using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Rooms;

namespace Leds.GameEngine.Domain.Combats.Tactical;

public sealed partial class TacticalCombat
{
    public const string WatcherKey = "canon.enemy.veilleur-tapis";
    public const string WatcherWard = "skill.hall.watcher.ward";
    public const string WatcherInquisition = "skill.hall.watcher.inquisition";
    public const string WatcherVigil = "skill.hall.watcher.vigil";
    public const string WatcherSight = "skill.hall.watcher.sight";
    public const string WatcherLantern = "skill.hall.watcher.lantern";
    public const string WatcherAttack = "skill.hall.watcher.attack";
    public const string WatcherMark = "hall.watcher.inquisition";
    public const string WatcherSentence = "hall.watcher.sentence";
    public const string WatcherMarkedBySight = "hall.watcher.sight";
    public const string WatcherProtected = "hall.watcher.ward";
    public const string WatcherMirror = "hall.watcher.mirror";
    public const string WatcherFury = "hall.watcher.fury";
    public const string WatcherSacrifice = "hall.watcher.vigil";
    public const string WatcherGrace = "hall.watcher.grace";
    public const string WatcherTransfer = "hall.watcher.transfer";
    public const string WatcherFocus = "hall.watcher.focus";
    private const string WatcherDamageSource = "hall.watcher.known-threat";
    private const string WatcherBlessingUsed = "hall.watcher.blessing-used";

    private Room? _watcherRoom;
    public bool? HallSconcesExtinguished => _watcherRoom?.HallSconcesExtinguished;
    public void BindHallSconces(Room room)
    {
        if (room.Id == RoomId && room.IsEntranceHall)
            _watcherRoom = room;
    }

    public static bool IsHallWatcher(Combatant actor) => actor.Side == CombatantSide.Enemy
        && actor.EnemyTalents is not null && actor.SourceDefinitionKey == WatcherKey;

    public static bool WatcherTalent(Combatant actor, string branch, int rank) =>
        IsHallWatcher(actor) && actor.EnemyTalents is { } tree && tree.BranchName == branch && tree.BranchRank >= rank;

    public static CombatStatusEffect? WatcherStatus(Combatant target, string key) =>
        target.StatusEffects.FirstOrDefault(effect => effect.Key == key);

    public void ApplyWatcherStatus(Combatant target, Combatant source, string key, string name, int amount,
        int turns = 0, bool add = false, CombatStat stat = CombatStat.None, bool asPercent = false, bool periodic = false,
        string? action = null)
    {
        if (target.IsDefeated) return;
        var clock = StatusClockFor(target.Id.Value);
        var effect = CombatStatusEffect.Create(key, name,
            periodic ? StatusEffectKind.DamageOverTime : StatusEffectKind.StatModifier,
            clock, turns * CombatTime.TicksPerTurn + (periodic ? 0 : 1), amount,
            tickInterval: periodic ? CombatTime.TicksPerTurn : 0, stat: stat,
            isMagnitudePercentOfBaseStat: asPercent, isPermanent: turns == 0,
            sourceCombatantId: source.Id.Value, sourceActionName: action ?? name, sourceCasterName: source.DisplayName);
        if (effect.IsVitalityPeriodic)
            target.ApplyStatusEffect(effect);
        else if (!add)
            target.ReplaceStatusEffect(effect);
        else if (WatcherStatus(target, key) is { } previous && !periodic)
        {
            // Keep the true stack magnitude even beyond the game's ordinary five-stack visual cap.
            var combined = previous.Magnitude + amount;
            target.ReplaceStatusEffect(CombatStatusEffect.Create(key, name, StatusEffectKind.StatModifier,
                clock, turns * CombatTime.TicksPerTurn + 1, combined, stat: stat, isMagnitudePercentOfBaseStat: asPercent, isPermanent: turns == 0,
                sourceCombatantId: source.Id.Value, sourceActionName: action ?? name, sourceCasterName: source.DisplayName));
        }
        else
        {
            target.ApplyStatusEffect(effect);
            WatcherStatus(target, key)?.ExtendDuration(effect.ExpiresAtTick);
        }
    }

    public bool RemoveWatcherStatus(Combatant target, string key)
    {
        if (WatcherStatus(target, key) is null) return false;
        target.RemoveStatusEffect(key);
        return true;
    }

    public Combatant? WatcherProtector(Combatant protectedAlly) =>
        WatcherStatus(protectedAlly, WatcherProtected)?.FirstStackSourceId is { } id
            ? Enemies.FirstOrDefault(e => e.Id.Value == id && !e.IsDefeated && IsHallWatcher(e))
            : null;

    public int WatcherSharedAmount(Combatant protector, int prospectiveVitalityLoss) =>
        WatcherPercent(prospectiveVitalityLoss,
            WatcherTalent(protector, "Vigie", 5) && WatcherStatus(protector, WatcherSacrifice) is not null ? 50 : 25);

    public static int WatcherPercent(int amount, int percent) =>
        (int)Math.Round(amount * percent / 100m, MidpointRounding.AwayFromZero);

    public static decimal WatcherIncomingMultiplier(Combatant target) =>
        1m + ((WatcherStatus(target, WatcherMark)?.Magnitude ?? 0)
             + (WatcherStatus(target, WatcherSentence)?.Magnitude ?? 0)
             + (WatcherStatus(target, WatcherMarkedBySight)?.Magnitude ?? 0)
             + (WatcherStatus(target, WatcherSacrifice)?.Magnitude ?? 0)
             - (WatcherStatus(target, WatcherGrace)?.Magnitude ?? 0)) / 100m;

    public CounterGuardRankChange? WatcherPull(Combatant target) =>
        target.IsDefeated ? null : ChangeFormationRank(target, SideBattleRank.Front);

    public bool WatcherObserveAllyDamage(Combatant target)
    {
        if (target.Side != CombatantSide.Enemy) return false;
        var watcher = Enemies.FirstOrDefault(e => (!e.IsDefeated || e == target) && WatcherTalent(e, "Vigie", 2));
        if (watcher is null) return false;
        if (target != watcher && WatcherProtector(target) != watcher)
            ApplyWatcherStatus(watcher, watcher, WatcherFury, "Colère de la Vigie", 2, add: true);
        if (target != watcher || !WatcherTalent(watcher, "Vigie", 3)
            || _watcherRoom is null || _watcherRoom.HallSconcesExtinguished
            || !Enemies.Any(e => !e.IsDefeated && WatcherStatus(e, WatcherProtected)?.FirstStackSourceId == watcher.Id.Value))
            return false;
        _watcherRoom.SetHallSconces(true);
        return true;
    }

    public void OnWatcherDefeated(Combatant target)
    {
        if (!IsHallWatcher(target)) return;
        if (WatcherStatus(target, WatcherSacrifice) is not null && _usedOnceSkillKeys.Add(WatcherBlessingUsed))
            foreach (var ally in Enemies.Where(e => !e.IsDefeated && e != target))
                ApplyWatcherStatus(ally, target, WatcherGrace, "Héritage de la Vigie", 15);
        foreach (var ally in Enemies)
        {
            if (WatcherStatus(ally, WatcherProtected)?.FirstStackSourceId != target.Id.Value) continue;
            RemoveWatcherStatus(ally, WatcherProtected);
            RemoveWatcherStatus(ally, WatcherMirror);
        }
    }

    // The durable damage tracker lives in the combat-local status snapshot. Its private
    // marker is filtered from the API; this is real PV damage, not the decaying threat score.
    public void RecordWatcherThreat(Combatant actor, int actualDamage)
    {
        if (actualDamage > 0 && actor.Side == CombatantSide.Player
            && Enemies.Any(e => !e.IsDefeated && WatcherTalent(e, "Clairvoyance", 1)))
            ApplyWatcherStatus(actor, actor, WatcherDamageSource, "Dégâts cumulés", actualDamage, add: true);
    }
    public static int WatcherThreat(Combatant target) => WatcherStatus(target, WatcherDamageSource)?.Magnitude ?? 0;
    public static bool IsPrivateWatcherMarker(string key) => key is WatcherDamageSource or WatcherFocus or WatcherTransfer;
}
