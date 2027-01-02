using Leds.GameEngine.Domain.Combats.StatusEffects;

namespace Leds.GameEngine.Domain.Combats.Tactical;

public static class MarshHunter
{
    public const string Key="noooluth.guette-vase", Warning="guette-vase.affut.", Open="guette-vase.gorge";
    public static Combatant Create()=>Combatant.CreateEnemy(Key,"Guette-vase","Bruiser",164,
        attackPower:16,defense:6,speed:9,magicDefense:5,rarity:"Common",authoredFinalStats:true,
        talentLoadout:new(0,0,false,null,SideBattleRank.Front,
            [new("Remous","Il vise le rang le plus peuplé. Quittez ce rang avant son prochain tour. Après le surgissement, même manqué, sa gorge reste exposée (−5 en défense physique) jusqu’au prochain affût.","Innate")]));

    public static SideBattleRank? Aim(Combatant actor)
    {
        foreach(var rank in Enum.GetValues<SideBattleRank>())
            if(actor.StatusEffects.Any(e=>e.Key==Warning+SideBattleRanks.WireName(rank)))return rank;
        return null;
    }
    public static void Signal(Combatant actor,SideBattleRank? rank,bool campaignBalance=false)
    {
        actor.RemoveStatusEffect(Open);
        foreach(var r in Enum.GetValues<SideBattleRank>())actor.RemoveStatusEffect(Warning+SideBattleRanks.WireName(r));
        string name=rank switch{SideBattleRank.Front=>"Avant",SideBattleRank.Middle=>"Milieu",_=>"Arrière"};
        actor.ApplyStatusEffect(CombatStatusEffect.Create(rank.HasValue?Warning+SideBattleRanks.WireName(rank.Value):Open,
            rank.HasValue?"Frappe annoncée · "+name:"Gorge exposée",StatusEffectKind.StatModifier,0,1,
            rank.HasValue?0:campaignBalance?-50:-5,stat:CombatStat.Defense,isPermanent:true));
    }
}
