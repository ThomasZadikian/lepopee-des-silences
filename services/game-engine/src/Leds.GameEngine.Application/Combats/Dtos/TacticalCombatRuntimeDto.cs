using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Combats.Dtos;

/// <summary>A combatant and their position in their side's formation.</summary>
public sealed record TacticalCombatantRuntimeDto(
    CombatantRuntimeDto Combatant,
    bool HasActed,
    IReadOnlyDictionary<string, int> SkillCooldowns,
    string Rank,
    int Slot,
    bool IsRearProtected = false,
    int? Level = null,
    int TalentPoints = 0,
    int TalentStatBonusPercent = 0,
    TacticalBasicAttackDto? BasicAttack = null,
    bool CanInspect = false,
    CombatantSkillRuntimeDto? BasicGuard = null,
    IReadOnlyList<string>? LegalMoveRanks = null,
    IReadOnlyList<CombatArtRuntimeDto>? Arts = null);

/// <summary>System action provided to all units, outside the learned skill inventory.</summary>
public sealed record TacticalBasicAttackDto(int Damage, IReadOnlyCollection<Guid> LegalTargetIds,
    IReadOnlyList<TacticalTargetPreviewDto>? TargetPreviews = null, string? UnavailableReason = null, string Category = "Physical");

public sealed record DelayedRiposteTargetDto(Guid ProtectedId, int TriggerRound);

public sealed record CounterGuardDto(Guid PorteurId, bool Active, bool Available, string? UnavailableReason,
    IReadOnlyList<Guid>? DesignationTargets = null, Guid? ProtectedId = null,
    bool Interposition = false, bool Retreat = false, bool Elan = false, bool DelayedRiposte = false,
    bool RearProtection = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<DelayedRiposteTargetDto>? DelayedRiposteTargets = null, bool FirmGuard = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? MobileRanks = null);

/// <summary>Authoritative turn and formation state for the side-view battle.</summary>
public sealed record SentinelSealDto(Guid CasterId, IReadOnlyList<string> Ranks, string? SafeRank);

public sealed record DamageMeterDto(int Rounds, bool Partial, IReadOnlyList<DamageMeterEntry> Entries);

public sealed record TacticalCombatRuntimeDto(
    Guid Id,
    string Status,
    int RoundNumber,
    Guid? ActiveCombatantId,
    IReadOnlyList<Guid> InitiativeOrder,
    IReadOnlyCollection<TacticalCombatantRuntimeDto> Allies,
    IReadOnlyCollection<TacticalCombatantRuntimeDto> Enemies,
    IReadOnlyCollection<CombatUsableItemDto> UsableBattleItems,
    IReadOnlyCollection<string> UsedOnceSkillKeys,
    bool CanFlee,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyDictionary<string, string>? SkillDescriptions = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    CounterGuardDto? CounterGuard = null,
    bool? HallSconcesExtinguished = null,
    IReadOnlyList<SentinelSealDto>? SentinelSeals = null,
    DamageMeterDto? DamageMeter = null,
    bool ArtsIntroduced = false, IReadOnlyList<Guid>? NextInitiativeOrder = null)
{
    public static TacticalCombatRuntimeDto FromDomain(
        TacticalCombat combat,
        IReadOnlyCollection<CombatUsableItemDto>? usableItems = null,
        Run? run = null)
    {
        ArgumentNullException.ThrowIfNull(combat);

        var activeAlly = combat.Allies.FirstOrDefault(c => c.Id.Value == combat.ActiveCombatantId && !c.IsDefeated);
        var items = usableItems ?? [];
        var damage = combat.DamageMeter.Snapshot();
        return new TacticalCombatRuntimeDto(
            Id: combat.Id.Value,
            Status: combat.Status.ToString(),
            RoundNumber: combat.RoundNumber,
            ActiveCombatantId: combat.ActiveCombatantId,
            InitiativeOrder: combat.InitiativeOrder,
            Allies: [.. combat.Allies.Select(c => Project(combat, c, run))],
            Enemies: [.. combat.Enemies.Select(c => Project(combat, c, run))],
            UsableBattleItems: [.. items.Select(item => ProjectItem(combat, activeAlly, item))],
            UsedOnceSkillKeys: [.. combat.UsedOnceSkillKeys],
            CanFlee: combat.CanFlee,
            CounterGuard: ProjectCounterGuard(combat),
            SkillDescriptions: MergeSkillDescriptions(combat),
            HallSconcesExtinguished: combat.HallSconcesExtinguished,
            SentinelSeals: combat.ActiveSentinelSeals.Select(seal => new SentinelSealDto(seal.CasterId,
                seal.Ranks.Select(SideBattleRanks.WireName).ToArray(),
                seal.SafeRank is { } safe ? SideBattleRanks.WireName(safe) : null)).ToArray(),
            DamageMeter: new(combat.RoundNumber, damage.Partial, damage.Entries),
            ArtsIntroduced: run?.ArtsIntroduced==true, NextInitiativeOrder: combat.PreviewInitiativeOrder());
    }

    public static IReadOnlyDictionary<string, string>? MergeSkillDescriptions(
        TacticalCombat combat, IReadOnlyDictionary<string, string>? catalog = null)
    {
        var descriptions = catalog is null
            ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, string>(catalog, StringComparer.OrdinalIgnoreCase);
        foreach (var skill in combat.Allies.SelectMany(ally => ally.Skills))
        {
            if ((PorteurWindTalents.Description(skill) ?? PorteurEarthTalents.Description(skill) ?? PorteurFireTalents.Description(skill) ?? ManeTalents.Description(skill) ?? MinaCombatKit.Description(skill) ?? SatyrTalents.Description(skill) ?? ThomasTalents.Description(skill)) is { } description)
                descriptions[skill.Key] = description;
        }
        foreach(var skill in combat.Allies.Concat(combat.Enemies).SelectMany(unit=>unit.Skills))
            if(descriptions.TryGetValue(skill.Key,out var text))
                descriptions[skill.Key]=BattleSkillDescriptions.WithoutBasePower(combat.UsesCampaignBalance?text.Replace("10 points de garde","100 points de garde").Replace("100 PV, 20 garde","1 000 PV, 200 garde").Replace("15 garde à tous","150 garde à tous"):text,skill.SkillType=="Damage"?skill.BasePower:null);
        return descriptions.Count == 0 ? null : descriptions;
    }

    private static CombatTalentProgression HeroProgression(TacticalCombat combat, Combatant actor)
    {
        if (actor == combat.CounterGuardPorteur)
            return combat.PorteurTalentProgression;
        if (SatyrTalents.IsSatyr(actor) && actor.PermanentSkills.Any(s=>s.Key==SatyrTalents.ManaBreath))
            return new(5,SatyrTalents.Points(actor),false);
        if (ThomasTalents.IsThomas(actor))
        {
            var points = Enumerable.Range(1, 5).Count(rank =>
                ThomasTalents.Has(actor, 1, rank) || ThomasTalents.Has(actor, 2, rank) || ThomasTalents.Has(actor, 3, rank));
            return new(5, points, points == 5 && actor.PermanentSkills.Any(skill => skill.Key == ThomasTalents.Synthesis));
        }
        var innate = actor.PermanentSkills.FirstOrDefault(skill => skill.Key is ManeTalents.Compassion or HizumiLightTalents.Prayer or MinaCombatKit.StandProud);
        if (innate is null)
            return default;
        var prefix = innate.Key is ManeTalents.Compassion or HizumiLightTalents.Prayer ? "mane." : "mina.";
        var rank = innate.Tags.Count(tag => tag.StartsWith(prefix, StringComparison.Ordinal) && !tag.EndsWith(".final", StringComparison.Ordinal));
        var final = actor.PermanentSkills.Any(skill => skill.Key is ManeTalents.Judgement or MinaCombatKit.GoldExperience);
        return new(5, Math.Clamp(rank, 0, 5), rank == 5 && final);
    }

    private static CounterGuardDto? ProjectCounterGuard(TacticalCombat combat)
    {
        if (!combat.HasCounterGuardTechnique || combat.CounterGuardPorteur is not { } porteur)
            return null;
        var id = porteur.Id.Value;
        var reason = combat.CounterGuardUnavailableReason(id);
        return new CounterGuardDto(id,
            combat.Status == CombatStatus.Active && combat.CounterGuardProtectorId == id,
            reason is null, reason,
            null, null,
            combat.CounterGuardUpgrades.HasFlag(CounterGuardTalents.Interposition),
            combat.CounterGuardUpgrades.HasFlag(CounterGuardTalents.Retreat),
            combat.CounterGuardUpgrades.HasFlag(CounterGuardTalents.Elan),
            combat.CounterGuardUpgrades.HasFlag(CounterGuardTalents.DelayedRiposte),
            combat.CounterGuardUpgrades.HasFlag(CounterGuardTalents.RearProtection),
            combat.Status == CombatStatus.Active && !porteur.IsDefeated && combat.CounterGuardDelayedWindows.Count > 0
                ? combat.CounterGuardDelayedWindows.Select(window =>
                    new DelayedRiposteTargetDto(window.ProtectedId, window.TriggerRound)).ToArray()
                : null,
            FirmGuard: combat.CounterGuardUpgrades.HasFlag(CounterGuardTalents.Designation),
            MobileRanks: reason is null && combat.CounterGuardUpgrades.HasFlag(CounterGuardTalents.MobileGuard)
                && !MinaCombatKit.BlocksRankMovement(porteur)
                ? Enum.GetValues<SideBattleRank>().Select(SideBattleRanks.WireName).ToArray() : null);
    }

    private static TacticalCombatantRuntimeDto Project(
        TacticalCombat combat, Domain.Combats.Combatant combatant, Run? run = null)
    {
        var position = combat.PositionOf(combatant.Id.Value);
        var turn = combat.TurnStateOf(combatant.Id.Value);

        var runtime = CombatantRuntimeDto.FromDomain(combatant, combat.StatusClockFor(combatant.Id.Value),
            combat.EmotionalAffinityMatrix,
            id => combat.Allies.Concat(combat.Enemies).FirstOrDefault(candidate => candidate.Id.Value == id)?.DisplayName,combat.StatusClockFor);
        var targets = combatant.Skills.ToDictionary(skill => skill.Key, skill => skill);
        runtime = runtime with
        {
            RarityStatBonusPercent = combat.UsesCampaignBalance&&combatant.Side==CombatantSide.Enemy ? (int)Math.Round((CampaignCombatBalance.RarityBudget(combatant.Rarity??"Common")/600m-1)*100) : runtime.RarityStatBonusPercent,
            EffectiveAttackRegister = combat.HasNeutralBasicAttack(combatant)
                ? EmotionalType.Neutral.ToString().ToLowerInvariant() : runtime.EffectiveAttackRegister,
            Skills = [.. runtime.Skills
                .Where(skill => !string.Equals(skill.Key, TacticalBasicGuard.LegacyKey, StringComparison.OrdinalIgnoreCase))
                .Select(skill => ProjectSkill(combat, combatant, targets[skill.Key], skill with
                    { Magnitude = CombatSkillEffectResolver.PreviewMagnitude(combat, combatant, targets[skill.Key]),
                      ResolvedDamageCategory = combat.UsesCampaignBalance&&targets[skill.Key].SkillType=="Damage"&&CampaignCombatBalance.DamageForm(combatant,targets[skill.Key]).Category!=skill.Category ? CampaignCombatBalance.DamageForm(combatant,targets[skill.Key]).Category : null }))]
        };

        // Reflect the same curve as the actual campaign stat sheet. Scripted
        // or archived opponents retain their authored/legacy descriptors.
        if(combat.UsesCampaignBalance&&combatant.Side==CombatantSide.Enemy&&
            CampaignCombatBalance.HasAuthoredEnemySheet(combatant.SourceDefinitionKey)&&runtime.EnemyTalents is {} calibrated)
            runtime=runtime with {EnemyTalents=calibrated with
            {TalentStatBonusPercent=CampaignCombatBalance.EnemyTalentBonusPercent(calibrated.TalentPoints)}};

        var heroProgression = HeroProgression(combat, combatant);
        var concealed = TacticalCombat.IsHallHimlit(combatant);
        if (concealed) runtime = runtime with { EnemyTalents = null };
        var enemyTalents = runtime.EnemyTalents;
        var guard = TacticalBasicGuard.For(combatant,combat.UsesCampaignBalance);
        return new TacticalCombatantRuntimeDto(
            Combatant: runtime,
            HasActed: turn.HasActed,
            SkillCooldowns: combat.CooldownsOf(combatant.Id.Value),
            Rank: SideBattleRanks.WireName(position.Rank),
            Slot: position.Slot,
            IsRearProtected: combat.IsRearProtected(combatant),
            Level: concealed ? 21 : combatant.Side == CombatantSide.Player ? heroProgression.Level : enemyTalents?.Level,
            TalentPoints: combatant.Side == CombatantSide.Player ? heroProgression.Points : enemyTalents?.TalentPoints ?? 0,
            TalentStatBonusPercent: combatant.Side == CombatantSide.Player
                ? heroProgression.StatBonusPercent : enemyTalents?.TalentStatBonusPercent ?? 0,
            BasicAttack: ProjectBasicAttack(combat, combatant),
            CanInspect: combatant.Side == CombatantSide.Enemy
                && (ThomasTalents.Effect(combatant, ThomasTalents.Analyzed) is not null
                    || run?.KnowsAnalyzedEnemy(combatant.SourceDefinitionKey) == true),
            BasicGuard: ProjectSkill(combat, combatant, guard,
                CombatantSkillRuntimeDto.FromDomain(guard) with { EffectiveManaCost = 0 }),
            LegalMoveRanks: combat.LegalVoluntaryMoveRanks(combatant).Select(SideBattleRanks.WireName).ToArray(),
            Arts: combatant.Side==CombatantSide.Player?CombatArtActions.Project(run,combat,combatant):null);
    }

    private static TacticalBasicAttackDto ProjectBasicAttack(TacticalCombat combat, Combatant actor)
    {
        var attack = TacticalBasicAttack.For(actor);
        var projection = ProjectSkill(combat, actor, attack, CombatantSkillRuntimeDto.FromDomain(attack));
        return new(TacticalBasicAttack.Power(actor), projection.LegalTargetIds ?? [],
            projection.TargetPreviews?.ToArray(), projection.UnavailableReason, attack.Category);
    }

    private static CombatantSkillRuntimeDto ProjectSkill(
        TacticalCombat combat, Combatant actor, CombatantSkill skill, CombatantSkillRuntimeDto dto)
    {
        dto=dto with {EffectiveManaCost=CombatSkillEffectResolver.EffectiveManaCost(combat,actor,skill)};
        if(skill.Key==MinaEarthTalents.Golem&&!combat.CanSummonMinaGolem(actor))return dto with {LegalTargetIds=[],UnavailableReason="Ourson est déjà sous forme de golem."};
        if (skill.Key == TacticalCombat.LastOathSkillKey && combat.LastOathUnavailableReason(actor) is { } oathRestriction)
            return dto with { LegalTargetIds = [], UnavailableReason = oathRestriction };
        if (ThomasTalents.HasNeutralTechniques(actor)) dto = dto with { EmotionalRegister = "neutral" };
        if (skill.Key == TacticalCombat.ButlerCall && combat.OpenEnemySlots == 0)
            return dto with { LegalTargetIds = [], UnavailableReason = "Aucune place libre pour un renfort." };
        if (actor.IsDefeated || combat.Status != CombatStatus.Active
            || (combat.ActiveCombatantId == actor.Id.Value && combat.TurnStateOf(actor.Id.Value).HasActed)
            || combat.RemainingCooldown(actor.Id.Value, skill.Key) > 0)
            return dto with { LegalTargetIds = [] };

        var restriction = SkillRestriction(combat, actor, skill);
        if (restriction is not null)
            return dto with { LegalTargetIds = [], UnavailableReason = restriction };

        var centers = SideBattleTargeting.LegalCenters(combat, actor, skill).ToArray();
        int Cost(Combatant? target)=>
            CombatSkillEffectResolver.EffectiveManaCost(combat,actor,skill,target);
        var targets=centers.Where(target=>actor.Mana>=Cost(target)).ToArray();
        int cheapest=centers.Length>0?centers.Min(Cost):Cost(null);
        dto=dto with {EffectiveManaCost=cheapest};
        if(targets.Length==0&&(centers.Length>0||actor.Mana<cheapest))
            return dto with {LegalTargetIds=[],UnavailableReason="Mana insuffisant."};
        // Only the active allied actor's predictions are used. Don't inflate every
        // response with forecasts for skills the player cannot select on this turn.
        var forecasts = combat.ActiveCombatantId == actor.Id.Value && actor.Side == CombatantSide.Player
            ? (skill.TacticalAreaShape==TacticalAreaShape.Map&&targets.Length>0?SideBattleTargeting.ResolveTargets(combat,actor,skill,actor.Id.Value).AsEnumerable():targets).Select(Forecast).OfType<TacticalTargetPreviewDto>().ToArray()
            : [];

        TacticalTargetPreviewDto? Forecast(Combatant target)
        {
            var forecast = CombatSkillEffectResolver.PreviewTarget(combat, actor, skill, target);
            if (forecast is null) return null;
            if (PorteurInnate.Drains(skill) && forecast.RedirectedToName is null)
                return forecast with { CasterHeal = combat.HealingBlocked ? 0 :
                    Math.Min(actor.MaxVitality - actor.CurrentVitality, PorteurInnate.DrainAmount(forecast.Amount,GhostEnemySkills.HasTrinket(combat,actor,skill))) };
            if (skill.Key is not (ManeTalents.Compassion or HizumiLightTalents.Prayer)) return forecast;
            var cost = CombatSkillEffectResolver.EffectiveManaCost(combat, actor, skill, target);
            return forecast with { EffectiveManaCost = cost };
        }
        return dto with
        {
            LegalTargetIds = [.. targets.Select(target => target.Id.Value)],
            RegisterChoices = skill.Key == ThomasTalents.Alteration ? ThomasTalents.SelectableElements(combat.EmotionalAffinityMatrix).ToArray() : null,
            TargetPreviews = forecasts.Length == 0 ? null : forecasts,
            AffectedTargetsByCenter = combat.ActiveCombatantId==actor.Id.Value && actor.Side==CombatantSide.Player
                ? targets.ToDictionary(t=>t.Id.Value,t=>(IReadOnlyList<Guid>)SideBattleTargeting.ResolveTargets(combat,actor,skill,t.Id.Value).Select(u=>u.Id.Value).ToArray()) : null
        };
    }

    private static CombatUsableItemDto ProjectItem(TacticalCombat combat, Combatant? actor, CombatUsableItemDto item)
    {
        var targetIds = ItemTargets(combat, actor, item);
        item = item with { LegalTargetIds = targetIds };
        if (targetIds.Count == 0)
        {
            var reason = actor is null || combat.Status != CombatStatus.Active
                ? null
                : combat.TurnStateOf(actor.Id.Value).HasActed
                    ? "Cette unité a déjà agi."
                    : combat.NextActionRestrictedToBasicAttack
                        ? "Loi de l’Éloge Funèbre : seule l’attaque de base est disponible."
                        : item.EffectType == "RevivePercent"
                            ? "Aucun allié K.O. ne peut être réanimé."
                            : "Aucune cible disponible.";
            return item with { UnavailableReason = reason };
        }

        if (actor is null || item.EffectType is not ("Heal" or "HealPercent"
            or "ConditionalHealOrPoison" or "HealPercentAndCleanseDot" or "HealPercentAndSilence"
            or "HealPercentAndEvasion" or "HealAndManaRestorePercent" or "HealAndManaRestoreFlat" or "RevivePercent"))
            return item;

        return item with
        {
            TargetPreviews = [.. combat.Allies.Where(target => targetIds.Contains(target.Id.Value)).Select(target =>
            {
                var healing = item.EffectType == "HealAndManaRestoreFlat" ? CombatHealingMath.ForItem(target,item.EffectAmount,0,false) : item.EffectType == "RevivePercent"
                    ? CombatHealingMath.ForRevive(target, item.EffectAmount)
                    : CombatHealingMath.ForItem(target, item.EffectAmount, actor.EffectiveHealingBonusPercent,
                        percentage: item.EffectType != "Heal");
                return new TacticalTargetPreviewDto(target.Id.Value, "Heal",
                    Math.Min(target.MaxVitality - target.CurrentVitality, healing));
            })]
        };
    }

    private static string? SkillRestriction(TacticalCombat combat, Combatant actor, CombatantSkill skill)
    {
        if (!TacticalBasicAttack.Is(skill) && !TacticalBasicGuard.Is(skill)
            && string.Equals(skill.Key, combat.ForgottenSkillKey, StringComparison.OrdinalIgnoreCase))
            return "Loi de l’Oubli Partiel : compétence oubliée pour cet étage.";

        if (combat.IsAttackBlockedByTapisPropre(actor, skill))
            return "Loi du Tapis Propre : pas d’attaque au premier tour. Attendre suffit, sans changer de rang.";

        return combat.NextActionRestrictedToBasicAttack
            && !TacticalBasicAttack.IsAnyBasicKey(skill.Key)
            ? "Loi de l’Éloge Funèbre : seule l’attaque de base est disponible."
            : null;
    }

    private static IReadOnlyCollection<Guid> ItemTargets(
        TacticalCombat combat, Combatant? actor, CombatUsableItemDto item)
    {
        if (actor is null || combat.Status != CombatStatus.Active
            || combat.TurnStateOf(actor.Id.Value).HasActed || combat.NextActionRestrictedToBasicAttack)
            return [];

        var allies = combat.Allies;
        var enemies = combat.Enemies.Where(enemy => !enemy.IsDefeated).ToArray();
        if (TacticalEquipmentAbilityCatalog.TryResolve(combat, actor.Id.Value, item.ItemId, out var ability))
        {
            return ability.BehaviorCode switch
            {
                "tactical-temporal-slow" => [actor.Id.Value],
                "tactical-extend-periodic-duration" => [.. enemies.Where(e => e.StatusEffects.Any(
                    effect => effect.Kind == Domain.Combats.StatusEffects.StatusEffectKind.DamageOverTime)).Select(e => e.Id.Value)],
                "tactical-mind-control" when enemies.Length >= 2 => [.. enemies.Select(e => e.Id.Value)],
                _ => []
            };
        }

        if (item.TargetingType == "SingleAny")
            return [.. allies.Where(ally=>!ally.IsDefeated).Concat(enemies).Select(unit=>unit.Id.Value)];

        if (item.TargetingType == "SingleEnemy")
            return [.. enemies.Select(enemy => enemy.Id.Value)];

        if (item.EffectType == "RevivePercent")
            return [.. allies.Where(ally => ally.IsDefeated && !combat.CannotRevive.Contains(ally.Id.Value)).Select(ally => ally.Id.Value)];

        return [.. allies.Where(ally => !ally.IsDefeated
            && (item.TargetingType != "Self" || ally.Id == actor.Id)).Select(ally => ally.Id.Value)];
    }

}
