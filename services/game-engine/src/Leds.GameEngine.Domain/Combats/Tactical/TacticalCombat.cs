using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Combat au tour par tour : formations sur trois rangs et initiative par vitesse.</summary>
public sealed partial class TacticalCombat : ICombatContext
{
    private readonly List<Combatant> _allies;
    private readonly List<Combatant> _enemies;
    private readonly Dictionary<Guid, SideBattlePosition> _positions;
    private readonly Dictionary<Guid, TacticalTurnState> _turnStates = new();
    private readonly Dictionary<(Guid CombatantId, string SkillKey), decimal> _skillCooldowns = new();
    private readonly Dictionary<Guid, int> _activationCounts = new();
    private readonly Dictionary<Guid, bool> _lastActivationUsedMagic = new();
    // One handoff can auto-skip several activations. Preserve their ticks in order.
    private readonly List<ActivationTicks> _activationStatusTicks = [];
    public sealed record ActivationTicks(
        Guid CombatantId, string Name, IReadOnlyCollection<StatusTickEvent> Ticks,
        IReadOnlyList<PeriodicStatusSnapshot>? PeriodicEffectsAfter = null,
        IReadOnlyList<PeriodicStatusSnapshot>? PeriodicEffectsBefore = null,
        IReadOnlyList<NonVitalityStatusSnapshot>? NonVitalityEffectsAfter = null,
        IReadOnlyList<NonVitalityStatusSnapshot>? NonVitalityEffectsBefore = null,
        int? MaxVitalityBefore = null,
        int? MaxVitalityAfter = null,
        int VitalityCapacityDelta = 0, bool CounterGuardExpired = false, CounterGuardRankChange? ForcedRankChange = null,
        bool SecondOpeningExpired = false, Guid? HallSconcesExtinguishedBy = null,
        IReadOnlyList<PeriodicRecovery>? BleedingRecoveries = null, int ManaRestored = 0);
    public sealed record PeriodicRecovery(Guid RecipientId,int Vitality,int Mana);
    private readonly HashSet<Guid> _cannotRevive = [];
    private readonly HashSet<string> _usedOnceSkillKeys = new(StringComparer.Ordinal);
    private readonly Dictionary<Guid, HashSet<string>> _equippedItemKeys;
    private List<Guid> _initiativeOrder = [];
    private int _activeIndex;

    private TacticalCombat(
        CombatId id,
        RunId runId,
        RoomId roomId,
        NodeId nodeId,
        List<Combatant> allies,
        List<Combatant> enemies,
        Dictionary<Guid, SideBattlePosition> positions,
        DateTime createdAtUtc,
        bool canFlee = false,
        RiskTier riskTier = RiskTier.Calme,
        IReadOnlyDictionary<Guid, IReadOnlyCollection<string>>? equippedItemKeys = null,
        EmotionalAffinityMatrixSnapshot? emotionalAffinityMatrix = null,
        bool turnOrderReversed = false,
        bool turnOrderLocked = false)
    {
        Id = id;
        RunId = runId;
        RoomId = roomId;
        NodeId = nodeId;
        _allies = allies;
        _enemies = enemies;
        _positions = positions;
        foreach (var combatantId in positions.Keys)
        {
            _activationCounts[combatantId] = 0;
            _lastActivationUsedMagic[combatantId] = false;
        }
        CreatedAtUtc = createdAtUtc;
        FleePermitted = canFlee;
        RiskTier = riskTier;
        EmotionalAffinityMatrix = emotionalAffinityMatrix
            ?? throw new DomainException("A Catalog emotional affinity matrix snapshot is required.");
        _equippedItemKeys = (equippedItemKeys
                ?? new Dictionary<Guid, IReadOnlyCollection<string>>())
            .ToDictionary(
                pair => pair.Key,
                pair => pair.Value.ToHashSet(StringComparer.OrdinalIgnoreCase));
        Status = CombatStatus.Active;
        RoundNumber = 1;
        TurnOrderReversed = turnOrderReversed;
        TurnOrderLocked = turnOrderLocked;

        RebuildInitiativeOrder();
    }

    public bool UsesCampaignBalance { get; private init; }
    public CombatId Id { get; }
    public RunId RunId { get; }
    public RoomId RoomId { get; }
    public NodeId NodeId { get; }
    public CombatStatus Status { get; private set; }
    public DateTime CreatedAtUtc { get; }
    public CombatDamageMeter DamageMeter { get; } = new();

    /// <summary>Round courant, à partir de 1. L'initiative est recalculée à chaque nouveau round.</summary>
    public int RoundNumber { get; private set; }

    public IReadOnlyCollection<Combatant> Allies => _allies.AsReadOnly();
    public Combatant? Protagonist => _allies.FirstOrDefault(ally =>
        ally.Side == CombatantSide.Player && PositionOf(ally.Id.Value).Slot == 0);

    public IReadOnlyCollection<Combatant> Enemies => _enemies.AsReadOnly();
    public EmotionalAffinityMatrixSnapshot EmotionalAffinityMatrix { get; }

    private IEnumerable<Combatant> AllCombatants => _allies.Concat(_enemies);

    /// <summary>
    /// L'ordre d'action du round, du plus rapide au plus lent, affiché par le client.
    /// </summary>
    public bool TurnOrderReversed { get; }
    public bool TurnOrderLocked { get; }

    public IReadOnlyList<Guid> InitiativeOrder => _initiativeOrder.AsReadOnly();
    public IReadOnlySet<string> UsedOnceSkillKeys => _usedOnceSkillKeys;

    public Guid? ActiveCombatantId =>
        Status != CombatStatus.ScriptedDefeat && _activeIndex >= 0 && _activeIndex < _initiativeOrder.Count
            ? _initiativeOrder[_activeIndex]
            : null;

    public bool HasLivingAllies => _allies.Any(a => !a.IsDefeated&&!MinaEarthTalents.IsGolem(a));
    public bool HasLivingEnemies => _enemies.Any(e => !e.IsDefeated);
    public bool FleePermitted { get; }
    public bool CanFlee => FleePermitted && Status == CombatStatus.Active
        && _allies.Any(ally => ally.Id.Value == ActiveCombatantId && !ally.IsDefeated
            && RankOf(ally) == SideBattleRank.Back && !TurnStateOf(ally.Id.Value).HasActed);
    public RiskTier RiskTier { get; }
    public IReadOnlyDictionary<Guid, IReadOnlyCollection<string>> EquippedItemKeys =>
        _equippedItemKeys.ToDictionary(
            pair => pair.Key,
            pair => (IReadOnlyCollection<string>)pair.Value.ToArray());

    public bool HasEquipmentBehavior(Guid combatantId, string behaviorCode) =>
        _equippedItemKeys.TryGetValue(combatantId, out var keys)
        && keys.Any(key => key.Equals($"behavior:{behaviorCode}", StringComparison.OrdinalIgnoreCase)
            || key.StartsWith($"behavior:{behaviorCode}|", StringComparison.OrdinalIgnoreCase));

    // A temporary offensive register override still takes priority over the weapon's default.
    public bool HasNeutralBasicAttack(Combatant actor) =>
        actor.AttackTypeOverride is null && HasEquipmentBehavior(actor.Id.Value, "neutral-basic-attack");

    public bool TryGetEquipmentBehaviorSource(
        Guid combatantId,
        string behaviorCode,
        out string sourceDefinitionKey)
    {
        sourceDefinitionKey = string.Empty;
        if (!_equippedItemKeys.TryGetValue(combatantId, out var keys))
            return false;

        var prefix = $"behavior:{behaviorCode}|";
        var token = keys.FirstOrDefault(key => key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        if (token is null)
            return false;

        sourceDefinitionKey = token[prefix.Length..];
        return !string.IsNullOrWhiteSpace(sourceDefinitionKey);
    }
    public IReadOnlyDictionary<Guid, int> ActivationCounts => _activationCounts;
    public IReadOnlyDictionary<Guid, bool> LastActivationUsedMagic => _lastActivationUsedMagic;
    /// <summary>Who the most recent activation's DoT/HoT/guard ticks (if any) landed on.</summary>
    public IReadOnlyList<ActivationTicks> ActivationStatusTicks => _activationStatusTicks;
    public IReadOnlySet<Guid> CannotRevive => _cannotRevive;
    public int StatusClockFor(Guid combatantId) =>
        _activationCounts.GetValueOrDefault(combatantId) * CombatTime.TicksPerTurn;

    //  Positions 

    public IReadOnlyDictionary<Guid, SideBattlePosition> Positions => _positions;

    public sealed record TacticalTurnState(bool HasActed)
    {
        public static readonly TacticalTurnState Fresh = new(false);
    }

    public TacticalTurnState TurnStateOf(Guid combatantId) =>
        _turnStates.GetValueOrDefault(combatantId, TacticalTurnState.Fresh);

    public bool HasUsedOnceSkill(string skillKey) =>
        _usedOnceSkillKeys.Contains(skillKey);

    private static string EquipmentTriggerKey(Guid combatantId, string triggerKey) =>
        $"equipment-trigger:{combatantId:N}:{triggerKey}";

    public bool HasConsumedEquipmentTrigger(Guid combatantId, string triggerKey) =>
        _usedOnceSkillKeys.Contains(EquipmentTriggerKey(combatantId, triggerKey));

    public bool TryConsumeEquipmentTrigger(Guid combatantId, string triggerKey) =>
        _usedOnceSkillKeys.Add(EquipmentTriggerKey(combatantId, triggerKey));

    public int RemainingCooldown(Guid combatantId, string skillKey) =>
        (int)Math.Ceiling(_skillCooldowns.GetValueOrDefault((combatantId, skillKey), 0m));

    public IReadOnlyDictionary<string, int> CooldownsOf(Guid combatantId) =>
        CooldownProgressOf(combatantId).ToDictionary(pair=>pair.Key,pair=>(int)Math.Ceiling(pair.Value),StringComparer.Ordinal);

    public IReadOnlyDictionary<string, decimal> CooldownProgressOf(Guid combatantId) =>
        _skillCooldowns.Where(pair => pair.Key.CombatantId == combatantId && pair.Value > 0)
            .ToDictionary(pair => pair.Key.SkillKey, pair => pair.Value, StringComparer.Ordinal);

    public void MarkOnceSkillUsed(string skillKey)
    {
        EnsureActive();

        if (string.IsNullOrWhiteSpace(skillKey))
            throw new DomainException("Once-per-combat skill key is required.");

        if (!_usedOnceSkillKeys.Add(skillKey))
            throw new DomainException($"Skill '{skillKey}' has already been used in this combat.");
    }

    //  Déroulé 

    /// <summary>
    /// Recalcule l'ordre d'initiative : Vitesse effective décroissante (croissante sous
    /// Sablier renversé), égalités tranchées par
    /// nom pour que l'ordre reste déterministe d'une exécution à l'autre. Les combattants à
    /// terre en sortent.
    /// </summary>
    public IReadOnlyList<Guid> PreviewInitiativeOrder()
    {
        var living = AllCombatants.Where(combatant => !combatant.IsDefeated&&!MinaEarthTalents.IsGolem(combatant));
        // File Indienne ignores speed without modifying it. Sablier remains
        // a distinct sort direction for a roster that is not ordered by name.
        return living
            .OrderBy(combatant => IsHallHimlit(combatant) ? 1 : 0)
            .ThenBy(combatant => TurnOrderLocked ? 0
                : TurnOrderReversed ? combatant.EffectiveSpeed : -combatant.EffectiveSpeed)
            .ThenBy(c => c.DisplayName, StringComparer.Ordinal)
            .ThenBy(c => c.Id.Value)
            .Select(c => c.Id.Value)
            .ToList();

    }

    public void RebuildInitiativeOrder()
    {
        _initiativeOrder=PreviewInitiativeOrder().ToList();
        _activeIndex=0;
    }

    /// <summary>
    /// Réanime un allié sur son rang et son emplacement, à temps pour le prochain round.
    /// </summary>
    public void Revive(Guid defeatedAllyId, int vitality)
    {
        EnsureActive();

        var ally = _allies.FirstOrDefault(c => c.Id.Value == defeatedAllyId)
            ?? throw new DomainException("Only an ally from this combat can be revived.");
        if (!ally.IsDefeated)
            throw new DomainException("The selected ally is not defeated.");
        if (_cannotRevive.Contains(defeatedAllyId))
            throw new DomainException("This ally cannot be revived during this combat.");

        ally.Revive(vitality);
    }

    /// <summary>
    /// Appelé lorsqu'un combattant est vaincu pour le retirer immédiatement de l'ordre d'initiative.
    /// Cela évite les incohérences où un combattant mort pourrait encore avoir son tour.
    /// </summary>
    /// <param name="combatantId">L'ID du combattant vaincu.</param>
    public void OnCombatantDefeated(Guid combatantId) => OnCombatantDefeated(combatantId, activationEvents: null);

    private void OnCombatantDefeated(Guid combatantId, List<ActivationTicks>? activationEvents)
    {
        var wasActive = ActiveCombatantId == combatantId;
        var defeated = RequireCombatant(combatantId);
        CleanTrainingBossEffects(defeated);
        OnButlerEscortDefeated(defeated, activationEvents);
        OnWatcherDefeated(defeated);
        defeated.RemoveStatusEffect(CollectiveRearProtectionKey);
        defeated.RemoveStatusEffect(SteadfastGuardKey);
        defeated.RemoveStatusEffect(FlurryEffectKey);
        defeated.RemoveStatusEffect(Combatant.LastBastionStatusKey);
        defeated.RemoveStatusEffect(FrenzyKey);
        if (CounterGuardProtectorId == combatantId)
            ClearCounterGuard();
        if (defeated == CounterGuardPorteur)
        {
            _counterGuardInterceptionPending = false;
            _counterGuardDelayedWindows.Clear();
            defeated.RemoveStatusEffect(CounterGuardElanEffectKey);
            ConsumeCounterGuardResolve(defeated);
            ClearLeapingStrikeExposure(defeated);
        }
        if (ActiveInterception is { } interception
            && (interception.ProtectedId == combatantId || interception.ProtectorId == combatantId))
            ActiveInterception = null;
        if (HasEquipmentBehavior(combatantId, "prevent-revive-signature-on-death"))
        {
            _cannotRevive.Add(combatantId);
            var recipientSide = defeated.Side;
            foreach (var ally in AllCombatants.Where(combatant =>
                         !combatant.IsDefeated && combatant.Side == recipientSide))
            {
                foreach (var stat in new[]
                         {
                             CombatStat.AttackPower,
                             CombatStat.Defense,
                             CombatStat.Speed,
                             CombatStat.Movement,
                             CombatStat.Focus,
                             CombatStat.MagicAttack,
                             CombatStat.MagicDefense
                         })
                {
                    ally.ApplyStatusEffect(CombatStatusEffect.Create(
                        $"equipment.diapason-audela.{stat}",
                        "Résonance de l’au-delà",
                        StatusEffectKind.StatModifier,
                        StatusClockFor(ally.Id.Value),
                        1,
                        magnitude: 10,
                        stat: stat,
                        isMagnitudePercentOfBaseStat: true,
                        isPermanent: true));
                }
            }
        }

        // Keep the outgoing slot until the action (including sacrifices) finishes.
        // Removing a fighter who already acted must not shift the active fighter.
        if (!wasActive)
        {
            var removedIndex = _initiativeOrder.IndexOf(combatantId);
            if (removedIndex >= 0)
            {
                _initiativeOrder.RemoveAt(removedIndex);
                if (removedIndex < _activeIndex)
                    _activeIndex--;
            }
        }
    }

    /// <summary>
    /// Passe la main au combattant suivant. En fin de liste, ouvre un nouveau round : l'horloge
    /// avance d'un tour plein, les statuts sont réévalués par l'appelant, et l'initiative est
    /// recalculée — un ralentissement subi en cours de round ne prend effet qu'au round suivant,
    /// ce qui garde l'ordre affiché honnête.
    ///
    /// Modifié pour filtrer les combattants vaincus (O-005).
    /// </summary>
    public void AdvanceToNextCombatant()
    {
        _activationStatusTicks.Clear();
        AdvanceActivation();
    }

    private void AdvanceActivation()
    {
        EnsureActive();

        if (ActiveCombatantId is { } completedId)
        {
            var completed = RequireCombatant(completedId);
            completed.AdvanceEmotionalAffinityModifiers();
            AdvanceFullOwnerTurnCooldowns(completedId);
            if(HizumiWaterTalents.AdvanceConcentration(this,completed))
            {
                foreach(var key in _skillCooldowns.Keys.Where(k=>k.CombatantId==completedId).ToArray())
                    _skillCooldowns[key]*=HizumiWaterTalents.RechargeFactor;
            }
            ExpirePorteurTurnEffects(completed);
            EngravedStones.ExpireAfterActivation(this, completed);
            CombatArts.ExpireAfterActivation(this, completed);
            CombatBlindness.ExpireAfterActivation(this, completed);
            CampaignStatusCatalog.ExpireAfterActivation(this, completed);
            EndMinaActivation(completed);
            if (completed == CounterGuardPorteur)
            {
                ExpireCounterGuardElan(completed);
                ExpireLeapingStrikeExposure(completed);
                ExpireLastBastion(completed);
            }
        }

        if (ActiveCombatantId is { } defeatedId && IsDefeated(defeatedId))
            _activeIndex--;

        // Filtrer les combattants vaincus de l'ordre d'initiative pour éviter les incohérences
        _initiativeOrder = _initiativeOrder.Where(id => !IsDefeated(id)).ToList();

        // Si plus personne, commencer un nouveau round
        if (_initiativeOrder.Count == 0)
        {
            BeginNextRound();
            return;
        }

        // Passer au suivant (en tenant compte du filtre)
        do
        {
            _activeIndex++;

            if (_activeIndex >= _initiativeOrder.Count)
            {
                BeginNextRound();
                return;
            }
        }
        while (IsDefeated(_initiativeOrder[_activeIndex]));

        BeginActiveActivation();
    }

    private void BeginNextRound()
    {
        RoundNumber++;
        _turnStates.Clear();
        RebuildInitiativeOrder();
        BeginActiveActivation();
    }

    private void BeginActiveActivation()
    {
        if (ActiveCombatantId is not { } combatantId)
            return;

        if (ActiveInterception?.ProtectedId == combatantId)
            ActiveInterception = null;
        var counterGuardExpired = CounterGuardProtectorId == combatantId;
        var keptOathExpired = counterGuardExpired && CounterGuardUpgrades.HasFlag(CounterGuardTalents.KeptOath)
            && CounterGuardPorteur is { } oathOwner && HasArmedLastOath(oathOwner);
        if (counterGuardExpired)
            ClearCounterGuard();
        var secondOpeningExpired = CounterGuardPorteur?.Id.Value == combatantId
            && _counterGuardDelayedWindows.Count > 0;
        if (secondOpeningExpired)
            _counterGuardDelayedWindows.Clear();

        _activationCounts[combatantId] = _activationCounts.GetValueOrDefault(combatantId) + 1;
        CurrentTick++;

        foreach (var key in _skillCooldowns.Keys
                     .Where(key => key.CombatantId == combatantId && !UsesFullOwnerTurnCooldown(key.SkillKey))
                     .ToArray())
        {
            var remaining = _skillCooldowns[key] - 1;
            if (remaining <= 0)
                _skillCooldowns.Remove(key);
            else
                _skillCooldowns[key] = remaining;
        }

        var combatant = RequireCombatant(combatantId);
        TickMinaGolem(combatant);
        var wasAlive = !combatant.IsDefeated;
        var statusClock = StatusClockFor(combatantId);
        var earlierClock = statusClock - CombatTime.TicksPerTurn;
        var periodicBefore = PeriodicStatusSnapshot.Capture(combatant, earlierClock);
        var nonVitalityBefore = NonVitalityStatusSnapshot.Capture(combatant, earlierClock,StatusClockFor);
        var forcedRankMove = ResolveMinaForcedRankMove(combatant);
        var eligibleForSteadfast = IsEligibleForSteadfastGuard(combatant);
        var watcherPeriodicTransfers = new List<ActivationTicks>();
        var statusTicks = combatant.TickStatusEffects(statusClock, CounterGuardDamageMultiplier(combatant)
            * WatcherIncomingMultiplier(combatant) * ButlerIncomingMultiplier(combatant) * MinaCombatKit.IncomingDamageMultiplier(combatant) * ManeTalents.IncomingDamageMultiplier(combatant),
            WatcherProtector(combatant) is not null || ManeTalents.Effect(combatant, ManeTalents.Soothing) is not null ? SharePeriodicDamage : null,
            status => status.FirstStackSourceId is { } sourceId && AllCombatants.FirstOrDefault(unit => unit.Id.Value == sourceId) is { } source
                ? ButlerOutgoingMultiplier(source) * HallCrackedTrayDamageMultiplier(source, combatant) : 1m,
            (effect,scheduled,amount)=>RollPeriodicCritical(combatant,effect,scheduled,amount));

        int SharePeriodicDamage(CombatStatusEffect effect, int incoming)
        {
            incoming = ManeTalents.ReduceNextPeriodicDamage(combatant, incoming);
            if (WatcherProtector(combatant) is not { } watcher) return incoming;
            var transferred = WatcherSharedAmount(watcher, Math.Min(combatant.CurrentVitality, Math.Max(0, incoming - combatant.Guard)));
            if (transferred <= 0) return incoming;
            var hpBefore = watcher.CurrentVitality;
            var guardBefore = watcher.Guard;
            var dealt = (int)Math.Round(transferred * WatcherIncomingMultiplier(watcher), MidpointRounding.AwayFromZero);
            if (dealt > 0) watcher.ApplyDamage(dealt);
            var shareExtinguishedSconces = WatcherObserveAllyDamage(watcher);
            watcherPeriodicTransfers.Add(new ActivationTicks(watcher.Id.Value, watcher.DisplayName,
                [new(WatcherProtected, "Regard protecteur", StatusEffectKind.DamageOverTime, dealt, false,
                    effect.StackSourceIds, hpBefore - watcher.CurrentVitality, watcher.IsDefeated, guardBefore - watcher.Guard)],
                HallSconcesExtinguishedBy: shareExtinguishedSconces ? watcher.Id.Value : null));
            if (watcher.IsDefeated)
            {
                RegisterCombatantDefeated();
                OnCombatantDefeated(watcher.Id.Value, watcherPeriodicTransfers);
            }
            return incoming - transferred;
        }
        var bleedingRecoveries=RecoverFromMinaBleeding(statusTicks);
        var tickExtinguishedSconces = false;
        foreach (var tick in statusTicks.Where(tick => tick.Kind == StatusEffectKind.DamageOverTime
            && !tick.Expired && (tick.AppliedAmount > 0 || tick.GuardAbsorbed > 0)))
        {
            tickExtinguishedSconces |= WatcherObserveAllyDamage(combatant);
            TryApplyMinaWorldExposure(combatant);
            if (tick.StackSourceIds.OfType<Guid>().FirstOrDefault() is var caster && caster != Guid.Empty
                && AllCombatants.FirstOrDefault(c => c.Id.Value == caster) is { } source)
            {
                RecordWatcherThreat(source, tick.AppliedAmount ?? 0);
                RecordSentinelDamage(source, tick.AppliedAmount ?? 0);
            }
        }
        if (eligibleForSteadfast && statusTicks.Any(tick => tick.Kind == StatusEffectKind.DamageOverTime
            && !tick.Expired && tick.AppliedAmount > 0))
            ApplySteadfastGuard(combatant);
        if ((counterGuardExpired || secondOpeningExpired) && !combatant.IsDefeated)
            GrantCounterGuardResolve(combatant, keptOathExpired ? 10 : CounterGuardResolvePerCharge);

        var periodicAfter = periodicBefore.Count > 0 ? PeriodicStatusSnapshot.Capture(combatant, statusClock) : null;

        int manaRestored = 0;
        void RecordActivation()
        {
            var nonVitalityAfter = NonVitalityStatusSnapshot.Capture(combatant, statusClock,StatusClockFor);
            var nonVitalityChanged = NonVitalityStatusSnapshot.StateChanged(nonVitalityBefore, nonVitalityAfter);
            if (statusTicks.Count > 0 || periodicBefore.Count > 0 || nonVitalityChanged || counterGuardExpired
                || secondOpeningExpired || forcedRankMove is not null || tickExtinguishedSconces||bleedingRecoveries.Count>0||manaRestored>0)
                _activationStatusTicks.Add(new ActivationTicks(combatantId, combatant.DisplayName, statusTicks,
                    periodicAfter, periodicBefore.Count > 0 ? periodicBefore : null,
                    nonVitalityChanged ? nonVitalityAfter : null,
                    nonVitalityChanged ? nonVitalityBefore : null,
                    CounterGuardExpired: counterGuardExpired, ForcedRankChange: forcedRankMove,
                    SecondOpeningExpired: secondOpeningExpired,
                    HallSconcesExtinguishedBy: tickExtinguishedSconces ? combatantId : null, BleedingRecoveries:bleedingRecoveries,ManaRestored:manaRestored));
            _activationStatusTicks.AddRange(watcherPeriodicTransfers);
            _activationStatusTicks.AddRange(SpreadMinaBomb(combatant, statusTicks));
        }

        AwardPeriodicCharge(combatant, statusTicks, wasAlive);
        if (combatant.IsDefeated)
        {
            RecordActivation();
            RegisterCombatantDefeated();
            OnCombatantDefeated(combatantId, _activationStatusTicks);
            CompleteIfAllEnemiesDefeated();
            FailIfAllAlliesDefeated();
            if (Status == CombatStatus.Active)
                AdvanceActivation();
            return;
        }

        if (HasEquipmentBehavior(combatantId, "defense-after-no-magic")
            && !_lastActivationUsedMagic.GetValueOrDefault(combatantId))
        {
            combatant.ApplyStatusEffect(CombatStatusEffect.Create(
                "equipment.gants-service-muet.conditional-defense",
                "Service muet",
                StatusEffectKind.StatModifier,
                StatusClockFor(combatantId),
                CombatTime.TicksPerTurn,
                magnitude: 10,
                stat: CombatStat.Defense,
                isMagnitudePercentOfBaseStat: true));
        }
        _lastActivationUsedMagic[combatantId] = false;

        if (!combatant.IsDefeated && combatant.MaxMana != int.MaxValue)
        {
            var regenerated = Math.Max(1, (int)Math.Floor(combatant.MaxMana * 0.04m));
            int manaBefore= combatant.Mana;
            combatant.GainMana(regenerated);
            SatyrTalents.PayArmor(this,combatant);
            manaRestored=Math.Max(0,combatant.Mana-manaBefore);
        }

        var metronome = ApplyMetronomeIfActive(combatantId);
        RecordActivation();
        if (metronome is not null)
            _activationStatusTicks.Add(metronome);
        ApplyFalaiseWindIfActive();

        if (Status == CombatStatus.Active
            && ActiveCombatantId == combatantId
            && combatant.IsActivationBlocked)
        {
            ConsumeBasicAttackRestriction();
            MarkActiveCombatantActed();
            AdvanceActivation();
        }
    }

    /// <summary>Each stack and scheduled tick uses its own source Focus.
    /// Source-less/environmental effects cannot critically hit. Seeds are stable
    /// across saves; a defeated source is still the origin of its applied effect.</summary>
    private (int[] Amounts,bool Critical) RollPeriodicCritical(Combatant target,CombatStatusEffect effect,int scheduled,int[] stackAmounts)
    {
        var result=new int[stackAmounts.Length];bool any=false;
        for(int i=0;i<effect.Stacks;i++)
        {
            int perStack=stackAmounts[i];
            var id=effect.StackOrigins[i].CasterId;
            var caster=id.HasValue?AllCombatants.FirstOrDefault(unit=>unit.Id.Value==id.Value):null;
            // The outgoing Vœux modifier is per origin, never an amplifier for an ally’s
            // stacks sharing the same Poison or Saignement. Healing ticks are unchanged.
            if(effect.Kind==StatusEffectKind.DamageOverTime&&caster is {IsDefeated:false}&&MinaDarkTalents.Vows(caster)!=null)
                perStack=(int)Math.Min(int.MaxValue,Math.Round(perStack*MinaDarkTalents.DamageMultiplier(caster),MidpointRounding.AwayFromZero));
            bool crit=caster is not null&&perStack>0&&DeterministicCombatRoll.UnitInterval(
                FormattableString.Invariant($"periodic-crit|{Id.Value:N}|{target.Id.Value:N}|{effect.Key}|{scheduled}|{id:N}|{i}"))
                <CriticalHitCalibration.ChanceFor(caster);
            any|=crit;
            result[i]=crit?CriticalHitCalibration.TacticalAmount(perStack):perStack;
        }
        return (result,any);
    }

    private ActivationTicks? ApplyMetronomeIfActive(Guid activeCombatantId)
    {
        if (CurrentTick % 5 != 0
            || !_allies.Any(ally =>
                !ally.IsDefeated
                && HasEquipmentBehavior(ally.Id.Value, "team-silence-every-five-activations")))
        {
            return null;
        }

        var target = _enemies
            .Where(enemy => !enemy.IsDefeated)
            .OrderByDescending(enemy => enemy.EffectiveSpeed)
            .ThenBy(enemy => enemy.Id.Value)
            .FirstOrDefault();
        if (target is null)
            return null;

        var targetId = target.Id.Value;
        var clock = StatusClockFor(targetId);
        // The active holder's effects are already included in RecordActivation, so only
        // emit a distinct status frame when the metronome affected somebody else.
        var before = targetId != activeCombatantId ? NonVitalityStatusSnapshot.Capture(target, clock) : null;
        target.ApplyStatusEffect(CombatStatusEffect.Create(
            "equipment.metronome-choeur.silence",
            "Silence du métronome",
            StatusEffectKind.Silence,
            clock,
            CombatTime.TicksPerTurn));
        if (before is null)
            return null;

        var after = NonVitalityStatusSnapshot.Capture(target, clock);
        return NonVitalityStatusSnapshot.StateChanged(before, after)
            ? new ActivationTicks(targetId, target.DisplayName, [], NonVitalityEffectsAfter: after, NonVitalityEffectsBefore: before)
            : null;
    }

    private void ApplyFalaiseWindIfActive()
    {
        if (!FalaiseWindEnabled
            || DeterministicCombatRoll.UnitInterval(
                $"falaise|{Id.Value:N}|{CurrentTick}") >= 0.10)
        {
            return;
        }

        var living = AllCombatants
            .Where(candidate => !candidate.IsDefeated)
            .OrderBy(candidate => candidate.Id.Value)
            .ToArray();
        if (living.Length == 0)
            return;

        var sample = DeterministicCombatRoll.UnitInterval(
            $"falaise-cible|{Id.Value:N}|{CurrentTick}");
        var pushed = living[Math.Min(living.Length - 1, (int)(sample * living.Length))];
        var position = PositionOf(pushed.Id.Value);
        if (position.Rank != SideBattleRank.Back)
            ChangeFormationRank(pushed, position.Rank + 1);
    }

    private void AwardPeriodicCharge(
        Combatant holder,
        IReadOnlyCollection<StatusTickEvent> ticks,
        bool wasAlive)
    {
        foreach (var tick in ticks.Where(tick => !tick.Expired && tick.Amount > 0))
        {
            var sources = tick.StackSourceIds
                .Where(sourceId => sourceId.HasValue && sourceId.Value != holder.Id.Value)
                .Select(sourceId => sourceId!.Value)
                .ToArray();

            if (sources.Length > 0)
            {
                var total = 0.3m + (0.1m * Math.Max(0, tick.StackCount - 1));
                foreach (var group in sources.GroupBy(sourceId => sourceId))
                {
                    var source = AllCombatants.FirstOrDefault(
                        candidate => candidate.Id.Value == group.Key);
                    if (source is null)
                        continue;

                    var share = Math.Round(
                        total * group.Count() / tick.StackCount,
                        1,
                        MidpointRounding.AwayFromZero);
                    source.GainCharge(share);
                }
            }

            if (tick.Kind == StatusEffectKind.DamageOverTime
                && !holder.IsDefeated)
            {
                holder.GainCharge(0.3m);
            }
        }

        if (wasAlive && holder.IsDefeated)
        {
            var firstSourceId = ticks
                .FirstOrDefault(tick =>
                    !tick.Expired
                    && tick.Amount > 0
                    && tick.Kind == StatusEffectKind.DamageOverTime)
                ?.FirstStackSourceId;
            if (firstSourceId.HasValue)
            {
                AllCombatants.FirstOrDefault(candidate =>
                        candidate.Id.Value == firstSourceId.Value)
                    ?.GainCharge(0.3m);
            }
        }
    }

    public SideBattleRank RankOf(Combatant combatant) => PositionOf(combatant.Id.Value).Rank;

    // Passing a turn still ends that activation. This law must not require a
    // change of rank (or a support skill) before it ever lets the actor attack.
    public bool IsAttackBlockedByTapisPropre(Combatant actor, CombatantSkill skill) =>
        TapisPropreEnabled
        && _activationCounts.GetValueOrDefault(actor.Id.Value) <= 1
        && string.Equals(skill.SkillType, "Damage", StringComparison.OrdinalIgnoreCase);

    private string? VoluntaryRankMoveRejection(Combatant actor, SideBattleRank rank)
    {
        if (actor.IsDefeated) return "A defeated combatant cannot change rank.";
        if (MinaCombatKit.BlocksRankMovement(actor)) return "Une unité immobilisée ne peut pas changer de rang.";
        if (ButlerIsRankLocked(actor) && rank != SideBattleRank.Back)
            return "Le Majordome reste à l’Arrière tant que ses alliés sont debout.";
        return RankOf(actor) == rank ? "This combatant already occupies this rank." : null;
    }

    public IReadOnlyList<SideBattleRank> LegalVoluntaryMoveRanks(Combatant actor) =>
        Status != CombatStatus.Active || ActiveCombatantId != actor.Id.Value
            || TurnStateOf(actor.Id.Value).HasActed
            ? []
            : Enum.GetValues<SideBattleRank>().Where(rank => VoluntaryRankMoveRejection(actor, rank) is null).ToArray();

    public void MoveActiveCombatantToRank(SideBattleRank rank)
    {
        EnsureActive();

        if (!Enum.IsDefined(rank))
            throw new DomainException("Unknown battle rank.");

        var id = ActiveCombatantId ?? throw new DomainException("No combatant is currently active.");
        var combatant = RequireCombatant(id);
        if (VoluntaryRankMoveRejection(combatant, rank) is { } rejection)
            throw new DomainException(rejection);
        var origin = PositionOf(id);

        MarkActiveCombatantActed();
        ChangeFormationRank(combatant, rank, voluntary: true);
        ApplySentinelSafeMove(combatant, origin.Rank, rank);
        ConsumeBasicAttackRestriction();
    }

    public CounterGuardRankChange? AdvanceIceColossus(Combatant actor)=>ChangeFormationRank(actor,SideBattleRank.Front,voluntary:true);

    public void Flee()
    {
        EnsureActive();
        if (!CanFlee)
            throw new DomainException("A side battle can only be fled from the back rank.");

        // Preserve the last valid rank for rendering after the run escapes.
        MarkActiveCombatantActed();
        Status = CombatStatus.Escaped;
    }

    /// <summary>
    /// Marque l'action du combattant actif comme dépensée. Le noyau de résolution a déjà fait le
    /// travail : cet agrégat n'enregistre que la consommation.
    /// </summary>
    public void MarkActiveCombatantActed(CombatantSkill? usedSkill = null)
    {
        EnsureActive();

        var combatantId = ActiveCombatantId
            ?? throw new DomainException("No combatant is currently active.");

        var state = TurnStateOf(combatantId);
        if (state.HasActed)
            throw new DomainException("This combatant has already acted this turn.");

        _turnStates[combatantId] = state with { HasActed = true };
        RequireCombatant(combatantId).MarkActedThisCombat();
        _lastActivationUsedMagic[combatantId] = string.Equals(
            usedSkill?.Category,
            "Magic",
            StringComparison.OrdinalIgnoreCase);

        if (usedSkill is { Cooldown: > 0 })
            _skillCooldowns[(combatantId, usedSkill.Key)] = usedSkill.Cooldown
                + (UsesFullOwnerTurnCooldown(usedSkill.Key) ? 1 : 0);
    }

    /// <summary>Proximity along the two opposing formations, independent of visual slots.</summary>
    public int DistanceBetween(Guid a, Guid b)
    {
        var first = (int)PositionOf(a).Rank;
        var second = (int)PositionOf(b).Rank;
        return RequireCombatant(a).Side == RequireCombatant(b).Side
            ? Math.Abs(first - second)
            : first + second + 1;
    }

    public void CompleteIfAllEnemiesDefeated()
    {
        if (Status == CombatStatus.Active && !HasLivingEnemies)
            Status = CombatStatus.Completed;
    }

    public void FailIfAllAlliesDefeated()
    {
        if (Status == CombatStatus.Active && !HasLivingAllies && !_enemies.Any(IsHallHimlit))
            Status = CombatStatus.Failed;
    }

    //  ICombatContext 

    /// <summary>
    /// Horloge du combat, avancée à chaque activation.
    /// </summary>
    public int CurrentTick { get; private set; }

    /// <inheritdoc />
    /// <remarks>Le numéro du tour global est celui du round.</remarks>
    public int TurnNumber => RoundNumber;

    public bool LowHpDamageAmplificationEnabled { get; private init; }
    public bool HealingBlocked { get; private init; }
    public bool PostDeathBasicAttackOnlyEnabled { get; private init; }
    public bool NextActionRestrictedToBasicAttack { get; private set; }
    public bool TapisPropreEnabled { get; private init; }
    public bool ThirdCupHealCorruptionEnabled { get; private init; }
    public bool FalaiseWindEnabled { get; private init; }
    public bool PresentationsEnabled { get; private init; }
    public bool MiroirEnabled { get; private init; }
    public bool HasMirrorTriggered { get; private set; }
    public string? ForgottenSkillKey { get; private init; }
    public bool DuelDamageAsymmetryEnabled { get; private init; }
    public int DotMagnitudeBonus { get; private init; }
    public int DotDurationExtensionTicks { get; private init; }

    // Lisibles depuis l'extérieur uniquement pour la persistance : `HitCounter` et
    // `HasFirstHitLanded` sont des compteurs de Loi en cours de combat. Les perdre à chaque
    // sauvegarde relancerait « une frappe sur N » à zéro à chaque rechargement de partie.
    public bool HitCounterDoubleDamageEnabled { get; private init; }
    public bool FirstHitCriticalEnabled { get; private init; }
    public int HitCounter { get; private set; }
    public bool HasFirstHitLanded { get; private set; }

    public bool RegisterLandedHit()
    {
        HitCounter++;
        return HitCounterDoubleDamageEnabled && HitCounter % CombatRules.HitCounterTrigger == 0;
    }

    public bool TryConsumeFirstHitCritical()
    {
        if (HasFirstHitLanded)
            return false;

        HasFirstHitLanded = true;
        return FirstHitCriticalEnabled;
    }

    /// <inheritdoc />
    /// <remarks>Arme la restriction du prochain combattant dans l'ordre d'initiative.</remarks>
    public void RegisterCombatantDefeated()
    {
        if (PostDeathBasicAttackOnlyEnabled)
            NextActionRestrictedToBasicAttack = true;
    }

    public void ConsumeBasicAttackRestriction() =>
        NextActionRestrictedToBasicAttack = false;

    public bool TryConsumeMirrorTrigger(Combatant caster)
    {
        if (!MiroirEnabled || HasMirrorTriggered || caster.Side != CombatantSide.Player)
            return false;

        HasMirrorTriggered = true;
        return true;
    }

    public Combatant? GetFastestLivingEnemy() => _enemies
        .Where(enemy => !enemy.IsDefeated)
        .OrderByDescending(enemy => enemy.EffectiveSpeed)
        .ThenBy(enemy => enemy.Id.Value)
        .FirstOrDefault();

    public (int HealAmount, bool Triggered) ApplyThirdCupRollIfActive(Combatant target, int healAmount)
    {
        if (!ThirdCupHealCorruptionEnabled)
            return (healAmount, false);

        var seed = $"troisieme-tasse|{Id.Value:N}|{target.Id.Value:N}|{CurrentTick}";
        if (DeterministicCombatRoll.UnitInterval(seed) >= 0.10)
            return (healAmount, false);

        target.ApplyStatusEffect(CombatStatusEffect.Create(
            "troisieme-tasse-poison",
            "Poison léger (Troisième Tasse)",
            StatusEffectKind.DamageOverTime,
            StatusClockFor(target.Id.Value),
            CombatTime.TicksPerTurn * 4,
            magnitude: 3,
            tickInterval: CombatTime.TicksPerTurn,
            sourceActionName: "Loi de la Troisième Tasse"));

        return (Math.Max(
            1,
            (int)Math.Round(healAmount * 0.5, MidpointRounding.AwayFromZero)), true);
    }

    //  Fabrique 

    public static TacticalCombat Create(
        CombatId id,
        RunId runId,
        RoomId roomId,
        NodeId nodeId,
        IReadOnlyCollection<(Combatant Combatant, SideBattlePosition Position)> allies,
        IReadOnlyCollection<(Combatant Combatant, SideBattlePosition Position)> enemies,
        DateTime createdAtUtc,
        bool hitCounterDoubleDamageEnabled = false,
        bool firstHitCriticalEnabled = false,
        bool lowHpDamageAmplificationEnabled = false,
        int dotDurationExtensionTicks = 0,
        bool duelDamageAsymmetryEnabled = false,
        int dotMagnitudeBonus = 0,
        bool healingBlocked = false,
        bool postDeathBasicAttackOnlyEnabled = false,
        bool tapisPropreEnabled = false,
        bool thirdCupHealCorruptionEnabled = false,
        bool canFlee = false,
        RiskTier riskTier = RiskTier.Calme,
        IReadOnlyDictionary<Guid, IReadOnlyCollection<string>>? equippedItemKeys = null,
        bool falaiseWindEnabled = false,
        bool presentationsEnabled = false,
        bool miroirEnabled = false,
        string? forgottenSkillKey = null,
        EmotionalAffinityMatrixSnapshot? emotionalAffinityMatrix = null,
        bool allySupportGranted = false,
        CounterGuardTalents counterGuardTalents = CounterGuardTalents.None,
        IReadOnlyDictionary<Guid, (IReadOnlyCollection<CombatantSkill> Skills, int Points)>? heroKits = null,
        bool talentTechniquesOnly = false,
        bool turnOrderReversed = false,
        bool turnOrderLocked = false,
        bool crackedTrayHelp = false,
        bool crackedTrayWatch = false,
        bool crackedTrayReport = false, bool campaignBalance = false)
    {
        if (allies.Count == 0)
            throw new DomainException("A tactical combat requires at least one ally.");
        if (enemies.Count == 0)
            throw new DomainException("A tactical combat requires at least one enemy.");
        if (allies.Count > Run.MaxPartySize)
            throw new DomainException(
                $"A tactical combat fields at most {Run.MaxPartySize} allies (got {allies.Count}).");

        var positions = new Dictionary<Guid, SideBattlePosition>();

        foreach (var formation in new[] { allies, enemies })
        {
            var slots = new HashSet<int>();
            foreach (var (combatant, position) in formation)
            {
                if (!Enum.IsDefined(position.Rank) || position.Slot < 0 || !slots.Add(position.Slot))
                    throw new DomainException($"Invalid battle slot for {combatant.DisplayName}.");

                positions.Add(combatant.Id.Value, position);
            }
        }

        var combat = new TacticalCombat(
            id, runId, roomId, nodeId,
            [.. allies.Select(a => a.Combatant)],
            [.. enemies.Select(e => e.Combatant)],
            positions,
            createdAtUtc,
            canFlee: canFlee,
            riskTier: riskTier,
            equippedItemKeys: equippedItemKeys,
            emotionalAffinityMatrix: emotionalAffinityMatrix,
            turnOrderReversed: turnOrderReversed,
            turnOrderLocked: turnOrderLocked)
        {
            UsesCampaignBalance = campaignBalance,
            HitCounterDoubleDamageEnabled = hitCounterDoubleDamageEnabled,
            FirstHitCriticalEnabled = firstHitCriticalEnabled,
            LowHpDamageAmplificationEnabled = lowHpDamageAmplificationEnabled,
            DotDurationExtensionTicks = dotDurationExtensionTicks,
            DuelDamageAsymmetryEnabled = duelDamageAsymmetryEnabled,
            DotMagnitudeBonus = dotMagnitudeBonus,
            HealingBlocked = healingBlocked,
            PostDeathBasicAttackOnlyEnabled = postDeathBasicAttackOnlyEnabled,
            TapisPropreEnabled = tapisPropreEnabled,
            ThirdCupHealCorruptionEnabled = thirdCupHealCorruptionEnabled,
            FalaiseWindEnabled = falaiseWindEnabled,
            PresentationsEnabled = presentationsEnabled,
            MiroirEnabled = miroirEnabled,
            ForgottenSkillKey = forgottenSkillKey,
            AllySupportGranted = allySupportGranted,
            CounterGuardUpgrades = counterGuardTalents,
        };
        if (talentTechniquesOnly)
        {
            foreach (var ally in combat._allies)
                ally.KeepOnlyBasicTacticalActions();
        }

        if (heroKits is not null)
        {
            foreach (var ally in combat._allies)
            {
                if (!heroKits.TryGetValue(ally.Id.Value, out var kit))
                    continue;
                ally.InstallHeroKit(kit.Skills);
                if(!campaignBalance&&ally!=combat.CounterGuardPorteur)ally.ApplyStartingStatBonus(kit.Points * CombatTalentProgression.StatPercentPerPoint);
                MinaCombatKit.ApplyPassives(combat, ally);
            }
        }
        combat.GrantPorteurCombatTalentSkills();
        if(!campaignBalance&&combat.PorteurTalentProgression.StatBonusPercent>0&&combat.CounterGuardPorteur is {} porteur)
            porteur.ApplyStartingStatBonus(combat.PorteurTalentProgression.StatBonusPercent);
        if (combat.PorteurTalentProgression.Points > 0 || heroKits?.Count > 0)
            combat.RebuildInitiativeOrder();
        combat.ApplyHallCrackedTrayPreparation(crackedTrayHelp, crackedTrayWatch, crackedTrayReport);
        combat.BeginActiveActivation();
        return combat;
    }

    /// <summary>
    /// Reconstruit un combat tactique depuis sa forme persistée.
    /// </summary>
    /// <remarks>
    /// L'ordre d'initiative est <b>restauré</b>, pas recalculé : un combattant peut avoir vu sa
    /// Vitesse changer en cours de round (statut, Loi), et le recalculer ici ferait sauter son
    /// tour à quelqu'un simplement parce que la partie a été rechargée. L'ordre n'est refait
    /// qu'au passage au round suivant, comme en jeu.
    /// </remarks>
    public static TacticalCombat Rehydrate(
        CombatId id,
        RunId runId,
        RoomId roomId,
        NodeId nodeId,
        IReadOnlyCollection<Combatant> allies,
        IReadOnlyCollection<Combatant> enemies,
        IReadOnlyDictionary<Guid, SideBattlePosition> positions,
        IReadOnlyDictionary<Guid, TacticalTurnState> turnStates,
        IReadOnlyList<Guid> initiativeOrder,
        int activeIndex,
        int roundNumber,
        CombatStatus status,
        DateTime createdAtUtc,
        bool hitCounterDoubleDamageEnabled = false,
        bool firstHitCriticalEnabled = false,
        bool lowHpDamageAmplificationEnabled = false,
        int dotDurationExtensionTicks = 0,
        bool duelDamageAsymmetryEnabled = false,
        int dotMagnitudeBonus = 0,
        bool healingBlocked = false,
        bool postDeathBasicAttackOnlyEnabled = false,
        bool nextActionRestrictedToBasicAttack = false,
        bool tapisPropreEnabled = false,
        bool thirdCupHealCorruptionEnabled = false,
        int hitCounter = 0,
        bool hasFirstHitLanded = false,
        int currentTick = 0,
        IEnumerable<string>? usedOnceSkillKeys = null,
        IReadOnlyDictionary<(Guid CombatantId, string SkillKey), int>? skillCooldowns = null,
        bool canFlee = false,
        RiskTier riskTier = RiskTier.Calme,
        IReadOnlyDictionary<Guid, IReadOnlyCollection<string>>? equippedItemKeys = null,
        IReadOnlyDictionary<Guid, int>? activationCounts = null,
        IReadOnlyDictionary<Guid, bool>? lastActivationUsedMagic = null,
        IReadOnlyCollection<Guid>? cannotRevive = null,
        bool falaiseWindEnabled = false,
        bool presentationsEnabled = false,
        bool miroirEnabled = false,
        bool hasMirrorTriggered = false,
        string? forgottenSkillKey = null,
        EmotionalAffinityMatrixSnapshot? emotionalAffinityMatrix = null,
        bool allySupportGranted = false,
        bool allySupportUsed = false,
        Interception? activeInterception = null,
        Guid? counterGuardProtectorId = null,
        Guid? counterGuardProtectedId = null,
        CounterGuardTalents counterGuardTalents = CounterGuardTalents.None,
        IReadOnlyCollection<CounterGuardDelayedWindow>? counterGuardDelayedWindows = null,
        bool turnOrderReversed = false,
        bool turnOrderLocked = false, IReadOnlyDictionary<(Guid CombatantId,string SkillKey),decimal>? exactSkillCooldowns=null, bool campaignBalance=false)
    {
        ArgumentNullException.ThrowIfNull(positions);
        ArgumentNullException.ThrowIfNull(turnStates);
        ArgumentNullException.ThrowIfNull(initiativeOrder);

        var combat = new TacticalCombat(
            id, runId, roomId, nodeId,
            [.. allies], [.. enemies],
            positions.ToDictionary(p => p.Key, p => p.Value),
            createdAtUtc,
            canFlee,
            riskTier,
            equippedItemKeys,
            emotionalAffinityMatrix,
            turnOrderReversed,
            turnOrderLocked)
        {
            UsesCampaignBalance = campaignBalance,
            Status = status,
            RoundNumber = roundNumber,
            HitCounterDoubleDamageEnabled = hitCounterDoubleDamageEnabled,
            FirstHitCriticalEnabled = firstHitCriticalEnabled,
            LowHpDamageAmplificationEnabled = lowHpDamageAmplificationEnabled,
            DotDurationExtensionTicks = dotDurationExtensionTicks,
            DuelDamageAsymmetryEnabled = duelDamageAsymmetryEnabled,
            DotMagnitudeBonus = dotMagnitudeBonus,
            HealingBlocked = healingBlocked,
            PostDeathBasicAttackOnlyEnabled = postDeathBasicAttackOnlyEnabled,
            NextActionRestrictedToBasicAttack = nextActionRestrictedToBasicAttack,
            TapisPropreEnabled = tapisPropreEnabled,
            ThirdCupHealCorruptionEnabled = thirdCupHealCorruptionEnabled,
            FalaiseWindEnabled = falaiseWindEnabled,
            PresentationsEnabled = presentationsEnabled,
            MiroirEnabled = miroirEnabled,
            HasMirrorTriggered = hasMirrorTriggered,
            ForgottenSkillKey = forgottenSkillKey,
            AllySupportGranted = allySupportGranted,
            CounterGuardUpgrades = counterGuardTalents,
            AllySupportUsed = allySupportUsed,
            ActiveInterception = activeInterception,
            CounterGuardProtectorId = counterGuardProtectorId,
            HitCounter = hitCounter,
            HasFirstHitLanded = hasFirstHitLanded,
            CurrentTick = currentTick,
        };

        combat.GrantPorteurCombatTalentSkills();

        if (counterGuardTalents.HasFlag(CounterGuardTalents.DelayedRiposte)
            && combat.CounterGuardPorteur is { IsDefeated: false } porteur
            && (counterGuardDelayedWindows ?? []).FirstOrDefault(window => window.ProtectedId == porteur.Id.Value
                && window.TriggerRound >= roundNumber && window.FirstEligibleTick <= currentTick + 1) is { } pendingWindow)
            combat._counterGuardDelayedWindows.Add(pendingWindow);
        combat._initiativeOrder = [.. initiativeOrder];
        combat._activeIndex = activeIndex;

        foreach (var (combatantId, turnState) in turnStates)
        {
            combat._turnStates[combatantId] = turnState;
        }

        foreach (var skillKey in usedOnceSkillKeys ?? [])
        {
            if (!string.IsNullOrWhiteSpace(skillKey))
            combat._usedOnceSkillKeys.Add(skillKey);
        }

        foreach (var (key, remaining) in exactSkillCooldowns
                     ?? (skillCooldowns??new Dictionary<(Guid,string),int>()).ToDictionary(p=>p.Key,p=>(decimal)p.Value))
        {
            if (remaining > 0)
                combat._skillCooldowns[key] = remaining;
        }

        foreach (var combatantId in combat._positions.Keys)
        {
            combat._activationCounts[combatantId] = Math.Max(
                0,
                activationCounts?.GetValueOrDefault(combatantId) ?? 0);
            combat._lastActivationUsedMagic[combatantId] =
                lastActivationUsedMagic?.GetValueOrDefault(combatantId) ?? false;
        }

        foreach (var combatantId in cannotRevive ?? [])
            combat._cannotRevive.Add(combatantId);

        return combat;
    }

    //  Garde-fous 

    private void EnsureActive()
    {
        if (Status != CombatStatus.Active)
            throw new DomainException($"This tactical combat is no longer active (status: {Status}).");
    }

    private bool IsDefeated(Guid combatantId) => RequireCombatant(combatantId).IsDefeated;

    private Combatant RequireCombatant(Guid combatantId) =>
        AllCombatants.FirstOrDefault(c => c.Id.Value == combatantId)
        ?? throw new DomainException($"Combatant '{combatantId}' is not part of this combat.");

    public SideBattlePosition PositionOf(Guid combatantId) =>
        _positions.TryGetValue(combatantId, out var position)
            ? position
            : throw new DomainException($"Combatant '{combatantId}' is not on the battlefield.");
}
