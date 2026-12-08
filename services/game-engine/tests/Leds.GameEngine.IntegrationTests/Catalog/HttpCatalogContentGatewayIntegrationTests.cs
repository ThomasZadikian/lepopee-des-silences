extern alias CatalogApi;

using FluentAssertions;
using CatalogApi::Leds.Catalog.Api;
using Leds.GameEngine.Application.Catalog.Contracts;
using Leds.GameEngine.Infrastructure.Catalog;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace Leds.GameEngine.IntegrationTests.Catalog;

public sealed class HttpCatalogContentGatewayIntegrationTests : IAsyncLifetime
{
    private PostgreSqlContainer _container = null!;
    private WebApplicationFactory<CatalogApiAssemblyMarker> _factory = null!;
    private HttpCatalogContentGateway _gateway = null!;

    public async Task InitializeAsync()
    {
        _container = new PostgreSqlBuilder("postgres:16")
            .Build();
        await _container.StartAsync();

        _factory = new WebApplicationFactory<CatalogApiAssemblyMarker>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureServices(services =>
                {
                    services.Configure<Microsoft.AspNetCore.Http.Json.JsonOptions>(_ => { });
                });

                builder.UseSetting(
                    "ConnectionStrings:CatalogDb",
                    _container.GetConnectionString());
                builder.UseSetting("CatalogContent:RunsEnabled", "false");
                builder.UseSetting("CatalogSeed:ApplyOnStartup", "true");
            });

        var httpClient = _factory.CreateClient();
        _gateway = new HttpCatalogContentGateway(httpClient);
    }

    public async Task DisposeAsync()
    {
        _factory?.Dispose();
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    [Fact]
    public async Task EmptyDraftDoesNotRepublishLegacyGameplay()
    {
        (await _gateway.ListActivePalaceLawDefinitionsAsync()).Should().BeEmpty();
        (await _gateway.ListAvailableCurseDefinitionsAsync()).Should().BeEmpty();
        (await _gateway.ListNpcDefinitionsAsync()).Should().BeEmpty();
        (await _gateway.GetItemDefinitionByKeyAsync("canon.item.tome-38")).IsFailure.Should().BeTrue();
        (await _gateway.GetEffectSetByKeyAsync("effect.law.silence-du")).IsFailure.Should().BeTrue();
        (await _gateway.GetRewardTemplateByKeyAsync("reward.item.default")).IsFailure.Should().BeTrue();
        (await _gateway.GetEnemyDefinitionByKeyAsync("canon.enemy.lamiz")).Should().BeNull();
        (await _gateway.GetSkillDefinitionByKeyAsync("skill.basic.strike")).Should().BeNull();
        (await _gateway.GetRoomBossProfileAsync("Memory")).Should().BeNull();
    }

    [Fact]
    public async Task DraftPreservesGatewayContractsForMissingDefinitions()
    {
        var law = await _gateway.GetPalaceLawDefinitionByKeyAsync("law-nonexistent");
        law.IsFailure.Should().BeTrue();
        law.Error.Code.Should().Be("catalog.palace_law_definition_not_found");
        var curse = await _gateway.GetCurseDefinitionByKeyAsync("curse-nonexistent");
        curse.IsFailure.Should().BeTrue();
        curse.Error.Code.Should().Be("catalog.curse_definition_not_found");
        var item = await _gateway.GetItemDefinitionByKeyAsync("item-nonexistent");
        item.IsFailure.Should().BeTrue();
        item.Error.Code.Should().Be("catalog.item_definition_not_found");
        var effect = await _gateway.GetEffectSetByKeyAsync("effect-nonexistent");
        effect.IsFailure.Should().BeTrue();
        effect.Error.Code.Should().Be("catalog.effect_set_not_found");
        var reward = await _gateway.GetRewardTemplateByKeyAsync("reward-nonexistent");
        reward.IsFailure.Should().BeTrue();
        reward.Error.Code.Should().Be("catalog.reward_template_not_found");
        (await _gateway.GetEnemyDefinitionByKeyAsync("enemy-nonexistent")).Should().BeNull();
        (await _gateway.GetSkillDefinitionByKeyAsync("skill-nonexistent")).Should().BeNull();
        (await _gateway.GetRoomBossProfileAsync("UnknownRoomType")).Should().BeNull();
    }

    // ── Anti-regression: no method throws NotAvailableYet ─────────────

    [Fact]
    public void NoMethod_ShouldThrow_NotAvailableYet()
    {
        var gatewayType = typeof(HttpCatalogContentGateway);
        var methods = gatewayType.GetMethods(
            System.Reflection.BindingFlags.Public |
            System.Reflection.BindingFlags.Instance)
            .Where(m => m.DeclaringType == gatewayType);

        foreach (var method in methods)
        {
            if (method.GetParameters().Length == 0)
            {
                continue;
            }

            var parameters = method.GetParameters()
                .Select(p => p.ParameterType == typeof(CancellationToken)
                    ? CancellationToken.None
                    : p.HasDefaultValue
                        ? p.DefaultValue
                        : GetDefault(p.ParameterType))
                .ToArray();

            var invocation = () =>
            {
                try
                {
                    var task = method.Invoke(_gateway, parameters);
                    if (task is Task t)
                    {
                        t.GetAwaiter().GetResult();
                    }
                }
                catch (System.Reflection.TargetInvocationException ex)
                    when (ex.InnerException is CatalogGatewayException cge
                        && cge.Message.Contains("not available"))
                {
                    throw cge;
                }
            };

            invocation.Should().NotThrow<CatalogGatewayException>(
                because: $"{method.Name} should not throw NotAvailableYet");
        }
    }

    private static object? GetDefault(Type type)
    {
        return type.IsValueType ? Activator.CreateInstance(type) : null;
    }
}
