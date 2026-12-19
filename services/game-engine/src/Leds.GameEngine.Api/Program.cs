using Leds.GameEngine.Api.Middleware;
using Leds.GameEngine.Api.DevTools;
using Leds.GameEngine.Application.DependencyInjection;
using Leds.GameEngine.Application.Combats.EncounterDrafts;
using Leds.GameEngine.Application.DevTools;
using Leds.GameEngine.Application.Runs.StartRun;
using Leds.GameEngine.Infrastructure.DependencyInjection;
using Leds.GameEngine.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Text;

const string CorsPolicyName = "LedsCorsPolicy";
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddHealthChecks();
builder.Services.AddProblemDetails();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddSingleton(provider =>
{
    var environment = provider.GetRequiredService<IWebHostEnvironment>();
    var configuration = provider.GetRequiredService<IConfiguration>();
    // Architecture C is the default in local development on this branch. Existing
    // saves keep their stored mode. Stop spatial creation separately from its reader.
    var enabled = environment.IsDevelopment() && configuration.GetValue("HallSpatialRun:Enabled", true);
    return new SpatialRunStartup(enabled,
        DefaultForNewRuns: enabled && configuration.GetValue("HallSpatialRun:DefaultForNewRuns", true),
        CombatEnabled: enabled && configuration.GetValue("HallSpatialRun:CombatEnabled", true));
});
builder.Services.AddGameEngineApplication();
builder.Services.AddGameEngineInfrastructure(builder.Configuration);
var enemyProfiles = builder.Configuration.GetSection("CatalogContent:CampaignEnemyProfiles").Get<CampaignEnemyProfile[]>() ?? [];
foreach (var builtIn in new[] { HallWatcherProfile.Create(), HallButlerProfile.Create(),
    DeveloperPlateauTraining.CampaignProfile(), DeveloperSentinelTraining.CampaignProfile() })
{
    if (!enemyProfiles.Any(profile => string.Equals(profile.EnemyKey, builtIn.EnemyKey, StringComparison.OrdinalIgnoreCase)))
        enemyProfiles = [.. enemyProfiles, builtIn];
}
builder.Services.AddSingleton(new CampaignEnemyProfiles(enemyProfiles));
builder.Services.AddSingleton<DeveloperCombatTrainingAccess>(provider =>
{
    var environment = provider.GetRequiredService<IWebHostEnvironment>();
    var configuration = provider.GetRequiredService<IConfiguration>();
    return new DeveloperCombatTrainingAccess(environment.IsDevelopment() && DevToolsOptions.FromConfiguration(configuration).Enabled
        && configuration.GetValue("CatalogContent:DeveloperTrainingEnabled", true));
});

var signingKey = builder.Configuration["Authentication:Jwt:SigningKey"];
if (string.IsNullOrWhiteSpace(signingKey) || Encoding.UTF8.GetByteCount(signingKey) < 32)
    throw new InvalidOperationException(
        "Authentication:Jwt:SigningKey must contain at least 32 UTF-8 bytes.");

var issuer = builder.Configuration["Authentication:Jwt:Issuer"] ?? "leds-player";
var audience = builder.Configuration["Authentication:Jwt:Audience"] ?? "leds-game-client";

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = issuer,
            ValidateAudience = true,
            ValidAudience = audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = "sub",
            RoleClaimType = "role"
        };
    });
builder.Services.AddAuthorization();

var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>()
    ?? Array.Empty<string>();

builder.Services.AddCors(options =>
{
    options.AddPolicy(CorsPolicyName, policy =>
    {
        policy
            .WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders("X-Correlation-Id");
    });
});

var app = builder.Build();

app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseMiddleware<CorrelationIdMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();

    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<GameEngineDbContext>();
    await dbContext.Database.MigrateAsync();
}

app.UseHttpsRedirection();

app.UseCors(CorsPolicyName);
app.UseAuthentication();
app.UseTraversalAvailability();
app.UseAuthorization();
app.UseMiddleware<SpatialRunBoundary>();

app.MapControllers();
app.MapHealthChecks("/health/live");
app.MapGameEngineDevTools();
app.MapDeveloperSandbox();

await app.RunAsync();

public partial class Program;
