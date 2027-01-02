using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.Player.Domain.Players;

internal static class CampDomainProof
{
    internal static bool EquivalentAfterWalking(NativePrologueInventory.Snapshot before,NativePrologueInventory.Snapshot after)
    {
        static bool Restored(int hp,int mp,int nextHp,int nextMp)
            =>hp==0?nextHp==0&&nextMp==mp:nextHp>=hp&&nextMp>=mp;
        if(!Restored(before.Vitality,before.Mana,after.Vitality,after.Mana))return false;
        var oldParty=before.Companions??[];var newParty=after.Companions??[];
        if(oldParty.Length!=newParty.Length||oldParty.Any(c=>!newParty.Any(n=>n.Key==c.Key&&Restored(c.Vitality,c.Mana,n.Vitality,n.Mana))))return false;
        // Keep ordinary strict equivalence everywhere except a physical route.
        return NativePrologueInventory.Equivalent(before with {Vitality=after.Vitality,Mana=after.Mana,
            Companions=after.Companions,WalkingRecoveryDistance=after.WalkingRecoveryDistance},after);
    }

    internal static void VerifyWalkingRecovery()
    {
        var initial=new NativePrologueInventory().Export();
        var bag=NativePrologueInventory.Restore(initial with {Vitality=10,Mana=10,
            Companions=initial.Companions!.Select(c=>c with {Vitality=c.Key=="mane"?0:10,Mana=10}).ToArray()});
        var step=EncounterDistance.DefaultUnits;
        bag.RecoverWalking(step-0.5f);
        if(bag.Vitality!=10||bag.Mana!=10)throw new InvalidOperationException("Pas incomplet : aucune récupération.");
        var saved=bag.Export();
        var json=System.Text.Json.JsonSerializer.Serialize(saved);
        bag=NativePrologueInventory.Restore(System.Text.Json.JsonSerializer.Deserialize<NativePrologueInventory.Snapshot>(json));
        if(NativePrologueInventory.Valid(saved with {WalkingRecoveryDistance=-1})||NativePrologueInventory.Valid(saved with {WalkingRecoveryDistance=step}))throw new InvalidOperationException("Reliquat de marche invalide accepté.");
        if(!NativePrologueInventory.Equivalent(saved,bag.Export()))throw new InvalidOperationException("Reste de pas non conservé.");
        bag.RecoverWalking(.5f);
        if(bag.Vitality!=11||bag.Mana!=11||bag.VitalityFor("mina")!=11||bag.ManaFor("thomas")!=11||
            bag.VitalityFor("mane")!=0||bag.ManaFor("mane")!=10)
            throw new InvalidOperationException("Récupération du groupe vivant, un PV et un PM par pas.");
        bag.RecoverWalking(step*2,NativePrologueInventory.ExplorationParty(1));
        if(bag.Vitality!=13||bag.Mana!=13||bag.VitalityFor("mina")!=11)
            throw new InvalidOperationException("Seuls les compagnons présents doivent récupérer.");
        var before=bag.Export();
        var start=new Godot.Vector2(10,10);
        var stopped=ExplorationMovement.MovePlayer(start,Godot.Vector2.Right,step,_=>false,bag);
        if(stopped!=start||!NativePrologueInventory.Equivalent(before,bag.Export()))
            throw new InvalidOperationException("Un déplacement bloqué ne doit rien restaurer.");
        var end=ExplorationMovement.MovePlayer(start,Godot.Vector2.Right,step,_=>true,bag);
        if(end.DistanceTo(start)<step-.01f||bag.Vitality!=14||bag.Mana!=14)
            throw new InvalidOperationException("Récupération au clavier.");
        var path=new Queue<Godot.Vector2>([end+Godot.Vector2.Right*15,end+new Godot.Vector2(15,15)]);
        ExplorationMovement.FollowPlayer(end,path,step,_=>true,out var traveled,bag);
        if(Math.Abs(traveled-step)>.01f||bag.Vitality!=15||bag.Mana!=15)
            throw new InvalidOperationException("Récupération sur une route au clic.");
        bag.RecoverWalking(100000);
        foreach(var key in new[]{"porteur","mina","thomas"})
            if(bag.VitalityFor(key)!=bag.MaxVitalityFor(key)||bag.ManaFor(key)!=bag.MaxManaFor(key))
                throw new InvalidOperationException("Récupération plafonnée aux maximums.");
        if(bag.Export().WalkingRecoveryDistance!=0)throw new InvalidOperationException("Aucune récupération en réserve.");
        Godot.GD.Print("EXPLORATION_WALK_RECOVERY_OK");
    }

    internal static void Run()
    {
        VerifyWalkingRecovery();
        ExplorationEndurance.Verify();
        var sprintBag=new NativePrologueInventory();
        var start=new Godot.Vector2(10,10);
        Godot.Input.ParseInputEvent(new Godot.InputEventKey{Keycode=Godot.Key.Shift,PhysicalKeycode=Godot.Key.Shift,Pressed=true});Godot.Input.FlushBufferedEvents();
        var ran=ExplorationMovement.MovePlayer(start,Godot.Vector2.Right,10,_=>true,sprintBag,dt:.1f);
        Godot.Input.ParseInputEvent(new Godot.InputEventKey{Keycode=Godot.Key.Shift,PhysicalKeycode=Godot.Key.Shift,Pressed=false});Godot.Input.FlushBufferedEvents();
        if(Math.Abs(ran.DistanceTo(start)-15)>.01||Math.Abs(sprintBag.Endurance-99)>.01)throw new InvalidOperationException("Maj doit appliquer la course réelle et consommer un point par dixième de seconde.");
        var sprintSave=sprintBag.Export();
        var resumedSprint=NativePrologueInventory.Restore(System.Text.Json.JsonSerializer.Deserialize<NativePrologueInventory.Snapshot>(System.Text.Json.JsonSerializer.Serialize(sprintSave)));
        if(!NativePrologueInventory.Equivalent(sprintSave,resumedSprint.Export())||Math.Abs(resumedSprint.Endurance-99)>.01)
            throw new InvalidOperationException("Endurance actuelle non conservée dans la sauvegarde.");
        var walked=ExplorationMovement.MovePlayer(ran,Godot.Vector2.Right,10,_=>true,resumedSprint,dt:.1f);
        if(Math.Abs(walked.DistanceTo(ran)-10)>.01||resumedSprint.Endurance!=resumedSprint.MaxEnduranceFor("porteur"))throw new InvalidOperationException("Marche et récupération après relâchement de Maj.");
        Godot.GD.Print("EXPLORATION_ENDURANCE_NATIVE_OK");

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
