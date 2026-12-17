using FluentAssertions;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.Runs;

public sealed class RunCombatStatsProjectionTests
{
    [Theory]
    [InlineData("the-world", 45, 37, 22, 28, 20)]
    [InlineData("crazy-diamond", 45, 34, 23, 35, 18)]
    public void RunProjectsBaseEquipmentAndTalentStatsThatMatchCombatOpening(
        string branch, int attack, int defense, int speed, int magicAttack, int magicDefense)
    {
        var gear = RunCharacterStatSnapshot.Create(109, 41, 31, 8, 18, 0, 7, 91, 0, 25, 16);
        var mina = RunCharacterSnapshot.Create(Guid.NewGuid(), "character.mina", "Mina", gear, [],
            emotionalRegisterCode: "Folie");
        mina.SetEquipmentBaseline(new(85, 13, 7, 0, 18, 0, 4, 67, 0, 10, 7, 4, []));
        mina.ReplaceTalentKeys([$"mina.{branch}.1"]);
        mina.SetEquipmentEvasion(5);
        mina.UpdateCurrentResources(70, 50);

        var run = TestGameEngineFactory.CreateRun();
        run.AttachPlayerSnapshot(RunPlayerSnapshot.Create(run.PlayerId, "Joueur",
            [
                RunCharacterSnapshot.Create(Guid.NewGuid(), "character.player.self", "Le Porteur",
                    RunCharacterStatSnapshot.Create(100, 12, 6, 0, 10, 0, 0, 85, 0), [],
                    emotionalRegisterCode: "Neutral"),
                mina,
            ], DateTimeOffset.UtcNow));

        var reloaded = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run));
        var member = RunPartySnapshotDto.FromDomain(reloaded.PlayerSnapshot, reloaded.PlayerState)!
            .Members.Single(member => member.Id == mina.CharacterId);

        member.CombatLevel.Should().Be(2);
        member.CurrentVitality.Should().Be(77);
        member.Mana.Should().Be(55);
        member.MaxVitality.Should().Be(120);
        member.MaxMana.Should().Be(100);
        var stats = member.CombatStats!.ToDictionary(row => row.Stat);
        stats["AttackPower"].Should().Be(new RunCombatStatDto("AttackPower", 13, 28, attack - 41, attack));
        stats["Defense"].Total.Should().Be(defense);
        stats["Speed"].Total.Should().Be(speed);
        stats["MagicAttack"].Should().Be(new RunCombatStatDto("MagicAttack", 10, 15, magicAttack - 25, magicAttack));
        stats["MagicDefense"].Total.Should().Be(magicDefense);
        stats["Evasion"].Should().Be(new RunCombatStatDto("Evasion", 0, 5, 0, 5));
        stats["StartingGuard"].Should().Be(new RunCombatStatDto("StartingGuard", 0, 8, 1, 9));
        stats.Keys.Should().NotContain("Initiative");

        var ally = Combatant.Create(CombatantId.New(), mina.DefinitionKey, mina.DisplayName, CombatantSide.Player,
            "Companion", gear.MaxVitality, mina.CurrentVitality, gear.StartingGuard, 0, mina.CurrentMana,
            0, attackPower: gear.AttackPower, defense: gear.Defense, speed: gear.Speed, focus: gear.Focus,
            maxMana: gear.Mana, magicAttack: gear.MagicAttack, magicDefense: gear.MagicDefense);
        ally.ApplyStatusEffect(CombatStatusEffect.Create(Combatant.EquipmentEvasionKey, "Esquive",
            StatusEffectKind.StatModifier, 0, 0, magnitude: 5, stat: CombatStat.Evasion, isPermanent: true));
        var enemy = Combatant.CreateEnemy("enemy.sentinel", "Sentinelle", "Guard", 80, speed: 99);
        TacticalCombat.Create(CombatId.New(), run.Id, RoomId.New(), NodeId.New(),
            [(ally, new SideBattlePosition(SideBattleRank.Front, 0))], [(enemy, new SideBattlePosition(SideBattleRank.Front, 0))],
            DateTime.UtcNow, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create(),
            heroKits: new Dictionary<Guid, (IReadOnlyCollection<CombatantSkill>, int)>
            {
                [ally.Id.Value] = (MinaCombatKit.Skills(mina.TalentKeys), 1)
            });

        stats["AttackPower"].Total.Should().Be(ally.EffectiveAttackPower);
        stats["Defense"].Total.Should().Be(ally.EffectiveDefense);
        stats["MagicDefense"].Total.Should().Be(ally.EffectiveMagicDefense);
        stats["MagicAttack"].Total.Should().Be(ally.EffectiveMagicAttack);
        stats["Speed"].Total.Should().Be(ally.EffectiveSpeed);
        stats["Focus"].Total.Should().Be(ally.EffectiveFocus);
        stats["Evasion"].Total.Should().Be(ally.EffectiveEvasion);
        stats["StartingGuard"].Total.Should().Be(ally.Guard);
        stats["MaxVitality"].Total.Should().Be(ally.MaxVitality);
        stats["Mana"].Total.Should().Be(ally.MaxMana);
        member.CurrentVitality.Should().Be(ally.CurrentVitality);
        member.Mana.Should().Be(ally.Mana);
    }
}
