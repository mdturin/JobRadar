using JobRadar.Data;
using JobRadar.Functions;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

var builder = FunctionsApplication.CreateBuilder(args);

// Defaults ship next to the binary. Inserted first, so environment variables (Aspire, Azure app settings) still win.
builder.Configuration.Sources.Insert(0, new JsonConfigurationSource
{
    Path = "appsettings.json",
    Optional = false,
    FileProvider = new PhysicalFileProvider(AppContext.BaseDirectory),
});

builder.AddServiceDefaults();
builder.AddSqlServerDbContext<JobRadarDbContext>(JobRadarDbContext.ConnectionName);
builder.AddAzureQueueServiceClient("queues");
builder.Services.AddRadar(builder.Configuration);

builder.Build().Run();
