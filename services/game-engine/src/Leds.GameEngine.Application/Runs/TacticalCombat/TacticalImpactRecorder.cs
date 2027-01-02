using Leds.GameEngine.Application.Combats.Actions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using TacticalFight = Leds.GameEngine.Domain.Combats.Tactical.TacticalCombat;

namespace Leds.GameEngine.Application.Runs.TacticalCombat;

/// <summary>
/// Mesure ce qu'une compétence a réellement fait, par différence d'état.
/// </summary>
/// <remarks>The event ledger reports applied resource and status changes, not raw predictions.</remarks>
public static class TacticalImpactRecorder
{
    public sealed record Snapshot(Guid CombatantId, int Vitality, bool WasDefeated, int Guard,
        IReadOnlyDictionary<string, (int Stacks, int ExpiresAt)>? Statuses = null,
        IReadOnlyList<PeriodicStatusSnapshot>? Periodic = null,
        IReadOnlyList<NonVitalityStatusSnapshot>? NonVitality = null,
        int? MaxVitality = null, long ManaRestorationTotal=0,long VitalityRestorationTotal=0);

    public static IReadOnlyList<Snapshot> Capture(
        IEnumerable<Combatant> targets, bool includeStateEffects = false, TacticalFight? combat = null) =>
        [.. targets.Select(t => new Snapshot(t.Id.Value, t.CurrentVitality, t.IsDefeated, t.Guard,
            includeStateEffects
                ? t.StatusEffects.ToDictionary(e => e.Key, e => (e.Stacks, e.ExpiresAtTick), StringComparer.OrdinalIgnoreCase)
                : null,
            combat is null ? null : PeriodicStatusSnapshot.Capture(t, combat.StatusClockFor(t.Id.Value)),
            combat is null ? null : NonVitalityStatusSnapshot.Capture(t, combat.StatusClockFor(t.Id.Value),combat.StatusClockFor),
            t.MaxVitality,t.ManaRestorationTotal,t.VitalityRestorationTotal))];

    /// <summary>Types de ligne de journal émis par CombatSkillEffectResolver.AddEffectivenessLog.</summary>
    private static readonly IReadOnlyDictionary<string, string> EffectivenessLogTypes =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["WeaknessHit"] = "Weak",
            ["ResistedHit"] = "Resistant",
            ["ImmuneHit"] = "Immune",
        };

    internal static IReadOnlyList<HeroicCombatCueDto>? HeroicCues(IEnumerable<CombatLogEntryDto> entries, params string[] kinds)
    {
        var cues = entries.Where(eventLog => kinds.Contains(eventLog.Type, StringComparer.Ordinal))
            .SelectMany(eventLog => eventLog.TargetIds.Select(id => new HeroicCombatCueDto(eventLog.Type, id))).Distinct().ToArray();
        return cues.Length == 0 ? null : cues;
    }

    /// <summary>
    /// Compare l'état relevé à l'état courant et produit un impact par cible réellement touchée.
    /// Une cible inchangée n'en produit aucun : un chiffre « 0 » qui s'envole au-dessus d'une
    /// tête raconterait un coup qui n'a pas eu lieu.
    /// </summary>
    /// <param name="logEntries">
    /// Le journal rendu par la résolution. Il porte la seule trace d'une esquive : la vitalité
    /// d'une cible manquée est rigoureusement identique avant et après, si bien que la
    /// différence d'état seule ne peut pas distinguer « manqué » de « pas visé ». Sans ce
    /// recoupement, une compétence entièrement ratée part sans laisser le moindre signe à
    /// l'écran, et le joueur ne sait pas pourquoi rien ne s'est produit.
    /// </param>
    public static IReadOnlyList<TacticalImpactDto> Diff(
        IReadOnlyList<Snapshot> before,
        IReadOnlyCollection<Combatant> targets,
        IReadOnlyCollection<CombatLogEntryDto>? logEntries = null,
        TacticalFight? combat = null)
    {
        var avoidedByTarget = logEntries?.Where(entry => entry.Type is "AttackMissed" or "AttackDodged")
            .SelectMany(entry => entry.TargetIds.Select(id => (Id: id, Dodged: entry.Type == "AttackDodged")))
            .ToLookup(entry => entry.Id, entry => entry.Dodged);

        var criticalIds = logEntries?.Where(entry => entry.Type == "CriticalHit")
            .SelectMany(entry => entry.TargetIds).ToHashSet();

        var effectivenessByTargetId = logEntries is null
            ? new Dictionary<Guid, string>()
            : logEntries
                .Where(e => EffectivenessLogTypes.ContainsKey(e.Type))
                .SelectMany(e => e.TargetIds.Select(id => (id, effectiveness: EffectivenessLogTypes[e.Type])))
                .GroupBy(x => x.id)
                .ToDictionary(group => group.Key, group => group.First().effectiveness);

        // A damage share is not a redirect: the original target still gets hit.
        var sharesByProtector = logEntries?.Where(entry => (entry.Type is "SharedProtection" or "WatcherProtection") && entry.TargetIds.Count == 2)
            .GroupBy(entry => entry.TargetIds.Last())
            .ToDictionary(group => group.Key, group => group.Select(entry => entry.TargetIds.First()).Distinct().ToArray());

        var creditedReactions = logEntries?.Where(entry => entry.ActorId.HasValue)
            .Select(entry => entry.Type switch
            {
                CombatSkillEffectResolver.MinaMiniatureExplosionLog => (Entry: entry, Key: MinaCombatKit.Miniature, Name: MinaCombatKit.SentinelEchoName),
                "HizumiGuardReflection" => (Entry: entry, Key: "reaction.hizumi.water-reflect", Name: "Reflet"),
                "ManeVengeanceReaction" => (Entry: entry, Key: ManeTalents.Vengeance, Name: "Vengeance"),
                "MinaGoldProtection" => (Entry: entry, Key: MinaCombatKit.GoldExperience, Name: MinaCombatKit.GoldTrailName),
                "WatcherReflection" => (Entry: entry, Key: "reaction.watcher-shield", Name: "Bouclier réflecteur"),
                "IvoryHornReflection" => (Entry: entry, Key: "reaction.ivory-horns", Name: "Petites cornes d’ivoire"),
                _ => (Entry: entry, Key: (string?)null, Name: (string?)null),
            })
            .Where(item => item.Key is not null)
            .SelectMany(item => item.Entry.TargetIds
                .Where(id => id != item.Entry.ActorId && (item.Entry.Type!="HizumiGuardReflection"||id==item.Entry.TargetIds.Last()))
                .Select(id => (Target: id, Credit: new TacticalDamageCredit(item.Entry.ActorId!.Value, item.Key!, item.Name!))))
            .ToLookup(item => item.Target, item => item.Credit);

        var reflections = logEntries?.Select(entry => entry.Reflection).OfType<ResolvedReflectionPresentation>()
            .SelectMany(cue => cue.Returned
                ? new[] { (Id: cue.ProtectedId, Cue: new TacticalReflectionCueDto(cue.Kind, "shield", cue.AttackerId)),
                    (Id: cue.AttackerId, Cue: new TacticalReflectionCueDto(cue.Kind, "return", cue.ProtectedId)) }
                : [(Id: cue.ProtectedId, Cue: new TacticalReflectionCueDto(cue.Kind, "shield", cue.AttackerId))])
            .ToLookup(item => item.Id, item => item.Cue);

        var lightningDischarges=logEntries?.Where(e=>e.Type=="LightningMarkConsumed").SelectMany(e=>e.TargetIds).ToHashSet();
        var earthBursts=logEntries?.Where(e=>e.Type=="EarthMarkBurst").SelectMany(e=>e.TargetIds).ToHashSet();
        var deepWounds=logEntries?.Where(e=>e.Type=="MinaDeepWound").SelectMany(e=>e.TargetIds).ToHashSet();
        var guardFractures=logEntries?.Where(e=>e.Type=="GuardFractured").SelectMany(e=>e.TargetIds).ToHashSet();
        var guardBypasses=logEntries?.Where(e=>e.Type=="GuardBypassed").SelectMany(e=>e.TargetIds).ToHashSet();
        var fireAbsorptions=logEntries?.Where(e=>e.Type=="FireAbsorbed").SelectMany(e=>e.TargetIds).ToHashSet();
        var impacts = new List<TacticalImpactDto>();

        foreach (var snapshot in before)
        {
            var target = targets.FirstOrDefault(t => t.Id.Value == snapshot.CombatantId);
            if (target is null)
                continue;

            var delta = snapshot.Vitality - target.CurrentVitality;
            int manaRestored=(int)Math.Clamp(target.ManaRestorationTotal-snapshot.ManaRestorationTotal,0,int.MaxValue);
            int vitalityRestored=(int)Math.Clamp(target.VitalityRestorationTotal-snapshot.VitalityRestorationTotal,0,int.MaxValue);
            var newlyDefeated = target.IsDefeated && !snapshot.WasDefeated;
            var maxChanged = snapshot.MaxVitality.HasValue && snapshot.MaxVitality.Value != target.MaxVitality;
            // The Guard ledger only ever goes down from a hit (it's restored to base at the
            // start of a round, never mid-resolution) — anything it lost this diff is exactly
            // what it kept off the vitality total below.
            var guardAbsorbed = Math.Max(0, snapshot.Guard - target.Guard);
            var guardGranted = snapshot.Statuses is null ? 0 : Math.Max(0, target.Guard - snapshot.Guard);
            var applied = snapshot.Statuses is null ? [] : target.StatusEffects
                .Where(e => !snapshot.Statuses.TryGetValue(e.Key, out var previous)
                    || e.Stacks > previous.Stacks || e.ExpiresAtTick > previous.ExpiresAt)
                .Select(e => new TacticalAppliedEffectDto(e.Key, e.DisplayName, e.Kind.ToString()))
                .ToArray();
            var periodicAfter = snapshot.Periodic is null || combat is null ? null
                : PeriodicStatusSnapshot.Capture(target, combat.StatusClockFor(target.Id.Value));
            var periodicChanged = periodicAfter is not null && snapshot.Periodic is { } periodicBefore
                && PeriodicStateChanged(periodicBefore, periodicAfter);
            var nonVitalityAfter = snapshot.NonVitality is null || combat is null ? null
                : NonVitalityStatusSnapshot.Capture(target, combat.StatusClockFor(target.Id.Value),combat.StatusClockFor);
            var nonVitalityChanged = nonVitalityAfter is not null && snapshot.NonVitality is { } nonVitalityBefore
                && NonVitalityStatusSnapshot.StateChanged(nonVitalityBefore, nonVitalityAfter);

            // Manquée ET intacte : une cible qu'un second effet de la même compétence a
            // touchée a bien perdu de la vitalité, et c'est ce chiffre-là qui doit s'afficher.
            effectivenessByTargetId.TryGetValue(snapshot.CombatantId, out var effectiveness);
            var unchanged = delta == 0 && guardAbsorbed == 0 && effectiveness != "Immune";
            var avoidance = avoidedByTarget?[snapshot.CombatantId];
            var dodged = unchanged && avoidance?.Contains(true) == true;
            var missed = unchanged && !dodged && avoidance?.Contains(false) == true;

            // Un coup entièrement absorbé laisse la vitalité intacte (delta == 0) mais n'est
            // pas rien : la Garde a fait exactement ce pour quoi elle existe, et guardAbsorbed
            // porte seul la preuve qu'il s'est passé quelque chose. Une immunité laisse aussi
            // la vitalité intacte (dégâts annulés à zéro) mais reste un événement à afficher —
            // sans cette clause, un coup immunisé ne produirait aucun impact du tout.
            var reflectionCues = reflections?[snapshot.CombatantId].Distinct().ToArray() is { Length: > 0 } cues ? cues : null;
            var fireAbsorbed=fireAbsorptions?.Contains(snapshot.CombatantId)==true;
            var lightningConsumed=lightningDischarges?.Contains(snapshot.CombatantId)==true;
            if (!lightningConsumed && !fireAbsorbed && reflectionCues is null && delta == 0 && !newlyDefeated && !missed && !dodged && guardAbsorbed == 0 && effectiveness != "Immune"
                && guardGranted == 0 && manaRestored==0&&vitalityRestored==0 && applied.Length == 0 && !periodicChanged && !nonVitalityChanged && !maxChanged)
                continue;

            impacts.Add(new TacticalImpactDto(
                snapshot.CombatantId, delta, newlyDefeated, missed, guardAbsorbed,
                effectiveness, guardGranted, applied.Length > 0 ? applied : null,
                PeriodicEffectsAfter: periodicChanged ? Project(periodicAfter, combat!) : null,
                PeriodicEffectsBefore: periodicChanged ? Project(snapshot.Periodic, combat!) : null,
                NonVitalityEffectsAfter: nonVitalityChanged ? ProjectNonVitality(nonVitalityAfter, combat!) : null,
                NonVitalityEffectsBefore: nonVitalityChanged ? ProjectNonVitality(snapshot.NonVitality, combat!) : null,
                MaxVitalityBefore: maxChanged ? snapshot.MaxVitality : null,
                MaxVitalityAfter: maxChanged ? target.MaxVitality : null,
                VitalityCapacityOnly: maxChanged && !newlyDefeated,
                SharedProtectionFor: sharesByProtector?.GetValueOrDefault(snapshot.CombatantId),
                Critical: !missed && !dodged && effectiveness != "Immune" && (delta != 0 && !maxChanged || guardAbsorbed > 0)
                    && criticalIds?.Contains(snapshot.CombatantId) == true,
                Dodged: dodged,
                DamageCredit: creditedReactions?[snapshot.CombatantId].Distinct().Take(2).ToArray() is [var credit] ? credit : null,
                ReflectionCues: reflectionCues, FireAbsorbed:fireAbsorbed, LightningMarkConsumed:lightningConsumed, GuardBypassed:guardBypasses?.Contains(snapshot.CombatantId)==true, EarthMarkBurst:earthBursts?.Contains(snapshot.CombatantId)==true, GuardFractured:guardFractures?.Contains(snapshot.CombatantId)==true, MinaDeepWound:deepWounds?.Contains(snapshot.CombatantId)==true,ManaRestored:manaRestored,VitalityRestored:vitalityRestored));
        }

        return impacts;
    }

    private static bool PeriodicStateChanged(
        IReadOnlyList<PeriodicStatusSnapshot> before, IReadOnlyList<PeriodicStatusSnapshot> after) =>
        before.Count != after.Count || before.Zip(after).Any(pair =>
            pair.First.Key != pair.Second.Key || pair.First.Stacks != pair.Second.Stacks
            || pair.First.ExpiresAtTick != pair.Second.ExpiresAtTick
            || pair.First.NextTickAtTick != pair.Second.NextTickAtTick
            || pair.First.PerTickAmount != pair.Second.PerTickAmount
            || !pair.First.Origins.SequenceEqual(pair.Second.Origins));

    private static CombatantStatusEffectDto[]? Project(
        IReadOnlyList<PeriodicStatusSnapshot>? effects, TacticalFight combat) =>
        effects?.Select(effect => CombatantStatusEffectDto.FromPeriodicSnapshot(effect,
            id => ResolveCaster(combat, id))).ToArray();

    private static CombatantStatusEffectDto[]? ProjectNonVitality(
        IReadOnlyList<NonVitalityStatusSnapshot>? effects, TacticalFight combat) =>
        effects?.Select(effect => CombatantStatusEffectDto.FromNonVitalitySnapshot(effect,
            id => ResolveCaster(combat, id))).ToArray();

    private static string? ResolveCaster(TacticalFight combat, Guid id) =>
        combat.Allies.Concat(combat.Enemies).FirstOrDefault(candidate => candidate.Id.Value == id)?.DisplayName;

    public static IReadOnlyList<MinaDetonationDto>? ActionDetonations(IReadOnlyCollection<CombatLogEntryDto> entries)
    {
        var detonations = entries.Where(entry => entry.Type == CombatSkillEffectResolver.MinaMiniatureExplosionLog)
            .SelectMany(entry => entry.TargetIds)
            .Distinct()
            .Select(targetId => new MinaDetonationDto(targetId, "miniature"))
            .ToArray();
        return detonations.Length == 0 ? null : detonations;
    }

    /// <summary>One event per activation, including combatants auto-skipped during a handoff.</summary>
    public static IReadOnlyList<TacticalCombatEventDto> BuildTickEvents(TacticalFight combat)
    {
        var events = new List<TacticalCombatEventDto>();
        foreach (var activation in combat.ActivationStatusTicks)
        {
            if (activation.ForcedRankChange is { } move)
                events.Add(TacticalCombatEventDto.Move(move.CombatantId, activation.Name, move.Rank, move.Previous)
                    with { Automatic = true });
            var impacts = activation.Ticks
                .Where(tick => !tick.Expired && ((tick.AppliedAmount ?? tick.Amount) > 0 || tick.GuardAbsorbed > 0)
                    && tick.Kind is StatusEffectKind.DamageOverTime or StatusEffectKind.HealOverTime)
                .Select(tick =>
                {
                    var amount = tick.AppliedAmount ?? tick.Amount;
                    return new TacticalImpactDto(
                        activation.CombatantId,
                        tick.Kind == StatusEffectKind.DamageOverTime ? amount : -amount,
                        Defeated: tick.CausedDefeat,
                        GuardAbsorbed: tick.GuardAbsorbed,
                        Critical: tick.Critical,
                        PeriodicEffect: new(tick.DisplayName,
                            [.. tick.StackSourceIds.OfType<Guid>().Distinct()], tick.EffectKey));
                })
                .ToArray();

            if (activation.PeriodicEffectsAfter is not null || activation.NonVitalityEffectsAfter is not null)
            {
                var after = Project(activation.PeriodicEffectsAfter, combat);
                var before = Project(activation.PeriodicEffectsBefore, combat);
                var nonVitalityAfter = ProjectNonVitality(activation.NonVitalityEffectsAfter, combat);
                var nonVitalityBefore = ProjectNonVitality(activation.NonVitalityEffectsBefore, combat);
                if (impacts.Length == 0)
                {
                    impacts = [new TacticalImpactDto(activation.CombatantId, activation.VitalityCapacityDelta, false,
                        PeriodicEffectsAfter: after, PeriodicEffectsBefore: before,
                        NonVitalityEffectsAfter: nonVitalityAfter, NonVitalityEffectsBefore: nonVitalityBefore,
                        MaxVitalityBefore: activation.MaxVitalityBefore,
                        MaxVitalityAfter: activation.MaxVitalityAfter,
                        VitalityCapacityOnly: activation.MaxVitalityBefore.HasValue)];
                }
                else
                {
                    // Apply the activation's net change with the last tick impact for this holder.
                    impacts[^1] = impacts[^1] with
                    {
                        PeriodicEffectsAfter = after,
                        PeriodicEffectsBefore = before,
                        NonVitalityEffectsAfter = nonVitalityAfter,
                        NonVitalityEffectsBefore = nonVitalityBefore
                    };
                }
            }

            if(activation.BleedingRecoveries is {Count:>0} returns)
                impacts=[..impacts,..returns.Select(recovery=>new TacticalImpactDto(recovery.RecipientId,-recovery.Vitality,false,
                    PeriodicEffect:new("Plaies bénies",[recovery.RecipientId],MinaWindTalents.BlessedWounds),ManaRestored:recovery.Mana))];

            if(activation.ManaRestored>0)
                impacts=[..impacts,new TacticalImpactDto(activation.CombatantId,0,false,
                    PeriodicEffect:new("Régénération du mana",[activation.CombatantId],"combat.mana-regeneration"),
                    ManaRestored:activation.ManaRestored)];

            var detonations = activation.Ticks.Where(tick => !tick.Expired)
                .Select(tick => tick.EffectKey == MinaCombatKit.PrimaryBomb ? "primary"
                    : tick.EffectKey.StartsWith(MinaCombatKit.SpreadBombPrefix, StringComparison.Ordinal) ? "spread" : null)
                .OfType<string>()
                .Distinct()
                .Select(kind => new MinaDetonationDto(activation.CombatantId, kind))
                .ToArray();
            if (impacts.Length > 0 || activation.CounterGuardExpired || activation.SecondOpeningExpired || detonations.Length > 0
                || activation.HallSconcesExtinguishedBy.HasValue)
                events.Add(TacticalCombatEventDto.Tick(activation.CombatantId, activation.Name, impacts)
                    with
                    {
                        CounterGuardExpired = activation.CounterGuardExpired,
                        HallSconcesExtinguishedBy = activation.HallSconcesExtinguishedBy,
                        SecondOpeningExpired = activation.SecondOpeningExpired,
                        MinaDetonations = detonations.Length == 0 ? null : detonations,
                    });

        }
        return events;
    }
}
