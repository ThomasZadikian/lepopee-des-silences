using Leds.GameEngine.Domain.Combats.Typing;

namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Single numerical contract for the currently playable campaign. The previous
/// scale remains readable for archived fights; a campaign fight must never mix scales.</summary>
public static class CampaignCombatBalance
{
    public const int ReferenceDefense = 100, DefenseFloor = 50;
    public const int BasicDefenseStability = 200, BasicGuard = 50, AnalysisGuard = 50;
    public const int AuraPower = 2, GuardBypass = 100, GolemVitality = 1000, GolemGuard = 200, GolemDefense = 100, GolemReturnGuard = 150;
    public const int HeroBudget = 500, CommonEnemyBudget = 600;
    public static int Damage(int power,int attack,int defense)
        => power<=0||attack<=0?0:RoundCap(power*(attack/10m)*ReferenceDefense/Math.Max(DefenseFloor,defense));
    public static int Healing(int power,int magicAttack)=>power<=0||magicAttack<=0?0:RoundCap(power*magicAttack/10m);
    public static int BasicDamage(int attack,int defense)=>attack<=0?0:Math.Max(1,RoundCap(attack*(decimal)BasicDefenseStability/(BasicDefenseStability+Math.Max(0m,defense))));
    public static int RoundCap(decimal amount)=>(int)Math.Clamp(Math.Round(amount,MidpointRounding.AwayFromZero),0m,(decimal)int.MaxValue);

    // The Porteur channels his spells through the stronger current attack stat.
    // Basic attacks stay physical; pure healing retains its healing formula.
    private static bool IsAdaptivePorteurSpell(Combatant actor,CombatantSkill skill)
        => !TacticalBasicAttack.IsAnyBasicKey(skill.Key) && actor.Side==CombatantSide.Player
            && actor.SourceDefinitionKey is "character.player.self" or "player.self" or "archetype.porteur";
    public static bool UsesMagicForDamage(Combatant actor,CombatantSkill skill)
        => IsAdaptivePorteurSpell(actor,skill) ? actor.EffectiveMagicAttack>actor.EffectiveAttackPower
            : string.Equals(skill.Category,"Magic",StringComparison.OrdinalIgnoreCase);
    public static CombatantSkill DamageForm(Combatant actor,CombatantSkill skill)
    {
        if(!IsAdaptivePorteurSpell(actor,skill))return skill;
        var category=UsesMagicForDamage(actor,skill)?"Magic":"Physical";
        return skill.Category==category?skill:skill.WithCategory(category);
    }
    public static int AttackStat(Combatant actor,CombatantSkill skill)=>UsesMagicForDamage(actor,skill)?actor.EffectiveMagicAttack:actor.EffectiveAttackPower;
    public static int DefenseStat(Combatant actor,CombatantSkill skill,Combatant target)=>UsesMagicForDamage(actor,skill)?target.EffectiveMagicDefense:target.EffectiveDefense;

    public static int RarityBudget(string rarity)=>rarity.ToLowerInvariant() switch
    {
        "uncommon"=>800,"rare"=>950,"epic"=>1100,"legendary"=>1250,"chromatic"=>1500,_=>600
    };
    // Level 1 = only the innate ability. Enemies advance on a separate,
    // deliberately non-linear curve; heroes stay at +10% per invested point.
    // The currently authored ordinary enemy branches end at five points.
    public static int EnemyTalentBonusPercent(int points)=>points switch
    {
        <=0=>0,1=>10,2=>40,3=>80,4=>120,_=>160
    };
    public static decimal EnemyFactor(string rarity,int level)
        =>RarityBudget(rarity)/600m*(1m+EnemyTalentBonusPercent(Math.Max(0,level-1))/100m);
    public static decimal HeroFactor(int talentPoints)=>1m+.10m*Math.Max(0,talentPoints);
    public static int Scale(int stat,decimal factor)=>RoundCap(stat*factor);
    // Largest remainder ensures the displayed five-stat total matches the rounded budget.
    public static int[] Allocate(int[] baseStats,decimal factor)
    {
        var exact=baseStats.Select(s=>s*factor).ToArray();
        var values=exact.Select(v=>(int)Math.Floor(v)).ToArray();
        var remainder=RoundCap(exact.Sum())-values.Sum();
        foreach(var i in Enumerable.Range(0,values.Length).OrderByDescending(i=>exact[i]-values[i]).ThenBy(i=>i).Take(remainder))values[i]++;
        return values;
    }

    /// <summary>Calibrate the descriptor once, keeping identity, targeting, cooldown, effects,
    /// category, and tags. Called for every playable kit and automatically reconstructed cast.</summary>
    public static CombatantSkill Skill(CombatantSkill s)
    {
        var (mana,power)=s.Key switch
        {
            PorteurInnate.Key => (63,12),
            PorteurFireTalents.Gerbes=>(75,10),PorteurFireTalents.Veille=>(90,0),
            PorteurEarthTalents.Wall=>(85,0),PorteurEarthTalents.Crust=>(63,0),
            PorteurWindTalents.Slash=>(63,14),PorteurWindTalents.Haste=>(40,0),PorteurWindTalents.Tailwind=>(95,5),
            SatyrTalents.ManaBreath=>(67,s.Tags.Any(t=>t==SatyrTalents.Fire(4)||t==SatyrTalents.Thunder(4)||t==SatyrTalents.Ice(4))?12:10),
            SatyrTalents.Burn=>(63,14),SatyrTalents.Lightning=>(63,14),SatyrTalents.Stalactite=>(67,18),
            SatyrTalents.StalactiteFall=>(0,18),SatyrTalents.IceTerrain=>(50,0),SatyrTalents.FrostArmor=>(30,0),SatyrTalents.IceColossus=>(55,0),
            MinaCombatKit.StandProud=>(57,14),MinaEarthTalents.Rengorgement=>(53,10),MinaEarthTalents.Strike=>(61,9),MinaEarthTalents.Golem=>(82,0),
            MinaWindTalents.Whirlwind=>(s.Tags.Contains(MinaWindTalents.Wind(4))?77:65,s.Tags.Contains(MinaWindTalents.Wind(4))?6:10),
            MinaDarkTalents.MarkSkill=>(90,4),MinaDarkTalents.VowsSkill=>(77,0),
            HizumiLightTalents.Prayer=>(47,12),HizumiLightTalents.Halo=>(60,10),HizumiWaterTalents.Shield=>(35,14),
            HizumiWaterTalents.Serenity=>(37,0),HizumiWaterTalents.Wave=>(68,10),
            "skill.wolf.bite"=>(18,8),PrologueEnemySkills.Disappear=>(55,0),PrologueEnemySkills.Whisper=>(115,5),PrologueEnemySkills.FlameBreath=>(80,9),
            AnnexEnemySkills.Mend or AnnexEnemySkills.Paste or AnnexEnemySkills.Toxic=>(65,s.BasePower),
            AnnexEnemySkills.Shard=>(65,10),AnnexEnemySkills.Thread or AnnexEnemySkills.Silk or AnnexEnemySkills.Fork or AnnexEnemySkills.Gold=>(80,6),
            AnnexEnemySkills.Stones=>(55,s.BasePower),AnnexEnemySkills.Tunnel=>(55,0),
            GhostEnemySkills.Torment=>(35,0),GhostEnemySkills.Summon=>(50,0),
            _=>(s.ManaCost,s.BasePower)
        };
        if(mana==s.ManaCost&&power==s.BasePower)return s;
        return CombatantSkill.Create(s.Key,s.DisplayName,s.SkillType,s.TargetingType,s.EffectType,mana,s.ChargeCost,power,
            s.Tags,s.StatusEffects,s.Category,s.BasePowerIsPercentOfMaxVitality,s.TacticalRange,s.TacticalAreaShape,s.RequiresLineOfSight,s.Cooldown,s.IsUltimate,s.EmotionalRegister);
    }
    private sealed record EnemySheet(int PV,int PM,int Attack,int Defense,int MagicAttack,int MagicDefense,int Speed,int Focus,int Guard=0);
    private static readonly IReadOnlyDictionary<string,EnemySheet> Sheets=new Dictionary<string,EnemySheet>
    {
        [CampaignEnemyCatalog.Wolf]=new(1000,80,190,95,120,115,80,2,20),
        [AnnexEnemySkills.Porcelain]=new(750,300,105,85,195,122,93,3),
        [AnnexEnemySkills.Mue]=new(950,350,110,110,120,120,140,2),
        [AnnexEnemySkills.Lithophage]=new(1250,250,100,205,95,140,60,2),
        [PrologueEnemySkills.WatcherKey]=new(800,250,115,125,135,136,89,4),
        [PrologueEnemySkills.ParticleKey]=new(730,500,105,105,175,95,120,1),
        [PrologueEnemySkills.SalamanderKey]=new(900,350,100,160,140,101,99,3),
        [GhostEnemySkills.Ghost]=new(1050,150,160,150,95,93,102,3),
        [MarshHunter.Key]=new(1200,0,190,100,75,105,130,2)
    };
    public static bool HasAuthoredEnemySheet(string key)=>Sheets.ContainsKey(key);
    public static Combatant Enemy(Combatant template)
    {
        if(!Sheets.TryGetValue(template.SourceDefinitionKey,out var s))return template;
        var rarity=template.SourceDefinitionKey is PrologueEnemySkills.SalamanderKey or GhostEnemySkills.Ghost?"Uncommon":template.Rarity??"Common";
        var factor=EnemyFactor(rarity,template.EnemyTalents?.Progression.Level??1);
        var values=Allocate([s.Attack,s.Defense,s.MagicAttack,s.MagicDefense,s.Speed],factor);
        var talents=template.EnemyTalents is {} t?t with {Entries=t.Entries.Select(entry=>entry.Name switch {PrologueEnemySkills.BurningAuraName=>entry with {Detail="Au début de chaque tour, inflige des dégâts magiques Feu de puissance 2 à tous les adversaires."},"Jet de porcelaine"=>entry with {Detail="10 puissance physique ; subit 50 % des dégâts réellement infligés."},"Remous"=>entry with {Detail=entry.Detail.Replace("−5 en défense physique","−50 en défense physique")},_=>entry}).ToArray()}:null;
        var enemy=Combatant.CreateEnemy(template.SourceDefinitionKey,template.DisplayName,template.Archetype,Scale(s.PV,factor),
            template.PermanentSkills.Select(Skill).ToArray(),startingGuard:s.Guard,attackPower:values[0],defense:values[1],speed:values[4],
            focus:s.Focus,magicAttack:values[2],magicDefense:values[3],mana:Scale(s.PM,factor),naturalEmotionalType:template.NaturalEmotionalType,
            rarity:rarity,talentLoadout:talents,authoredFinalStats:true);
        if(template.SourceDefinitionKey==CampaignEnemyCatalog.Wolf)
        {
            enemy.ApplyEquipmentCombatModifiers(100,0,0);
            enemy.ApplyVitalityDamage(enemy.MaxVitality-Scale(enemy.MaxVitality,.60m));
        }
        return enemy;
    }
    public static Combatant GhostSoldier(Combatant ghost)
    {
        int Share(int n)=>Scale(n,.35m);
        return Combatant.CreateEnemy(GhostEnemySkills.Soldier,"Allié tombé au combat","Soldier",Math.Max(1,Share(ghost.MaxVitality)),
            mana:Share(ghost.MaxMana),attackPower:Share(ghost.EffectiveAttackPower),defense:Share(ghost.EffectiveDefense),
            magicAttack:Share(ghost.EffectiveMagicAttack),magicDefense:Share(ghost.EffectiveMagicDefense),speed:Math.Max(1,Share(ghost.EffectiveSpeed)),
            focus:Share(ghost.EffectiveFocus),naturalEmotionalType:EmotionalType.Darkness,rarity:"Common",authoredFinalStats:true);
    }
}
