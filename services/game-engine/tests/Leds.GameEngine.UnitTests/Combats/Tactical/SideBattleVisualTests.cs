using System.Text.Json;
using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    [Theory]
    [InlineData(null, "fist")]
    [InlineData("item.starter.porteur.weapon", "sword")]
    [InlineData("weapon.lame-seuil", "sword")]
    [InlineData("weapon.dagues-murmure", "dagger")]
    [InlineData("weapon.lance-pelerin", "spear")]
    [InlineData("weapon.espadon-cendre", "greatsword")]
    [InlineData("item.weapon.arc-relieur", "bow")]
    [InlineData("weapon.arbalete-protocole", "crossbow")]
    [InlineData("item.weapon.marteau-forge", "hammer")]
    [InlineData("item.weapon.baton-silences", "staff")]
    [InlineData("weapon.grimoire-orage", "grimoire")]
    [InlineData("item.palace-starter.epee", "sword")]
    [InlineData("item.palace-starter.baton", "staff")]
    [InlineData("item.palace-starter.livre.rare", "grimoire")]
    [InlineData("item.palace-starter.sceptre.chromatic.magicdefense", "sceptre")]
    [InlineData("item.weapon.unknown", "generic")]
    public void StrikeVisualUsesMainWeaponFamilyNeverTheDisplayName(string? weapon, string visual)
    {
        var strike = CombatantSkill.Create("skill.basic.strike", "Arc, Griffe ou Bâton ?",
            "Damage", "SingleEnemy", "Damage", 0, 0, 5, emotionalRegister: "Neutral");

        TacticalActionVisual.ForSkill(strike, weapon).Should().Be(visual);
    }

    [Fact]
    public void ActualWeaponOverridesUnarmedTemplateCue()
    {
        var strike = CombatantSkill.Create("skill.basic.strike", "Frappe",
            "Damage", "SingleEnemy", "Damage", 0, 0, 5, tags: ["visual:fist"], emotionalRegister: "Neutral");
        TacticalActionVisual.ForSkill(strike, "weapon.arc-souvenir").Should().Be("bow");
    }

    [Theory]
    [InlineData("canon.skill.griffe-dos", "Physical", null, "claw")]
    [InlineData("test.skill.epee-balaye", "Physical", null, "sword")]
    [InlineData("test.skill.arc-d-or", "Magic", null, "magic")]
    [InlineData("test.skill.arcane", "Physical", null, "generic")]
    [InlineData("test.skill.blade", "Physical", "visual:claw", "claw")]
    [InlineData("test.skill.uncoded", "Magic", "visual:staff", "staff")]
    [InlineData("test.skill.uncoded", "Physical", "visual:bogus", "generic")]
    public void AuthoredTagsAndStableKeysClassifyAttacks(
        string key, string category, string? tag, string visual)
    {
        var skill = CombatantSkill.Create(key, "Nom localisé indifférent", "Damage", "SingleEnemy", "Damage",
            0, 0, 7, tags: tag is null ? [] : [tag], category: category, emotionalRegister: "Neutral");

        TacticalActionVisual.ForSkill(skill).Should().Be(visual);
    }

    [Fact]
    public void DefenseAndRiposteHaveTheirOwnWireCues()
    {
        var guard = CombatantSkill.Create("test.skill.barrier", "Garde", "Defense", "Self", "AddCurrentGuard",
            0, 0, 5, category: "Magic", emotionalRegister: "Neutral");
        TacticalActionVisual.ForSkill(guard).Should().Be("guard");
        TacticalActionVisual.ForSkill(Skill(TacticalCombat.CounterGuardRiposteKey, "Physical")).Should().Be("riposte");

        using var present = JsonDocument.Parse(JsonSerializer.Serialize(
            TacticalCombatEventDto.Skill(Guid.NewGuid(), "Porteur", guard.Key, guard.DisplayName, Guid.NewGuid(), [],
                visual: TacticalActionVisual.ForSkill(guard)),
            new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        present.RootElement.GetProperty("visual").GetString().Should().Be("guard");

        using var absent = JsonDocument.Parse(JsonSerializer.Serialize(
            TacticalCombatEventDto.Move(Guid.NewGuid(), "Porteur"), new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        absent.RootElement.TryGetProperty("visual", out _).Should().BeFalse();
    }

    [Fact]
    public async Task SkillEndpointUsesActingCompanionsWeaponNotTheProtagonists()
    {
        var combatantKey = Guid.NewGuid();
        var heroKey = Guid.NewGuid();
        var strike = Skill("skill.basic.strike", "Physical");
        var protagonist = Ally("hero", "Porteur", "Protagonist", 100, speed: 10);
        var companion = Combatant.Create(CombatantId.New(), "companion", "Mina", CombatantSide.Player,
            "Support", 100, 100, 0, 0, 0, 0, [strike], speed: 20,
            characterInstanceId: combatantKey);
        var enemy = Combatant.CreateEnemy("e", "Sentinelle", "Guard", 100, speed: 4);
        var run = TestGameEngineFactory.CreateRun();
        run.AttachPlayerSnapshot(RunPlayerSnapshot.Create(run.PlayerId, "Porteur",
        [
            RunCharacterSnapshot.Create(heroKey, "hero", "Porteur", RunCharacterStatSnapshot.CreateDefault(), [], emotionalRegisterCode: "Neutral",
                equipmentLoadout: [new(Guid.NewGuid(), null, "weapon.lame-seuil", "MainWeapon")]),
            RunCharacterSnapshot.Create(combatantKey, "companion", "Mina", RunCharacterStatSnapshot.CreateDefault(), [], emotionalRegisterCode: "Neutral",
                equipmentLoadout: [new(Guid.NewGuid(), null, "weapon.dagues-murmure", "MainWeapon")])
        ], DateTimeOffset.UtcNow));
        Make([(protagonist, SideBattleRank.Front), (companion, SideBattleRank.Front)],
            [(enemy, SideBattleRank.Front)], run: run);
        var handler = new UseTacticalSkillCommandHandler(RepositoryWith(run), new CombatSkillEffectResolver(),
            Mock.Of<ICombatResolutionService>(), Mock.Of<IRewardOfferRepository>(), Mock.Of<IClock>(), EmptyDriver());

        var response = await handler.Handle(new(run.Id.Value, strike.Key, enemy.Id.Value, false, companion.Id.Value), default);

        response.Events.Should().ContainSingle()
            .Which.Should().Match<TacticalCombatEventDto>(action => action.ActorId == companion.Id.Value && action.Visual == "dagger");
    }
}
