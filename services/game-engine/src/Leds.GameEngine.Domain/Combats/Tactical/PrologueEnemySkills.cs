using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Typing;

namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Prologue-only entities. Their identity is unrelated to the Hall Watchers.</summary>
public static class PrologueEnemySkills
{
    public const string WatcherKey = "intro.veilleur", ParticleKey = "intro.particule", SalamanderKey = "intro.salamandre";
    public const string Disappear = "skill.intro.veilleur.disparition",
        DisappearStatus = "prologue.veilleur.disparition",
        Whisper = "skill.intro.particule.chuchotement",
        FlameBreath = "skill.intro.salamandre.gerbe-de-flamme",
        BurningAura = "talent.intro.salamandre.aura-brulante";
    public const int BurningAuraDamage = 4;
    public const string BurningAuraName = "Aura brûlante";

    public static bool IsDisappeared(Combatant unit) =>
        unit.SourceDefinitionKey == WatcherKey && unit.StatusEffects.Any(effect=>effect.Key==DisappearStatus);

    public static bool ConsumeDisappearance(Combatant unit)
    {
        if(!IsDisappeared(unit))return false;
        unit.RemoveStatusEffect(DisappearStatus);
        return true;
    }

    public static CombatantSkill Disappearance() => CombatantSkill.Create(
        Disappear,"Disparition","Buff","Self","Buff",0,0,0,
        tags:["visual:prologue-disparition"],
        statusEffects:[new(DisappearStatus,"Disparition",StatusEffectKind.StatModifier,1,CombatTime.TicksPerTurn,IsPermanent:true)],
        category:"Magic",tacticalRange:0,cooldown:2,emotionalRegister:"Neutral");

    public static CombatantSkill Whispering() => CombatantSkill.Create(
        Whisper,"Chuchotement","Damage","AllEnemies","Damage",0,0,5,
        tags:["visual:prologue-whisper"],category:"Magic",tacticalRange:99,
        tacticalAreaShape:TacticalAreaShape.Map,emotionalRegister:"Neutral");

    public static CombatantSkill FlameBreathing() => CombatantSkill.Create(
        FlameBreath,"Gerbe de flamme","Damage","AllEnemies","Damage",19,0,9,
        tags:["fire","visual:magic"],category:"Magic",tacticalRange:99,
        tacticalAreaShape:TacticalAreaShape.Map,cooldown:2,emotionalRegister:"Melancolie");

    public static Combatant Salamander() => Combatant.CreateEnemy(SalamanderKey,"Salamandre géante","Boss",280,
        skills:[FlameBreathing()],attackPower:9,defense:8,speed:7,focus:2,magicAttack:12,magicDefense:9,mana:140,
        naturalEmotionalType:EmotionalType.Melancolie,rarity:"Uncommon",authoredFinalStats:true,
        talentLoadout:new(1,1,false,"Salamandre",SideBattleRank.Middle,
            [new("Gerbe de flamme","Souffle une gerbe de flammes infligeant des dégâts de Feu à tous les adversaires.","Innate"),
             new(BurningAuraName,$"Au début de chacun de ses tours, inflige {BurningAuraDamage} dégâts à tous les adversaires vivants.","Branch")]));

    public static Combatant Watcher() => Combatant.CreateEnemy(WatcherKey,"Veilleur","Shadow",52,
        skills:[Disappearance()],attackPower:8,defense:3,speed:9,magicAttack:6,magicDefense:5,
        rarity:"Common",talentLoadout:new(0,0,false,null,SideBattleRank.Front,
            [new("Disparition","Absorbe la prochaine attaque directe qui le touche, puis réapparaît. Les dégâts périodiques restent possibles.","Innate")]));

    public static Combatant Particle() => Combatant.CreateEnemy(ParticleKey,"Particule","Disruptor",39,
        skills:[Whispering()],attackPower:5,defense:2,speed:11,magicAttack:7,magicDefense:4,
        rarity:"Common",talentLoadout:new(0,0,false,null,SideBattleRank.Middle,
            [new("Chuchotement","Une vibration magique inflige de légers dégâts à tous les adversaires.","Innate")]));
}
