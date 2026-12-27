using Godot;

public partial class TempleFolie
{
    float distanceSinceSave;

    bool TryCheckpoint()
    {
        if(!connected)return true;
        var checkpoint=NativePrologueTravel.Destination("folie",foot,4,campArrival);
        if(NativePrologueSave.SuppressWrites)return NativePrologueSave.Valid(checkpoint);
        if(NativePrologueSave.Write(checkpoint)){distanceSinceSave=0;return true;}
        GD.PushWarning("Impossible d’enregistrer la traversée de la Folie.");
        return false;
    }

    void SaveFolie()
    {
        if(!connected||arriving||arrivalDialogue.Active||transitioning||encounterOpening||inventory.FolieEncounters.Pending)return;
        TryCheckpoint();
    }

    void ReturnToLentilles()
    {
        if(!connected||arriving||arrivalDialogue.Active||transitioning||encounterOpening||inventory.FolieEncounters.Pending||!ExplorationPassageSequence.InReach(foot,entrance,scenery.Grid))return;
        transitioning=true;path.Clear();pendingFind=null;arts.CancelContext();if(veil.Active)veil.Toggle();
        CallDeferred(nameof(PassToLentilles));
    }

    void PassToLentilles()=>NativePrologueTravel.Pass(GetTree(),
        NativePrologueTravel.Destination("lentilles",NativePrologueTravel.LentillesFolieReturn,4,campArrival),FolieLeg(foot,entrance));

    void EnterGrotto()
    {
        if(!connected||arriving||arrivalDialogue.Active||transitioning||encounterOpening||inventory.FolieEncounters.Pending||!ExplorationPassageSequence.InReach(foot,exit,scenery.Grid))return;
        transitioning=true;path.Clear();pendingFind=null;arts.CancelContext();if(veil.Active)veil.Toggle();
        CallDeferred(nameof(PassToGrotto));
    }
    void PassToGrotto()
    {
        if(NativePrologueTravel.Stage(GetTree())=="grotto-proof-reentry")NativePrologueTravel.UpdateProofBag(GetTree());
        NativePrologueTravel.Pass(GetTree(),
            NativePrologueTravel.Destination("grotte",inventory.Grotto.Presented?NativePrologueTravel.GrottoReentry:NativePrologueTravel.GrottoEntrance,4,campArrival),FolieLeg(foot,exit));
    }

    void BeginEncounter()
    {
        if(!connected||FlowProof||!inventory.FolieEncounters.Pending||encounterOpening||transitioning)return;
        // Exact pending intent remains in the inventory if storage is unavailable or
        // the process exits; the same formation is launched when the save is resumed.
        path.Clear();pendingFind=null;arts.CancelContext();if(veil.Active)veil.Toggle();
        encounterOpening=true;battleSaveFailed=false;
        CallDeferred(nameof(OpenEncounter));
    }

    void OpenEncounter()
    {
        try
        {
            if(!TryCheckpoint())
            {
                encounterOpening=false;battleSaveFailed=true;Layout(0,0);return;
            }
            var checkpoint=NativePrologueTravel.Destination("folie",foot,4,campArrival);
            if(EncounterProof)
            {
                NativePrologueTravel.VerifyCheckpoint(checkpoint);
                GetTree().Root.SetMeta("folie_proof_battle_x",foot.X);
                GetTree().Root.SetMeta("folie_proof_battle_y",foot.Y);
                NativePrologueTravel.SetStage(GetTree(),"folie-proof-combat");
                GD.Print($"FOLIE_REAL_MOVEMENT_ENCOUNTER_OK : {foot} · {inventory.FolieEncounters.Distance:F2} unités · formation {inventory.FolieEncounters.Formation}");
            }
            BattleScreen.OpenFolieEncounter(GetTree(),inventory,checkpoint);
        }
        catch(Exception ex)
        {
            encounterOpening=false;battleSaveFailed=true;Layout(0,0);
            GD.PushError("Rencontre Folie : "+ex);
            if(EncounterProof)GetTree().Quit(1);
        }
    }

    void VerifyGrottoPassage()
    {
        try
        {
            string stage=NativePrologueTravel.Stage(GetTree());
            if(stage=="grotto-proof-folie")
            {
                Go(exit);for(int i=0;i<100&&!transitioning;i++)Tick(.05f,false);
                if(!transitioning)throw new Exception("Le seuil oriental de la Folie doit mener à la grotte.");
                GD.Print("GROTTO_FOLIE_EXIT_OK : traversée réelle du passage oriental.");
            }
            else if(stage=="grotto-proof-return-folie")
            {
                if(foot!=NativePrologueTravel.FolieGrottoReturn||!inventory.Grotto.Resolved||!inventory.Grotto.AftermathComplete||!inventory.Grotto.RunesAnalyzed||
                    inventory.FolieEncounters.Pending)throw new Exception("Retour de la grotte invalide.");
                NativePrologueTravel.VerifyCheckpoint(NativePrologueTravel.Destination("folie",foot,4,campArrival));
                NativePrologueTravel.SetStage(GetTree(),"grotto-proof-reentry");
                // Real movement from the last safe edge of the doorway, with
                // the encounter counter one unit short of its next combat.
                var routeToExit=scenery.Grid.Path(foot,exit);
                var edge=routeToExit.Last(p=>p.DistanceTo(exit)>26);
                foot=exit.MoveToward(edge,24);
                if(!scenery.Grid.Can(foot))throw new Exception("Appui de vérification devant la porte invalide.");
                var meter=inventory.FolieEncounters;
                float remaining=meter.ThresholdSteps*FolieEncounterMeter.UnitsPerStep-meter.Distance-1;
                if(remaining>0)meter.ObserveMovement(remaining);
                var prior=meter.Export();
                Go(exit);for(int i=0;i<200&&!transitioning&&!encounterOpening;i++)Tick(.05f,false);
                if(!transitioning||encounterOpening||meter.Pending||meter.Export()!=prior)
                    throw new Exception("Le seuil physique ne doit pas déclencher une rencontre concurrente.");
                GD.Print("FOLIE_THRESHOLD_PRIORITY_OK : passage oriental prioritaire au compteur de rencontre.");
            }
            else throw new Exception("Vérification passage grotte inattendue : "+stage);
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }

    void VerifyEncounterFlow()
    {
        try
        {
            var stage=NativePrologueTravel.Stage(GetTree());
            if(stage=="folie-proof-encounter-start")
            {
                NativePrologueTravel.VerifyBag(GetTree());
                if(arriving||inventory.FolieEncounters.Pending||!inventory.FolieEncounters.Presented)
                    throw new InvalidOperationException("Marche de vérification non initialisée.");
                var start=foot;Go(exit);
                for(int i=0;i<240&&!encounterOpening;i++)Tick(.05f,false);
                if(!encounterOpening||!inventory.FolieEncounters.Pending||foot.DistanceTo(start)<18
                    ||path.Count!=0||inventory.FolieEncounters.Formation!=0)
                    throw new InvalidOperationException("Le seuil doit lancer une rencontre réelle à partir de la marche.");
            }
            else if(stage=="folie-proof-combat")
            {
                var prior=new Vector2((float)GetTree().Root.GetMeta("folie_proof_battle_x").AsDouble(),
                    (float)GetTree().Root.GetMeta("folie_proof_battle_y").AsDouble());
                if(foot!=prior||arriving||inventory.FolieEncounters.Pending||inventory.FolieEncounters.Completed!=1
                    ||inventory.FolieEncounters.Distance!=0)
                    throw new InvalidOperationException("La victoire doit rétablir la position exacte et réarmer le compteur sans arrivée.");
                var meter=inventory.FolieEncounters.Export();
                for(int i=0;i<40;i++)Tick(.05f,false);
                if(foot!=prior||encounterOpening||inventory.FolieEncounters.Export()!=meter)
                    throw new InvalidOperationException("L’attente et la caméra ne doivent pas compter.");
                NativePrologueTravel.VerifyCheckpoint(NativePrologueTravel.Destination("folie",foot,4,campArrival));
                GD.Print("TEMPLE_FOLIE_ENCOUNTER_FLOW_OK : véritable marche, combat, retour au point exact, compteur réarmé.");
                GetTree().Quit();
            }
            else throw new InvalidOperationException("Étape de combat Folie inattendue.");
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }

    void VerifyFlow()
    {
        try
        {
            var stage=NativePrologueTravel.Stage(GetTree());
            NativePrologueTravel.VerifyBag(GetTree());
            if(stage=="folie-proof-first")
            {
                if(!arriving||inventory.FolieEncounters.Presented||inventory.FolieEncounters.Pending||foot!=entrance)
                    throw new InvalidOperationException("La première entrée doit démarrer au nord-ouest.");
                for(int i=0;i<220&&arriving;i++)Tick(.05f,false);
                if(CanExplore||inventory.FolieEncounters.Presented||!arrivalDialogue.Active)
                    throw new InvalidOperationException("La présentation ne doit pas rendre la main avant l’avertissement et le tutoriel.");
                var arrivalFoot=foot;
                arrivalDialogue.VerifyPages(dt=>Tick(dt,false),_UnhandledInput,WarningLines(),()=>{
                    Go(exit);
                    if(CanExplore||inventory.FolieEncounters.Presented||inventory.FolieEncounters.Pending||path.Count!=0||foot!=arrivalFoot)
                        throw new InvalidOperationException("L’avertissement doit suspendre déplacements et rencontres.");
                });
                GD.Print("FOLIE_ARRIVAL_DIALOGUE_OK : avertissement de Hizumi, tutoriel et activation des rencontres après validation.");
                if(arriving||!inventory.FolieEncounters.Presented||foot.DistanceTo(arrivalMark)>24)
                    throw new InvalidOperationException("Première présentation et marche dans l’escalier non achevées.");
                if(inventory.FolieEncounters.ObserveMovement(150)||inventory.FolieEncounters.Pending)
                    throw new InvalidOperationException("Cinq pas ne déclenchent pas une rencontre.");
                var checkpoint=NativePrologueTravel.Destination("folie",foot,4,campArrival);
                NativePrologueTravel.VerifyCheckpoint(checkpoint);
                NativePrologueTravel.UpdateProofBag(GetTree());
                NativePrologueTravel.SetStage(GetTree(),"folie-proof-return-lentilles");
                Go(entrance);for(int i=0;i<1500&&!transitioning;i++)Tick(.05f,false);
                if(!transitioning)throw new InvalidOperationException("Le retour aux Lentilles ne se déclenche pas.");
                GD.Print("FOLIE_FIRST_ENTRY_OK : présentation unique, compteur et sauvegarde conservés.");
            }
            else if(stage=="folie-proof-reentry")
            {
                if(arriving||!inventory.FolieEncounters.Presented||inventory.FolieEncounters.Pending)
                    throw new InvalidOperationException("La seconde entrée ne doit rejouer ni arrivée ni rencontre.");
                NativePrologueTravel.VerifyCheckpoint(NativePrologueTravel.Destination("folie",foot,4,campArrival));
                FolieEncounterMeter.Verify();
                GD.Print("TEMPLE_FOLIE_FLOW_OK : Lentilles → Folie → Lentilles → Folie, vrai SceneTree, mêmes ressources, compteur et reprise.");
                GetTree().Quit();
            }
            else throw new InvalidOperationException("Étape de vérification Folie inattendue.");
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
}
