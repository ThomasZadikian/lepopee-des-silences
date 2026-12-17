using System.Text.Json;
using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    [Fact]
    public void AnOldGardienneMarkerDoesNotRedirectDamageOrExposeAnAction()
    {
        var rear = Ally("rear", "Mina", "Support", 100, speed: 10);
        var front = Ally("front", "Porteur", "Guard", 100, speed: 20);
        var strike = Skill("test.retired.gardienne.strike", "Physical");
        var enemy = Combatant.CreateEnemy("enemy", "Sentinelle", "Guard", 100, [strike], speed: 15);
        enemy.ApplyEquipmentCombatModifiers(100, 0, 0);
        front.GainGuard(10);
        var original = Make([(front, SideBattleRank.Front), (rear, SideBattleRank.Middle)],
            [(enemy, SideBattleRank.Front)]);
        original.MarkOnceSkillUsed("equipment:opaque-key");
        var entity = TacticalCombatPersistenceMapper.ToEntity(original, original.RunId.Value);
        entity.TacticalUsedOnceSkillKeysCsv += $";@support:granted;@support:used;@support:ward:{rear.Id.Value:N}:{front.Id.Value:N}";
        var combat = TacticalCombatPersistenceMapper.ToDomain(entity, original.EmotionalAffinityMatrix);
        combat.UsedOnceSkillKeys.Should().Equal("equipment:opaque-key");
        var ally = combat.Allies.Single(unit => unit.Id == rear.Id);
        var result = new CombatSkillEffectResolver().Resolve(combat, combat.Enemies.Single(), strike, [ally]);
        result.AllyRedirects.Should().BeNull();
        ally.CurrentVitality.Should().BeLessThan(100);
        combat.Allies.Single(unit => unit.Id == front.Id).Guard.Should().Be(10);
        JsonSerializer.Serialize(TacticalCombatRuntimeDto.FromDomain(combat)).Should().NotContain("AllySupport");
    }
}
