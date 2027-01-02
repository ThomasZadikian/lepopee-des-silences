using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.EnemyTurns.Bossing;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.SharedBuildingBlocks.Time;
using Order=SideBattleSession.Order;

// One native command dispatch: preview and persisted campaign share exactly the
// application handlers. Only storage and outcome resolution differ (training
// cannot award real loot). Neither transport implements its own combat rules.
internal static class BattleCommandRouter
{
    internal static TacticalEnemyTurnDriver CreateEnemyDriver(CombatSkillEffectResolver resolver,IClock clock,
        Func<TacticalCombat,Combatant,SideBattleRank?>? scriptedMove=null)=>
        new(resolver,clock,typeof(IBossBehavior).Assembly.GetTypes()
            .Where(t=>!t.IsAbstract&&typeof(IBossBehavior).IsAssignableFrom(t)&&t.GetConstructor(Type.EmptyTypes)!=null
                && !typeof(Leds.GameEngine.Application.Combats.EnemyTurns.Bossing.Canon.CanonBossBehaviorBase).IsAssignableFrom(t))
            .Select(t=>(IBossBehavior)Activator.CreateInstance(t)!),scriptedMove);

    internal static Task<TacticalCombatResponse> Send(Run run,Order order,IRunRepository runs,
        IRewardOfferRepository rewards,IClock clock,CombatSkillEffectResolver resolver,
        ITacticalEnemyTurnDriver enemyTurns,ICombatResolutionService outcome,CancellationToken ct)
    {
        Guid id=run.Id.Value;
        return order.Key switch
        {
            "pass"=>new EndTacticalTurnCommandHandler(runs,enemyTurns,outcome,rewards,clock).Handle(new(id,order.Actor),ct),
            "move"=>new MoveSideBattleRankCommandHandler(runs,enemyTurns,outcome,rewards,clock).Handle(new(id,order.Rank!,order.Actor),ct),
            "flee"=>new FleeSideBattleCommandHandler(runs,clock).Handle(new(id,order.Actor),ct),
            "counter"=>new ArmCounterGuardCommandHandler(runs,enemyTurns,outcome,rewards,clock).Handle(new(id,run.PlayerId,order.Actor,order.Target,order.Rank),ct),
            "item"=>new UseTacticalItemCommandHandler(runs,outcome,rewards,clock,resolver,enemyTurns).Handle(new(id,order.Item!.Value,order.Target,order.Actor),ct),
            _=>new UseTacticalSkillCommandHandler(runs,resolver,outcome,rewards,clock,enemyTurns).Handle(new(id,order.Key,order.Target,order.Confirm,order.Actor,order.Register),ct)
        };
    }
}
