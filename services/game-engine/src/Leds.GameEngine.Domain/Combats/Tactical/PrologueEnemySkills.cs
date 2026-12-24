using Leds.GameEngine.Domain.Combats.StatusEffects;

namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Prologue-only entities. Their identity is unrelated to the Hall Watchers.</summary>
public static class PrologueEnemySkills
{
    public const string WatcherKey = "intro.veilleur", ParticleKey = "intro.particule";
    public const string Disappear = "skill.intro.veilleur.disparition",
        DisappearStatus = "prologue.veilleur.disparition",
        Whisper = "skill.intro.particule.chuchotement";

    public static bool IsDisappeared(Combatant unit) =>
        unit.SourceDefinitionKey == WatcherKey && unit.StatusEffects.Any(effect=>effect.Key==DisappearStatus);

    public static CombatantSkill Disappearance() => CombatantSkill.Create(
        Disappear,"Disparition","Buff","Self","Buff",0,0,0,
        tags:["visual:prologue-disparition"],
        statusEffects:[new(DisappearStatus,"Disparition",StatusEffectKind.StatModifier,1,CombatTime.TicksPerTurn)],
        category:"Magic",tacticalRange:0,cooldown:2,emotionalRegister:"Neutral");

    public static CombatantSkill Whispering() => CombatantSkill.Create(
        Whisper,"Chuchotement","Damage","AllEnemies","Damage",0,0,5,
        tags:["visual:prologue-whisper"],category:"Magic",tacticalRange:99,
        tacticalAreaShape:TacticalAreaShape.Map,emotionalRegister:"Neutral");

    public static Combatant Watcher() => Combatant.CreateEnemy(WatcherKey,"Veilleur","Shadow",52,
        skills:[Disappearance()],attackPower:8,defense:3,speed:9,magicAttack:6,magicDefense:5,
        rarity:"Common",talentLoadout:new(0,0,false,null,SideBattleRank.Front,
            [new("Disparition","Ne subit aucun dégât d’une attaque directe durant un tour. Les dégâts périodiques restent possibles.","Innate")]));

    public static Combatant Particle() => Combatant.CreateEnemy(ParticleKey,"Particule","Disruptor",39,
        skills:[Whispering()],attackPower:5,defense:2,speed:11,magicAttack:7,magicDefense:4,
        rarity:"Common",talentLoadout:new(0,0,false,null,SideBattleRank.Middle,
            [new("Chuchotement","Une vibration magique inflige de légers dégâts à tous les adversaires.","Innate")]));
}
