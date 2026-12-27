using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Common;

namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Authored dream opponent. The displayed statistics are final, not rarity-scaled a second time.</summary>
public static class MinaDreamEye
{
    public const string Key="story.mina.dream.eye", GazeKey="skill.story.eye.regard-infini", Illusion="story.eye.illusion-infinie";
    public const string Description="Plonge la cible dans une illusion infinie. Elle ne peut plus attaquer, se défendre, se déplacer ni fuir.";
    public static CombatantSkill Gaze()=>CombatantSkill.Create(GazeKey,"Regard infini","Debuff","SingleEnemy","Debuff",0,0,0,
        tags:["visual:regard-infini"],statusEffects:[new(Illusion,"Illusion infinie",StatusEffectKind.Stun,0,1,IsPermanent:true)],
        category:"Magic",tacticalRange:99,cooldown:6,emotionalRegister:"Silence");
    public static Combatant Create()=>Combatant.CreateEnemy(Key,"L’Œil","Boss",8500,
        [Gaze()],startingGuard:75,attackPower:145,defense:100,speed:140,focus:5,magicAttack:175,magicDefense:135,mana:2200,
        naturalEmotionalType:EmotionalType.Silence,rarity:"Legendary",authoredFinalStats:true,
        talentLoadout:new(14,14,true,"Talents de l’Œil",SideBattleRank.Middle,
            [new("Regard infini",Description,"Innate")],HeroicPoints:1));
}

public sealed partial class TacticalCombat
{
    private void EnsureMinaDream()
    {
        EnsureActive();
        if(_allies.Count!=1||_allies[0].SourceDefinitionKey!="character.mina"||_enemies.Count!=1||
           _enemies[0].SourceDefinitionKey!=MinaDreamEye.Key)
            throw new DomainException("Cette chorégraphie est réservée au rêve de Mina.");
    }
    // Scripted movement before initiative begins: no action/turn or resources are spent.
    public void StageMinaDreamRank(Combatant actor,SideBattleRank rank)
    {
        EnsureMinaDream();
        if(actor!=_allies[0]&&actor!=_enemies[0]||Math.Abs((int)RankOf(actor)-(int)rank)!=1)
            throw new DomainException("Déplacement narratif invalide.");
        ChangeFormationRank(actor,rank,voluntary:true);
    }
    public void ResolveMinaDreamGaze()
    {
        EnsureMinaDream();
        var eye=_enemies[0];var mina=_allies[0];var gaze=eye.Skills.Single(s=>s.Key==MinaDreamEye.GazeKey);
        if(ActiveCombatantId!=eye.Id.Value)throw new DomainException("Le regard doit venir de l’Œil.");
        mina.ApplyStatusEffect(CombatStatusEffect.Create(MinaDreamEye.Illusion,"Illusion infinie",StatusEffectKind.Stun,
            StatusClockFor(mina.Id.Value),1,isPermanent:true,sourceCombatantId:eye.Id.Value,sourceActionName:gaze.DisplayName,sourceCasterName:eye.DisplayName));
        MarkActiveCombatantActed(gaze);
        _activeIndex=-1;
        Status=CombatStatus.ScriptedDefeat;
    }
}
