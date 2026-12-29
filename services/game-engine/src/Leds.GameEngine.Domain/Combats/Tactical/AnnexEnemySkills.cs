using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Typing;

namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Upper temple bestiary. All branches are mutually exclusive; the first rank unlocks one.</summary>
public static class AnnexEnemySkills
{
    public const string Porcelain="intro.porcelaire", Mue="intro.mue", Lithophage="intro.lithophage";
    public const string Mend="skill.intro.porcelaire.recollage", Shard="skill.intro.porcelaire.jet-porcelaine",
        Paste="skill.intro.porcelaire.colle-pateuse", Toxic="skill.intro.porcelaire.colle-toxique",
        Thread="skill.intro.mue.filaments", Silk="skill.intro.mue.fil-soie",
        Fork="skill.intro.mue.branche-filamentaire", Gold="skill.intro.mue.fil-dore",
        Stones="skill.intro.lithophage.jet-pierre", Tunnel="skill.intro.lithophage.tunnel",
        Emerge="skill.intro.lithophage.emergence";
    public const string Poison="poison", Slow="slow", PasteStatus="annex.colle-pateuse",
        StonePhysical="annex.armure-pierre.physique", StoneMagic="annex.armure-pierre.magique", Claw="annex.griffe-pierre",
        Burrow="annex.tunnel", TunnelReady="annex.tunnel.ready";
    public const string ClawName="Griffe de pierre";
    public static bool IsSpecies(string key)=>key is Porcelain or Mue or Lithophage;
    public static bool IsSkill(string key)=>key.StartsWith("skill.intro.porcelaire.",StringComparison.Ordinal)
        ||key.StartsWith("skill.intro.mue.",StringComparison.Ordinal)||key.StartsWith("skill.intro.lithophage.",StringComparison.Ordinal);

    public static SkillStatusEffectSpec PoisonSpec()=>new(Poison,"Poison",StatusEffectKind.DamageOverTime,7,
        5*CombatTime.TicksPerTurn,CombatTime.TicksPerTurn,MagnitudeIsPercentOfMax:true);
    public static SkillStatusEffectSpec SlowSpec()=>new(Slow,"Ralentissement",StatusEffectKind.StatModifier,-30,
        5*CombatTime.TicksPerTurn,Stat:CombatStat.Speed,MagnitudeIsPercentOfBaseStat:true);
    public static CombatStatusEffect CanonicalPoison(int clock,Guid? source=null,string? action=null,string? caster=null)=>CombatStatusEffect.Create(Poison,"Poison",StatusEffectKind.DamageOverTime,
        clock,5*CombatTime.TicksPerTurn,7,tickInterval:CombatTime.TicksPerTurn,isMagnitudePercentOfMax:true,sourceCombatantId:source,sourceActionName:action,sourceCasterName:caster);
    public static CombatStatusEffect CanonicalSlow(int clock)=>CombatStatusEffect.Create(Slow,"Ralentissement",StatusEffectKind.StatModifier,
        clock,5*CombatTime.TicksPerTurn,-30,stat:CombatStat.Speed,isMagnitudePercentOfBaseStat:true);
    public static bool IsCanonicalNonStacking(CombatStatusEffect effect)=>
        (effect.Key==Poison&&effect.IsMagnitudePercentOfMax)||(effect.Key==Slow&&effect.IsMagnitudePercentOfBaseStat)||effect.Key==PasteStatus;

    static CombatantSkill Heal(int branch)=>CombatantSkill.Create(branch==2?Paste:Mend,"Recollage","Heal","SingleAlly","Heal",6,0,15,
        tags:["visual:annex-recollage"],statusEffects:branch==2?[new(PasteStatus,"Colle pâteuse",StatusEffectKind.StatModifier,20,2*CombatTime.TicksPerTurn,
            Stat:CombatStat.Defense,MagnitudeIsPercentOfBaseStat:true)]:[],category:"Magic",basePowerIsPercentOfMaxVitality:true,tacticalRange:99,cooldown:2,emotionalRegister:"Memoire");
    static CombatantSkill PoisonCast()=>CombatantSkill.Create(Toxic,"Recollage toxique","Debuff","SingleEnemy","Debuff",6,0,0,
        tags:["visual:annex-poison"],statusEffects:[PoisonSpec()],category:"Magic",tacticalRange:99,cooldown:2,emotionalRegister:"Rupture");
    static CombatantSkill Damage(string key,string name,int power,int mana,string category,string visual,string register,int cooldown=0,
        IReadOnlyCollection<SkillStatusEffectSpec>? statuses=null)=>CombatantSkill.Create(key,name,"Damage","SingleEnemy","Damage",mana,0,power,
        tags:["visual:"+visual],statusEffects:statuses,category:category,tacticalRange:99,cooldown:cooldown,emotionalRegister:register);
    public static CombatantSkill Filaments(int branch)=>Damage(branch switch{1=>Silk,2=>Fork,3=>Gold,_=>Thread},"Filaments",6,5,"Magic",
        branch==3?"annex-fil-dore":"annex-filaments","Silence",1,[SlowSpec()]);
    public static CombatantSkill StoneThrow(int count)=>Damage(Stones,"Jet de pierre",checked(2*count),5,"Physical","annex-stones","Rupture",1);
    public static CombatantSkill Emerging()=>Damage(Emerge,"Tunnel · Surgissement",6,0,"Physical","annex-emerge","Rupture");
    static CombatantSkill TunnelSkill()=>CombatantSkill.Create(Tunnel,"Tunnel","Buff","Self","Buff",7,0,0,tags:["visual:annex-tunnel"],
        statusEffects:[new(Burrow,"Sous terre",StatusEffectKind.StatModifier,0,CombatTime.TicksPerTurn),
            new(TunnelReady,"Surgissement préparé",StatusEffectKind.StatModifier,0,1,IsPermanent:true)],
        category:"Physical",tacticalRange:0,cooldown:3,emotionalRegister:"Rupture");
    public static Combatant Create(string species,int branch=0,string rarity="Common")
    {
        if(branch is <0 or >3)throw new ArgumentOutOfRangeException(nameof(branch));
        var (name,archetype,hp,mp,atk,def,matk,mdef,speed,focus,register,rank,innate,branches)=species switch
        {
            Porcelain=>("Le Porcelaire","Support",95,45,9,5,4,7,8,1,EmotionalType.Memoire,SideBattleRank.Middle,
                new EnemyTalentEntry("Recollage","Rend 15 % des PV maximum à un allié ou à lui-même.","Innate"),
                new EnemyTalentEntry[]{new("Jet de porcelaine","8 puissance physique ; subit 50 % des dégâts réellement infligés.","Branch"),
                    new("Colle pâteuse","Recollage augmente aussi la défense physique de 20 % pendant deux tours.","Branch"),
                    new("Colle toxique","Remplace le soin par Poison : 7 % des PV maximum par tour durant cinq tours.","Branch")}),
            Mue=>("La Mue","Disruptor",89,55,4,9,8,3,12,2,EmotionalType.Silence,SideBattleRank.Middle,
                new EnemyTalentEntry("Filaments","6 puissance magique, Ralentissement : −30 % de vitesse durant cinq tours.","Innate"),
                new EnemyTalentEntry[]{new("Fil de soie","Filaments inflige 30 % de dégâts supplémentaires.","Branch"),
                    new("Branche filamentaire","Filaments touche un adversaire proche supplémentaire.","Branch"),
                    new("Fil doré","Rend au lanceur 75 % des dégâts infligés par Filaments.","Branch")}),
            Lithophage=>("Le Lithophage","Guard",135,68,4,12,5,9,6,0,EmotionalType.Rupture,SideBattleRank.Front,
                new EnemyTalentEntry("Armure de pierre","Chaque dégât subi augmente de 2 % la défense correspondante, cumulable.","Innate"),
                new EnemyTalentEntry[]{new("Jet de pierre","Consomme les pierres : 2 puissance physique par charge.","Branch"),
                    new(ClawName,"Remplace la défense par +2 % d’attaque physique par dégât reçu, cumulable.","Branch"),
                    new("Tunnel","Intouchable jusqu’au prochain tour ; surgit sous un adversaire et inflige 6 puissance physique.","Branch")}),
            _=>throw new ArgumentException("Espèce d’annexe inconnue.",nameof(species))
        };
        CombatantSkill[] skills=species switch
        {
            Porcelain when branch==3=>[PoisonCast()],
            Porcelain when branch==1=>[Heal(0),Damage(Shard,"Jet de porcelaine",8,5,"Physical","annex-shard","Rupture",1)],
            Porcelain=>[Heal(branch)],
            Mue=>[Filaments(branch)],
            Lithophage when branch==1=>[StoneThrow(1)],
            Lithophage when branch==3=>[TunnelSkill()],
            _=>[]
        };
        var entries=branch==0?new[]{innate}:new[]{innate,branches[branch-1]};
        return Combatant.CreateEnemy(species,name,archetype,hp,skills:skills,mana:mp,attackPower:atk,defense:def,magicAttack:matk,
            magicDefense:mdef,speed:speed,focus:focus,naturalEmotionalType:register,rarity:rarity,
            talentLoadout:new(1,branch==0?0:1,false,branch==0?null:branches[branch-1].Name,rank,entries));
    }

    public static bool IsBurrowed(Combatant actor)=>actor.SourceDefinitionKey==Lithophage&&actor.StatusEffects.Any(e=>e.Key==Burrow);
    public static bool IsIntangible(Combatant actor)=>IsBurrowed(actor)||PrologueEnemySkills.IsDisappeared(actor);
    public static bool MustEmerge(Combatant actor)=>actor.SourceDefinitionKey==Lithophage&&actor.StatusEffects.Any(e=>e.Key==TunnelReady);
    public static void LeaveTunnel(Combatant actor){actor.RemoveStatusEffect(Burrow);actor.RemoveStatusEffect(TunnelReady);}
    public static int StoneCount(Combatant actor)=>actor.StatusEffects.Where(e=>e.Key is StonePhysical or StoneMagic).Sum(e=>e.Magnitude/2);
    public static void SpendStones(Combatant actor){actor.RemoveStatusEffect(StonePhysical);actor.RemoveStatusEffect(StoneMagic);}
    public static void ReceiveDamage(Combatant actor,bool physical)
    {
        if(actor.IsDefeated||actor.SourceDefinitionKey!=Lithophage||IsBurrowed(actor))return;
        bool claw=actor.EnemyTalents?.BranchName==ClawName;
        var key=claw?Claw:physical?StonePhysical:StoneMagic;
        var stat=claw?CombatStat.AttackPower:physical?CombatStat.Defense:CombatStat.MagicDefense;
        int previous=actor.StatusEffects.FirstOrDefault(e=>e.Key==key)?.Magnitude??0;
        // Generic status effects cap stacks at five. This innate has no stated cap;
        // represent its count as an accumulating percentage in one durable status.
        int next=checked(previous+2);
        actor.ReplaceStatusEffect(CombatStatusEffect.Create(key,claw?ClawName:physical?"Armure de pierre · physique":"Armure de pierre · magique",
            StatusEffectKind.StatModifier,0,1,next,stat:stat,isMagnitudePercentOfBaseStat:true,isPermanent:true));
    }
}
