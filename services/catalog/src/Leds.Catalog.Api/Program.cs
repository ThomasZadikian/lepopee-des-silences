using Leds.Catalog.Api.Middleware;
using Leds.Catalog.Application.DependencyInjection;
using Leds.Catalog.Infrastructure.DependencyInjection;
using Leds.Catalog.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCatalogApplication();
builder.Services.AddCatalogInfrastructure(builder.Configuration);

builder.Services.AddControllers();
builder.Services.AddHealthChecks();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

app.UseCatalogExceptionHandling();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
    if (app.Environment.IsDevelopment())
        await dbContext.Database.MigrateAsync();

    var runsEnabled = app.Configuration.GetValue<bool>("CatalogContent:RunsEnabled");
    var hallCombatLoop = app.Configuration.GetValue("CatalogContent:PublishHallCombatLoop", false);
    // The Hall stage deliberately does not import the previous catalogue.
    if (runsEnabled && !hallCombatLoop && app.Configuration.GetValue<bool>("CatalogSeed:ApplyOnStartup"))
    {
        var externalSeeder = scope.ServiceProvider.GetRequiredService<ExternalCatalogContentSeeder>();
        await externalSeeder.ApplyAsync();
    }

    if (hallCombatLoop)
    {
        await CatalogHallCombatLoopBootstrap.ApplyAsync(dbContext);
        await CatalogPalierBootstrap.ApplyAsync(dbContext);
    }
    else if (app.Configuration.GetValue("CatalogContent:PublishHallWatcher", false))
        await CatalogHallWatcherBootstrap.ApplyAsync(dbContext);

    var integrityValidator = scope.ServiceProvider.GetRequiredService<CatalogIntegrityValidator>();
    if (runsEnabled)
    {
        await CatalogCampaignLawsBootstrap.ApplyAsync(dbContext);
        await integrityValidator.ValidateAsync(hallCombatLoop: hallCombatLoop);
    }
    else
    {
        await CatalogDraftBootstrap.EnsureCharacterArchetypeAsync(dbContext);
        await integrityValidator.ValidateDraftAsync();
    }
}

app.MapControllers();
app.MapHealthChecks("/health/live");

app.Run();

public partial class Program;
