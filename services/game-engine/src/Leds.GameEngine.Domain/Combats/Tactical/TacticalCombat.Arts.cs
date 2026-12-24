namespace Leds.GameEngine.Domain.Combats.Tactical;

public sealed partial class TacticalCombat
{
    // Télékinésie is a forced, adjacent-rank displacement; not the ordinary
    // voluntary move command nor any of Mina's existing talent techniques.
    public IReadOnlyList<string> LegalTelekinesisDirections(Combatant target)
    {
        if(Status!=CombatStatus.Active||target.IsDefeated||!_enemies.Contains(target))return [];
        var rank=RankOf(target);
        List<string> directions=[];
        if(rank>SideBattleRank.Front&&!ButlerIsRankLocked(target))directions.Add(CombatArts.Advance);
        if(rank<SideBattleRank.Back)directions.Add(CombatArts.Repel);
        return directions;
    }

    public CounterGuardRankChange? Telekinesis(Combatant target,string direction)
    {
        if(!LegalTelekinesisDirections(target).Contains(direction,StringComparer.Ordinal))return null;
        return ChangeFormationRank(target,RankOf(target)+(direction==CombatArts.Advance?-1:1));
    }
}
