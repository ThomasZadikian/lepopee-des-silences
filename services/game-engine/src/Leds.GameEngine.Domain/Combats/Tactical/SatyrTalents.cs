using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Typing;

namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Active elemental kit. Historical Analyst keys are never interpreted as fire talents.</summary>
public static partial class SatyrTalents
{
    public const string ManaBreath = "skill.satyr.mana-breath";
    public const string Burn = "skill.satyr.burn";
    public const string Lightning = "skill.satyr.lightning";
    public const string LightningDischarge = "skill.satyr.lightning-discharge";
    public const string Friction = "status.satyr.friction";
    public const string LightningMark = "status.satyr.lightning-mark";
    public static string Thunder(int rank) => FormattableString.Invariant($"satyr.thunder.{rank}");
    public static string Fire(int rank) => FormattableString.Invariant($"satyr.fire.{rank}");
    private static readonly HashSet<string> KnownKeys = Enumerable.Range(1,5)
        .SelectMany(rank=>new[]{Fire(rank),Thunder(rank),Ice(rank)}).ToHashSet(StringComparer.Ordinal);
    public static bool IsSatyr(Combatant actor) => actor.Side == CombatantSide.Player && actor.SourceDefinitionKey == "character.thomas";
    public static bool Has(Combatant actor,int rank) => IsSatyr(actor) && actor.PermanentSkills.Any(s => s.Key==ManaBreath && s.Tags.Contains(Fire(rank)));
    public static bool HasThunder(Combatant actor,int rank) => IsSatyr(actor) && actor.PermanentSkills.Any(s=>s.Key==ManaBreath&&s.Tags.Contains(Thunder(rank)));
    public static int Points(Combatant actor) => Enumerable.Range(1,5).Count(rank=>Has(actor,rank)||HasThunder(actor,rank)||HasIce(actor,rank));
    public static int Points(IReadOnlyCollection<string> keys)=>keys.Where(KnownKeys.Contains).Distinct().Count();
    public static bool IsTalent(string key)=>KnownKeys.Contains(key);

    public static IReadOnlyCollection<CombatantSkill> Skills(IReadOnlyCollection<string> selected)
    {
        var tags=ClassicalTalentLoadout.Read(selected,KnownKeys);
        List<CombatantSkill> skills=[
            CombatantSkill.Create(ManaBreath,"Souffle de mana","Damage","AllEnemies","Damage",
                12,0,(tags.Contains(Fire(4))||tags.Contains(Thunder(4))||tags.Contains(Ice(4)))?10:7,tags:tags,category:"Magic",
                tacticalAreaShape:TacticalAreaShape.Map,emotionalRegister:"Neutral")
        ];
        if(tags.Contains(Fire(1)))
            skills.Add(CombatantSkill.Create(Burn,"Brûlure","Damage","SingleEnemy","Damage",
                8,0,12,tags:tags,category:"Magic",emotionalRegister:"Fire"));
        if(tags.Contains(Thunder(1)))
            skills.Add(CombatantSkill.Create(Lightning,"Foudre","Damage","SingleEnemy","Damage",
                8,0,12,tags:tags,category:"Magic",emotionalRegister:"Lightning"));
        skills.AddRange(IceSkills(tags));
        return skills;
    }

    public static bool Absorbs(Combatant actor,EmotionalType element) => element==EmotionalType.Fire && Has(actor,2);
    public static int BurningStacks(Combatant actor) => actor.StatusEffects.FirstOrDefault(e=>e.Key==CampaignStatusCatalog.BurningKey)?.Stacks??0;
    public static decimal OutgoingMultiplier(Combatant actor,Combatant? target) =>
        target!=null&&target.Side!=actor.Side&&Has(actor,5)&&BurningStacks(target)>0?1.10m:1m;
    public static bool AppliesBurn(Combatant actor,CombatantSkill skill,double roll) =>
        (skill.Key==Burn&&Has(actor,3)) || (skill.Key==ManaBreath&&Has(actor,4)&&roll<.10);
    public static int FrictionStacks(Combatant actor)=>actor.StatusEffects.FirstOrDefault(e=>e.Key==Friction)?.Stacks??0;
    public static bool IsLightningAttack(Combatant actor,CombatantSkill skill)=>
        skill.Key!=LightningDischarge && ElementalCombatRules.AttackElement(actor,skill)==EmotionalType.Lightning;
    public static decimal FrictionMultiplier(Combatant actor,CombatantSkill skill)=>
        IsLightningAttack(actor,skill)?1m+FrictionStacks(actor)*.02m:1m;
    public static void RegisterIncomingHit(TacticalCombat battle,Combatant target,Combatant attacker)
    {
        if(target.IsDefeated||target.Side==attacker.Side||!HasThunder(target,2))return;
        // The renewable charge has no arbitrary five-stack cap; it is spent as a unit.
        target.ReplaceStatusEffect(CombatStatusEffect.Create(Friction,"Friction",StatusEffectKind.StatModifier,
            battle.StatusClockFor(target.Id.Value),1,magnitude:2,stacks:FrictionStacks(target)+1,isPermanent:true,
            sourceCombatantId:target.Id.Value,sourceActionName:"Friction",sourceCasterName:target.DisplayName));
    }
    public static void ConsumeFriction(Combatant actor,CombatantSkill skill)
    {
        if(IsLightningAttack(actor,skill))actor.RemoveStatusEffect(Friction);
    }

    public static bool AppliesParalysis(Combatant actor,CombatantSkill skill,double roll)=>
        (skill.Key==Lightning&&HasThunder(actor,3)&&roll<.10)||
        (skill.Key==ManaBreath&&HasThunder(actor,4)&&roll<.05);
    public static void Paralyze(TacticalCombat battle,Combatant target,Combatant actor,CombatantSkill skill)
    {
        if(target.IsDefeated||target.StatusEffects.Any(e=>e.Key==CampaignStatusCatalog.ParalysisKey))return;
        target.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Paralysis,
            battle.StatusClockFor(target.Id.Value),actor.Id.Value,skill.DisplayName,actor.DisplayName));
    }
    // A hit on an unmarked unit begins a new two-turn window. A hit on a
    // marked unit consumes it instead of refreshing/recreating it.
    public static bool MarkOrConsume(TacticalCombat battle,Combatant target,Combatant actor)
    {
        if(target.IsDefeated||!HasThunder(actor,5))return false;
        if(target.StatusEffects.Any(e=>e.Key==LightningMark&&e.FirstStackSourceId==actor.Id.Value))
        {
            target.RemoveStatusEffect(LightningMark);
            return true;
        }
        target.ReplaceStatusEffect(CombatStatusEffect.Create(LightningMark,"Marque Éclair",
            StatusEffectKind.StatModifier,battle.StatusClockFor(target.Id.Value),2*CombatTime.TicksPerTurn+1,
            sourceCombatantId:actor.Id.Value,sourceActionName:"Éclair",sourceCasterName:actor.DisplayName));
        return false;
    }
    public static CombatantSkill DischargeSkill()=>CombatantSkill.Create(LightningDischarge,"Éclair",
        "Damage","SingleEnemy","Damage",0,0,4,category:"Magic",emotionalRegister:"Lightning");
    internal static void ExpireMarkAfterActivation(TacticalCombat battle,Combatant unit)
    {
        if(unit.StatusEffects.Any(e=>e.Key==LightningMark&&battle.StatusClockFor(unit.Id.Value)>=e.ExpiresAtTick-1))
            unit.RemoveStatusEffect(LightningMark);
    }
    public static string? Description(CombatantSkill skill) => skill.Key switch
    {
        ManaBreath => "Libère une vague de mana sur tous les ennemis, leur infligeant des dégâts magiques neutres."
            +(skill.Tags.Contains(Fire(4))?" Chaque ennemi touché a indépendamment 10 % de chances de subir Embrasement.":"")
            +(skill.Tags.Contains(Thunder(4))?" Chaque ennemi touché a indépendamment 5 % de chances de subir Paralysie.":"")
            +(skill.Tags.Contains(Ice(4))?" Les ennemis ralentis subissent 10 % de dégâts supplémentaires.":""),
        Burn => "Envoie une gerbe de flamme sur un ennemi."
            +(skill.Tags.Contains(Fire(3))?" Inflige également Embrasement.":""),
        Lightning => "Envoie une décharge électrique vers la cible."
            +(skill.Tags.Contains(Thunder(3))?" A 10 % de chances de paralyser la cible.":"")
            +(skill.Tags.Contains(Thunder(5))?" Pose une marque Éclair pendant 2 tours ; le prochain impact de Foudre la consume et inflige des dégâts électriques supplémentaires.":""),
        _=>IceDescription(skill)
    };
}
