using FluentAssertions;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed class TacticalCombatDeepBranchCoverageTests
{
    [Fact]
    public void FleeRequiresALivingUnspentAllyAtTheRearAndAPermittedEncounter()
    {
        CreateCombat().CanFlee.Should().BeFalse();
        var escapable = CreateCombat(canFlee: true);
        escapable.CanFlee.Should().BeTrue();
        var completed = RehydrateFrom(escapable, status: CombatStatus.Completed);
        completed.CanFlee.Should().BeFalse();

        escapable.MarkActiveCombatantActed();
        escapable.CanFlee.Should().BeFalse();
    }

    [Fact]
    public void CreateRejectsEmptyOversizedAndDuplicateFormations()
    {
        Assert.Throws<DomainException>(() => CreateCombat([], [Enemy("enemy")]));
        Assert.Throws<DomainException>(() => CreateCombat([Ally("ally")], []));
        var oversized = Enumerable.Range(0, Run.MaxPartySize + 1)
            .Select(index => Ally($"ally-{index}"))
            .ToArray();
        Assert.Throws<DomainException>(() => CreateCombat(oversized, [Enemy("enemy")]));

        var sameSlot = new SideBattlePosition(SideBattleRank.Front, 0);
        Assert.Throws<DomainException>(() => TacticalCombat.Create(
            CombatId.New(), RunId.New(), RoomId.New(), NodeId.New(),
            [(Ally("a"), sameSlot), (Ally("b"), sameSlot)],
            [(Enemy("enemy"), sameSlot)], DateTime.UtcNow,
            emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create()));
    }

    [Fact]
    public void Rehydrate_ShouldNormalizeOptionalCollectionsCooldownsAndActivationCounts()
    {
        var original = CreateCombat();
        var ally = original.Allies.Single();
        var enemy = original.Enemies.Single();
        var unknown = Guid.NewGuid();
        var restored = TacticalCombat.Rehydrate(
            original.Id, original.RunId, original.RoomId, original.NodeId,
            [ally], [enemy],
            new Dictionary<Guid, SideBattlePosition>
            {
                [ally.Id.Value] = original.PositionOf(ally.Id.Value),
                [enemy.Id.Value] = original.PositionOf(enemy.Id.Value)
            },
            new Dictionary<Guid, TacticalCombat.TacticalTurnState>
            {
                [ally.Id.Value] = new(false)
            },
            [ally.Id.Value, enemy.Id.Value], 0, 2, CombatStatus.Active, DateTime.UtcNow,
            usedOnceSkillKeys: ["", "skill.once"],
            skillCooldowns: new Dictionary<(Guid CombatantId, string SkillKey), int>
            {
                [(ally.Id.Value, "positive")] = 2,
                [(ally.Id.Value, "zero")] = 0,
                [(unknown, "other")] = 3
            },
            activationCounts: new Dictionary<Guid, int> { [ally.Id.Value] = -4, [enemy.Id.Value] = 3 },
            lastActivationUsedMagic: new Dictionary<Guid, bool> { [enemy.Id.Value] = true },
            cannotRevive: [ally.Id.Value],
            emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());

        restored.HasUsedOnceSkill("skill.once").Should().BeTrue();
        restored.HasUsedOnceSkill("").Should().BeFalse();
        restored.RemainingCooldown(ally.Id.Value, "positive").Should().Be(2);
        restored.RemainingCooldown(ally.Id.Value, "zero").Should().Be(0);
        restored.CooldownsOf(ally.Id.Value).Should().ContainSingle().Which.Key.Should().Be("positive");
        restored.CooldownsOf(enemy.Id.Value).Should().BeEmpty();
        restored.ActivationCounts[ally.Id.Value].Should().Be(0);
        restored.ActivationCounts[enemy.Id.Value].Should().Be(3);
        restored.LastActivationUsedMagic[ally.Id.Value].Should().BeFalse();
        restored.LastActivationUsedMagic[enemy.Id.Value].Should().BeTrue();
        restored.CannotRevive.Should().Contain(ally.Id.Value);
    }

    [Fact]
    public void Revive_ShouldCoverUnknownLivingForbiddenAndSuccessfulRevival()
    {
        var user = Ally("user");
        var fallen = Ally("fallen");
        fallen.MarkDefeated();
        var combat = CreateCombat([user, fallen], [Enemy("enemy")]);

        Assert.Throws<DomainException>(() => combat.Revive(Guid.NewGuid(), 10));
        Assert.Throws<DomainException>(() => combat.Revive(user.Id.Value, 10));

        var forbidden = RehydrateFrom(combat, cannotRevive: [fallen.Id.Value]);
        Assert.Throws<DomainException>(() => forbidden.Revive(fallen.Id.Value, 10));

        var destination = combat.PositionOf(fallen.Id.Value);
        combat.Revive(fallen.Id.Value, 25);
        fallen.IsDefeated.Should().BeFalse();
        fallen.CurrentVitality.Should().Be(25);
        combat.PositionOf(fallen.Id.Value).Should().Be(destination);
    }

    [Fact]
    public void MirrorPostDeathAndCombatantLookup_ShouldCoverAllGuards()
    {
        var disabled = CreateCombat();
        var ally = disabled.Allies.Single();
        var enemy = disabled.Enemies.Single();
        disabled.TryConsumeMirrorTrigger(ally).Should().BeFalse();
        disabled.RegisterCombatantDefeated();
        disabled.NextActionRestrictedToBasicAttack.Should().BeFalse();
        disabled.GetFastestLivingEnemy().Should().Be(enemy);
        Assert.Throws<DomainException>(() => disabled.PositionOf(Guid.NewGuid()));

        var enabled = CreateCombat(mirrorEnabled: true, postDeathBasicAttackOnlyEnabled: true);
        var enabledAlly = enabled.Allies.Single();
        var enabledEnemy = enabled.Enemies.Single();
        enabled.TryConsumeMirrorTrigger(enabledEnemy).Should().BeFalse();
        enabled.TryConsumeMirrorTrigger(enabledAlly).Should().BeTrue();
        enabled.TryConsumeMirrorTrigger(enabledAlly).Should().BeFalse();
        enabled.RegisterCombatantDefeated();
        enabled.NextActionRestrictedToBasicAttack.Should().BeTrue();
        enabled.ConsumeBasicAttackRestriction();
        enabled.NextActionRestrictedToBasicAttack.Should().BeFalse();

        enabledEnemy.MarkDefeated();
        enabled.GetFastestLivingEnemy().Should().BeNull();
    }

    [Fact]
    public void OnceSkillAndEquipmentTrigger_ShouldCoverBlankDuplicateAndFirstSecondTriggerPaths()
    {
        var combat = CreateCombat();
        Assert.Throws<DomainException>(() => combat.MarkOnceSkillUsed(" "));
        combat.MarkOnceSkillUsed("skill.once");
        Assert.Throws<DomainException>(() => combat.MarkOnceSkillUsed("skill.once"));
        var actor = combat.Allies.Single().Id.Value;
        combat.TryConsumeEquipmentTrigger(actor, "trigger").Should().BeTrue();
        combat.TryConsumeEquipmentTrigger(actor, "trigger").Should().BeFalse();

        var completed = RehydrateFrom(combat, status: CombatStatus.Completed);
        Assert.Throws<DomainException>(() => completed.MarkOnceSkillUsed("another"));
    }

    private static TacticalCombat CreateCombat(
        bool canFlee = false,
        bool mirrorEnabled = false,
        bool postDeathBasicAttackOnlyEnabled = false) =>
        CreateCombat([Ally("ally")], [Enemy("enemy")], canFlee,
            mirrorEnabled, postDeathBasicAttackOnlyEnabled);

    private static TacticalCombat CreateCombat(
        IReadOnlyCollection<Combatant> allies,
        IReadOnlyCollection<Combatant> enemies,
        bool canFlee = false,
        bool mirrorEnabled = false,
        bool postDeathBasicAttackOnlyEnabled = false)
    {
        var allyPlacements = allies.Select((combatant, index) =>
            (combatant, new SideBattlePosition(SideBattleRank.Back, index))).ToArray();
        var enemyPlacements = enemies.Select((combatant, index) =>
            (combatant, new SideBattlePosition(SideBattleRank.Front, index))).ToArray();
        return TacticalCombat.Create(
            CombatId.New(), RunId.New(), RoomId.New(), NodeId.New(),
            allyPlacements, enemyPlacements, DateTime.UtcNow,
            canFlee: canFlee,
            miroirEnabled: mirrorEnabled,
            postDeathBasicAttackOnlyEnabled: postDeathBasicAttackOnlyEnabled,
            emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
    }

    private static TacticalCombat RehydrateFrom(
        TacticalCombat combat,
        CombatStatus? status = null,
        IReadOnlyCollection<Guid>? cannotRevive = null) =>
        TacticalCombat.Rehydrate(
            combat.Id, combat.RunId, combat.RoomId, combat.NodeId,
            combat.Allies, combat.Enemies, combat.Positions,
            combat.Allies.Concat(combat.Enemies)
                .ToDictionary(c => c.Id.Value, c => combat.TurnStateOf(c.Id.Value)),
            combat.InitiativeOrder, 0, combat.RoundNumber, status ?? combat.Status, combat.CreatedAtUtc,
            canFlee: combat.FleePermitted,
            cannotRevive: cannotRevive,
            emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());

    private static Combatant Ally(string key) => Combatant.CreateAlly($"ally.{key}", key, "Hero", 100);
    private static Combatant Enemy(string key) => Combatant.CreateEnemy($"enemy.{key}", key, "Enemy", 100);
}
