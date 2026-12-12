using JobRadar.Data;
using JobRadar.MigrationService;

var builder = Host.CreateApplicationBuilder(args);
builder.AddServiceDefaults();
builder.AddSqlServerDbContext<JobRadarDbContext>(JobRadarDbContext.ConnectionName);
builder.Services.AddHostedService<Worker>();

builder.Build().Run();
