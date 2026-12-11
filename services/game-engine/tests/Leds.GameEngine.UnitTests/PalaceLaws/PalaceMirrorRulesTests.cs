using FluentAssertions;
using Leds.GameEngine.Application.PalaceLaws;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.UnitTests.PalaceLaws;

public sealed class PalaceMirrorRulesTests
{
    [Fact]
    public void CopiesStandardCampaignOffenseButNotNativeActionsOrSupport()
    {
        var ally = Combatant.CreateAlly("character.mina", "Mina", "Hero", 100);
        var enemy = Combatant.CreateEnemy("enemy.test", "Ennemi", "Enemy", 100);
        var studiousAlly = Combatant.CreateAlly("character.thomas", "Thomas", "Hero", 100);
        var standProud = CombatantSkill.Create(MinaCombatKit.StandProud, "Stand Proud", "Damage",
            "SingleEnemy", "Damage", 12, 0, 18, emotionalRegister: "Neutral");
        var copy = PalaceMirrorRules.OffensiveCopy(standProud, ally, [enemy]);
        copy.Should().NotBeNull();
        copy!.BasePower.Should().Be(18);
        copy.ManaCost.Should().Be(0);
        var analyst = ThomasTalents.Skills([ThomasTalents.Node(2, 1)]).Single(skill => skill.Key == ThomasTalents.Analyst);
        PalaceMirrorRules.OffensiveCopy(analyst, studiousAlly, [enemy])!.EffectType.Should().Be("Damage");
        PalaceMirrorRules.OffensiveCopy(analyst, studiousAlly, [ally]).Should().BeNull();
        PalaceMirrorRules.OffensiveCopy(TacticalBasicAttack.For(ally), ally, [enemy]).Should().BeNull();
    }
}
