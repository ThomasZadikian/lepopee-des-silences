using System.Collections.ObjectModel;

namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Definition keys for the currently playable authored native
/// campaign. Construction stays in domain factories so custom behaviors,
/// affinities, talent progression and effect resolution are not reimplemented.
/// XP metadata and spawn routing have one authoritative lookup.</summary>
public static class CampaignEnemyCatalog
{
    public const string Wolf="intro.wolf";
    public const int StartingWolfVitality=600;
    public enum ExperienceMode { Scaled,Fixed,Scripted }
    public sealed class Definition
    {
        public string Key{get;}
        public ExperienceMode Experience{get;}
        public int BaseExperience{get;}
        public bool Variants{get;}
        internal Func<int,string?,Combatant> Factory{get;}
        internal Definition(string key,ExperienceMode mode,int amount,bool variants,Func<int,string?,Combatant> factory)
        { Key=key;Experience=mode;BaseExperience=amount;Variants=variants;Factory=factory; }
    }
    static Definition Fixed(string key,int amount,Func<Combatant> factory,ExperienceMode mode=ExperienceMode.Fixed)
        =>new(key,mode,amount,false,(_,_)=>factory());
    static Definition Annex(string key,int amount)=>new(key,ExperienceMode.Scaled,amount,true,(branch,rarity)=>AnnexEnemySkills.Create(key,branch,rarity??"Common"));
    public static IReadOnlyList<Definition> All{get;}=Array.AsReadOnly(new[]
    {
        Fixed(Wolf,30,CreateWolf,ExperienceMode.Scaled),
        Fixed(PrologueEnemySkills.WatcherKey,35,PrologueEnemySkills.Watcher,ExperienceMode.Scaled),
        Fixed(PrologueEnemySkills.ParticleKey,25,PrologueEnemySkills.Particle,ExperienceMode.Scaled),
        Annex(AnnexEnemySkills.Porcelain,35),
        Annex(AnnexEnemySkills.Mue,35),
        Annex(AnnexEnemySkills.Lithophage,45),
        Fixed(PrologueEnemySkills.SalamanderKey,200,PrologueEnemySkills.Salamander,ExperienceMode.Scaled),
        Fixed(GhostEnemySkills.Ghost,75,GhostEnemySkills.CreateGhost),
        Fixed(GhostEnemySkills.Soldier,0,GhostEnemySkills.CreateSoldier),
        Fixed(MarshHunter.Key,65,MarshHunter.Create,ExperienceMode.Scaled),
        Fixed(MinaDreamEye.Key,0,MinaDreamEye.Create,ExperienceMode.Scripted)
    });
    static readonly IReadOnlyDictionary<string,Definition> byKey=All.ToDictionary(d=>d.Key,StringComparer.Ordinal);
    public static IReadOnlyDictionary<string,int> ScaledExperience{get;}=new ReadOnlyDictionary<string,int>(
        All.Where(d=>d.Experience==ExperienceMode.Scaled).ToDictionary(d=>d.Key,d=>d.BaseExperience,StringComparer.Ordinal));
    public static bool TryFixedExperience(string key,out int amount)
    {
        if(byKey.TryGetValue(key,out var definition)&&definition.Experience==ExperienceMode.Fixed){amount=definition.BaseExperience;return true;}
        amount=0;return false;
    }
    public static Definition? Find(string key)=>byKey.GetValueOrDefault(key);

    public static Combatant Spawn(string key,int branch=0,string? rarity=null)
    {
        if(!byKey.TryGetValue(key,out var definition))throw new ArgumentException("Espèce de campagne inconnue : "+key,nameof(key));
        if(!definition.Variants&&(branch!=0||rarity!=null))throw new ArgumentException("Cette rencontre possède une fiche fixe : "+key);
        var enemy=key==GhostEnemySkills.Soldier?CampaignCombatBalance.GhostSoldier(Spawn(GhostEnemySkills.Ghost)):CampaignCombatBalance.Enemy(definition.Factory(branch,rarity));
        if(enemy.SourceDefinitionKey!=key)throw new InvalidOperationException("Identifiant de combattant incohérent : "+key);
        return enemy;
    }

    static Combatant CreateWolf()
    {
        var bite=CombatantSkill.Create("skill.wolf.bite","Morsure","Damage","SingleEnemy","Damage",
            0,0,10,tags:["melee","visual:claw"],category:"Physical",tacticalRange:1,emotionalRegister:"Neutral");
        var wolf=Combatant.CreateEnemy(Wolf,"Loup blessé","Guard",maxVitality:100,skills:[bite],startingGuard:20,
            attackPower:16,defense:1,speed:8,mana:8,rarity:"Common",
            talentLoadout:new EnemyTalentLoadout(0,0,false,null,SideBattleRank.Front,
                [new EnemyTalentEntry("Morsure","Inflige des dégâts physiques à un ennemi au corps à corps.","Innate")]));
        // Authored tutorial conditions; no other enemy receives these changes.
        wolf.ApplyEquipmentCombatModifiers(100,0,0);
        wolf.ApplyVitalityDamage(wolf.MaxVitality-60);
        return wolf;
    }
}
