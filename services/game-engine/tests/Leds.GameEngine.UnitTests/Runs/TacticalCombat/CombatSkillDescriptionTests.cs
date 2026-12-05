using FluentAssertions;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common.Factories;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Leds.GameEngine.UnitTests.Combats.Presentation;

public sealed class CombatSkillDescriptionTests
{
    [Fact]
    public async Task ResumedEncounterIncludesOnlyDescriptionsOfItsActualSkills()
    {
        var (run, catalog, handler) = Fixture();
        catalog.Setup(gateway => gateway.ListSkillDefinitionsByKeysAsync(
            It.Is<IReadOnlyCollection<string>>(keys => keys.Contains("enemy.hit") && keys.Contains("ally.hit")),
            It.IsAny<CancellationToken>())).ReturnsAsync([
                Definition("enemy.hit", "Une frappe du gardien."),
                Definition("Ally.Hit", "  "),
                Definition("unseen.secret", "Ce sort ne fait pas partie du combat.")
            ]);

        var result = await handler.Handle(new(run.Id.Value), default);

        result.SkillDescriptions.Should().NotBeNull().And.ContainSingle()
            .Which.Should().Be(new KeyValuePair<string, string>("enemy.hit", "Une frappe du gardien."));
        catalog.VerifyAll();
    }

    [Fact]
    public async Task CatalogFailureDoesNotPreventResumingTheSnapshot()
    {
        var (run, catalog, handler) = Fixture();
        catalog.Setup(gateway => gateway.ListSkillDefinitionsByKeysAsync(
            It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Catalogue indisponible"));

        var restored = await handler.Handle(new(run.Id.Value), default);

        restored.Id.Should().Be(run.RequireActiveTacticalCombat().Id.Value);
        restored.SkillDescriptions.Should().BeNull();
    }

    private static (
        Run Run, Mock<ICatalogContentGateway> Catalog, GetCurrentTacticalCombatQueryHandler Handler) Fixture()
    {
        var ally = Combatant.CreateAlly("hero", "Porteur", "Guard", 25, skills: [Skill("ally.hit")]);
        var enemy = Combatant.CreateEnemy("warden", "Veilleur", "Guard", 25, [Skill("enemy.hit")]);
        var (run, _) = TestTacticalCombatHelper.CreateRunWithCombat(
            TestGameEngineFactory.CreateRun(), [ally], [enemy]);
        var repository = new Mock<IRunRepository>();
        repository.Setup(repo => repo.GetByIdAsync(run.Id, It.IsAny<CancellationToken>())).ReturnsAsync(run);
        var catalog = new Mock<ICatalogContentGateway>(MockBehavior.Strict);
        return (run, catalog, new GetCurrentTacticalCombatQueryHandler(repository.Object,
            catalog.Object, NullLogger<GetCurrentTacticalCombatQueryHandler>.Instance));
    }

    private static CombatantSkill Skill(string key) =>
        CombatantSkill.Create(key, key, "Damage", "SingleEnemy", "Damage", 0, 0, 6, emotionalRegister: "Neutral");

    private static CatalogSkillDefinition Definition(string key, string description) =>
        new(key, key, description, "Damage", "SingleEnemy", "Damage", 0, 0, 6, [], "Neutral");
}
