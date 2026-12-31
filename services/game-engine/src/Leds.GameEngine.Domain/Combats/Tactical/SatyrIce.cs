using Leds.GameEngine.Domain.Combats.StatusEffects;

namespace Leds.GameEngine.Domain.Combats.Tactical;

public static partial class SatyrTalents
{
    public const string Stalactite="skill.satyr.stalactite", StalactiteFall="skill.satyr.stalactite-fall",
        IceTerrain="skill.satyr.ice-terrain", FrostArmor="skill.satyr.frost-armor", IceColossus="skill.satyr.ice-colossus",
        IceBurst="skill.satyr.ice-burst";
    public const string SuspendedIce="status.satyr.stalactite", FrostArmorStatus="status.satyr.frost-armor",
        ColossusStatus="status.satyr.colossus", ColossusTaunt="status.satyr.colossus-taunt",
        PendingIceBurst="status.satyr.ice-burst-pending";
    public static string Ice(int rank)=>FormattableString.Invariant($"satyr.ice.{rank}");
    public static bool HasIce(Combatant actor,int rank)=>IsSatyr(actor)&&actor.PermanentSkills.Any(s=>s.Key==ManaBreath&&s.Tags.Contains(Ice(rank)));
    public static bool IsIceSkill(string key)=>key is Stalactite or IceTerrain or FrostArmor or IceColossus;
    private static IEnumerable<CombatantSkill> IceSkills(IReadOnlyCollection<string> tags)
    {
        if(tags.Contains(Ice(1)))yield return CombatantSkill.Create(Stalactite,"Stalactite","Damage","SingleEnemy","SatyrStalactite",8,0,14,tags:tags,category:"Magic",emotionalRegister:"Ice");
        if(tags.Contains(Ice(2)))yield return CombatantSkill.Create(IceTerrain,"Terrain de glace","Debuff","AllEnemies","Debuff",7,0,0,tags:tags,category:"Magic",emotionalRegister:"Ice",cooldown:3,tacticalAreaShape:TacticalAreaShape.Map,statusEffects:[CampaignStatusCatalog.Slow]);
        if(tags.Contains(Ice(3)))yield return CombatantSkill.Create(FrostArmor,"Armure de givre","Buff","Self","SatyrFrostArmor",5,0,0,tags:tags,category:"Magic",emotionalRegister:"Ice",cooldown:5);
        if(tags.Contains(Ice(5)))yield return CombatantSkill.Create(IceColossus,"Colosse de glace","Buff","Self","SatyrColossus",8,0,0,tags:tags,category:"Magic",emotionalRegister:"Ice",cooldown:2);
    }
    public static CombatantSkill FallSkill()=>CombatantSkill.Create(StalactiteFall,"Stalactite","Damage","SingleEnemy","Damage",0,0,14,category:"Magic",emotionalRegister:"Ice");
    public static CombatantSkill BurstSkill()=>CombatantSkill.Create(IceBurst,"Colosse de glace","Damage","AllEnemies","Damage",0,0,0,category:"Magic",emotionalRegister:"Ice");
    public static decimal IceBreathMultiplier(Combatant actor,CombatantSkill skill,Combatant target)=>
        skill.Key==ManaBreath&&HasIce(actor,4)&&target.StatusEffects.Any(e=>e.Key==CampaignStatusCatalog.SlowKey)?1.10m:1m;
    public static void Suspend(TacticalCombat battle,Combatant actor,Combatant target)
    {
        // The caster's personal clock determines arrival; changes in target speed do not.
        target.ReplaceStatusEffect(CombatStatusEffect.Create(SuspendedIce,"Stalactite suspendue",StatusEffectKind.StatModifier,
            battle.StatusClockFor(target.Id.Value),1,magnitude:battle.StatusClockFor(actor.Id.Value)+CombatTime.TicksPerTurn,
            isPermanent:true,sourceCombatantId:actor.Id.Value,sourceActionName:"Stalactite",sourceCasterName:actor.DisplayName));
    }
    public static CombatStatusEffect? Effect(Combatant actor,string key)=>actor.StatusEffects.FirstOrDefault(e=>e.Key==key);
    public static void ConsumeSuspendedIce(Combatant actor)=>actor.RemoveStatusEffect(SuspendedIce);
    public static int ConsumeIceBurst(Combatant actor)
    {
        var damage=Effect(actor,PendingIceBurst)?.Magnitude??0;actor.RemoveStatusEffect(PendingIceBurst);return damage;
    }
    public static int ArmorDefensePercent(Combatant actor)=>Effect(actor,FrostArmorStatus)!=null?5:0;
    public static void ApplyArmor(TacticalCombat battle,Combatant actor)=>actor.ReplaceStatusEffect(CombatStatusEffect.Create(
        FrostArmorStatus,"Armure de givre",StatusEffectKind.StatModifier,battle.StatusClockFor(actor.Id.Value),5*CombatTime.TicksPerTurn+1,
        magnitude:5,sourceCombatantId:actor.Id.Value,sourceActionName:"Armure de givre",sourceCasterName:actor.DisplayName));
    internal static void PayArmor(TacticalCombat battle,Combatant actor)
    {
        if(Effect(actor,FrostArmorStatus)==null)return;
        var cost=Math.Max(1,(int)Math.Ceiling(actor.MaxMana*.01m));
        if(actor.Mana<cost)actor.RemoveStatusEffect(FrostArmorStatus);
        else actor.SpendMana(cost);
    }
    internal static void ExpireIceAfterActivation(TacticalCombat battle,Combatant actor)
    {
        var clock=battle.StatusClockFor(actor.Id.Value);
        foreach(var key in new[]{FrostArmorStatus,ColossusStatus,ColossusTaunt})
            if(Effect(actor,key) is {} e&&clock>=e.ExpiresAtTick-1)actor.RemoveStatusEffect(key);
    }
    public static void ApplyColossus(TacticalCombat battle,Combatant actor)
    {
        foreach(var key in new[]{ColossusStatus,ColossusTaunt})
            actor.ReplaceStatusEffect(CombatStatusEffect.Create(key,key==ColossusStatus?"Colosse de glace":"Provocation du colosse",StatusEffectKind.StatModifier,
                battle.StatusClockFor(actor.Id.Value),2*CombatTime.TicksPerTurn+1,stacks:key==ColossusStatus?5:1,
                sourceCombatantId:actor.Id.Value,sourceActionName:"Colosse de glace",sourceCasterName:actor.DisplayName));
    }
    public static int ColossusCharges(Combatant actor)=>Effect(actor,ColossusStatus)?.Stacks??0;
    public static bool Attracts(Combatant actor)=>!actor.IsDefeated&&Effect(actor,ColossusTaunt)!=null;
    public static int ReduceColossusDamage(Combatant actor,int amount)
    {
        var stacks=ColossusCharges(actor);
        return stacks==0||amount<=0?amount:Math.Max(1,(int)Math.Round(amount*(1m-stacks*.15m),MidpointRounding.AwayFromZero));
    }
    // Store actual lost guard + HP before rounding the single total by 50%.
    // Preserve the original expiry when a plate is spent.
    public static void ReceiveColossusDamage(Combatant actor,int actual)
    {
        if(actual<=0||Effect(actor,ColossusStatus) is not {} e)return;
        var stored=(int)Math.Min(int.MaxValue,(long)e.Magnitude+actual);
        actor.RemoveStatusEffect(ColossusStatus);
        if(e.Stacks==1)
        {
            if(!actor.IsDefeated)actor.ReplaceStatusEffect(CombatStatusEffect.Create(PendingIceBurst,"Colosse brisé",StatusEffectKind.StatModifier,0,1,
                magnitude:(int)Math.Round(stored*.50m,MidpointRounding.AwayFromZero),isPermanent:true,sourceCombatantId:actor.Id.Value));
        }
        else if(!actor.IsDefeated)actor.ReplaceStatusEffect(CombatStatusEffect.Rehydrate(e.Key,e.DisplayName,e.Kind,e.EmotionalType,e.Stat,
            stored,e.Stacks-1,0,int.MaxValue,e.ExpiresAtTick,stackOrigins:e.StackOrigins.Take(e.Stacks-1).ToArray()));
    }
    private static string? IceDescription(CombatantSkill skill)=>skill.Key switch
    {
        Stalactite=>"Crée une stalactite au-dessus de l’ennemi qui s’effondre sur lui au prochain tour de Satyr.",
        IceTerrain=>"Crée un terrain de glace sous tous les ennemis et leur inflige Ralentissement pendant 5 tours.",
        FrostArmor=>"Augmente les défenses physique et magique de Satyr de 5 % pendant 5 tours. Consomme 1 % des PM maximum à chaque tour.",
        IceColossus=>"Satyr rejoint le premier rang et attire les attaques pendant 2 tours. Cinq charges réduisent les dégâts subis de 15 % chacune. Chaque impact brise une charge et stocke 50 % des dégâts subis. Si la dernière charge est brisée, les dégâts stockés sont répartis entre les ennemis vivants.",
        _=>null
    };
}
