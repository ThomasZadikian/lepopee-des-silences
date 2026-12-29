using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.Player.Domain.Players;

internal static class CampDomainProof
{
    internal static void Run()
    {
        var stats = PlayerCharacterStatBlock.CreateDefaultPorteur();
        if (stats.MaxVitality != 100 || stats.AttackPower != 12) throw new InvalidOperationException("Profil Porteur");
        var types=ElementalCombatRules.LegacyTypes.ToArray();
        var aff=EmotionalAffinityMatrixSnapshot.Create("prototype",
            from a in types from b in types select new EmotionalAffinityRuleSnapshot(a,b,DamageEffectiveness.Neutral,1));
        var n=MapNode.Create(NodeEventType.Combat,20,"training.no-loot",0,0,[]);
        var room=Room.Create(0,RoomType.Threshold,"Neutral",bossProfile:null,nodes:[n]);
        var run=Leds.GameEngine.Domain.Runs.Run.StartNew(Guid.NewGuid(),"prototype",Room.InfiniteWayLayout,"prototype",room,
            DateTimeOffset.UtcNow,emotionalAffinityMatrix:aff,mode:RunMode.DeveloperCombatTraining,explorationMode:ExplorationMode.LegacyNode);
        run.SelectNode(n.Id.Value);
        var hero=Combatant.Create(CombatantId.New(),"player.self","Porteur",CombatantSide.Player,"Protagonist",
            100,100,0,0,0,0,attackPower:12,defense:5,speed:20);
        var foe=Combatant.CreateEnemy("enemy.smoke","Adversaire","Support",100,attackPower:5,speed:1);
        var combat=TacticalCombat.Create(CombatId.New(),run.Id,room.Id,n.Id,
            [(hero,new(SideBattleRank.Front,0))],[(foe,new(SideBattleRank.Front,0))],DateTime.UnixEpoch,emotionalAffinityMatrix:aff);
        run.StartTacticalCombat(combat);
        combat.MoveActiveCombatantToRank(SideBattleRank.Back);
        if (!combat.TurnStateOf(hero.Id.Value).HasActed) throw new InvalidOperationException("Action du Porteur");
        combat.AdvanceToNextCombatant();
        if(combat.ActiveCombatantId!=foe.Id.Value) throw new InvalidOperationException("Initiative");
        var snapshot=NativeRunCheckpoint.Encode(run);
        var loaded=NativeRunCheckpoint.Decode(snapshot);
        var resumed=loaded.RequireActiveTacticalCombat();
        if(loaded.Id!=run.Id||loaded.CurrentRoomId!=run.CurrentRoomId||resumed.Id!=combat.Id||
           resumed.ActiveCombatantId!=foe.Id.Value||resumed.CurrentTick!=combat.CurrentTick||
           !resumed.TurnStateOf(hero.Id.Value).Equals(combat.TurnStateOf(hero.Id.Value)))
            throw new InvalidOperationException("Reprise d’une traversée en combat");
        try{
            NativeRunCheckpoint.Decode("""{"Version":2,"Run":{}}"""u8);
            throw new InvalidOperationException("Version de sauvegarde non reconnue acceptée.");
        }catch(InvalidDataException){}
        Godot.GD.Print("RUN_CHECKPOINT_OK : sérialisation canonique, reprise du même combat et du même tour.");
    }
}
