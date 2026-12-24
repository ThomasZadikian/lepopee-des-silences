using Godot;

public partial class TempleLentilles
{
    bool CanEnterFolie=>NativeProfile.ArtsIntroduced&&NativeProfile.Inventory.LensRockMoved;
    Vector2 FindFolieReturn()
    {
        if(!CanEnterFolie)throw new InvalidOperationException("Le passage de la Folie n’est pas dégagé.");
        var prefer=NativePrologueTravel.LentillesFolieReturn;
        if(Grid.Can(prefer)&&prefer.DistanceTo(exit)>32&&Grid.Path(prefer,exit).Length>0
            &&Grid.Path(prefer,entrance).Length>0)return prefer;
        return Enumerable.Range(0,Grid.Rows).SelectMany(y=>Enumerable.Range(0,Grid.Columns)
            .Where(x=>Grid.Can(x,y)).Select(x=>new Vector2(x*Grid.Unit,y*Grid.Unit)))
            .Where(p=>p.DistanceTo(exit) is >32 and <145)
            .OrderBy(p=>p.DistanceSquaredTo(prefer))
            .First(p=>Grid.Path(p,exit).Length>0&&Grid.Path(p,entrance).Length>0);
    }
    void EnterFolie()
    {
        if(!connected||transitioning||arrivalActive||PuzzleBusy||!CanEnterFolie||foot.DistanceTo(exit)>22)return;
        transitioning=true;path.Clear();quickArts.CancelContext();if(lensVeil.Active)lensVeil.Toggle();
        CallDeferred(nameof(PassToFolie));
    }
    void PassToFolie()=>NativePrologueTravel.Pass(GetTree(),
        NativePrologueTravel.Destination("folie",NativeProfile.Inventory.FolieEncounters.Presented?NativePrologueTravel.FolieReentry:NativePrologueTravel.FolieEntrance,4,campArrival));

    void VerifyFoliePassage()
    {
        try
        {
            string stage=NativePrologueTravel.Stage(GetTree());
            if(stage is "folie-proof-first-lentilles" or "folie-proof-encounter-lentilles")NativePrologueTravel.VerifyBag(GetTree());
            else if(stage=="folie-proof-return-lentilles")
            {
                NativePrologueTravel.VerifyBag(GetTree());
                if(foot.DistanceTo(exit)<=32||foot.DistanceTo(exit)>145||!Grid.Can(foot)||!NativeProfile.Inventory.FolieEncounters.Presented)
                    throw new InvalidOperationException("Retour de la Folie invalide ou trop près du seuil.");
                GD.Print("FOLIE_LENTILLES_RETURN_OK : seuil hors déclencheur, rocher déplacé et présentation préservés.");
            }
            else throw new InvalidOperationException("Étape de vérification Folie inattendue.");
            if(!CanEnterFolie||Grid.Path(foot,exit).Length==0)
                throw new InvalidOperationException("Le chemin vers le seuil dégagé doit être réel.");
            NativePrologueTravel.SetStage(GetTree(),stage switch {"folie-proof-first-lentilles"=>"folie-proof-first","folie-proof-encounter-lentilles"=>"folie-proof-encounter-start",_=>"folie-proof-reentry"});
            Go(exit);
            for(int i=0;i<1500&&!transitioning;i++)Tick(.05f,false);
            if(!transitioning)throw new InvalidOperationException("Le seuil sud ne déclenche pas la Folie.");
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
}
