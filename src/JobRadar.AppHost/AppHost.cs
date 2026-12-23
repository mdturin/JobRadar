using Microsoft.Extensions.Configuration;

// Path-based project references: a Microsoft.NET.Sdk AppHost gets no generated Projects.* types in Aspire 17
// (see docs/spike-notes.md).
const string DefaultFetchSchedule = "0 0 5 * * *";

var builder = DistributedApplication.CreateBuilder(args);

// The end-to-end test sets Radar:UseDataVolume=false, so its rows never land in the local dev database.
var sql = builder.AddSqlServer("sql");
if (builder.Configuration.GetValue("Radar:UseDataVolume", defaultValue: true))
{
    sql.WithDataVolume();
}

var db = sql.AddDatabase("jobradar");

// Set Radar:QueuePort to let a system outside this AppHost read the found-jobs queue on a fixed port.
var queuePort = builder.Configuration.GetValue<int?>("Radar:QueuePort");
var storage = builder.AddAzureStorage("storage").RunAsEmulator(emulator =>
{
    if (queuePort is { } port)
    {
        emulator.WithQueuePort(port);
    }
});
var queues = storage.AddQueues("queues");

var migrations = builder.AddDotnetProject("migrations", "../JobRadar.MigrationService/JobRadar.MigrationService.csproj")
    .WithReference(db)
    .WaitFor(db);

// The timer's %Radar:FetchSchedule% is resolved by the Functions host, which never reads the worker's
// appsettings.json, so the AppHost always passes the schedule (UTC cron).
var functions = builder.AddAzureFunctionsProject("functions", "../JobRadar.Functions/JobRadar.Functions.csproj")
    .WithHostStorage(storage)
    .WithReference(db)
    .WithReference(queues)
    .WaitFor(storage)
    .WaitForCompletion(migrations)
    .WithEnvironment("Radar__FetchSchedule", builder.Configuration["Radar:FetchSchedule"] ?? DefaultFetchSchedule)
    .WithEnvironment("Radar__Feed__Enabled", builder.Configuration["Radar:Feed:Enabled"] ?? "false");

// The companies whose boards are read are personal, so they live in AppHost user-secrets, never in the repo:
//   dotnet user-secrets set Sources:Boards:Greenhouse:0 <board> --project src/JobRadar.AppHost
foreach (var (key, value) in builder.Configuration.GetSection("Sources:Boards").AsEnumerable())
{
    if (!string.IsNullOrWhiteSpace(value))
    {
        functions.WithEnvironment(key.Replace(":", "__", StringComparison.Ordinal), value);
    }
}

// Telegram is optional. Without these AppHost user-secrets, alerts go to the log instead:
//   dotnet user-secrets set Telegram:BotToken <token> --project src/JobRadar.AppHost
//   dotnet user-secrets set Telegram:ChatId <chat-id> --project src/JobRadar.AppHost
var botToken = builder.Configuration["Telegram:BotToken"];
var chatId = builder.Configuration["Telegram:ChatId"];
if (!string.IsNullOrWhiteSpace(botToken) && !string.IsNullOrWhiteSpace(chatId))
{
    var tokenParameter = builder.AddParameter("telegram-bot-token", botToken, secret: true);
    functions
        .WithEnvironment("Telegram__BotToken", tokenParameter)
        .WithEnvironment("Telegram__ChatId", chatId);
}

builder.Build().Run();
