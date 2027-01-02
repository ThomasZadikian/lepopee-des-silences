using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Application.Combats.Actions;
using Leds.GameEngine.Application.Combats.EnemyTurns.Ai;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Typing;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.DevTools;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Common;

namespace Leds.GameEngine.Application.Combats.Effects;

public sealed partial class CombatSkillEffectResolver : ICombatSkillEffectResolver
{
    private readonly ICombatantTypeProfileProvider _typeProfileProvider;

    private static readonly CombatantSkill CounterGuardRiposte = CombatantSkill.Create(
        TacticalCombat.CounterGuardRiposteKey, TacticalCombat.CounterGuardRiposteName,
        "Damage", "SingleEnemy", "Damage", manaCost: 0, chargeCost: 0, basePower: 10,
        category: "Physical", emotionalRegister: "Neutral");

    private static readonly CombatantSkill LastOathRiposte = CombatantSkill.Create(
        TacticalCombat.LastOathRiposteKey, TacticalCombat.LastOathName,
        "Damage", "SingleEnemy", "Damage", manaCost: 0, chargeCost: 0, basePower: 10,
        category: "Physical", emotionalRegister: "Neutral");

    internal const string DelayedRiposteKey = "skill.porteur.counter-guard.delayed-riposte";
    private static readonly CombatantSkill DelayedRiposte = CombatantSkill.Create(
        DelayedRiposteKey, "Seconde ouverture", "Damage", "SingleEnemy", "Damage",
        manaCost: 0, chargeCost: 0, basePower: 10, category: "Physical", emotionalRegister: "Neutral");

    private static readonly CombatantSkill SecondRiposte = CombatantSkill.Create(
        "skill.porteur.counter-guard.second-riposte", "Seconde riposte", "Damage", "SingleEnemy", "Damage",
        manaCost: 0, chargeCost: 0, basePower: 10, category: "Physical", emotionalRegister: "Neutral");

    public CombatSkillEffectResolver(ICombatantTypeProfileProvider? typeProfileProvider = null)
    {
        _typeProfileProvider = typeProfileProvider ?? new EmotionalTypeProfileProvider();
    }

    public CombatSkillEffectResolution Resolve(
        ICombatContext combat,
        Combatant actor,
        CombatantSkill skill,
        IReadOnlyCollection<Combatant> targets)
    {
        if (targets.Count == 0)
        {
            throw new DomainException("At least one target is required to resolve a skill effect.");
        }

        if (combat is TacticalCombat && TacticalBasicAttack.Is(skill))
            skill = TacticalBasicAttack.For(actor);

        if(combat is TacticalCombat summonBattleCheck&&skill.Key==MinaEarthTalents.Golem&&!summonBattleCheck.CanSummonMinaGolem(actor))
            throw new DomainException("Ourson est déjà sous forme de golem.");
        if(combat is TacticalCombat targetBattle&&MinaEarthTalents.IsDirectHostile(actor,skill)&&targets.Count==1&&targetBattle.ActiveMinaGolem is {} summoned)
            targets=[summoned];
        ValidateResources(combat, actor, skill, targets.First());
        if(skill.Key==MinaDarkTalents.VowsSkill&&actor.CurrentVitality<=MinaDarkTalents.VowCost(actor))throw new DomainException("PV insuffisants pour Vœux sombres.");

        if (skill.Key == AnnexEnemySkills.Stones)
        {
            int stones=AnnexEnemySkills.StoneCount(actor);
            if(stones==0) throw new DomainException("Aucune pierre accumulée.");
            skill=AnnexEnemySkills.StoneThrow(stones);
            if(combat is TacticalCombat {UsesCampaignBalance:true})skill=CampaignCombatBalance.Skill(skill);
            AnnexEnemySkills.SpendStones(actor);
        }

        if (skill.Key == MinaCombatKit.StandProud && targets.First().Side == actor.Side)
            skill = MinaCombatKit.StandProudHealing(skill);

        // A blinded creature misses the entire damaging action, not one
        // random target or a single strike. Ordinary hit rolls are bypassed,
        // including the normally guaranteed basic attack.
        if (ResolveEffectType(skill) == "Damage" && CombatBlindness.Consume(actor))
        {
            ConsumeResources(combat, actor, skill, targets.First());
            ApplyMinaRengorgement(combat,actor,skill);
            SatyrTalents.ConsumeFriction(actor,skill);
            var misses = targets.Where(target => !target.IsDefeated).Select(target =>
                CreateLog("AttackMissed", $"{actor.DisplayName} rate {skill.DisplayName} contre {target.DisplayName} (Aveuglement).",
                    actor, skill, [target])).ToList();
            if(combat is TacticalCombat darkBlind)PayMinaDarkAttack(darkBlind,actor,skill,misses);
            return new CombatSkillEffectResolution(misses);
        }

        if(combat is TacticalCombat whirl&&skill.Key==MinaWindTalents.Whirlwind)
            return ResolveMinaWhirlwind(whirl,actor,skill,targets);

        if (combat is TacticalCombat flurry && flurry.IsPorteurFlurry(actor, skill) && targets.Count == 1)
            return ResolvePorteurFlurry(flurry, actor, skill, targets.First());

        var bossBattle = combat as TacticalCombat;
        var boss = bossBattle?.TrainingBoss;
        if (boss is not null && actor == boss && skill.Key == TacticalCombat.TrainingBossRotation)
            return ResolveTrainingBossRotation(bossBattle!, boss, skill, targets);
        var bossStartingRank = boss is null ? (SideBattleRank?)null : bossBattle!.RankOf(boss);
        var bossFighters = boss is null ? null : Observed(bossBattle!);
        var beforeBossCast = bossFighters is null ? null
            : TacticalImpactRecorder.Capture(bossFighters, includeStateEffects: true, combat: bossBattle);

        var logEntries = new List<CombatLogEntryDto>();
        var watcherEvents = new List<TacticalCombatEventDto>();
        var possibleRiposte = combat is TacticalCombat guarded && actor.Side == CombatantSide.Enemy
            && (ResolveEffectType(skill) == "Damage" || skill.Key == TacticalCombat.ButlerTea)
            && ((guarded.CounterGuardProtectorId.HasValue && TacticalCombat.CanCounterGuardInterceptStrike(skill, targets.Count))
                || (guarded.CounterGuardDelayedWindows.Count > 0 && TacticalCombat.IsCounterGuardPhysicalMelee(skill)))
            ? guarded : null;
        var observed = possibleRiposte is null ? null : Observed(possibleRiposte);
        var beforeCast = observed is null
            ? null : TacticalImpactRecorder.Capture(observed, includeStateEffects: true, combat: possibleRiposte);
        TacticalCombat.CounterGuardReaction? interception = null;
        List<Guid>? secondOpeningCandidates = possibleRiposte?.CounterGuardDelayedWindows.Count > 0 ? [] : null;

        // Both sides pay the complete cost before casting.
        var darkEchoBattle=combat as TacticalCombat;
        var darkEchoTarget=darkEchoBattle!=null&&MinaDarkTalents.Echoes(actor,skill)?targets.First():null;
        var darkEchoObserved=darkEchoTarget==null?null:darkEchoBattle!.Allies.Concat(darkEchoBattle.Enemies).ToArray();
        var darkEchoBefore=darkEchoObserved==null?null:TacticalImpactRecorder.Capture(darkEchoObserved,includeStateEffects:true,combat:darkEchoBattle);
        int darkEchoVitality=darkEchoTarget?.CurrentVitality??0;
        var goldProtectsAtCast = skill.Key == MinaCombatKit.GoldExperience && MinaCombatKit.IsCritical(actor);
        ConsumeResources(combat, actor, skill, targets.First());
        ApplyMinaRengorgement(combat,actor,skill);
        var leapBattle = combat as TacticalCombat;
        var isLeap = leapBattle is not null
            && targets.Any(target => SideBattleTargeting.IsLeapingStrike(leapBattle, actor, skill, target));
        var masteredLeap = isLeap && skill.Key == TacticalCombat.RankWideLeapSkillKey
            && leapBattle!.HasHeroicBranchMastery(actor, CounterGuardTalents.RankWideLeap);
        if (isLeap && !masteredLeap)
            leapBattle!.ApplyLeapingStrikeExposure(actor);

        // Gates AppliesToActor status effects (e.g. a self-buff on hit) and, per-target,
        // which targets actually receive a Damage skill's attached status effects (DoT,
        // debuff...): only a Damage skill can actually miss, so every other effect type
        // "connects" unconditionally (hitTargetIds stays null — no per-target gating).
        var attackLanded = true;
        HashSet<Guid>? hitTargetIds = null;
        List<AllyRedirectDto> allyRedirects = [];

        var heroicLeapTargets = masteredLeap ? targets.Where(unit => !unit.IsDefeated).ToArray() : [];
        switch (ResolveEffectType(skill))
        {
            case "ThomasAnalyst" or "ThomasErudition" or "ThomasLink" or "ThomasAlteration" or "ThomasAlert" or "ThomasSynthesis" when combat is TacticalCombat thomasBattle:
                ResolveThomasTechnique(thomasBattle, actor, skill, targets, logEntries, allyRedirects);
                break;
            case "PlateauStep" when combat is TacticalCombat plateauBattle:
                ResolvePlateauUtility(plateauBattle, actor, skill, logEntries, watcherEvents);
                break;
            case "SentinelPrepareSeal" when combat is TacticalCombat sentinelBattle:
                ResolveSentinelPreparation(sentinelBattle, actor, skill, targets, logEntries);
                break;
            case "ButlerBow" when combat is TacticalCombat butlerBattle:
                ResolveButlerBow(butlerBattle, actor, skill, logEntries);
                if (skill.Key == TacticalCombat.ButlerFearBow)
                    ResolveDamage(butlerBattle, actor, skill, butlerBattle.Allies.Where(unit => !unit.IsDefeated).ToArray(),
                        logEntries, allyRedirects, allowCounterGuard: false, out _, talentEvents: watcherEvents);
                break;
            case "MinaEarthGolem" when combat is TacticalCombat minaGolemBattle:
                var golem=minaGolemBattle.SummonMinaGolem(actor)??throw new DomainException("Ourson est déjà sous forme de golem.");
                logEntries.Add(CreateLog("MinaGolemSummoned","Ourson prend la forme du golem.",actor,skill,[golem]));
                return new CombatSkillEffectResolution(logEntries,PrimaryEvents:[TacticalCombatEventDto.Skill(actor.Id.Value,actor.DisplayName,skill.Key,skill.DisplayName,golem.Id.Value,[],visual:"mina-earth-golem")
                    with {SpawnedId=golem.Id.Value}]);
            case "GhostSummon" when combat is TacticalCombat ghostBattle:
                var soldier=ghostBattle.UsesCampaignBalance?CampaignCombatBalance.GhostSoldier(actor):GhostEnemySkills.CreateSoldier();
                if(ghostBattle.TrySummonGhostSoldier(actor,soldier))
                {
                    watcherEvents.Add(TacticalCombatEventDto.Skill(actor.Id.Value,actor.DisplayName,skill.Key,skill.DisplayName,soldier.Id.Value,[],visual:"summon")
                        with {SpawnedId=soldier.Id.Value,Automatic=true});
                    logEntries.Add(CreateLog("GhostReinforcement","Le Fantôme invoque un allié tombé au combat.",actor,skill,[soldier]));
                }
                break;
            case "ButlerCall" when combat is TacticalCombat summonBattle:
                ResolveButlerCall(summonBattle, actor, skill, logEntries, watcherEvents);
                break;
            case "ButlerTea" when combat is TacticalCombat teaBattle:
                var guest = targets.Single();
                if (guest.Side == actor.Side)
                    ResolveButlerTea(teaBattle, actor, skill, guest, logEntries);
                else
                {
                    var hits = ResolveDamage(teaBattle, actor, skill, targets, logEntries, allyRedirects,
                        allowCounterGuard: true, out interception, secondOpeningCandidates: secondOpeningCandidates, talentEvents: watcherEvents);
                    if (hits.Contains(guest.Id.Value)) teaBattle.ApplyButlerTeaExposure(guest, actor);
                }
                break;
            case "WatcherWard" or "WatcherVigil" or "WatcherSight" when combat is TacticalCombat watcherBattle:
                ResolveWatcherUtility(watcherBattle, actor, skill, targets, logEntries, watcherEvents);
                break;
            case "MinaMiniature" or "MinaTheWorld" or "MinaGoldExperience" when combat is TacticalCombat minaBattle:
                ResolveMinaUtility(minaBattle, actor, skill, targets, logEntries, goldProtectsAtCast);
                break;
            case "ManeWaterShield" or "ManeSerenity" or "ManeWave" or "ManePrayer" or "ManeHalo" or "ManeCompassion" or "ManeJudgement" or "ManeVengeance" or "ManeBrotherlyLove" or "ManePity"
                when combat is TacticalCombat maneBattle:
                ResolveManeSkill(maneBattle, actor, skill, targets, logEntries, allyRedirects, watcherEvents);
                break;
            case "SatyrStalactite" when combat is TacticalCombat iceBattle:
                SatyrTalents.Suspend(iceBattle,actor,targets.Single());
                logEntries.Add(CreateLog("StatusApplied","Une stalactite se forme au-dessus de la cible.",actor,skill,targets));
                break;
            case "SatyrFrostArmor" when combat is TacticalCombat armorBattle:
                SatyrTalents.ApplyArmor(armorBattle,actor);
                logEntries.Add(CreateLog("StatusApplied","Satyr s’entoure de givre.",actor,skill,[actor]));
                break;
            case "SatyrColossus" when combat is TacticalCombat colossusBattle:
                if(colossusBattle.AdvanceIceColossus(actor) is {} move)
                    watcherEvents.Add(TacticalCombatEventDto.Move(actor.Id.Value,actor.DisplayName,move.Rank,move.Previous) with {Automatic=true});
                SatyrTalents.ApplyColossus(colossusBattle,actor);
                logEntries.Add(CreateLog("StatusApplied","Satyr devient un Colosse de glace.",actor,skill,[actor]));
                break;
            case "MinaDarkVows" when combat is TacticalCombat vowBattle:
                int sacrifice=MinaDarkTalents.CastVows(vowBattle,actor);
                logEntries.Add(CreateLog("MinaVowsCast",$"{actor.DisplayName} sacrifie {sacrifice} PV.",actor,skill,[actor]));
                break;
            case "Damage":
                // Record actual enemy PV loss for the new innate, including overkill cap.
                var drainBefore = PorteurInnate.Drains(skill) || skill.Key is AnnexEnemySkills.Shard or AnnexEnemySkills.Gold
                    ? combat.Allies.Concat(combat.Enemies).Where(t=>t.Side!=actor.Side)
                        .ToDictionary(t => t.Id.Value, t => (t.CurrentVitality,t.Guard))
                    : null;
                hitTargetIds = ResolveDamage(combat, actor, skill, targets, logEntries,
                    allyRedirects, allowCounterGuard: true, out interception, damageMultiplier:IntrinsicSkillDamageMultiplier(combat,actor,skill),
                    secondOpeningCandidates: secondOpeningCandidates, talentEvents: watcherEvents);
                // Spend the stored charge once on the selected lightning attack, not each hit.
                SatyrTalents.ConsumeFriction(actor,skill);
                if(skill.Key==SatyrTalents.Lightning)
                {
                    var discharged=logEntries.Where(e=>e.Type=="LightningMarkConsumed").SelectMany(e=>e.TargetIds).ToHashSet();
                    var recipients=combat.Allies.Concat(combat.Enemies).Where(t=>!t.IsDefeated&&discharged.Contains(t.Id.Value)).ToArray();
                    if(recipients.Length>0)
                        ResolveDamage(combat,actor,SatyrTalents.DischargeSkill(),recipients,logEntries,allyRedirects,
                            allowCounterGuard:false,out _,talentEvents:watcherEvents,guaranteedHit:true);
                }
                if (drainBefore != null && !actor.IsDefeated)
                {
                    var lost = combat.Allies.Concat(combat.Enemies).Where(t => hitTargetIds.Contains(t.Id.Value)&&drainBefore.ContainsKey(t.Id.Value))
                        .Sum(t => Math.Max(0, drainBefore[t.Id.Value].CurrentVitality - t.CurrentVitality)
                            +(skill.Key==PorteurInnate.Key?0:Math.Max(0,drainBefore[t.Id.Value].Guard-t.Guard)));
                    if(skill.Key==AnnexEnemySkills.Shard)
                    {
                        int recoil=(int)Math.Round(lost*.5m,MidpointRounding.AwayFromZero);
                        if(recoil>0){actor.ApplyVitalityDamage(recoil);logEntries.Add(CreateLog("DamageApplied",$"{actor.DisplayName} perd {recoil} PV par le recul.",actor,skill,[actor]));}
                    }
                    else if(!combat.HealingBlocked)
                    {
                        int heal=skill.Key==AnnexEnemySkills.Gold?(int)Math.Round(lost*.75m,MidpointRounding.AwayFromZero):PorteurInnate.DrainAmount(lost,GhostEnemySkills.HasTrinket(combat,actor,skill));
                        if(heal>0)ResolveHeal(combat,actor,skill,[actor],logEntries,heal);
                    }
                }
                if(combat is TacticalCombat earthBattle)
                    ResolveEarthMarks(earthBattle,actor,skill,hitTargetIds,logEntries,watcherEvents);
                if (combat is TacticalCombat plateauDamage)
                    FinishPlateauDamage(plateauDamage, actor, skill, hitTargetIds, watcherEvents, logEntries);
                attackLanded = hitTargetIds.Count > 0;
                if(combat is TacticalCombat darkBattle)
                {
                    ApplyMinaDarkPoison(darkBattle,actor,skill,darkBattle.Enemies.Where(t=>hitTargetIds.Contains(t.Id.Value)),logEntries);
                    PayMinaDarkAttack(darkBattle,actor,skill,logEntries);
                }
                break;

            case "Buff" when combat is TacticalCombat wallBattle && skill.Key==PorteurEarthTalents.Wall:
                if(PorteurEarthTalents.Has(actor,3))
                {
                    var blast=PorteurEarthTalents.BlastSkill();
                    var enemies=SideBattleTargeting.ResolveTargets(wallBattle,actor,blast,actor.Id.Value);
                    var hits=new HashSet<Guid>();
                    // The protection is unaffected by a miss of the offensive secondary effect.
                    if(!CombatBlindness.Consume(actor))
                        hits=ResolveDamage(wallBattle,actor,blast,enemies,logEntries,allyRedirects,
                            allowCounterGuard:false,out _,talentEvents:watcherEvents);
                    else foreach(var foe in enemies)
                        logEntries.Add(CreateLog("AttackMissed",$"{actor.DisplayName} rate Mur détonnant contre {foe.DisplayName}.",actor,blast,[foe]));
                    ResolveEarthMarks(wallBattle,actor,blast,hits,logEntries,watcherEvents);
                }
                break;
            case "LastOath" when combat is TacticalCombat oathCombat:
                oathCombat.PrepareLastOath(actor);
                logEntries.Add(CreateLog("LastOathArmed", $"{actor.DisplayName} prépare Dernier serment.", actor, skill, [actor]));
                break;
            case "Frenzy" when combat is TacticalCombat frenzyCombat:
                frenzyCombat.ApplyFrenzy(actor);
                logEntries.Add(CreateLog("FrenzyActivated", $"{actor.DisplayName} entre en Frénésie.", actor, skill, [actor]));
                break;

            case "Guard":
                ResolveGuard(actor, skill, targets, logEntries);
                break;

            case "LastBastion" when combat is TacticalCombat bastionBattle:
                bastionBattle.ApplyLastBastion(actor);
                logEntries.Add(CreateLog("EffectApplied", $"{actor.DisplayName} active Dernier rempart.",
                    actor, skill, [actor]));
                break;

            case "Weaken":
                ResolveTextEffect(actor, skill, targets, "EffectApplied", "weakens", logEntries);
                break;

            case "Heal":
                // "Loi des Visites Terminées" (room.hopital): "les sorts de soin sont sans
                // effet dans cette salle" — item-based healing (a separate command path,
                // UseItemInCombatCommandHandler) is untouched.
                if (!combat.HealingBlocked)
                {
                    ResolveHeal(combat, actor, skill, targets, logEntries);
                    if (combat is TacticalCombat minaHeal) FinishMinaHealing(minaHeal, actor, skill, targets);
                }
                break;

            case "RestoreMana":
                ResolveRestoreMana(actor, skill, targets, logEntries);
                break;

            case "Disrupt":
                ResolveTextEffect(actor, skill, targets, "EffectApplied", "disrupts", logEntries);
                break;

            case "CopySkills":
                ResolveCopySkills(combat, actor, skill, targets, logEntries);
                break;

            case "ExtendDotDuration":
                ResolveExtendDotDuration(combat, actor, skill, targets, logEntries);
                break;

            default:
                // Status-only spell (pure buff/debuff/control): no instant effect —
                // the durable status(es) below do the work.
                if (skill.StatusEffects.Count == 0)
                    throw new DomainException(
                        $"Unsupported skill effect type: {skill.EffectType} (skill '{skill.Key}'). " +
                        "A skill with a non-instant EffectType (e.g. Debuff/Buff/Status) must have an " +
                        "effect set in the catalog so it resolves to a durable status effect.");
                break;
        }

        // Apply the durable status(es) (poison/regen/buff/control) on top, if declared.
        // An applied status carried by a physical hit follows the actual recipient.
        var redirectedTargets = allyRedirects.Count == 0 ? targets
            : targets.Select(target => allyRedirects.FirstOrDefault(redirect => redirect.ProtectedId == target.Id.Value)
                is { } redirect && combat is TacticalCombat tactical
                ? tactical.Allies.Concat(tactical.Enemies).First(unit => unit.Id.Value == redirect.ProtectorId) : target)
                .DistinctBy(target => target.Id).ToArray();
        ApplySkillStatus(combat, actor, skill, redirectedTargets, logEntries, attackLanded, hitTargetIds);

        if (masteredLeap)
        {
            if (heroicLeapTargets.Any(unit => unit.IsDefeated))
                logEntries.Add(CreateLog("HeroicLanding", "Bond met un ennemi K.-O. : le Porteur ne devient pas Exposé.", actor, skill, [actor]));
            else
                leapBattle!.ApplyLeapingStrikeExposure(actor);
        }

        // Capture the cause before merging logs from follow-up actions such as a riposte.
        var extinguishedBy = HallSconcesExtinguishedBy(logEntries);
        IReadOnlyList<TacticalImpactDto>? primaryImpacts = null;
        List<TacticalCombatEventDto> followUp = watcherEvents;
        if(darkEchoTarget!=null&&darkEchoBattle!=null&&darkEchoObserved!=null&&darkEchoBefore!=null
            &&hitTargetIds?.Contains(darkEchoTarget.Id.Value)==true&&!darkEchoTarget.IsDefeated
            &&darkEchoVitality>darkEchoTarget.CurrentVitality)
        {
            primaryImpacts=TacticalImpactRecorder.Diff(darkEchoBefore,darkEchoObserved,logEntries,darkEchoBattle);
            ResolveMinaShadowEcho(darkEchoBattle,actor,darkEchoTarget,darkEchoVitality-darkEchoTarget.CurrentVitality,followUp,logEntries);
        }
        if (possibleRiposte is { } tactical && observed is not null && beforeCast is not null)
        {
            if (interception is { } guard)
            {
                var countered = (guard.Heroic || TacticalCombat.IsCounterGuardPhysicalMelee(skill))
                    && guard.Protector.CanPerformRiposte && !actor.IsDefeated;
                var opening = tactical.CompleteCounterGuardInterception(countered);
                if (opening.HasValue)
                {
                    var redirectIndex = allyRedirects.FindIndex(redirect => redirect.Kind == "CounterGuard");
                    if (redirectIndex >= 0)
                        allyRedirects[redirectIndex] = allyRedirects[redirectIndex] with { DelayedRiposteTriggerRound = opening };
                }
                var groupGuard = guard.Heroic ? Array.Empty<Combatant>() : tactical.GrantGroupGuardAfterInterception(guard.Protector);
                if (groupGuard.Count > 0)
                    logEntries.Add(CreateLog("GroupGuard", "Garde collective : +3 garde aux autres alliés.",
                        guard.Protector, skill, groupGuard));
                if (countered)
                {
                    primaryImpacts = TacticalImpactRecorder.Diff(beforeCast, observed, logEntries, tactical);
                    var reaction = guard.Heroic
                        ? ResolveLastOath(tactical, guard.Protector, actor)
                        : ResolveRipostes(tactical, guard.Protector, actor, CounterGuardRiposte, "CounterGuardRiposte",
                            (guard.DamageCancelled ? 2m : 1m) * (guard.Focused ? 1.05m : 1m),
                            doubleImmediateFollowUp: guard.DamageCancelled);
                    followUp.AddRange(reaction.Events);
                    logEntries.AddRange(reaction.Log);
                }
            }
            if (secondOpeningCandidates is not null)
            {
                foreach (var allyId in secondOpeningCandidates)
                {
                    if (tactical.TryConsumeDelayedCounterGuard(allyId, [actor.Id.Value]) is not { } attacker)
                        continue;
                    primaryImpacts ??= TacticalImpactRecorder.Diff(beforeCast, observed, logEntries, tactical);
                    if (ResolveDelayedRiposte(tactical, attacker, allyId) is not { } reaction) continue;
                    followUp.AddRange(reaction.Events);
                    logEntries.AddRange(reaction.Log);
                    break;
                }
            }
        }

        if (bossBattle is not null && boss is not null && bossFighters is not null && beforeBossCast is not null)
        {
            primaryImpacts ??= TacticalImpactRecorder.Diff(beforeBossCast, bossFighters, logEntries, bossBattle);
            if (!boss.IsDefeated && bossStartingRank != bossBattle.RankOf(boss))
                followUp.Add(TacticalCombatEventDto.Move(boss.Id.Value, boss.DisplayName,
                    bossBattle.RankOf(boss), bossStartingRank) with { Visual = "back-jump", Automatic = true });
            if (actor == boss && !boss.IsDefeated && ResolveEffectType(skill) == "Damage")
            {
                if (skill.Key == DeveloperBossTraining.Sweep.Key)
                    AppendTrainingBossRebound(bossBattle, boss, followUp, logEntries);
                else
                    AppendTrainingBossMotion(bossBattle, boss, bossBattle.AdvanceTrainingBoss, followUp);
            }
            ResolveTrainingBossPhases(bossBattle, followUp, logEntries);
        }

        return new CombatSkillEffectResolution(logEntries, allyRedirects.Count > 0 ? allyRedirects : null,
            primaryImpacts, followUp.Count > 0 ? followUp : null, HallSconcesExtinguishedBy: extinguishedBy);
    }

    internal (IReadOnlyList<TacticalCombatEventDto> Events, IReadOnlyList<CombatLogEntryDto> Log)? ResolveDelayedRiposte(
        TacticalCombat combat, Combatant enemy, Guid protectedId)
    {
        if (combat.Status != CombatStatus.Active || combat.CounterGuardPorteur is not { CanPerformRiposte: true } porteur
            || enemy.IsDefeated || !combat.Enemies.Contains(enemy)) return null;
        var result = ResolveRipostes(combat, porteur, enemy, DelayedRiposte, "CounterGuardDelayedRiposte", .50m);
        return ([result.Events[0] with { DelayedRiposteProtectedId = protectedId }, .. result.Events.Skip(1)], result.Log);
    }

    private (IReadOnlyList<TacticalCombatEventDto> Events, IReadOnlyList<CombatLogEntryDto> Log) ResolveRipostes(
        TacticalCombat combat, Combatant porteur, Combatant enemy, CombatantSkill skill, string logKind, decimal multiplier,
        bool doubleImmediateFollowUp = false)
    {
        var opened = ResolveReaction(combat, porteur, enemy, skill, logKind, multiplier, allowRally: true);
        var first = opened.Result;
        if (skill.Key == DelayedRiposteKey || !combat.CounterGuardUpgrades.HasFlag(CounterGuardTalents.DoubleRiposte) || enemy.IsDefeated || !porteur.CanPerformRiposte)
            return ([first.Event], first.Log);

        var second = ResolveReaction(combat, porteur, enemy, SecondRiposte, "CounterGuardSecondRiposte",
            doubleImmediateFollowUp ? .50m : .25m, allowRally: !opened.Rallied).Result;
        return ([first.Event, second.Event], [.. first.Log, .. second.Log]);
    }

    private (IReadOnlyList<TacticalCombatEventDto> Events, IReadOnlyList<CombatLogEntryDto> Log) ResolveLastOath(
        TacticalCombat combat, Combatant porteur, Combatant attacker)
    {
        var fighters = Observed(combat);
        var before = TacticalImpactRecorder.Capture(fighters, includeStateEffects: true, combat: combat);
        var rank = combat.RankOf(attacker);
        Combatant[] row = [attacker, .. combat.Enemies.Where(enemy => enemy != attacker && !enemy.IsDefeated && combat.RankOf(enemy) == rank)];
        var log = new List<CombatLogEntryDto>
        {
            CreateLog("LastOathRiposte", $"{porteur.DisplayName} riposte sur le rang de {attacker.DisplayName}.",
                porteur, LastOathRiposte, row)
        };
        ResolveDamage(combat, porteur, LastOathRiposte, row, log, [], allowCounterGuard: false, out _, damageMultiplier: 2m);
        var struck = (combat.CounterGuardUpgrades & (CounterGuardTalents.RallyRiposte | CounterGuardTalents.BulwarkWave)) != 0
            ? DamagedEnemies(before, fighters, log, combat, row) : [];
        var rallied = TryRallyRiposte(combat, porteur, LastOathRiposte, struck.Length > 0, log);
        if (row.Any(enemy => enemy.IsDefeated) && combat.CounterGuardUpgrades.HasFlag(CounterGuardTalents.UnyieldingLine))
        {
            var protectedAllies = combat.Allies.Where(ally => ally != porteur && !ally.IsDefeated).ToArray();
            foreach (var ally in protectedAllies) ally.GainGuard(8);
            if (protectedAllies.Length > 0)
                log.Add(CreateLog("HeroicUnyielding", "Le rang ne cède pas : +8 garde aux autres alliés.", porteur, LastOathRiposte, protectedAllies));
        }
        var sweep = TacticalCombatEventDto.Skill(porteur.Id.Value, porteur.DisplayName, LastOathRiposte.Key,
            LastOathRiposte.DisplayName, attacker.Id.Value, TacticalImpactRecorder.Diff(before, fighters, log, combat),
            visual: TacticalActionVisual.Riposte) with
        {
            ThreatenedTargetIds = [.. row.Select(enemy => enemy.Id.Value)],
            Automatic = true,
            HeroicCues = TacticalImpactRecorder.HeroicCues(log, "HeroicReprise", "HeroicUnyielding"),
            HallSconcesExtinguishedBy = HallSconcesExtinguishedBy(log),
        };
        var events = new List<TacticalCombatEventDto> { sweep };
        if (combat.CounterGuardUpgrades.HasFlag(CounterGuardTalents.BulwarkWave))
        {
            foreach (var enemy in struck)
                if (combat.PushHeroicEnemy(enemy) is { } move)
                {
                    events.Add(TacticalCombatEventDto.Move(move.CombatantId, enemy.DisplayName, move.Rank, move.Previous)
                        with { Automatic = true, HeroicCues = [new("HeroicWave", enemy.Id.Value)] });
                    log.Add(CreateLog("HeroicWave", $"{enemy.DisplayName} est repoussé d’un rang.", porteur, LastOathRiposte, [enemy]));
                }
        }
        if (!combat.CounterGuardUpgrades.HasFlag(CounterGuardTalents.DoubleRiposte) || attacker.IsDefeated || !porteur.CanPerformRiposte)
            return (events, log);
        var second = ResolveReaction(combat, porteur, attacker, SecondRiposte, "CounterGuardSecondRiposte", .50m,
            allowRally: !rallied).Result;
        events.Add(second.Event);
        log.AddRange(second.Log);
        return (events, log);
    }

    private ((TacticalCombatEventDto Event, IReadOnlyList<CombatLogEntryDto> Log) Result, bool Rallied) ResolveReaction(
        TacticalCombat combat, Combatant porteur, Combatant enemy, CombatantSkill skill, string logKind, decimal multiplier, bool allowRally)
    {
        var fighters = combat.Allies.Concat(combat.Enemies).ToArray();
        var before = TacticalImpactRecorder.Capture(fighters, includeStateEffects: true, combat: combat);
        List<CombatLogEntryDto> log =
        [
            CreateLog(logKind, $"{porteur.DisplayName} riposte contre {enemy.DisplayName}.", porteur, skill, [enemy])
        ];
        // Reactions bypass reach, spend no turn, and cannot start another Counter-guard.
        ResolveDamage(combat, porteur, skill, [enemy], log, [], allowCounterGuard: false, out _, damageMultiplier: multiplier);
        var rallied = allowRally && combat.CounterGuardUpgrades.HasFlag(CounterGuardTalents.RallyRiposte)
            && TryRallyRiposte(combat, porteur, skill,
            DamagedEnemies(before, fighters, log, combat, [enemy]).Length > 0, log);
        var evt = TacticalCombatEventDto.Skill(porteur.Id.Value, porteur.DisplayName, skill.Key, skill.DisplayName,
            enemy.Id.Value, TacticalImpactRecorder.Diff(before, fighters, log, combat), visual: TacticalActionVisual.Riposte)
            with
            {
                HeroicCues = TacticalImpactRecorder.HeroicCues(log, "HeroicReprise"),
                HallSconcesExtinguishedBy = HallSconcesExtinguishedBy(log),
            };
        return ((evt, log), rallied);
    }

    private static Combatant[] DamagedEnemies(IReadOnlyList<TacticalImpactRecorder.Snapshot> before,
        IReadOnlyCollection<Combatant> fighters, IReadOnlyList<CombatLogEntryDto> log,
        TacticalCombat combat, IReadOnlyCollection<Combatant> targets)
    {
        var damaged = TacticalImpactRecorder.Diff(before, fighters, log, combat)
            .Where(hit => hit.VitalityDelta > 0 || hit.GuardAbsorbed > 0).Select(hit => hit.CombatantId).ToHashSet();
        return targets.Where(enemy => damaged.Contains(enemy.Id.Value)).ToArray();
    }

    private static bool TryRallyRiposte(TacticalCombat combat, Combatant porteur, CombatantSkill skill, bool dealtDamage, List<CombatLogEntryDto> log)
    {
        if (!dealtDamage || porteur.IsDefeated || !combat.CounterGuardUpgrades.HasFlag(CounterGuardTalents.RallyRiposte))
            return false;
        porteur.GainGuard(5);
        log.Add(CreateLog("HeroicReprise", "Reprise : +5 garde au Porteur.", porteur, skill, [porteur]));
        return true;
    }

    private static (int Mana,int Charge) ValidateResources(ICombatContext combat, Combatant actor, CombatantSkill skill, Combatant? target = null)
    {
        if (combat is TacticalCombat && (TacticalBasicAttack.Is(skill) || TacticalBasicGuard.Is(skill)))
            return (0,0);
        var manaCost = EffectiveManaCost(combat, actor, skill, target);
        var chargeCost = EffectiveChargeCost(combat,actor,skill);
        if (actor.Mana < manaCost)
            throw new DomainException("Mana insuffisant.");
        if (actor.Charge < chargeCost)
            throw new DomainException(
                $"{actor.DisplayName} does not have enough Charge for {skill.DisplayName}.");
        return (manaCost,chargeCost);
    }

    private static void ConsumeResources(ICombatContext combat, Combatant actor, CombatantSkill skill, Combatant? target = null)
    {
        var (mana,charge) = ValidateResources(combat,actor,skill,target);
        actor.SpendMana(mana);
        actor.SpendCharge(charge);
    }

    internal static int EffectiveManaCost(ICombatContext combat, Combatant actor, CombatantSkill skill, Combatant? target = null)
    {
        if (combat is TacticalCombat && (TacticalBasicAttack.Is(skill) || TacticalBasicGuard.Is(skill)))
            return 0;
        // Mina's "Protection de Him'Lit" (-5%, permanent) is the only source of this
        // today — see Combatant.EffectiveSkillCostReductionPercent.
        // "Loi du Silence Dû" (law.silence-du): "les sorts coûtent +2 mana" — a flat bonus
        // added on top of the percentage reduction above, distinct unit (see
        // Combatant.EffectiveFlatManaCostBonus).
        var flatManaCostAdjustment = 0;
        // "Grain du chœur" (item.grain-choeur): "les compétences de registre Silence
        // coûtent -2 Mana" — register-specific, so it can't live on the generic
        // EffectiveFlatManaCostBonus stat (that one applies to every skill regardless of
        // register); enabled by the Catalog-authored runtime behavior carried by the wearer.
        if ((ElementalCombatRules.IsElemental(combat.EmotionalAffinityMatrix)
                ? ElementalCombatRules.AttackElement(actor,skill)==EmotionalType.Darkness
                : string.Equals(skill.EmotionalRegister, "Silence", StringComparison.OrdinalIgnoreCase))
            && combat is TacticalCombat tacticalChoeur
            && tacticalChoeur.HasEquipmentBehavior(actor.Id.Value, "silence-mana-minus-two"))
        {
            flatManaCostAdjustment -= 2;
        }
        var baseCost = skill.ManaCost + (target is null ? 0 : ManeTalents.ExtraManaForTarget(skill, target.Side == actor.Side));
        return ManaCostAfterModifiers(actor,baseCost,flatManaCostAdjustment);
    }

    internal static int ManaCostAfterModifiers(Combatant actor,int baseCost,int flatAdjustment=0)
        => Math.Max(0,ApplyCostReduction(baseCost,actor.EffectiveSkillCostReductionPercent)+actor.EffectiveFlatManaCostBonus+flatAdjustment);

    internal static int EffectiveChargeCost(ICombatContext combat,Combatant actor,CombatantSkill skill)
        =>combat is TacticalCombat&&(TacticalBasicAttack.Is(skill)||TacticalBasicGuard.Is(skill))?0:ApplyCostReduction(skill.ChargeCost,actor.EffectiveSkillCostReductionPercent);

    private static int ApplyCostReduction(int baseCost, int reductionPercent) =>
        reductionPercent == 0
            ? baseCost
            // reductionPercent is negative for a beneficial reduction (e.g. -5 for Mina's
            // "Protection de Him'Lit"), so adding it (not subtracting) is what shrinks cost.
            : Math.Max(0, (int)Math.Round(baseCost * (1.0 + reductionPercent / 100.0)));

    private static void ResolveHeal(
        ICombatContext combat,
        Combatant actor,
        CombatantSkill skill,
        IReadOnlyCollection<Combatant> targets,
        List<CombatLogEntryDto> logEntries, int? fixedAmount = null, bool criticalFixedHeal = false, bool applyThirdCup = true)
    {
        foreach (var target in targets)
        {
            if (target.IsDefeated || target.CurrentVitality >= target.MaxVitality)
                continue;

            var healAmount = fixedAmount ?? CombatHealingMath.ForSkill(actor, skill, target,combat is TacticalCombat {UsesCampaignBalance:true});
            // Proportional life steal remains proportional to actual PV lost;
            // it must not receive a second critical roll. Authored healing spells
            // (including percent-of-max skills) are independently eligible.
            bool critical=(fixedAmount is null||criticalFixedHeal)&&combat is TacticalCombat&&healAmount>0
                && DeterministicCombatRoll.UnitInterval("heal|"+BuildCritSeed(combat,actor,target,skill))
                    < CriticalHitCalibration.ChanceFor(actor);
            if(critical)healAmount=CriticalHitCalibration.TacticalAmount(healAmount);

            // "Loi de la Troisième Tasse": may halve healAmount and apply a light
            // poison to the target. No-op when the law is inactive.
            var (correctedHealAmount, thirdCupTriggered) = applyThirdCup
                ? combat.ApplyThirdCupRollIfActive(target, healAmount) : (healAmount,false);
            healAmount = correctedHealAmount;

            var before = target.CurrentVitality;
            target.ApplyHeal(healAmount);
            var healed = target.CurrentVitality - before;

            if (healed > 0)
            {
                if (actor.Side == CombatantSide.Player)
                    actor.AccrueThreat(healed * ThreatTuning.ThreatPerHealing);

                logEntries.Add(CreateLog(
                    "HealApplied",
                    $"{target.DisplayName} recovers {healed} vitality.",
                    actor,
                    skill,
                    [target]));

                if(critical)logEntries.Add(CreateLog("CriticalHit",
                    $"Soin critique sur {target.DisplayName} !", actor, skill, [target]));

                if (thirdCupTriggered)
                {
                    logEntries.Add(CreateLog(
                        "StatusApplied",
                        $"{target.DisplayName}'s cup was the third one — a light poison sets in.",
                        actor,
                        skill,
                        [target]));
                }
            }
        }
    }

    // "Recharge" (Encrier Vivant) : transfère du mana brut à un allié — pas de bonus/
    // malus de stat, contrairement à Heal (pas de ressource "MagicAttack de mana").
    private static void ResolveRestoreMana(
        Combatant actor,
        CombatantSkill skill,
        IReadOnlyCollection<Combatant> targets,
        List<CombatLogEntryDto> logEntries)
    {
        foreach (var target in targets)
        {
            if (target.IsDefeated || target.Mana >= target.MaxMana)
                continue;

            var before = target.Mana;
            target.GainMana(skill.BasePower);
            var restored = target.Mana - before;

            if (restored > 0)
            {
                logEntries.Add(CreateLog(
                    "ManaRestored",
                    $"{target.DisplayName} recovers {restored} mana.",
                    actor,
                    skill,
                    [target]));
            }
        }
    }

    // "Création" (sort légendaire de l'Architecte) : le lanceur duplique temporairement
    // les sorts de sa cible. BasePower encode ici le nombre de TOURS (et non une
    // puissance) — même degré de liberté contextuelle par EffectType que Heal/Guard
    // ailleurs dans ce résolveur. Limite connue : seuls les sorts eux-mêmes sont
    // copiés, pas les StatusEffects qu'ils portent (ex. un debuff attaché à un sort
    // copié ne s'appliquerait pas) — non modélisé pour l'instant.
    private static void ResolveCopySkills(
        ICombatContext combat,
        Combatant actor,
        CombatantSkill skill,
        IReadOnlyCollection<Combatant> targets,
        List<CombatLogEntryDto> logEntries)
    {
        var durationTicks = CombatTime.TicksPerTurn * Math.Max(1, skill.BasePower);

        foreach (var target in targets)
        {
            if (target.IsDefeated || target.Id == actor.Id)
                continue;
            var copyable = target.Skills.Where(known => !TacticalCombat.IsPorteurTalentSkill(known.Key)).ToArray();
            if (copyable.Length == 0)
                continue;

            actor.ApplyStatusEffect(CombatStatusEffect.Create(
                key: $"creation:{target.Id.Value:N}",
                displayName: skill.DisplayName,
                kind: StatusEffectKind.SkillGrant,
                currentTick: combat.CurrentTick,
                durationTicks: durationTicks,
                grantedSkills: copyable));

            logEntries.Add(CreateLog(
                "StatusApplied",
                $"{actor.DisplayName} duplicates {target.DisplayName}'s skills.",
                actor,
                skill,
                [target]));
        }
    }

    // "Écriture continuelle" (l'Écrivain, sort légendaire) : allonge de BasePower% le
    // nombre de ticks RESTANTS de tous les DamageOverTime actifs sur la cible — pas
    // la durée d'origine, et pas un nouveau stack (voir CombatStatusEffect.Reinforce :
    // re-appliquer un DoT n'allonge jamais sa durée ; seul ExtendDuration le fait).
    // BasePower encode ici un pourcentage (25 = +25%), même degré de liberté
    // contextuelle par EffectType que Heal ("% des PV max")/Création ("nb de tours").
    private static void ResolveExtendDotDuration(
        ICombatContext combat,
        Combatant actor,
        CombatantSkill skill,
        IReadOnlyCollection<Combatant> targets,
        List<CombatLogEntryDto> logEntries)
    {
        foreach (var target in targets)
        {
            if (target.IsDefeated)
                continue;

            var statusClock = combat is TacticalCombat tactical
                ? tactical.StatusClockFor(target.Id.Value) : combat.CurrentTick;
            var extendedAny = false;
            foreach (var effect in target.StatusEffects.Where(e => e.Kind == StatusEffectKind.DamageOverTime))
            {
                var remaining = effect.ExpiresAtTick - statusClock;
                if (remaining <= 0)
                    continue;

                var extendedRemaining = (int)Math.Round(remaining * (1.0 + Math.Max(0, skill.BasePower) / 100.0));
                effect.ExtendDuration(statusClock + extendedRemaining);
                extendedAny = true;
            }

            if (extendedAny)
            {
                logEntries.Add(CreateLog(
                    "StatusApplied",
                    $"{target.DisplayName}'s afflictions linger longer.",
                    actor,
                    skill,
                    [target]));
            }
        }
    }

    // One charge per actual enemy struck. The periodic record carries source-scaled
    // power, retains the original cadence, survives ordinary status dispels, and
    // is consumed BEFORE the burst so it cannot recursively mark itself.
    private void ResolveEarthMarks(TacticalCombat battle, Combatant actor,CombatantSkill skill,
        IReadOnlySet<Guid> hits,List<CombatLogEntryDto> log,List<TacticalCombatEventDto> events)
    {
        if(!PorteurEarthTalents.Marks(actor,skill)||actor.IsDefeated)return;
        foreach(var target in battle.Allies.Concat(battle.Enemies).Where(t=>hits.Contains(t.Id.Value)
            &&t.Side!=actor.Side&&!t.IsDefeated&&!AnnexEnemySkills.IsBurrowed(t)).ToArray())
        {
            var mark=battle.UsesCampaignBalance?PorteurEarthTalents.Mark with {Magnitude=CampaignCombatBalance.Damage(PorteurEarthTalents.TickPower,CampaignCombatBalance.AttackStat(actor,skill),CampaignCombatBalance.DefenseStat(actor,skill,target))}:PorteurEarthTalents.Mark;
            ApplyStatusEffectSpec(battle,skill,mark,target,actor);
            if(!PorteurEarthTalents.ConsumeFullMark(target))continue;
            log.Add(CreateLog("EarthMarkBurst",$"La Marque terrestre de {target.DisplayName} explose.",actor,skill,[target]));
            ResolveDamage(battle,actor,PorteurEarthTalents.BurstSkill(),[target],log,[],
                allowCounterGuard:false,out _,talentEvents:events,guaranteedHit:true);
        }
    }

    private static void ApplySkillStatus(
        ICombatContext combat,
        Combatant actor,
        CombatantSkill skill,
        IReadOnlyCollection<Combatant> targets,
        List<CombatLogEntryDto> logEntries,
        bool attackLanded,
        IReadOnlySet<Guid>? hitTargetIds)
    {
        if (skill.StatusEffects.Count == 0)
            return;

        // Effects flagged AppliesToActor land on the CASTER instead of the skill's
        // targets — e.g. a damage skill that also buffs itself on hit (La liberté
        // retrouvée: +10% Speed on the caster when it strikes an enemy). Gated on
        // attackLanded so a miss grants nothing.
        if (!actor.IsDefeated && attackLanded)
        {
            foreach (var spec in skill.StatusEffects.Where(s => s.AppliesToActor))
            {
                ApplyStatusEffectSpec(combat, skill, spec, actor, actor);

                logEntries.Add(CreateLog(
                    "StatusApplied",
                    $"{actor.DisplayName} gains {spec.DisplayName}.",
                    actor,
                    skill,
                    [actor]));
            }
        }

        foreach (var target in targets)
        {
            if (target.IsDefeated || actor.Side!=target.Side&&AnnexEnemySkills.IsBurrowed(target))
                continue;

            // A Damage skill that also carries a DoT/debuff must actually connect with
            // THIS target before that status effect takes hold — a missed hit shouldn't
            // still poison. Non-Damage skills (pure status effects) have no miss roll,
            // so hitTargetIds is null there and every target is affected as before.
            if (hitTargetIds is not null && !hitTargetIds.Contains(target.Id.Value))
                continue;

            foreach (var spec in skill.StatusEffects.Where(s => !s.AppliesToActor))
            {
                if(spec.Key==AnnexEnemySkills.PasteStatus&&(target==actor||combat.HealingBlocked)) continue;
                ApplyStatusEffectSpec(combat, skill, spec, target, actor);

                logEntries.Add(CreateLog(
                    "StatusApplied",
                    $"{target.DisplayName} is afflicted by {spec.DisplayName}.",
                    actor,
                    skill,
                    [target]));

                if (target.Side != actor.Side)
                {
                }
            }
        }
    }

    private static void ApplyStatusEffectSpec(
        ICombatContext combat, CombatantSkill skill, SkillStatusEffectSpec spec, Combatant recipient, Combatant caster)
    {
        var recipientClock = combat is TacticalCombat tacticalClock
            ? tacticalClock.StatusClockFor(recipient.Id.Value)
            : combat.CurrentTick;
        // Equipment-driven DOT resistance (e.g. Main de Khasma) shortens the
        // duration of an incoming DamageOverTime effect; the per-tick damage
        // reduction itself is applied later, at tick time (Combatant.TickStatusEffects).
        var durationTicks = spec.Kind == StatusEffectKind.DamageOverTime && recipient.DotDurationReductionPercent > 0 && !spec.IsPermanent
            ? Math.Max(1, (int)Math.Round(
                spec.DurationTicks * (1.0 - Math.Min(recipient.DotDurationReductionPercent, 100) / 100.0)))
            : spec.DurationTicks;

        // "Loi de l'Écriture" (law.ecriture): "tous les DoT (des deux camps) durent
        // +2 tours" — a flat tick bonus on top of the equipment-driven reduction above,
        // symmetric across both sides.
        if (spec.Kind == StatusEffectKind.DamageOverTime && !spec.IsPermanent)
        {
            durationTicks += combat.DotDurationExtensionTicks;
        }

        // "Le Protocole" (Bestiaire, famille Veilleurs du Seuil, mécanique de famille) :
        // tant que le Porteur de Plateau est vivant dans ce combat, tous les debuffs
        // qu'un ennemi inflige à un joueur durent 1 tour de plus. "Debuff" est identifié
        // par la même convention déjà en place ci-dessous pour le Momentum (cross-side =
        // nuisible) ; calculé en direct plutôt que via un flag persisté sur Combat, car la
        // condition ("vivant") peut basculer en cours de combat si le Porteur meurt.
        if (!spec.IsPermanent
            && caster.Side == CombatantSide.Enemy
            && recipient.Side == CombatantSide.Player
            && combat.Enemies.Any(e => !e.IsDefeated
                && !TacticalCombat.IsHallPlateau(e)
                && string.Equals(e.SourceKey, "canon.enemy.porteur-plateau", StringComparison.OrdinalIgnoreCase)))
        {
            durationTicks += CombatTime.TicksPerTurn;
        }

        if (!spec.IsPermanent
            && combat is TacticalCombat tacticalEquipment
            && caster.Side != recipient.Side
            && tacticalEquipment.HasEquipmentBehavior(caster.Id.Value, "hostile-status-duration-plus-one"))
        {
            durationTicks += CombatTime.TicksPerTurn;
        }

        if (spec.Kind == StatusEffectKind.DamageOverTime
            && !spec.IsPermanent
            && combat is TacticalCombat tacticalInk
            && tacticalInk.HasEquipmentBehavior(caster.Id.Value, "first-dot-duration-plus-one")
            && recipient.StatusEffects.All(effect =>
                !string.Equals(effect.Key, spec.Key, StringComparison.OrdinalIgnoreCase)))
        {
            durationTicks += CombatTime.TicksPerTurn;
        }

        // "Grain du chœur" (item.grain-choeur): "le Silence appliqué dure une activation
        // supplémentaire" — only on its first application (same "first-stack" convention
        // as Encrier de poche above), not re-extended on every stack refresh.
        if (spec.Kind == StatusEffectKind.Silence
            && !spec.IsPermanent
            && combat is TacticalCombat tacticalChoeurDuration
            && tacticalChoeurDuration.HasEquipmentBehavior(caster.Id.Value, "silence-duration-plus-one")
            && recipient.StatusEffects.All(effect =>
                !string.Equals(effect.Key, spec.Key, StringComparison.OrdinalIgnoreCase)))
        {
            durationTicks += CombatTime.TicksPerTurn;
        }

        // A flat periodic effect keeps its own stat scaling: it applies over
        // multiple ticks, so the direct-hit curve is not reapplied each turn.
        // Percent-of-max effects are already expressed in the target's HP.
        var statMultiplier = spec.Kind == StatusEffectKind.DamageOverTime && !spec.MagnitudeIsPercentOfMax
            ? StatModifierDamageMultiplier(skill, caster, recipient)
                * MagicCategoryDamageMultiplier(skill, caster, recipient)
                * PhysicalCategoryDamageMultiplier(skill, caster)
                * FireDamageMultiplier(combat,skill, caster)
            : 1.0;

        // Equipment/skill-driven DOT damage bonus (e.g. l'Écrivain's Plume d'écrivain)
        // is baked into the per-tick magnitude at cast time, from the CASTER's stat —
        // distinct from the recipient-side DotDamageReductionPercent applied at tick time.
        var bonusMultiplier = spec.Kind == StatusEffectKind.DamageOverTime && caster.EffectiveDotDamageBonusPercent > 0
            ? 1.0 + caster.EffectiveDotDamageBonusPercent / 100.0
            : 1.0;

        var magnitude = spec.Kind == StatusEffectKind.DamageOverTime
            ? Math.Max(1, (int)Math.Round(spec.Magnitude * statMultiplier * bonusMultiplier
                * (double)(FrenzyOutgoingDamageMultiplier(combat, caster) * TacticalCombat.FlurryOutgoingDamageMultiplier(caster)),
                MidpointRounding.AwayFromZero))
            : spec.Magnitude;

        if(CampaignStatusCatalog.FixedMagnitude(spec))magnitude=spec.Magnitude;

        // "Loi de la Marée Haute" (law.maree-haute, Pluie violacée): "+1 dégât par tour à
        // tous les DoT" — a flat bonus on flat-magnitude DoTs only; percent-of-max DoTs
        // (e.g. "Une destinée cruelle") aren't comparable to a flat unit and are excluded.
        if (spec.Kind == StatusEffectKind.DamageOverTime && !spec.MagnitudeIsPercentOfMax && !spec.IsPermanent)
        {
            magnitude += combat.DotMagnitudeBonus;
        }

        recipient.ApplyStatusEffect(CombatStatusEffect.Create(
            key: spec.Key,
            displayName: spec.DisplayName,
            kind: spec.Kind,
            currentTick: recipientClock,
            durationTicks: durationTicks,
            magnitude: magnitude,
            stacks: spec.Stacks + (MinaEarthTalents.ReinforcesBuff(combat,caster,recipient,skill,spec)?1:0),
            tickInterval: spec.TickInterval,
            stat: spec.Stat,
            emotionalType: spec.EmotionalType,
            isMagnitudePercentOfMax: spec.MagnitudeIsPercentOfMax,
            isMagnitudePercentOfBaseStat: spec.MagnitudeIsPercentOfBaseStat,
            isPermanent: spec.IsPermanent,
            sourceCombatantId: caster.Id.Value,
            affinityOutcome: spec.AffinityOutcome,
            affinityPriority: spec.AffinityPriority,
            sourceActionName: skill.DisplayName,
            sourceCasterName: caster.DisplayName,
            sourceIsPhysical: spec.Kind == StatusEffectKind.DamageOverTime
                && (combat is TacticalCombat {UsesCampaignBalance:true}? CampaignCombatBalance.DamageForm(caster,skill).Category=="Physical":string.Equals(skill.Category, "Physical", StringComparison.OrdinalIgnoreCase))));
    }

    /// <returns>The ids of every target actually struck (not missed) by this skill.</returns>
    private HashSet<Guid> ResolveDamage(
        ICombatContext combat,
        Combatant actor,
        CombatantSkill skill,
        IReadOnlyCollection<Combatant> targets,
        List<CombatLogEntryDto> logEntries,
        List<AllyRedirectDto> allyRedirects,
        bool allowCounterGuard,
        out TacticalCombat.CounterGuardReaction? riposte,
        decimal damageMultiplier = 1m,
        List<Guid>? secondOpeningCandidates = null,
        int strikeIndex = 0,
        List<TacticalCombatEventDto>? talentEvents = null, bool heroicFlurryFinisher = false, bool guaranteedHit=false)
    {
        riposte = null;
        if(combat is TacticalCombat {UsesCampaignBalance:true})skill=CampaignCombatBalance.DamageForm(actor,skill);
        if(combat is TacticalCombat golemBattle&&MinaEarthTalents.IsDirectHostile(actor,skill)&&targets.Count==1&&golemBattle.ActiveMinaGolem is {} summoned)
            targets=[summoned];
        // Attacks invoked by special techniques and reactions also use the
        // same guaranteed miss rule at the common direct-damage boundary.
        if (!guaranteedHit && CombatBlindness.Consume(actor))
        {
            foreach (var target in targets.Where(target => !target.IsDefeated))
                logEntries.Add(CreateLog("AttackMissed", $"{actor.DisplayName} rate {skill.DisplayName} contre {target.DisplayName} (Aveuglement).", actor, skill, [target]));
            return [];
        }
        int? counterGuardRedirectIndex = null;
        var steadfastTriggered = false;
        var basicAttack = combat is TacticalCombat && TacticalBasicAttack.Is(skill);
        var attackType = basicAttack ? EmotionalType.Neutral : ResolveSkillAttackType(_typeProfileProvider, combat, actor, skill);
        // Effective Focus = base + active Focus buffs/debuffs; equipment (e.g. Iris's
        // Doudou de Ethan: +5%) adds a flat bonus on top, still capped by MaxCritChance.
        var critChance = CriticalHitCalibration.ChanceFor(actor);
        var staggers = IsStaggerSkill(skill);
        var hitTargetIds = new HashSet<Guid>();
        var actorStartedAlive = !actor.IsDefeated;
        var heroicSweep = skill.Key == TacticalCombat.LastOathRiposteKey;
        var spentHeroicElan = false;
        Combatant? miniatureOwner = null;
        List<(Combatant Owner, int Amount)>? goldReturns = null;
        List<(Combatant Holder,int Absorbed)>? waterReturns=null;
        if (combat is TacticalCombat minaReactions && !actor.IsDefeated)
        {
            AccrueMinaSlowAttempt(minaReactions, actor, targets);
            miniatureOwner = TriggerMinaMiniature(minaReactions, actor, skill, targets, logEntries);
            if (actor.IsDefeated) return hitTargetIds;
        }

        Combatant? vengeanceTarget = null;
        foreach (var intendedTarget in targets)
        {
            if (intendedTarget.IsDefeated || (actorStartedAlive && actor.IsDefeated)) continue;
            var target = intendedTarget;
            var bossRedirect = false;
            var focused = false;
            var damageCancelled = false;
            if (!guaranteedHit && (!basicAttack || actor.EffectiveAccuracyModifier<0))
            {
                var accuracyModifier = actor.HitChanceBonusPercent
                    - (combat is TacticalCombat { HallSconcesExtinguished: true } ? 10 : 0);
                var hitRoll = DeterministicCombatRoll.UnitInterval(
                    StrikeSeed(BuildHitSeed(combat, actor, target, skill), strikeIndex));
                var hitOutcome = HitChanceCalibration.ResolveAttack(hitRoll,basicAttack,actor.EffectiveAccuracyModifier,accuracyModifier,target.EffectiveEvasion);
                if (hitOutcome != HitOutcome.Landed)
                {
                    var dodged = hitOutcome == HitOutcome.Dodged;
                    logEntries.Add(CreateLog(
                        dodged ? "AttackDodged" : "AttackMissed",
                        dodged
                            ? $"{target.DisplayName} esquive {skill.DisplayName}."
                            : $"{actor.DisplayName} rate {skill.DisplayName} contre {target.DisplayName}.",
                        actor,
                        skill,
                        [target]));
                    continue;
                }
            }

            var goldShielded = combat is TacticalCombat && actor.Side != target.Side
                && MinaCombatKit.Find(target, MinaCombatKit.GoldGuard) is not null;
            if (!goldShielded && !MinaEarthTalents.IsGolem(target) && allowCounterGuard && TacticalCombat.CanCounterGuardInterceptStrike(skill, targets.Count)
                && combat is TacticalCombat counterGuard
                && counterGuard.TryInterceptCounterGuardHit(actor, target, skill) is { } reaction)
            {
                var porteur = reaction.Protector;
                focused = reaction.Focused;
                counterGuardRedirectIndex = allyRedirects.Count;
                allyRedirects.Add(new AllyRedirectDto(target.Id.Value, porteur.Id.Value, "CounterGuard",
                    reaction.Position is { } position ? [TacticalRankChangeDto.FromDomain(position)] : null,
                    IsDamageCancelled: reaction.DamageCancelled, IsHeroicCounterGuard: reaction.Heroic));
                logEntries.Add(CreateLog("CounterGuardIntercepted",
                    reaction.DamageCancelled
                        ? $"{porteur.DisplayName} annule le coup destiné à {target.DisplayName} grâce à Frénésie."
                        : $"{porteur.DisplayName} encaisse le coup à la place de {target.DisplayName}.",
                    porteur, skill, [target, porteur]));
                if (counterGuard.TryExtendFrenzyFromInterception(porteur, target))
                    logEntries.Add(CreateLog("HeroicSecondWind", "Second souffle : Frénésie gagne un tour.", porteur, skill, [porteur]));
                target = porteur;
                damageCancelled = reaction.DamageCancelled;
                riposte = reaction;
            }

            if (combat is TacticalCombat bossShield && actor.Side == CombatantSide.Player
                && bossShield.TrainingBossShieldFor(target) is { } shield)
            {
                bossRedirect = true;
                allyRedirects.Add(new AllyRedirectDto(target.Id.Value, shield.Id.Value, "BossShield"));
                logEntries.Add(CreateLog("BossShield", $"{target.DisplayName} saisit {shield.DisplayName} pour encaisser le coup.",
                    target, skill, [target, shield]));
                target = shield;
            }

            // The Veilleur's shield consumes itself at the first landed direct
            // strike. Existing periodic effects keep ticking normally; attached
            // on-hit effects cannot pass through an absorbed strike.
            if (actor.Side != target.Side && PrologueEnemySkills.ConsumeDisappearance(target))
            {
                logEntries.Add(CreateLog("ImmuneHit", $"{target.DisplayName} réapparaît après avoir absorbé une attaque.", actor, skill, [target]));
                continue;
            }

            // Tunnel remains a timed phase (not a one-hit shield).
            if (actor.Side != target.Side && AnnexEnemySkills.IsBurrowed(target))
            {
                hitTargetIds.Add(target.Id.Value);
                logEntries.Add(CreateLog("ImmuneHit", $"{target.DisplayName} est intangible : aucun dégât direct.", actor, skill, [target]));
                continue;
            }

            if (!damageCancelled)
                hitTargetIds.Add(target.Id.Value);

            // "Loi du Treizième Coup": every 13th landed hit (all sides combined) deals
            // double damage. Registered here, right as the hit is confirmed to land.
            var isThirteenthHit = combat.RegisterLandedHit();

            // "Loi de la Première Impression": the combat's very first landed hit (any
            // side, whoever lands it) is forced to critical. Combat-scoped, not
            // combatant-scoped — consumed the moment ANY hit lands, at most once.
            var isFirstHitCritical = combat.TryConsumeFirstHitCritical();
            if (damageCancelled)
                continue;

            var defenderProfile = _typeProfileProvider.Resolve(target, combat.EmotionalAffinityMatrix);
            var critRoll = DeterministicCombatRoll.UnitInterval(StrikeSeed(BuildCritSeed(combat, actor, target, skill), strikeIndex));
            var basePower = basicAttack ? TacticalBasicAttack.DamageAgainst(actor,target,combat is TacticalCombat {UsesCampaignBalance:true}) : ResolveDamagePower(combat, actor, target, skill);

            var effectiveCritChance = isFirstHitCritical ? 1.0 : critChance;

            var outcome = basicAttack ? BasicAttackOutcome(actor,target,effectiveCritChance,critRoll,combat is TacticalCombat {UsesCampaignBalance:true}) : DamageCalculator.Calculate(
                basePower,
                attackType,
                defenderProfile,
                effectiveCritChance,
                critRoll,
                minimumDamage: combat is TacticalCombat ? 0 : 1,
                critMultiplier: combat is TacticalCombat
                    ? CriticalHitCalibration.TacticalCritMultiplier
                    : CriticalHitCalibration.CritMultiplier,
                effectivenessOverride: combat is TacticalCombat
                    ? ThomasTalents.OverrideEffectiveness(actor, target, skill, defenderProfile, combat.EmotionalAffinityMatrix, attackType)
                    : null);

            if (!basicAttack) outcome = ApplyEquipmentDamageReduction(outcome, target, attackType);

            if (!basicAttack && isThirteenthHit && outcome.FinalAmount > 0)
            {
                outcome = outcome with { FinalAmount = outcome.FinalAmount * 2 };
                logEntries.Add(CreateLog(
                    "ThirteenthHit",
                    $"Le treizième coup frappe {target.DisplayName} — dégâts doublés !",
                    actor,
                    skill,
                    [target]));
            }

            // "Loi de la Curée": +15% damage taken while the TARGET is already below
            // 25% of its max vitality — checked against vitality as it stood BEFORE
            // this hit lands, symmetric across both sides.
            if (!basicAttack) outcome = ApplyLowVitalityAmplification(combat, target, outcome);
            var battle = combat as TacticalCombat;
            var sharingProtector = MinaEarthTalents.IsGolem(target)?null:battle?.SharedProtectionFor(actor, target, skill);
            var multiplier = basicAttack && battle is not null
                ? BasicAttackProtectionMultiplier(battle, actor, target, skill, focused, sharingProtector is not null, bossRedirect)
                : (focused ? .95m : damageMultiplier)
                * (sharingProtector is null ? battle?.CounterGuardDamageMultiplier(target, riposte?.Protector == target) ?? 1m : 1m)
                * LeapingStrikeDamageMultiplier(combat, actor, skill, target, allowCounterGuard)
                * CasterConditionMultiplier(combat, actor)
                * (bossRedirect ? 1.5m : 1m)
                * TacticalCombat.WatcherIncomingMultiplier(target)
                * (TacticalCombat.WatcherTalent(actor, "Inquisition", 4)
                   && TacticalCombat.WatcherStatus(target, TacticalCombat.WatcherSentence)?.FirstStackSourceId == actor.Id.Value
                    ? 1.05m : 1m)
                * PlateauDamageMultiplier(battle, actor, target, skill, intendedTarget.Id != targets.First().Id)
                * TacticalCombat.SentinelDamageMultiplier(actor, target, skill);
            var deepWound=MinaWindTalents.DeepWounds(actor,target);
            var situationalMultiplier = multiplier * MinaEarthTalents.ReinforcementDamage(combat,actor,skill)*deepWound
                * (battle is null ? 1m : ThomasTalents.DirectMultiplier(actor, target, outcome.Effectiveness)
                * ThomasTalents.NeutralTacticalBonus(actor,target,skill,combat.EmotionalAffinityMatrix,attackType)
                    * ThomasTalents.OutgoingMultiplier(battle, actor, target, skill) * SatyrTalents.OutgoingMultiplier(actor,target)*SatyrTalents.IceBreathMultiplier(actor,skill,target))
                * ManeTalents.DirectDamageMultiplier(actor, target)
                * MinaCombatKit.IncomingDamageMultiplier(target) * MinaCombatKit.OutgoingDamageMultiplier(actor, skill)
                * (target == miniatureOwner ? .75m : 1m)
                * (battle?.ButlerDamageMultiplier(actor, target) ?? 1m);
            var incoming = ScaleDamage(outcome.FinalAmount, situationalMultiplier);
            if (SatyrTalents.Absorbs(target,attackType))
            {
                if(battle is not null)SatyrTalents.RegisterIncomingHit(battle,target,actor);
                hitTargetIds.Remove(target.Id.Value);
                var healed=(!combat.HealingBlocked)?Math.Min(incoming,target.MaxVitality-target.CurrentVitality):0;
                if(healed>0)target.ApplyHeal(healed);
                logEntries.Add(CreateLog("FireAbsorbed",$"{target.DisplayName} absorbe les flammes (+{healed} PV).",actor,skill,[target]));
                continue;
            }
            if (goldShielded && incoming > 0 && battle is not null)
            {
                MinaCombatKit.Consume(target, MinaCombatKit.GoldGuard);
                hitTargetIds.Remove(target.Id.Value);
                // Resolve reflection after the attack's complete set of recipients. A
                // lethal reflection must not retrospectively cancel the rest of an area hit.
                (goldReturns ??= []).Add((target, MinaCombatKit.Percent(incoming, 10)));
                continue;
            }

            var reflects = battle is not null && CanReflectFirstMeleeHit(battle, actor, target)
                && !battle.HasConsumedEquipmentTrigger(target.Id.Value, FirstMeleeReflectionTrigger);
            var elan = battle?.CounterGuardResolveMultiplier(actor) ?? 1m;
            // Spend only on the first direct impact actually applied, including damage absorbed by guard.
            // Immunity, invulnerability and reflection leave the charges for the next eligible impact.
            var spendElan = elan > 1m && incoming > 0 && !reflects
                && outcome.Effectiveness != DamageEffectiveness.Immune && actor.Side != target.Side;
            if (spendElan)
                incoming = ScaleDamage(outcome.FinalAmount, situationalMultiplier * elan);
            var targetAmount = sharingProtector is null ? incoming : ScaleDamage(incoming, .75m);
            outcome = outcome with { FinalAmount = targetAmount };

            logEntries.Add(CreateLog(
                "SkillUsed",
                $"{actor.DisplayName} uses {skill.DisplayName} on {target.DisplayName} for {outcome.FinalAmount} damage{DescribeOutcome(outcome)}.",
                actor,
                skill,
                [target]));

            if (outcome.IsCritical)
            {
                logEntries.Add(CreateLog(
                    "CriticalHit",
                    $"Critical hit on {target.DisplayName}!",
                    actor,
                    skill,
                    [target]));

                // Momentum: an aggressive, impactful hit earns the actor a faster follow-up.
            }

            AddEffectivenessLog(actor, skill, target, outcome.Effectiveness, logEntries);

            if (outcome.Effectiveness == DamageEffectiveness.Immune || outcome.FinalAmount <= 0)
            {
                // Immune or no damage: nothing to apply, but the encounter still logged the attempt.
                continue;
            }

            long waterBefore=target.AqueousGuardConsumedTotal;
            if (battle is not null) ApplySentinelPreImpact(battle, actor, target, skill, logEntries);
            var guardBefore = target.Guard;
            var vitalityBefore = target.CurrentVitality;

            if (combat is TacticalCombat hornCombat
                && CanReflectFirstMeleeHit(hornCombat, actor, target)
                && hornCombat.TryConsumeEquipmentTrigger(target.Id.Value, FirstMeleeReflectionTrigger))
            {
                var reflected = (int)Math.Round(
                    (sharingProtector is null ? outcome.FinalAmount : incoming) * 0.5,
                    MidpointRounding.AwayFromZero);
                reflected = ScaleDamage(reflected, hornCombat.CounterGuardDamageMultiplier(actor)
                    * LeapingStrikeDamageMultiplier(hornCombat, target, skill, actor, allowLeapingStrike: false));
                if (reflected > 0)
                {
                    var previousHp = actor.CurrentVitality;
                    var canBrace = hornCombat.IsEligibleForSteadfastGuard(actor);
                    actor.ApplyDamage(reflected);
                    var hpLost = previousHp - actor.CurrentVitality;
                    steadfastTriggered |= canBrace && hpLost > 0;
                }

                logEntries.Add(CreateLog(
                    "IvoryHornReflection",
                    $"Les Petites cornes d’ivoire annulent l’attaque et renvoient {reflected} dégâts à {actor.DisplayName}.",
                    target,
                    skill,
                    [actor]));
                continue;
            }

            if (spendElan)
            {
                if (heroicSweep) spentHeroicElan = true;
                else battle!.ConsumeCounterGuardResolve(actor);
            }

            var share = sharingProtector is null ? 0
                : Math.Min(ScaleDamage(incoming, .15m), incoming - targetAmount);
            if (share > 0 && sharingProtector is not null && battle is not null)
            {
                var beforeShare = sharingProtector.CurrentVitality;
                long shareWater=sharingProtector.AqueousGuardConsumedTotal;
                var canBrace = battle.IsEligibleForSteadfastGuard(sharingProtector);
                ApplySharedProtection(battle, actor, target, sharingProtector, skill,
                    ScaleDamage(share, battle.CounterGuardDamageMultiplier(sharingProtector)
                        * LeapingStrikeDamageMultiplier(combat, actor, skill, sharingProtector, false)),
                    logEntries, allyRedirects);
                steadfastTriggered |= canBrace && beforeShare > sharingProtector.CurrentVitality;
                if(sharingProtector.AqueousGuardConsumedTotal>shareWater)
                    (waterReturns??=[]).Add((sharingProtector,(int)(sharingProtector.AqueousGuardConsumedTotal-shareWater)));
            }

            if (battle?.WatcherProtector(target) is { } watcher)
            {
                var transfer = battle.WatcherSharedAmount(watcher, Math.Min(target.CurrentVitality,
                    Math.Max(0, outcome.FinalAmount - CombatantRuntimeState.GuardAvailable(target.Guard,PorteurFireTalents.IgnoreGuard(actor,skill,combat is TacticalCombat {UsesCampaignBalance:true})))));
                if (transfer > 0)
                {
                    var redirected = ScaleDamage(transfer, TacticalCombat.WatcherIncomingMultiplier(watcher));
                    var previousHp = watcher.CurrentVitality;
                    var previousGuard = watcher.Guard;
                    watcher.ApplyDamage(redirected);
                    WatcherObserveDamage(battle, actor, watcher, skill, previousHp - watcher.CurrentVitality,
                        previousGuard - watcher.Guard, logEntries);
                    logEntries.Add(CreateLog("WatcherProtection", $"Regard protecteur : le Veilleur reçoit {redirected} dégâts destinés à {target.DisplayName}.",
                        watcher, skill, [target, watcher]));
                    if (watcher.IsDefeated)
                    {
                        battle.RegisterCombatantDefeated();
                        battle.OnCombatantDefeated(watcher.Id.Value);
                    }
                    outcome = outcome with { FinalAmount = outcome.FinalAmount - transfer };
                }
            }
            var targetCanBrace = battle?.IsEligibleForSteadfastGuard(target) == true;
            ApplyPlateauGuardChip(battle, actor, target, skill);
            var amount = outcome.FinalAmount;
            var protectedAmount=target.PreviewIncomingProtectionDamage(amount);
            bool blessing=target.HasPriestessBlessing;
            int? maximumAfterProtection=null;
            if (riposte?.Protector == target && battle?.TrySaveHeroicLastBreath(target, protectedAmount) == true)
            {
                maximumAfterProtection=CombatantRuntimeState.GuardAvailable(target.Guard,PorteurFireTalents.IgnoreGuard(actor,skill,combat is TacticalCombat {UsesCampaignBalance:true})) + target.CurrentVitality - 1;
                logEntries.Add(CreateLog("HeroicLastBreath", $"{target.DisplayName} est sauvé à 1 PV.", target, skill, [target]));
            }
            if (amount > 0) target.ApplyDamage(amount,maximumAfterProtection,physical:skill.Category=="Physical",
                ignoredGuard:PorteurFireTalents.IgnoreGuard(actor,skill,combat is TacticalCombat {UsesCampaignBalance:true}));
            if(battle is not null)SatyrTalents.RegisterIncomingHit(battle,target,actor);
            if(battle is not null && !target.IsDefeated && actor.Side!=target.Side)
            {
                var roll=DeterministicCombatRoll.UnitInterval("paralysis|"+BuildHitSeed(combat,actor,target,skill));
                if(SatyrTalents.AppliesParalysis(actor,skill,roll)&&!target.StatusEffects.Any(e=>e.Key==CampaignStatusCatalog.ParalysisKey))
                {
                    ApplyStatusEffectSpec(combat,skill,CampaignStatusCatalog.Paralysis,target,actor);
                    logEntries.Add(CreateLog("StatusApplied",$"{target.DisplayName} subit Paralysie.",actor,skill,[target]));
                }
                if(skill.Key==SatyrTalents.Lightning&&SatyrTalents.HasThunder(actor,5))
                {
                    if(SatyrTalents.MarkOrConsume(battle,target,actor))
                        logEntries.Add(CreateLog("LightningMarkConsumed",$"Éclair : la marque de {target.DisplayName} se consume.",actor,skill,[target]));
                    else
                        logEntries.Add(CreateLog("StatusApplied",$"{target.DisplayName} est marqué par Éclair.",actor,skill,[target]));
                }
            }
            if (battle is not null && !target.IsDefeated && actor.Side!=target.Side
                && (MinaEarthTalents.Bleeds(skill,DeterministicCombatRoll.UnitInterval("mina-earth-bleed|"+BuildHitSeed(combat,actor,target,skill)))
                  ||MinaWindTalents.Cuts(actor,skill,DeterministicCombatRoll.UnitInterval(StrikeSeed("mina-wind-bleed|"+BuildHitSeed(combat,actor,target,skill),strikeIndex)))))
            {
                ApplyStatusEffectSpec(combat,skill,CampaignStatusCatalog.Bleeding,target,actor);
                logEntries.Add(CreateLog("StatusApplied",$"{target.DisplayName} subit Saignement.",actor,skill,[target]));
            }
            if (battle is not null && !target.IsDefeated && actor.Side!=target.Side
                && SatyrTalents.AppliesBurn(actor,skill,DeterministicCombatRoll.UnitInterval("burn|"+BuildHitSeed(combat,actor,target,skill))))
            {
                ApplyStatusEffectSpec(combat,skill,CampaignStatusCatalog.Burning,target,actor);
                logEntries.Add(CreateLog("StatusApplied",$"{target.DisplayName} subit Embrasement.",actor,skill,[target]));
            }
            if (battle is not null && !target.IsDefeated && actor.Side!=target.Side
                && PorteurFireTalents.AppliesDazzled(actor,skill,vitalityBefore-target.CurrentVitality,
                    DeterministicCombatRoll.UnitInterval("dazzled|"+BuildHitSeed(combat,actor,target,skill))))
            {
                ApplyStatusEffectSpec(combat,skill,CampaignStatusCatalog.Dazzled,target,actor);
                logEntries.Add(CreateLog("StatusApplied",$"{target.DisplayName} subit Ébloui.",actor,skill,[target]));
            }
            if(blessing&&!target.HasPriestessBlessing)
                logEntries.Add(CreateLog("PriestessBlessing","La bénédiction de la prêtresse absorbe la moitié du premier coup.",
                    target,skill,[target]));
            if (heroicFlurryFinisher && !target.IsDefeated && Math.Min(target.Guard, 5) is > 0 and var chipped)
            {
                target.ApplyDamage(chipped);
                logEntries.Add(CreateLog("HeroicFlurry", $"Maîtrise de Rafale : {chipped} garde supplémentaire retirée.", actor, skill, [target]));
            }

            var absorbed = guardBefore - target.Guard;
            var vitalityDamage = vitalityBefore - target.CurrentVitality;
            if(target.AqueousGuardConsumedTotal>waterBefore)
                (waterReturns??=[]).Add((target,(int)(target.AqueousGuardConsumedTotal-waterBefore)));
            if(battle!=null&&skill.Key==MinaDarkTalents.MarkSkill&&!target.IsDefeated&&target.Side!=actor.Side)
            {
                MinaDarkTalents.SetMark(battle,actor,target,vitalityDamage);
                logEntries.Add(CreateLog("StatusApplied",$"{target.DisplayName} reçoit Marque des ombres.",actor,skill,[target]));
            }
            if((absorbed>0||vitalityDamage>0)&&deepWound>1m)
                logEntries.Add(CreateLog("MinaDeepWound","",actor,skill,[target]));
            if((absorbed>0||vitalityDamage>0)&&guardBefore>0&&skill.Key==MinaCombatKit.StandProud&&MinaEarthTalents.Has(actor,2))
                logEntries.Add(CreateLog("GuardFractured","",actor,skill,[target]));
            if(vitalityDamage>0&&guardBefore>absorbed&&PorteurFireTalents.IgnoreGuard(actor,skill,combat is TacticalCombat {UsesCampaignBalance:true})>0)
                logEntries.Add(CreateLog("GuardBypassed","",actor,skill,[target]));
            if (battle?.TryWeakenTrainingBoss(target, vitalityDamage) is not null)
                logEntries.Add(CreateLog("BossWeakness", $"{target.DisplayName} est repoussé et subit Faiblesse.", actor, skill, [target]));
            steadfastTriggered |= targetCanBrace && vitalityDamage > 0;
            if (secondOpeningCandidates is not null && TacticalCombat.IsCounterGuardPhysicalMelee(skill)
                && (vitalityDamage > 0 || absorbed > 0))
                secondOpeningCandidates.Add(target.Id.Value);
            if (battle is not null)
            {
                WatcherObserveDamage(battle, actor, target, skill, vitalityDamage, absorbed, logEntries);
                ApplyWatcherAttack(battle, actor, target, skill, vitalityDamage, absorbed, logEntries);
                if (vitalityDamage > 0 && actor.Side == CombatantSide.Enemy
                    && target.Side == CombatantSide.Player)
                    vengeanceTarget ??= target;
                ObserveMinaImpact(battle, actor, target, skill, vitalityDamage + absorbed, talentEvents);
                WatcherReflect(battle, actor, target, skill, vitalityDamage, absorbed, logEntries);
                ApplyPlateauHit(battle, actor, target, skill, guardBefore, absorbed, vitalityDamage, talentEvents, logEntries);
                ObserveSentinelHit(battle, actor, target, skill, guardBefore, vitalityDamage, logEntries);
            }

            target.RecordLastAttacker(actor.Id.Value);
            target.RecordDamageTaken(blessing?protectedAmount:outcome.FinalAmount);

            if (actor.Side == CombatantSide.Player)
            {
                actor.AccrueThreat(
                    vitalityDamage * ThreatTuning.ThreatPerVitalityDamage
                    + absorbed * ThreatTuning.ThreatPerGuardAbsorbed);
            }

            if (absorbed > 0)
            {
                logEntries.Add(CreateLog(
                    "DamageApplied",
                    $"{target.DisplayName}'s guard absorbs {absorbed} damage.",
                    actor,
                    skill,
                    [target]));

                if (guardBefore > 0 && target.Guard == 0)
                {
                    // Momentum: breaking through a target's guard entirely earns a tempo boost.
                }
            }

            if (vitalityDamage > 0)
            {
                logEntries.Add(CreateLog(
                    "DamageApplied",
                    $"{target.DisplayName} takes {vitalityDamage} damage.",
                    actor,
                    skill,
                    [target]));
            }

            if (target.IsDefeated)
            {
                // "Loi de l'Éloge Funèbre": arms the next actor's basic-attack-only
                // restriction. No-op when the law isn't active.
                combat.RegisterCombatantDefeated();
                if (combat is TacticalCombat defeatTacticalCombat)
                {
                    defeatTacticalCombat.OnCombatantDefeated(target.Id.Value);
                    TryCastFreeSignatureSkillOnDefeat(defeatTacticalCombat, target, logEntries, allyRedirects);
                }

                logEntries.Add(CreateLog(
                    "TargetDefeated",
                    $"{target.DisplayName} is defeated.",
                    actor,
                    skill,
                    [target]));
            }
            else if (staggers)
            {
                logEntries.Add(CreateLog(
                    "Stagger",
                    $"{target.DisplayName}'s momentum is broken.",
                    actor,
                    skill,
                    [target]));
            }
        }

        if(combat is TacticalCombat waterBattle&&waterReturns is not null)
            foreach(var (holder,consumed) in waterReturns)
                ResolveHizumiReflection(waterBattle,actor,holder,consumed,logEntries);
        if (combat is TacticalCombat goldBattle && goldReturns is not null)
        {
            foreach (var (owner, amount) in goldReturns)
            {
                var reflected = ApplyMinaReactionDamage(goldBattle, owner, actor, amount);
                logEntries.Add(CreateLog("MinaGoldProtection",
                    $"Sillage d’or annule le coup destiné à {owner.DisplayName} et renvoie {reflected} dégâts.",
                    owner, skill, [owner, actor]) with
                {
                    Reflection = new("gold", owner.Id.Value, actor.Id.Value, Returned: reflected > 0),
                });
            }
        }

        if (counterGuardRedirectIndex is { } index && combat is TacticalCombat formation)
        {
            var redirect = allyRedirects[index];
            var ally = formation.Allies.First(unit => unit.Id.Value == redirect.ProtectedId);
            if (formation.CompleteCounterGuardInterposition(ally) is { } interposition)
                allyRedirects[index] = redirect = redirect with
                {
                    RankChanges = [.. redirect.RankChanges ?? [], TacticalRankChangeDto.FromDomain(interposition)]
                };
            if (formation.CompleteCounterGuardRetreat(ally) is { } retreat)
            {
                allyRedirects[index] = redirect with
                {
                    RankChanges = [.. redirect.RankChanges ?? [], TacticalRankChangeDto.FromDomain(retreat)]
                };
                logEntries.Add(CreateLog("CounterGuardRetreat", $"{ally.DisplayName} recule d’un rang.",
                    ally, skill, [ally]));
            }
        }

        if (vengeanceTarget is not null && combat is TacticalCombat vengeanceBattle)
            ManeReactWithVengeance(vengeanceBattle, actor, vengeanceTarget, logEntries);

        if (steadfastTriggered && combat is TacticalCombat afterHit && afterHit.CounterGuardPorteur is { } protectedPorteur)
            afterHit.ApplySteadfastGuard(protectedPorteur);

        if (spentHeroicElan && combat is TacticalCombat oathBattle)
            oathBattle.ConsumeCounterGuardResolve(actor);
        return hitTargetIds;

    }

    private static int ScaleDamage(int amount, decimal multiplier) => multiplier == 1m || amount <= 0
        ? amount : (int)Math.Round(amount * multiplier, MidpointRounding.AwayFromZero);

    private void ApplySharedProtection(TacticalCombat battle, Combatant actor, Combatant target, Combatant protector,
        CombatantSkill skill, int share, List<CombatLogEntryDto> log, List<AllyRedirectDto> redirects)
    {
        var vitality = protector.CurrentVitality;
        var guard = protector.Guard;
        protector.ApplyDamage(share);
        protector.RecordLastAttacker(actor.Id.Value);
        protector.RecordDamageTaken(share);
        var lost = vitality - protector.CurrentVitality;
        var absorbed = guard - protector.Guard;
        log.Add(CreateLog("SharedProtection",
            $"Partage des dégâts : {protector.DisplayName} encaisse une part du coup destiné à {target.DisplayName}.",
            protector, skill, [target, protector]));
        if (absorbed > 0)
            log.Add(CreateLog("DamageApplied", $"{protector.DisplayName}'s guard absorbs {absorbed} damage.", actor, skill, [protector]));
        if (lost > 0)
            log.Add(CreateLog("DamageApplied", $"{protector.DisplayName} takes {lost} damage.", actor, skill, [protector]));
        if (!protector.IsDefeated) return;

        battle.RegisterCombatantDefeated();
        battle.OnCombatantDefeated(protector.Id.Value);
        log.Add(CreateLog("TargetDefeated", $"{protector.DisplayName} is defeated.", actor, skill, [protector]));
        TryCastFreeSignatureSkillOnDefeat(battle, protector, log, redirects);
    }

    /// <summary>
    /// "Diapason de l'au-delà" (item.diapason-audela): "lancement gratuit du sort signature"
    /// on the wearer's death. No authored field designates a "signature skill", so the
    /// wearer's IsUltimate-flagged skill is used as the best available proxy — same
    /// convention as any other narrative shorthand resolved against existing data instead of
    /// new authoring. Cast directly via ResolveDamage (bypassing ConsumeResources entirely,
    /// per "ignore-all-costs-and-cooldown") at the nearest living opposing combatant.
    /// Damage-only: a status-only ultimate silently no-ops (documented simplification —
    /// re-entering the full status-application pipeline from inside a defeat callback isn't
    /// worth the complexity for a single accessory).
    /// </summary>
    private void TryCastFreeSignatureSkillOnDefeat(
        TacticalCombat combat, Combatant defeated, List<CombatLogEntryDto> logEntries, List<AllyRedirectDto> allyRedirects)
    {
        if (!combat.HasEquipmentBehavior(defeated.Id.Value, "prevent-revive-signature-on-death")
            || !combat.TryConsumeEquipmentTrigger(defeated.Id.Value, "diapason-audela:signature-cast"))
            return;

        var signatureSkill = defeated.Skills.FirstOrDefault(s => s.IsUltimate);
        if (signatureSkill is null || ResolveEffectType(signatureSkill) != "Damage")
            return;

        var opposingSide = defeated.Side == CombatantSide.Player ? CombatantSide.Enemy : CombatantSide.Player;
        var nearestTarget = combat.Allies.Concat(combat.Enemies)
            .Where(c => !c.IsDefeated && c.Side == opposingSide)
            .Where(c => SideBattleTargeting.CanReach(combat, defeated, signatureSkill, c))
            .OrderBy(c => combat.DistanceBetween(defeated.Id.Value, c.Id.Value))
            .FirstOrDefault();
        if (nearestTarget is null)
            return;

        logEntries.Add(CreateLog(
            "EquipmentTriggered",
            $"Le Diapason de l'au-delà lance {signatureSkill.DisplayName} gratuitement.",
            defeated,
            signatureSkill,
            [nearestTarget]));

        ResolveDamage(combat, defeated, signatureSkill, [nearestTarget], logEntries, allyRedirects,
            allowCounterGuard: false, out _);
    }

    // Equipment-driven typed damage reduction (e.g. Craie créatrice: -15% Mémoire),
    // independent of the categorical weak/resist/immune type system already applied
    // by DamageCalculator above — a flat percentage taken off whatever it produced.
    private static DamageOutcome ApplyEquipmentDamageReduction(
        DamageOutcome outcome, Combatant target, EmotionalType attackType)
    {
        if (outcome.FinalAmount <= 0
            || !target.TypedDamageReductionPercent.TryGetValue(attackType, out var percent)
            || percent <= 0)
        {
            return outcome;
        }

        var reduced = (int)Math.Round(outcome.FinalAmount * (1.0 - Math.Min(percent, 100) / 100.0));
        return outcome with { FinalAmount = Math.Max(0, reduced) };
    }

    private static bool IsStaggerSkill(CombatantSkill skill)
    {
        return skill.Tags is { Count: > 0 }
            && skill.Tags.Any(tag => string.Equals(tag?.Trim(), "stagger", StringComparison.OrdinalIgnoreCase));
    }

    // Baseline added to both sides of the ratio (tunable). Keeps the multiplier
    // well-behaved when either stat is 0 (no authored stat block yet), while
    // making the ABSOLUTE Attack/Defense values matter, not just buff/debuff
    // deltas — two combatants both sitting at the baseline produce a neutral
    // 1.0 multiplier, same as the old delta-only formula's no-buff case.
    private const double AttackDefenseBaseline = 20.0;

    // Magic-category skills use EffectiveMagicAttack/EffectiveMagicDefense instead of
    // the physical AttackPower/Defense pair — symmetric ratio, separate stat channel.
    // Every combatant predating the Bestiaire chantier has MagicAttack/MagicDefense at
    // 0/0 by default, which keeps this multiplier neutral (1.0) for them.
    private static double StatModifierDamageMultiplier(CombatantSkill skill, Combatant actor, Combatant target)
    {
        var isMagic = string.Equals(skill.Category, "Magic", StringComparison.OrdinalIgnoreCase);
        var attack = isMagic ? actor.EffectiveMagicAttack : actor.EffectiveAttackPower;
        if(skill.Key==MinaEarthTalents.Rengorgement&&CampaignStatusCatalog.Stacks(actor,CampaignStatusCatalog.GalvanizedKey)==0)
            attack+=MinaCombatKit.Percent(actor.BaseStatSnapshot.AttackPower,CampaignStatusCatalog.GalvanizedAttackPercent);
        var defense = isMagic ? target.EffectiveMagicDefense : target.EffectiveDefense;

        var multiplier = (AttackDefenseBaseline + attack) / (AttackDefenseBaseline + defense);

        return Math.Clamp(multiplier, 0.25, 3.0);
    }

    private static EmotionalType ResolveSkillAttackType(
        ICombatantTypeProfileProvider typeProfileProvider, ICombatContext combat, Combatant actor, CombatantSkill skill)
    {
        if (ElementalCombatRules.IsElemental(combat.EmotionalAffinityMatrix))
            return ElementalCombatRules.AttackElement(actor, skill);
        if (combat is TacticalCombat tactical
            && (string.Equals(skill.Key, "skill.basic.strike", StringComparison.OrdinalIgnoreCase)
                || SideBattleTargeting.IsDedicatedBond(skill))
            && tactical.HasNeutralBasicAttack(actor))
            return EmotionalType.Neutral;

        return typeProfileProvider.ResolveAttackType(actor, skill);
    }

    private static decimal FrenzyOutgoingDamageMultiplier(ICombatContext combat, Combatant actor) =>
        combat is TacticalCombat tactical && tactical.HasFrenzy(actor) ? 1.25m : 1m;

    private static decimal LeapingStrikeDamageMultiplier(
        ICombatContext combat, Combatant actor, CombatantSkill skill, Combatant target, bool allowLeapingStrike = true)
    {
        if (combat is not TacticalCombat tactical)
            return 1m;
        var multiplier = allowLeapingStrike && SideBattleTargeting.IsLeapingStrike(tactical, actor, skill, target)
            ? .75m : 1m;
        if (string.Equals(skill.Category, "Physical", StringComparison.OrdinalIgnoreCase))
            multiplier *= 1m + target.EffectivePhysicalDamageTakenPercent / 100m;
        return multiplier;
    }

    internal static TacticalTargetPreviewDto? PreviewTarget(
        TacticalCombat combat, Combatant actor, CombatantSkill skill, Combatant target, bool includeResolve = true)
    {
        // Aqueous protection previews real guard, never a capped PV heal.
        if(skill.Key==HizumiWaterTalents.Shield&&!target.IsDefeated&&target.Side==actor.Side&&actor.Mana>=EffectiveManaCost(combat,actor,skill,target))
            return new(target.Id.Value,"Guard",CombatHealingMath.ForSkill(actor,HizumiWaterTalents.GuardForm(skill),target,combat.UsesCampaignBalance));
        // Only instant HP effects. Statuses, secondary procs and random outcomes are not forecast.
        skill = ManeTalents.PreviewSkill(actor, skill, target);
        if (skill.Key == ThomasTalents.Analyst && actor.Side != target.Side)
            skill = ThomasTalents.AnalystDamage(skill);
        if (skill.Key == MinaCombatKit.StandProud && target.Side == actor.Side)
            skill = MinaCombatKit.StandProudHealing(skill);
        if(skill.Key==AnnexEnemySkills.Stones){skill=AnnexEnemySkills.StoneThrow(AnnexEnemySkills.StoneCount(actor));if(combat.UsesCampaignBalance)skill=CampaignCombatBalance.Skill(skill);}
        if(skill.Key==SatyrTalents.Stalactite){skill=SatyrTalents.FallSkill();if(combat.UsesCampaignBalance)skill=CampaignCombatBalance.Skill(skill);}
        var effect = ResolveEffectType(skill);
        if (effect is not ("Damage" or "Heal") || target.IsDefeated)
            return null;

        if (actor.Mana < EffectiveManaCost(combat,actor,skill,target))return null;

        if (effect == "Heal")
        {
            var healing = combat.HealingBlocked ? 0 : CombatHealingMath.ForSkill(actor, skill, target,combat is TacticalCombat {UsesCampaignBalance:true});
            return new(target.Id.Value, "Heal", Math.Clamp(healing, 0, target.MaxVitality - target.CurrentVitality));
        }

        if (actor.Side == CombatantSide.Player && combat.TrainingBossShieldFor(target) is { } shield)
            return new(target.Id.Value, "Damage", 0, RedirectedToName: shield.DisplayName);

        if (actor.Side != target.Side && (AnnexEnemySkills.IsBurrowed(target) ||
            (PrologueEnemySkills.IsDisappeared(target) && !combat.IsPorteurFlurry(actor,skill))))
            return new(target.Id.Value, "Damage", 0, "Immune");

        if (TacticalBasicAttack.Is(skill))
            return PreviewBasicAttack(combat, actor, skill, target);

        if(combat.UsesCampaignBalance)skill=CampaignCombatBalance.DamageForm(actor,skill);
        if (combat.IsPorteurFlurry(actor, skill))
            return PreviewPorteurFlurry(combat, actor, skill, target);

        var elan = includeResolve ? combat.CounterGuardResolveMultiplier(actor) : 1m;
        if (elan > 1m && skill.TacticalAreaShape != TacticalAreaShape.Single)
        {
            // Forecast a landed hit. Any earlier recipient that takes damage or loses
            // guard would use the charge first. Misses can change that at execution.
            var recipients = SideBattleTargeting.ResolveTargets(combat, actor, skill, skill.TacticalAreaShape==TacticalAreaShape.Map?actor.Id.Value:target.Id.Value);
            if (recipients.TakeWhile(unit => unit != target).Any(unit => unit.Side != actor.Side
                && PreviewTarget(combat, actor, skill, unit, includeResolve: false) is { } preview
                && (preview.Amount > 0 || preview.GuardAbsorbed > 0)))
                elan = 1m;
        }
        var attackType = ResolveSkillAttackType(PreviewTypeProfile, combat, actor, skill);
        var defender = PreviewTypeProfile.Resolve(target, combat.EmotionalAffinityMatrix);
        // Normal landed hit at the middle of the variation band. No hit/crit/variation
        // seed is evaluated, and no law counter or once-per-combat effect is consumed.
        var power = ResolveDamagePower(combat, actor, target, skill);
        var outcome = DamageCalculator.Calculate(power, attackType, defender,
            critChance: 0, critRoll: 1, minimumDamage: 0,
            effectivenessOverride: ThomasTalents.OverrideEffectiveness(actor, target, skill, defender, combat.EmotionalAffinityMatrix, attackType));
        outcome = ApplyEquipmentDamageReduction(outcome, target, attackType);
        outcome = ApplyLowVitalityAmplification(combat, target, outcome);

        var sharing = combat.SharedProtectionFor(actor, target, skill) is not null;
        var amount = ScaleDamage(outcome.FinalAmount, (sharing ? 1m : combat.CounterGuardDamageMultiplier(target))
            * LeapingStrikeDamageMultiplier(combat, actor, skill, target)
            * CasterConditionMultiplier(combat, actor)
            * TacticalCombat.WatcherIncomingMultiplier(target)
            * combat.ButlerDamageMultiplier(actor, target)
            * PlateauDamageMultiplier(combat, actor, target, skill, secondary: false)
            * TacticalCombat.SentinelDamageMultiplier(actor, target, skill)
            * ThomasTalents.DirectMultiplier(actor, target, outcome.Effectiveness)
                * ThomasTalents.NeutralTacticalBonus(actor,target,skill,combat.EmotionalAffinityMatrix,attackType)
            * ThomasTalents.OutgoingMultiplier(combat, actor, target, skill) * SatyrTalents.OutgoingMultiplier(actor,target)*SatyrTalents.IceBreathMultiplier(actor,skill,target)
            * ManeTalents.DirectDamageMultiplier(actor, target)
            * MinaCombatKit.IncomingDamageMultiplier(target) * MinaCombatKit.OutgoingDamageMultiplier(actor, skill)
            * elan * IntrinsicSkillDamageMultiplier(combat,actor,skill)*MinaEarthTalents.ReinforcementDamage(combat,actor,skill)*MinaWindTalents.DeepWounds(actor,target));
        if (SatyrTalents.Absorbs(target,attackType))
            return new(target.Id.Value,"Heal",combat.HealingBlocked?0:Math.Min(amount,target.MaxVitality-target.CurrentVitality));
        if (MinaCombatKit.Find(target, MinaCombatKit.GoldGuard) is not null)
            amount = 0;
        if (sharing)
            amount = ScaleDamage(amount, .75m);
        if (amount > 0 && CanReflectFirstMeleeHit(combat, actor, target)
            && !combat.HasConsumedEquipmentTrigger(target.Id.Value, FirstMeleeReflectionTrigger))
            amount = 0;

        if (combat.WatcherProtector(target) is { } watcher)
            amount -= combat.WatcherSharedAmount(watcher, Math.Min(target.CurrentVitality, Math.Max(0, amount - CombatantRuntimeState.GuardAvailable(target.Guard,PorteurFireTalents.IgnoreGuard(actor,skill,combat is TacticalCombat {UsesCampaignBalance:true})))));
        amount=target.PreviewIncomingProtectionDamage(amount);
        var (absorbed,vitalityDamage) = CombatantRuntimeState.SplitDamage(amount,target.Guard,PorteurFireTalents.IgnoreGuard(actor,skill,combat is TacticalCombat {UsesCampaignBalance:true}));
        return new(target.Id.Value, "Damage", Math.Min(target.CurrentVitality, vitalityDamage),
            outcome.Effectiveness == DamageEffectiveness.Neutral ? null : outcome.Effectiveness.ToString(), absorbed,
            IsLeapingStrike: SideBattleTargeting.IsLeapingStrike(combat, actor, skill, target));
    }

    private static readonly EmotionalTypeProfileProvider PreviewTypeProfile = new();
    private const string FirstMeleeReflectionTrigger = "cornes-ivoire:first-melee";

    private static bool CanReflectFirstMeleeHit(TacticalCombat combat, Combatant actor, Combatant target) =>
        combat.DistanceBetween(actor.Id.Value, target.Id.Value) <= 1
        && combat.HasEquipmentBehavior(target.Id.Value, "reflect-first-melee-hit");

    private static DamageOutcome ApplyLowVitalityAmplification(
        ICombatContext combat, Combatant target, DamageOutcome outcome, int? predictedVitality = null)
    {
        if (combat.LowHpDamageAmplificationEnabled && outcome.FinalAmount > 0
            && (predictedVitality ?? target.CurrentVitality) * 100 < target.MaxVitality * CombatRules.LowHpDamageAmplificationThresholdPercent)
        {
            outcome = outcome with
            {
                FinalAmount = (int)Math.Round(
                    outcome.FinalAmount * (1.0 + CombatRules.LowHpDamageAmplificationBonusPercent / 100.0))
            };
        }
        return outcome;
    }

    private static int ResolveDamagePower(
        ICombatContext combat, Combatant actor, Combatant target, CombatantSkill skill)
    {
        return combat is TacticalCombat
            ? ResolveTacticalPower(combat, actor, skill, target)
            : ApplyStatMultiplier(
                skill.BasePower,
                StatModifierDamageMultiplier(skill, actor, target)
                * MagicCategoryDamageMultiplier(skill, actor, target)
                * PhysicalCategoryDamageMultiplier(skill, actor)
                * FireDamageMultiplier(combat,skill, actor)
                * DuelDamageAsymmetryMultiplier(combat, skill));
    }

    // The same formula serves actual impacts and the target-free card. A
    // missing recipient means exactly zero defense and zero incoming reduction.
    private static int ResolveTacticalPower(ICombatContext combat, Combatant actor, CombatantSkill skill, Combatant? target)
    {
        var campaign=combat is TacticalCombat {UsesCampaignBalance:true};
        if(campaign)skill=CampaignCombatBalance.DamageForm(actor,skill);
        var isMagic = string.Equals(skill.Category, "Magic", StringComparison.OrdinalIgnoreCase);
        var attack = isMagic ? actor.EffectiveMagicAttack : actor.EffectiveAttackPower;
        if(skill.Key==MinaEarthTalents.Rengorgement&&CampaignStatusCatalog.Stacks(actor,CampaignStatusCatalog.GalvanizedKey)==0)
            attack+=MinaCombatKit.Percent(actor.BaseStatSnapshot.AttackPower,CampaignStatusCatalog.GalvanizedAttackPercent);
        var defense = isMagic ? target?.EffectiveMagicDefense : target?.EffectiveDefense;
        return ApplyStatMultiplier(
            campaign
                ?CampaignCombatBalance.Damage(MinaEarthTalents.Power(actor,skill,target),attack,defense??CampaignCombatBalance.ReferenceDefense)
                :TacticalDamageFormula.CalculateBaseDamage(MinaEarthTalents.Power(actor,skill,target), attack, defense ?? 0),
            MagicCategoryDamageMultiplier(skill, actor, target)
            * PhysicalCategoryDamageMultiplier(skill, actor)
            * FireDamageMultiplier(combat,skill, actor)
            * DuelDamageAsymmetryMultiplier(combat, skill));
    }

    // Magic-category skills (e.g. Pomenian's "Connaissance académique") are boosted
    // by the caster's magic damage bonus and mitigated by the target's magic damage
    // reduction; Physical-category skills are untouched by either.
    private static double MagicCategoryDamageMultiplier(CombatantSkill skill, Combatant actor, Combatant? target)
    {
        if (!string.Equals(skill.Category, "Magic", StringComparison.OrdinalIgnoreCase))
        {
            return 1.0;
        }

        var bonus = 1.0 + actor.EffectiveMagicDamageBonusPercent / 100.0;
        var reduction = 1.0 - Math.Min(target?.EffectiveMagicDamageReductionPercent ?? 0, 100) / 100.0;
        return Math.Max(0.0, bonus * reduction);
    }

    /// <summary>"Loi du Silence Dû" (law.silence-du): "les attaques physiques infligent
    /// +8% de dégâts" — symmetric counterpart to <see cref="MagicCategoryDamageMultiplier"/>,
    /// boosting Physical-category skills only (no reduction side exists for this stat yet).</summary>
    private static double PhysicalCategoryDamageMultiplier(CombatantSkill skill, Combatant actor)
    {
        if (!string.Equals(skill.Category, "Physical", StringComparison.OrdinalIgnoreCase))
        {
            return 1.0;
        }

        return Math.Max(0.0, 1.0 + actor.EffectivePhysicalDamageBonusPercent / 100.0);
    }

    private static double FireDamageMultiplier(ICombatContext combat,CombatantSkill skill, Combatant actor)
    {
        var isFire = ElementalCombatRules.IsElemental(combat.EmotionalAffinityMatrix)
            ? ElementalCombatRules.AttackElement(actor,skill)==EmotionalType.Fire
            : skill.Key == TacticalCombat.WatcherLantern || skill.Tags.Any(tag =>
                string.Equals(tag, "fire", StringComparison.OrdinalIgnoreCase)
                || string.Equals(tag, "feu", StringComparison.OrdinalIgnoreCase))
            || skill.Key.Contains("flamme", StringComparison.OrdinalIgnoreCase)
            || skill.Key.Contains("cendre", StringComparison.OrdinalIgnoreCase)
            || skill.Key.Contains("forge", StringComparison.OrdinalIgnoreCase)
            || skill.Key.Contains("souffle", StringComparison.OrdinalIgnoreCase);

        return isFire
            ? Math.Max(0.0, 1.0 + actor.EffectiveFireDamageBonusPercent / 100.0)
            : 1.0;
    }

    /// <summary>"Loi du Duel" (law.duel): "les attaques et sorts mono-cibles infligent
    /// +20% ; les attaques et sorts de zone infligent -20%", both sides. Mono-target =
    /// SingleEnemy/SingleAlly; area-of-effect = AllEnemies/AllAllies. Any other
    /// targeting type (e.g. Self) is neither and stays at 1.0.</summary>
    private static double DuelDamageAsymmetryMultiplier(ICombatContext combat, CombatantSkill skill)
    {
        if (!combat.DuelDamageAsymmetryEnabled)
            return 1.0;

        return skill.TargetingType switch
        {
            "SingleEnemy" or "SingleAlly" => 1.0 + CombatRules.DuelSingleTargetBonusPercent / 100.0,
            "AllEnemies" or "AllAllies" => 1.0 - CombatRules.DuelAreaOfEffectPenaltyPercent / 100.0,
            _ => 1.0
        };
    }

    private static int ApplyStatMultiplier(int basePower, double statMultiplier)
    {
        if (basePower <= 0 || Math.Abs(statMultiplier - 1.0) < 1e-12)
        {
            return basePower;
        }

        return Math.Max(1, (int)Math.Round(basePower * statMultiplier, MidpointRounding.AwayFromZero));
    }


    private static string DescribeOutcome(DamageOutcome outcome)
    {
        var parts = new List<string>();

        if (outcome.IsCritical)
        {
            parts.Add("critical");
        }

        switch (outcome.Effectiveness)
        {
            case DamageEffectiveness.Weak:
                parts.Add("weakness");
                break;
            case DamageEffectiveness.Resistant:
                parts.Add("resisted");
                break;
            case DamageEffectiveness.Immune:
                parts.Add("immune");
                break;
        }

        return parts.Count == 0 ? string.Empty : $" ({string.Join(", ", parts)})";
    }

    private static void AddEffectivenessLog(
        Combatant actor,
        CombatantSkill skill,
        Combatant target,
        DamageEffectiveness effectiveness,
        List<CombatLogEntryDto> logEntries)
    {
        var (type, message) = effectiveness switch
        {
            DamageEffectiveness.Weak => ("WeaknessHit", $"{target.DisplayName} is weak to this — damage amplified."),
            DamageEffectiveness.Resistant => ("ResistedHit", $"{target.DisplayName} resists — damage reduced."),
            DamageEffectiveness.Immune => ("ImmuneHit", $"{target.DisplayName} is immune — no damage."),
            _ => (string.Empty, string.Empty)
        };

        if (type.Length == 0)
        {
            return;
        }

        logEntries.Add(CreateLog(type, message, actor, skill, [target]));
    }

    private static string StrikeSeed(string seed, int strikeIndex) =>
        strikeIndex == 0 ? seed : FormattableString.Invariant($"{seed}|strike:{strikeIndex}");

    private static string BuildCritSeed(ICombatContext combat, Combatant actor, Combatant target, CombatantSkill skill)
    {
        return string.Join(
            '|',
            "crit",
            combat.Id.Value.ToString("N"),
            combat.TurnNumber.ToString(),
            actor.Id.Value.ToString("N"),
            target.Id.Value.ToString("N"),
            skill.Key);
    }

    private static string BuildHitSeed(ICombatContext combat, Combatant actor, Combatant target, CombatantSkill skill)
    {
        return string.Join(
            '|',
            "hit",
            combat.Id.Value.ToString("N"),
            combat.TurnNumber.ToString(),
            actor.Id.Value.ToString("N"),
            target.Id.Value.ToString("N"),
            skill.Key);
    }

    private static void ResolveGuard(
        Combatant actor,
        CombatantSkill skill,
        IReadOnlyCollection<Combatant> targets,
        List<CombatLogEntryDto> logEntries)
    {
        foreach (var target in targets)
        {
            target.GainGuard(skill.BasePower);

            if (actor.Side == CombatantSide.Player)
                actor.AccrueThreat(skill.BasePower * ThreatTuning.ThreatPerGuardGranted);

            logEntries.Add(CreateLog(
                "GuardGained",
                $"{target.DisplayName} gains {skill.BasePower} guard.",
                actor,
                skill,
                [target]));
        }
    }

    private static void ResolveTextEffect(
        Combatant actor,
        CombatantSkill skill,
        IReadOnlyCollection<Combatant> targets,
        string type,
        string verb,
        List<CombatLogEntryDto> logEntries)
    {
        foreach (var target in targets)
        {
            logEntries.Add(CreateLog(
                type,
                $"{actor.DisplayName} {verb} {target.DisplayName}.",
                actor,
                skill,
                [target]));
        }
    }

    private static string ResolveEffectType(CombatantSkill skill)
    {
        if (string.Equals(skill.EffectType, "AddCurrentGuard", StringComparison.OrdinalIgnoreCase))
        {
            return "Guard";
        }

        if (string.Equals(skill.EffectType, "DamageVitality", StringComparison.OrdinalIgnoreCase))
        {
            return "Damage";
        }

        if (string.Equals(skill.EffectType, "Heal", StringComparison.OrdinalIgnoreCase) ||
    string.Equals(skill.EffectType, "RestoreVitality", StringComparison.OrdinalIgnoreCase))
        {
            return "Heal";
        }

        return skill.EffectType;
    }

    private static CombatLogEntryDto CreateLog(
        string type,
        string message,
        Combatant actor,
        CombatantSkill skill,
        IReadOnlyCollection<Combatant> targets)
    {
        return new CombatLogEntryDto(
            OccurredAtUtc: DateTime.UtcNow,
            Type: type,
            Message: message,
            ActorId: actor.Id.Value,
            SkillKey: skill.Key,
            TargetIds: targets.Select(t => t.Id.Value).ToArray());
    }
}
