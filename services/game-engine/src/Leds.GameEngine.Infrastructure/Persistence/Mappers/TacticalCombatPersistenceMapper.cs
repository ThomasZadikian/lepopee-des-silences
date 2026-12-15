using System.Globalization;
using System.Text.Json;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Persistence.Entities;

namespace Leds.GameEngine.Infrastructure.Persistence.Mappers;

/// <summary>Persists the authoritative formation and turn state in the existing save schema.</summary>
public static class TacticalCombatPersistenceMapper
{
    // Infinite Way 0.1 used (-1,-1) to distinguish formation battles from old grid fights.
    // Coordinate-shaped columns stay a wire encoding only: domain and API use ranks and unit IDs.
    private const int FormationOrigin = -1;

    // Reserved markers in the existing combat-local use ledger. Keep them out of
    // the public skill key set and hydrate the typed support state explicitly.
    private const string SupportPrefix = "@support:";
    private const string SupportGranted = SupportPrefix + "granted";
    private const string SupportUsed = SupportPrefix + "used";
    private const string SupportWardPrefix = SupportPrefix + "ward:";
    private const string CounterGuardWardPrefix = SupportPrefix + "counter-guard:";

    private const string CounterGuardFocusPrefix = SupportPrefix + "counter-guard-focus:";
    private const string CounterGuardTalentsPrefix = SupportPrefix + "counter-guard-talents:";
    private const string EnemyTalentPrefix = SupportPrefix + "enemy-talents-v1:";
    private const string PalaceFormationPrefix = SupportPrefix + "palace-formation-v1:";
    private const string DamageMeterPrefix = SupportPrefix + "damage-meter-v1:";
    private const string CounterGuardDelayedPrefix = SupportPrefix + "counter-guard-delayed:";

    private static IEnumerable<string> SupportMarkers(TacticalCombat combat)
    {
        yield return DamageMeterPrefix + Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(combat.DamageMeter.Snapshot()));
        if (combat.PalaceFormationActions > 0)
            yield return string.Create(CultureInfo.InvariantCulture,
                $"{PalaceFormationPrefix}{combat.PalaceFormationActions}:{combat.PalaceGroupedFrontActions}");
        if (combat.AllySupportGranted) yield return SupportGranted;
        if (combat.AllySupportUsed) yield return SupportUsed;
        if (combat.ActiveInterception is { } ward)
            yield return $"{SupportWardPrefix}{ward.ProtectedId:N}:{ward.ProtectorId:N}";
        if (combat.CounterGuardProtectorId is { } porteur)
            yield return $"{CounterGuardWardPrefix}{porteur:N}";
        if (combat.CounterGuardProtectedId is { } protectedId)
            yield return $"{CounterGuardFocusPrefix}{protectedId:N}";
        if (combat.CounterGuardUpgrades != CounterGuardTalents.None)
            yield return $"{CounterGuardTalentsPrefix}{(int)combat.CounterGuardUpgrades}";
        foreach (var enemy in combat.Enemies.Where(enemy => enemy.EnemyTalents is not null))
            yield return $"{EnemyTalentPrefix}{enemy.Id.Value:N}:{Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(enemy.EnemyTalents))}";
        foreach (var window in combat.CounterGuardDelayedWindows)
            yield return string.Create(CultureInfo.InvariantCulture,
                $"{CounterGuardDelayedPrefix}{window.ProtectedId:N}:{window.TriggerRound}:{window.FirstEligibleTick}");
    }

    private static TacticalCombat.Interception? ParseSupportWard(IReadOnlyCollection<string> storedKeys)
    {
        var marker = storedKeys.FirstOrDefault(key => key.StartsWith(SupportWardPrefix, StringComparison.Ordinal));
        var ids = marker?[SupportWardPrefix.Length..].Split(':');
        return ids is { Length: 2 } && Guid.TryParseExact(ids[0], "N", out var target)
            && Guid.TryParseExact(ids[1], "N", out var protector) ? new(target, protector) : null;
    }

    private static Guid? ParseCounterGuardId(IReadOnlyCollection<string> storedKeys, string prefix)
    {
        var marker = storedKeys.FirstOrDefault(key => key.StartsWith(prefix, StringComparison.Ordinal));
        return marker is not null && Guid.TryParseExact(marker[prefix.Length..], "N", out var porteur)
            ? porteur : null;
    }

    public static bool IsFormation(CombatEntity entity) =>
        entity.TacticalOriginX == FormationOrigin && entity.TacticalOriginY == FormationOrigin;

    private static int EncodeRank(CombatantSide side, SideBattleRank rank) =>
        side == CombatantSide.Player ? 3 - (int)rank : 4 + (int)rank;

    private static SideBattleRank DecodeRank(CombatantSide side, int value)
    {
        var rank = (SideBattleRank)(side == CombatantSide.Player ? 3 - value : value - 4);
        return Enum.IsDefined(rank) ? rank : throw new InvalidOperationException("Invalid formation rank in combat save.");
    }

    public static CombatEntity ToEntity(TacticalCombat combat, Guid runId)
    {
        ArgumentNullException.ThrowIfNull(combat);

        return new CombatEntity
        {
            Id = combat.Id.Value,
            RunId = runId,
            RoomId = combat.RoomId.Value,
            NodeId = combat.NodeId.Value,
            Status = combat.Status.ToString(),

            TurnNumber = combat.RoundNumber,
            CurrentTick = combat.CurrentTick,

            HitCounter = combat.HitCounter,
            HasFirstHitLanded = combat.HasFirstHitLanded,
            HitCounterDoubleDamageEnabled = combat.HitCounterDoubleDamageEnabled,
            FirstHitCriticalEnabled = combat.FirstHitCriticalEnabled,
            LowHpDamageAmplificationEnabled = combat.LowHpDamageAmplificationEnabled,
            DotDurationExtensionTicks = combat.DotDurationExtensionTicks,
            DuelDamageAsymmetryEnabled = combat.DuelDamageAsymmetryEnabled,
            TurnOrderReversed = combat.TurnOrderReversed,
            TurnOrderLocked = combat.TurnOrderLocked,
            DotMagnitudeBonus = combat.DotMagnitudeBonus,
            HealingBlocked = combat.HealingBlocked,
            PostDeathBasicAttackOnlyEnabled = combat.PostDeathBasicAttackOnlyEnabled,
            NextActionRestrictedToBasicAttack = combat.NextActionRestrictedToBasicAttack,
            TapisPropreEnabled = combat.TapisPropreEnabled,
            ThirdCupHealCorruptionEnabled = combat.ThirdCupHealCorruptionEnabled,
            FalaiseWindEnabled = combat.FalaiseWindEnabled,
            PresentationsEnabled = combat.PresentationsEnabled,
            MiroirEnabled = combat.MiroirEnabled,
            HasMirrorTriggered = combat.HasMirrorTriggered,
            ForgottenSkillKey = combat.ForgottenSkillKey,

            ActiveCombatantId = combat.ActiveCombatantId,
            CreatedAtUtc = combat.CreatedAtUtc,
            UpdatedAtUtc = DateTime.UtcNow,

            TacticalOriginX = FormationOrigin,
            TacticalOriginY = FormationOrigin,
            TacticalRoundNumber = combat.RoundNumber,
            TacticalActiveIndex = combat.InitiativeOrder.Count == 0
                ? 0
                : Math.Max(0, combat.InitiativeOrder
                    .ToList()
                    .IndexOf(combat.ActiveCombatantId ?? Guid.Empty)),
            TacticalInitiativeOrderCsv = string.Join(';', combat.InitiativeOrder),
            TacticalPositionsCsv = string.Join(';', combat.Allies.Concat(combat.Enemies).Select(c =>
            {
                var position = combat.PositionOf(c.Id.Value);
                return FormattableString.Invariant($"{c.Id.Value}:{EncodeRank(c.Side, position.Rank)},{position.Slot}");
            })),
            TacticalTurnStatesCsv = string.Join(';', combat.Allies.Concat(combat.Enemies)
                .Select(c =>
                {
                    var turn = combat.TurnStateOf(c.Id.Value);
                    return $"{c.Id.Value}:0,{(turn.HasActed ? 1 : 0)}";
                })),
            TacticalUsedOnceSkillKeysCsv = string.Join(';', combat.UsedOnceSkillKeys.Concat(SupportMarkers(combat))),
            TacticalSkillCooldownsCsv = string.Join(';', combat.Allies.Concat(combat.Enemies)
                .SelectMany(c => combat.CooldownsOf(c.Id.Value)
                    .Select(pair => $"{c.Id.Value}:{pair.Key},{pair.Value}"))),
            TacticalEscapeX = combat.FleePermitted ? 0 : null,
            TacticalEscapeY = combat.FleePermitted ? 0 : null,
            TacticalRiskTier = combat.RiskTier.ToString(),
            TacticalEquippedItemsCsv = string.Join(';', combat.EquippedItemKeys
                .Where(pair => pair.Value.Count > 0)
                .Select(pair => $"{pair.Key}:{string.Join(',', pair.Value)}")),
            TacticalActivationCountsCsv = string.Join(
                ';',
                combat.ActivationCounts.Select(pair => $"{pair.Key}:{pair.Value}")),
            TacticalLastMagicCsv = string.Join(
                ';',
                combat.LastActivationUsedMagic.Select(pair =>
                    $"{pair.Key}:{(pair.Value ? 1 : 0)}")),
            TacticalCannotReviveCsv = string.Join(';', combat.CannotRevive),

            Combatants = [.. combat.Allies.Concat(combat.Enemies)
                .Select(c => CombatPersistenceMapper.ToEntity(c, combat.Id.Value))],
        };
    }

    public static TacticalCombat ToDomain(
        CombatEntity entity,
        EmotionalAffinityMatrixSnapshot? emotionalAffinityMatrix = null,
        bool ignoreRiskTier = false)
    {
        ArgumentNullException.ThrowIfNull(entity);

        if (!IsFormation(entity))
            throw new InvalidOperationException($"Combat '{entity.Id}' does not use the Infinite Way formation format.");

        var combatants = entity.Combatants.Select(CombatPersistenceMapper.ToDomain).ToList();

        // Ordonnancement stable pour que l'affichage ne dépende pas de celui rendu par la base.
        var allies = combatants
            .Where(c => c.Side == CombatantSide.Player)
            .OrderBy(c => string.Equals(c.SourceKey, "player.self", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(c => c.SourceKey, StringComparer.Ordinal)
            .ThenBy(c => c.Id.Value)
            .ToList();
        var enemies = combatants
            .Where(c => c.Side == CombatantSide.Enemy)
            .OrderBy(c => c.SourceKey, StringComparer.Ordinal)
            .ThenBy(c => c.Id.Value)
            .ToList();

        var storedKeys = ParseStringList(entity.TacticalUsedOnceSkillKeysCsv);
        var loadedEnemies = enemies.ToDictionary(enemy => enemy.Id.Value);
        foreach (var marker in storedKeys.Where(k => k.StartsWith(EnemyTalentPrefix, StringComparison.Ordinal)))
        {
            var fields = marker[EnemyTalentPrefix.Length..].Split(':', 2);
            if (fields.Length != 2 || !Guid.TryParseExact(fields[0], "N", out var id)
                || !loadedEnemies.TryGetValue(id, out var enemy))
                throw new InvalidOperationException("Invalid enemy talent combat snapshot.");
            enemy.RestoreEnemyTalents(JsonSerializer.Deserialize<EnemyTalentLoadout>(Convert.FromBase64String(fields[1]))
                ?? throw new InvalidOperationException("Missing enemy talent combat snapshot."));
        }
        var combat = TacticalCombat.Rehydrate(
            new CombatId(entity.Id),
            new RunId(entity.RunId),
            new RoomId(entity.RoomId),
            new NodeId(entity.NodeId),
            allies,
            enemies,
            ParsePositions(entity.TacticalPositionsCsv, combatants),
            ParseTurnStates(entity.TacticalTurnStatesCsv),
            ParseGuidList(entity.TacticalInitiativeOrderCsv),
            entity.TacticalActiveIndex ?? 0,
            entity.TacticalRoundNumber ?? 1,
            Enum.Parse<CombatStatus>(entity.Status),
            entity.CreatedAtUtc,
            entity.HitCounterDoubleDamageEnabled,
            entity.FirstHitCriticalEnabled,
            entity.LowHpDamageAmplificationEnabled,
            entity.DotDurationExtensionTicks,
            entity.DuelDamageAsymmetryEnabled,
            entity.DotMagnitudeBonus,
            entity.HealingBlocked,
            entity.PostDeathBasicAttackOnlyEnabled,
            entity.NextActionRestrictedToBasicAttack,
            entity.TapisPropreEnabled,
            entity.ThirdCupHealCorruptionEnabled,
            entity.HitCounter,
            entity.HasFirstHitLanded,
            entity.CurrentTick,
            storedKeys.Where(key => !key.StartsWith(SupportPrefix, StringComparison.Ordinal)),
            ParseSkillCooldowns(entity.TacticalSkillCooldownsCsv),
            entity.TacticalEscapeX.HasValue && entity.TacticalEscapeY.HasValue,
            ignoreRiskTier ? RiskTier.Unrated
                : string.IsNullOrWhiteSpace(entity.TacticalRiskTier)
                    ? RiskTier.Calme
                    : Enum.Parse<RiskTier>(entity.TacticalRiskTier),
            ParseEquippedItems(entity.TacticalEquippedItemsCsv),
            ParseActivationCounts(entity.TacticalActivationCountsCsv),
            ParseBooleanMap(entity.TacticalLastMagicCsv),
            ParseGuidList(entity.TacticalCannotReviveCsv),
            entity.FalaiseWindEnabled,
            false, // Retired Palace law; never restore its combat flag.
            entity.MiroirEnabled,
            entity.HasMirrorTriggered,
            null, // Retired Palace law; never restore a forgotten skill.
            emotionalAffinityMatrix,
            allySupportGranted: storedKeys.Contains(SupportGranted),
            allySupportUsed: storedKeys.Contains(SupportUsed),
            activeInterception: ParseSupportWard(storedKeys),
            counterGuardProtectorId: ParseCounterGuardId(storedKeys, CounterGuardWardPrefix),
            counterGuardProtectedId: ParseCounterGuardId(storedKeys, CounterGuardFocusPrefix),
            counterGuardTalents: ParseCounterGuardTalents(storedKeys),
            counterGuardDelayedWindows: ParseCounterGuardDelayedWindows(storedKeys),
            turnOrderReversed: entity.TurnOrderReversed,
            turnOrderLocked: entity.TurnOrderLocked);
        var meter = storedKeys.FirstOrDefault(key => key.StartsWith(DamageMeterPrefix, StringComparison.Ordinal));
        var snapshot = meter is null ? null : JsonSerializer.Deserialize<DamageMeterSnapshot>(
            Convert.FromBase64String(meter[DamageMeterPrefix.Length..]));
        combat.DamageMeter.Restore(snapshot);
        var formation = storedKeys.FirstOrDefault(key => key.StartsWith(PalaceFormationPrefix, StringComparison.Ordinal));
        var samples = formation?[PalaceFormationPrefix.Length..].Split(':');
        if (samples is { Length: 2 }
            && int.TryParse(samples[0], NumberStyles.None, CultureInfo.InvariantCulture, out var actions)
            && int.TryParse(samples[1], NumberStyles.None, CultureInfo.InvariantCulture, out var grouped)
            && actions >= grouped)
            combat.RestorePalaceFormationSamples(actions, grouped);
        return combat;
    }

    private static CounterGuardTalents ParseCounterGuardTalents(IReadOnlyCollection<string> keys)
    {
        var marker = keys.FirstOrDefault(key => key.StartsWith(CounterGuardTalentsPrefix, StringComparison.Ordinal));
        var all = CounterGuardTalents.Interposition | CounterGuardTalents.Designation | CounterGuardTalents.Retreat
            | CounterGuardTalents.Elan | CounterGuardTalents.DelayedRiposte | CounterGuardTalents.RearProtection
            | CounterGuardTalents.LeapingStrike | CounterGuardTalents.DoubleRiposte | CounterGuardTalents.SharedProtection
            | CounterGuardTalents.VigilantLeap | CounterGuardTalents.CollectiveRearProtection | CounterGuardTalents.SteadfastGuard
            | CounterGuardTalents.RankWideLeap | CounterGuardTalents.Flurry | CounterGuardTalents.LastBastion | CounterGuardTalents.Frenzy | TacticalCombat.HeroicMask;
        return marker is not null && int.TryParse(marker[CounterGuardTalentsPrefix.Length..], out var value)
            && (value & ~(int)all) == 0 ? (CounterGuardTalents)value : CounterGuardTalents.None;
    }

    private static TacticalCombat.CounterGuardDelayedWindow[] ParseCounterGuardDelayedWindows(
        IReadOnlyCollection<string> storedKeys)
    {
        var windows = new List<TacticalCombat.CounterGuardDelayedWindow>();
        foreach (var marker in storedKeys.Where(key => key.StartsWith(CounterGuardDelayedPrefix, StringComparison.Ordinal)))
        {
            var fields = marker[CounterGuardDelayedPrefix.Length..].Split(':');
            if (fields.Length is not (2 or 3) || !Guid.TryParseExact(fields[0], "N", out var ally)
                || !int.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out var round) || round <= 1)
                continue;
            var tick = 0;
            if (fields.Length == 3 && !int.TryParse(fields[2], NumberStyles.None, CultureInfo.InvariantCulture, out tick))
                continue;
            windows.Add(new(ally, round, tick));
        }
        return [.. windows];
    }

    private static List<Guid> ParseGuidList(string? csv) =>
        string.IsNullOrWhiteSpace(csv)
            ? []
            : [.. csv.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(Guid.Parse)];

    private static List<string> ParseStringList(string? csv) =>
        string.IsNullOrWhiteSpace(csv)
            ? []
            : [.. csv.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];

    private static Dictionary<Guid, SideBattlePosition> ParsePositions(
        string? csv, IReadOnlyCollection<Combatant> combatants)
    {
        var positions = new Dictionary<Guid, SideBattlePosition>();
        if (string.IsNullOrWhiteSpace(csv))
            return positions;

        var sides = combatants.ToDictionary(c => c.Id.Value, c => c.Side);
        foreach (var entry in csv.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = entry.IndexOf(':');
            var id = Guid.Parse(entry[..separator]);
            var values = entry[(separator + 1)..].Split(',');
            positions[id] = new SideBattlePosition(
                DecodeRank(sides[id], int.Parse(values[0], CultureInfo.InvariantCulture)),
                int.Parse(values[1], CultureInfo.InvariantCulture));
        }

        return positions;
    }

    private static Dictionary<(Guid CombatantId, string SkillKey), int> ParseSkillCooldowns(
        string? csv)
    {
        var cooldowns = new Dictionary<(Guid CombatantId, string SkillKey), int>();
        if (string.IsNullOrWhiteSpace(csv))
            return cooldowns;

        foreach (var entry in csv.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var idSeparator = entry.IndexOf(':');
            var valueSeparator = entry.LastIndexOf(',');
            var combatantId = Guid.Parse(entry[..idSeparator]);
            var skillKey = entry[(idSeparator + 1)..valueSeparator];
            var remaining = int.Parse(
                entry[(valueSeparator + 1)..],
                CultureInfo.InvariantCulture);
            cooldowns[(combatantId, skillKey)] = remaining;
        }

        return cooldowns;
    }

    private static Dictionary<Guid, IReadOnlyCollection<string>> ParseEquippedItems(string? csv)
    {
        var items = new Dictionary<Guid, IReadOnlyCollection<string>>();
        if (string.IsNullOrWhiteSpace(csv))
            return items;

        foreach (var entry in csv.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = entry.IndexOf(':');
            if (separator <= 0)
                continue;

            items[Guid.Parse(entry[..separator])] = entry[(separator + 1)..]
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }

        return items;
    }

    private static Dictionary<Guid, int> ParseActivationCounts(string? csv)
    {
        var counts = new Dictionary<Guid, int>();
        if (string.IsNullOrWhiteSpace(csv))
            return counts;

        foreach (var entry in csv.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = entry.IndexOf(':');
            if (separator > 0)
                counts[Guid.Parse(entry[..separator])] = int.Parse(
                    entry[(separator + 1)..],
                    CultureInfo.InvariantCulture);
        }

        return counts;
    }

    private static Dictionary<Guid, bool> ParseBooleanMap(string? csv)
    {
        var values = new Dictionary<Guid, bool>();
        if (string.IsNullOrWhiteSpace(csv))
            return values;

        foreach (var entry in csv.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = entry.IndexOf(':');
            if (separator > 0)
                values[Guid.Parse(entry[..separator])] = entry[(separator + 1)..] == "1";
        }

        return values;
    }

    private static Dictionary<Guid, TacticalCombat.TacticalTurnState> ParseTurnStates(string? csv)
    {
        var states = new Dictionary<Guid, TacticalCombat.TacticalTurnState>();

        if (string.IsNullOrWhiteSpace(csv))
            return states;

        foreach (var entry in csv.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = entry.IndexOf(':');
            var id = Guid.Parse(entry[..separator]);
            var flags = entry[(separator + 1)..].Split(',');

            states[id] = new TacticalCombat.TacticalTurnState(
                HasActed: flags[1] == "1");
        }

        return states;
    }
}
