using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Typing;

namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Fixed, authored optional encounter under the temple.</summary>
public static class GhostEnemySkills
{
    public const string Ghost="intro.fantome-guerres",Soldier="intro.allie-tombe",
        Curse="curse",Torment="skill.intro.fantome-guerres.tourment",Summon="skill.intro.fantome-guerres.invoquer",
        TrinketBehavior="emperor-trinket-perce-nuit";
    public static CombatantSkill TormentSkill()=>CombatantSkill.Create(Torment,"Tourment","Debuff","SingleEnemy","Debuff",5,0,0,
        tags:["visual:magic"],statusEffects:[new(Curse,"Malédiction",StatusEffectKind.DamageOverTime,3,5*CombatTime.TicksPerTurn,CombatTime.TicksPerTurn)],
        category:"Magic",tacticalRange:99,cooldown:2,emotionalRegister:"Darkness");
    public static CombatantSkill SummonSkill()=>CombatantSkill.Create(Summon,"Allié tombé au combat","Buff","Self","GhostSummon",8,0,0,
        tags:["visual:summon"],category:"Magic",tacticalRange:0,cooldown:3,emotionalRegister:"Darkness");
    public static Combatant CreateGhost()=>Combatant.CreateEnemy(Ghost,"Fantôme des vieilles guerres","Boss",140,
        skills:[TormentSkill(),SummonSkill()],mana:80,attackPower:13,defense:12,magicAttack:14,magicDefense:9,speed:15,focus:3,
        naturalEmotionalType:EmotionalType.Darkness,rarity:"Rare",authoredFinalStats:true,
        talentLoadout:new(1,1,false,"Allié tombé au combat",SideBattleRank.Middle,
          [new("Tourment","Malédiction : −10 % de vitesse et 3 dégâts magiques par tour durant 5 tours.","Innate"),
           new("Allié tombé au combat","Invoque un soldat possédant 35 % des statistiques du Fantôme, sans ses talents.","Branch")]));
    public static Combatant CreateSoldier()=>Combatant.CreateEnemy(Soldier,"Allié tombé au combat","Soldier",49,
        mana:28,attackPower:5,defense:4,magicAttack:5,magicDefense:3,speed:5,focus:1,
        naturalEmotionalType:EmotionalType.Darkness,rarity:"Common",authoredFinalStats:true);
    public static bool HasTrinket(ICombatContext combat,Combatant actor,CombatantSkill skill)
        =>skill.Key==PorteurInnate.Key&&actor.Side==CombatantSide.Player&&combat is TacticalCombat tactical&&tactical.HasEquipmentBehavior(actor.Id.Value,TrinketBehavior);
}
