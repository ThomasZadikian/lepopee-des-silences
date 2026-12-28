using Godot;

public partial class TempleLentilles
{
    ExplorationPassageMarker? folieMarker;
    // The entire lower landing is a threshold, not a tiny target in the middle
    // of the painted steps. Keep the centre as a click-to-walk destination.
    bool IsFolieLanding(Vector2 at)=>at.Y>=exit.Y-16&&at.Y<=extent.Y&&Mathf.Abs(at.X-exit.X)<=192;
    bool AtFolieThreshold(Vector2 at)=>IsFolieLanding(at)&&Grid.Can(at);
    bool CanEnterFolie=>NativeProfile.ArtsIntroduced&&NativeProfile.Inventory.LensRockMoved;
    Vector2 FindFolieReturn()
    {
        if(!CanEnterFolie)throw new InvalidOperationException("Le passage de la Folie n’est pas dégagé.");
        var prefer=NativePrologueTravel.LentillesFolieReturn;
        if(Grid.Can(prefer)&&!AtFolieThreshold(prefer)&&prefer.DistanceTo(exit)>32&&Grid.Path(prefer,exit).Length>0
            &&Grid.Path(prefer,entrance).Length>0)return prefer;
        return Enumerable.Range(0,Grid.Rows).SelectMany(y=>Enumerable.Range(0,Grid.Columns)
            .Where(x=>Grid.Can(x,y)).Select(x=>new Vector2(x*Grid.Unit,y*Grid.Unit)))
            .Where(p=>!AtFolieThreshold(p)&&p.DistanceTo(exit) is >32 and <145)
            .OrderBy(p=>p.DistanceSquaredTo(prefer))
            .First(p=>Grid.Path(p,exit).Length>0&&Grid.Path(p,entrance).Length>0);
    }
    void EnterFolie()
    {
        if(!connected||transitioning||arrivalActive||PuzzleBusy||!CanEnterFolie||!AtFolieThreshold(foot))return;
        transitioning=true;path.Clear();quickArts.CancelContext();if(lensVeil.Active)lensVeil.Toggle();
        CallDeferred(nameof(PassToFolie));
    }
    void PassToFolie()=>NativePrologueTravel.Pass(GetTree(),
        NativePrologueTravel.Destination("folie",NativeProfile.Inventory.FolieEncounters.Presented?NativePrologueTravel.FolieReentry:NativePrologueTravel.FolieEntrance,4,campArrival),LensLeg(foot,exit));

    void VerifyFoliePassage()
    {
        try
        {
            string stage=NativePrologueTravel.Stage(GetTree());
            if(stage is "folie-proof-first-lentilles" or "folie-proof-encounter-lentilles")NativePrologueTravel.VerifyBag(GetTree());
            else if(stage=="folie-proof-return-lentilles")
            {
                NativePrologueTravel.VerifyBag(GetTree());
                if(AtFolieThreshold(foot)||foot.DistanceTo(exit)<=32||foot.DistanceTo(exit)>145||!Grid.Can(foot)||!NativeProfile.Inventory.FolieEncounters.Presented)
                    throw new InvalidOperationException("Retour de la Folie invalide ou trop près du seuil.");
                GD.Print("FOLIE_LENTILLES_RETURN_OK : seuil hors déclencheur, rocher déplacé et présentation préservés.");
            }
            else throw new InvalidOperationException("Étape de vérification Folie inattendue.");
            if(!CanEnterFolie||Grid.Path(foot,exit).Length==0)
                throw new InvalidOperationException("Le chemin vers le seuil dégagé doit être réel.");
            void WalkClick(Vector2 destination)
            {
                _UnhandledInput(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=world.GetGlobalTransformWithCanvas()*destination});
                for(int i=0;i<1500&&path.Count>0&&!transitioning&&!PuzzleBusy;i++)Tick(.05f,false);
            }
            // Reproduce the actual player's route and input, not a direct call to EnterFolie.
            WalkClick(rockStand);
            if(foot.DistanceTo(rockStand)>16||transitioning)throw new InvalidOperationException("Le haut de l’escalier doit rester praticable.");
            _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E});
            if(PuzzleBusy||rockBubble.Visible||transitioning)throw new InvalidOperationException("Après Télékinésie, le haut de l’escalier ne doit plus ouvrir la fenêtre du rocher.");
            WalkClick(new Vector2(480,1152));
            if(transitioning||PuzzleBusy||foot.DistanceTo(new Vector2(480,1152))>16)throw new InvalidOperationException("La marche au milieu de l’escalier ne doit pas déclencher le changement de salle.");
            NativePrologueTravel.SetStage(GetTree(),stage switch {"folie-proof-first-lentilles"=>"folie-proof-first","folie-proof-encounter-lentilles"=>"folie-proof-encounter-start",_=>"folie-proof-reentry"});
            // Exercise the right side with a mouse click and the left side with
            // the actual movement key; the encounter route clicks the painted edge.
            if(stage=="folie-proof-return-lentilles")
            {
                WalkClick(new Vector2(448,1280));
                if(transitioning||foot.DistanceTo(new Vector2(448,1280))>16)throw new InvalidOperationException("La dernière marche avant le seuil doit rester accessible.");
                var down=new InputEventKey{Keycode=Key.Down,PhysicalKeycode=Key.Down,Pressed=true};
                Input.ParseInputEvent(down);Input.FlushBufferedEvents();
                try
                {
                    for(int i=0;i<20&&!transitioning;i++)Tick(.05f,true);
                }
                finally
                {
                    Input.ParseInputEvent(new InputEventKey{Keycode=Key.Down,PhysicalKeycode=Key.Down,Pressed=false});
                    Input.FlushBufferedEvents();
                }
            }
            else WalkClick(stage=="folie-proof-encounter-lentilles"?new Vector2(528,1344):new Vector2(592,1312));
            if(!transitioning||foot.Y<1296)throw new InvalidOperationException("La transition doit se déclencher en bas de l’escalier, même en longeant son côté.");
            GD.Print("LENTILLES_STAIR_BOTTOM_OK : interaction du rocher retirée, descente réelle et seuil inférieur franchi.");
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
}
