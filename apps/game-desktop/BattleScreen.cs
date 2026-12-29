using Godot;

// Approved, single native combat screen. Stage is only the presentation context;
// all encounters, including training and scripted bosses, use TacticalCombat.
internal enum BattleStage { Training, Clearing, Hall, Palier, ProloguePreview, PrologueEncounter, GrottoEncounter, GrottoPreview, Marsh, MinaDream, AnnexEncounter }

internal static class BattleScreen
{
    internal const string ScenePath="res://SideBattle.tscn";

    internal static SideBattle CreatePreview(BattleStage stage,Leds.GameEngine.Domain.Runs.RunItem? herb=null)
    {
        if(stage is not (BattleStage.Training or BattleStage.Clearing))
            throw new ArgumentException("Seuls les ateliers et le duel de prévisualisation sont jetables.");
        var battle=Instantiate();
        battle.Configure(stage,null,null,herb);
        return battle;
    }

    // A real traversal supplies an existing, authoritative, persisted combat.
    // The screen never starts a disposable encounter as a campaign fallback.
    internal static SideBattle CreateForSession(IBattleSession session,BattleStage stage,string title)
    {
        ArgumentNullException.ThrowIfNull(session);
        if(session is not (NativeCampaignSession or SpatialBattleSession)||stage==BattleStage.Training)
            throw new ArgumentException("Une traversée exige une session de campagne et un décor de combat.");
        var battle=Instantiate();
        battle.Configure(stage,session,title);
        return battle;
    }

    // The scenario tutorial is an authored one-off encounter (not a fallback for
    // a persistent Palace battle). It must receive the actually collected herb.
    internal static void OpenClearingTutorial(SceneTree tree,Leds.GameEngine.Domain.Runs.RunItem herb)
    {
        ArgumentNullException.ThrowIfNull(herb);
        OpenPreview(tree,BattleStage.Clearing,herb);
    }

    internal static void OpenPreview(SceneTree tree,BattleStage stage,Leds.GameEngine.Domain.Runs.RunItem? herb=null)
    {
        var battle=CreatePreview(stage,herb);
        var status=tree.ChangeSceneToNode(battle);
        if(status!=Error.Ok)
        {
            battle.Free();
            throw new InvalidOperationException($"Impossible de charger le combat unique : {status}");
        }
    }

    internal static void OpenProloguePreview(SceneTree tree)
    {
        var battle=Instantiate();
        battle.Configure(BattleStage.ProloguePreview,PrologueFollyEncounter.Preview(),"Souterrains · Atelier du prologue");
        if(tree.ChangeSceneToNode(battle)!=Error.Ok){battle.Free();throw new InvalidOperationException("Impossible de lancer le combat du prologue.");}
    }

    // This is the live Folie encounter, not the disposable preview. The current
    // pending checkpoint is saved before replacing the exploration scene.
    internal static void OpenFolieEncounter(SceneTree tree,NativePrologueInventory inventory,NativePrologueSave.Snapshot checkpoint)
    {
        var transaction=FolieBattleTransaction.Begin(inventory,checkpoint);
        if(!NativePrologueSave.SuppressWrites&&!NativePrologueSave.Write(checkpoint))
            throw new InvalidOperationException("Impossible de sauvegarder la prochaine rencontre de la Folie.");
        var battle=Instantiate();
        battle.Configure(BattleStage.PrologueEncounter,transaction.Session,"Souterrains · La Folie");
        battle.Finished+=status=>
        {
            if(transaction.Finish(status) is {} completed)
            {
                NativeProfile.Inventory=transaction.Inventory;
                NativePrologueTravel.Pass(tree,completed);
            }
            else
            {
                // A failed attempt never overwrites the pre-combat checkpoint.
                // Continue from the title will replay the same pending encounter.
                NativeProfile.Resume=null;
                NativeProfile.NewPrologue=false;
                NativeProfile.ResumeCamp=false;
                NativeProfile.ArrivingFromClearing=false;
                var error=tree.ChangeSceneToFile(NativeProfile.MenuScene);
                if(error!=Error.Ok)throw new InvalidOperationException($"Retour au titre impossible : {error}");
            }
        };
        if(tree.ChangeSceneToNode(battle)!=Error.Ok){battle.Free();throw new InvalidOperationException("Impossible de lancer la rencontre de la Folie.");}
    }

    internal static void OpenAnnex(SceneTree tree,NativePrologueInventory inventory,NativePrologueSave.Snapshot checkpoint)
    {
        var tx=new AnnexBattleTransaction(inventory,checkpoint);
        if(!NativePrologueSave.SuppressWrites&&!NativePrologueSave.Write(checkpoint))
            throw new InvalidOperationException("Impossible de sauvegarder la rencontre d’annexe.");
        var battle=Instantiate();
        battle.Configure(BattleStage.AnnexEncounter,tx.Session,NativePrologueTravel.RoomName(checkpoint.Scene));
        battle.Finished+=status=>
        {
            if(tx.Finish(status) is {} completed)
            {
                NativeProfile.Inventory=tx.Inventory;NativePrologueTravel.Pass(tree,completed);
            }
            else
            {
                NativeProfile.Resume=null;NativeProfile.NewPrologue=false;NativeProfile.ResumeCamp=false;NativeProfile.ArrivingFromClearing=false;
                if(tree.ChangeSceneToFile(NativeProfile.MenuScene)!=Error.Ok)throw new InvalidOperationException("Retour au titre impossible.");
            }
        };
        if(tree.ChangeSceneToNode(battle)!=Error.Ok){battle.Free();throw new InvalidOperationException("Impossible de lancer la rencontre d’annexe.");}
    }

    internal static void OpenEmperorGhost(SceneTree tree,NativePrologueInventory live,NativePrologueSave.Snapshot checkpoint)
    {
        if(!live.RelicAvailable||live.RelicDefeated||checkpoint.Scene!="annexe-chambre-cachee"||!NativePrologueSave.Valid(checkpoint))
            throw new InvalidOperationException("Rencontre du Fantôme indisponible.");
        if(!NativePrologueSave.SuppressWrites&&!NativePrologueSave.Write(checkpoint))
            throw new InvalidOperationException("Sauvegarde avant le Fantôme impossible.");
        var inventory=NativePrologueInventory.Restore(checkpoint.Bag);
        var run=PrologueFollyEncounter.StartWithEnemies(checkpoint.Name??"Porteur",DateTimeOffset.UtcNow,inventory,NativePrologueInventory.RelicBattleReceipt,
            [Leds.GameEngine.Domain.Combats.Tactical.GhostEnemySkills.CreateGhost()]);
        var session=SideBattleSession.StartScenario(run,inventory);
        var battle=Instantiate();
        battle.Configure(BattleStage.AnnexEncounter,session,"Chambre retirée · Fantôme des vieilles guerres");
        bool ended=false;
        battle.Finished+=status=>
        {
            if(ended||session.View.Status!=status||status=="Active")throw new InvalidOperationException("Verdict du Fantôme invalide.");
            ended=true;
            if(status=="Completed")
            {
                inventory.RecordRelicVictory(session);
                var complete=checkpoint with{Bag=inventory.Export()};
                if(!NativePrologueSave.Valid(complete))throw new InvalidOperationException("Victoire du Fantôme non sauvegardable.");
                NativeProfile.Inventory=inventory;NativePrologueTravel.Pass(tree,complete);
            }
            else
            {
                NativeProfile.Resume=null;NativeProfile.NewPrologue=false;NativeProfile.ResumeCamp=false;
                NativeProfile.ArrivingFromClearing=false;
                if(tree.ChangeSceneToFile(NativeProfile.MenuScene)!=Error.Ok)throw new InvalidOperationException("Retour au titre impossible.");
            }
        };
        if(tree.ChangeSceneToNode(battle)!=Error.Ok){battle.Free();throw new InvalidOperationException("Impossible de lancer le Fantôme.");}
    }

    internal static void OpenGrotto(SceneTree tree,NativePrologueInventory inventory,NativePrologueSave.Snapshot? checkpoint)
    {
        GrottoBattleTransaction? transaction=checkpoint is null?null:GrottoBattleTransaction.Begin(inventory,checkpoint);
        if(checkpoint!=null&&!NativePrologueSave.SuppressWrites&&!NativePrologueSave.Write(checkpoint))
            throw new InvalidOperationException("Impossible de sauvegarder la rencontre de la salamandre.");
        var session=transaction?.Session??SideBattleSession.StartScenario(
            PrologueFollyEncounter.StartSalamander("Porteur",DateTimeOffset.UtcNow,inventory),inventory);
        var battle=Instantiate();
        battle.Configure(transaction==null?BattleStage.GrottoPreview:BattleStage.GrottoEncounter,session,"Grotte · Salamandre géante");
        battle.Finished+=status=>
        {
            if(transaction?.Finish(status) is {} completed)
            {
                NativeProfile.Inventory=transaction.Inventory;
                NativePrologueTravel.Pass(tree,completed);
            }
            else
            {
                NativeProfile.Resume=null;NativeProfile.NewPrologue=false;NativeProfile.ResumeCamp=false;
                NativeProfile.ArrivingFromClearing=false;
                var error=tree.ChangeSceneToFile(NativeProfile.MenuScene);
                if(error!=Error.Ok)throw new InvalidOperationException($"Retour au titre impossible : {error}");
            }
        };
        if(tree.ChangeSceneToNode(battle)!=Error.Ok){battle.Free();throw new InvalidOperationException("Impossible de lancer la rencontre de la salamandre.");}
    }

    internal static SideBattle CreateHunter(MarshEncounter encounter)
    {
        var battle=Instantiate();
        battle.Configure(BattleStage.Marsh,encounter.Session,"Marécage · Guette-vase");
        return battle;
    }

    internal static SideBattle CreateMinaDream(NativePrologueInventory inventory)
    {
        var battle=Instantiate();
        battle.Configure(BattleStage.MinaDream,new MinaDreamBattleSession(inventory),"Rêve de Mina");
        return battle;
    }

    private static SideBattle Instantiate()=>GD.Load<PackedScene>(ScenePath).Instantiate<SideBattle>();

    internal static void Verify()
    {
        var training=CreatePreview(BattleStage.Training);
        var clearing=CreatePreview(BattleStage.Clearing);
        try
        {
            if(training.SceneFilePath!=ScenePath||clearing.SceneFilePath!=ScenePath||training.IsClearing||!clearing.IsClearing)
                throw new Exception("Le duel et l'atelier doivent instancier la même scène de combat.");
            try{CreatePreview(BattleStage.Hall);throw new Exception("Une salle de campagne ne peut pas ouvrir un atelier de secours.");}
            catch(ArgumentException){}
        }
        finally{training.Free();clearing.Free();}
        GD.Print("SINGLE_BATTLE_SYSTEM_OK");
    }
}
