namespace Leds.GameEngine.Domain.Combats.Tactical;
public sealed partial class TacticalCombat
{
    public bool CanSummonGhostSoldier(Combatant actor)=>_enemies.Contains(actor)&&!actor.IsDefeated&&actor.SourceDefinitionKey==GhostEnemySkills.Ghost
        &&OpenEnemySlots>0&&_enemies.Count(e=>!e.IsDefeated&&e.SourceDefinitionKey==GhostEnemySkills.Soldier)<2;
    public bool TrySummonGhostSoldier(Combatant actor,Combatant soldier)
    {
        if(!CanSummonGhostSoldier(actor)||soldier.Side!=CombatantSide.Enemy||soldier.SourceDefinitionKey!=GhostEnemySkills.Soldier)return false;
        var occupied=_enemies.Where(e=>!e.IsDefeated).Select(e=>PositionOf(e.Id.Value).Slot).ToHashSet();
        var slot=Enumerable.Range(0,EnemyLimit).First(i=>!occupied.Contains(i));
        _enemies.Add(soldier);_positions.Add(soldier.Id.Value,new(SideBattleRank.Front,slot));
        _activationCounts.Add(soldier.Id.Value,0);_lastActivationUsedMagic.Add(soldier.Id.Value,false);
        return true;
    }
}
