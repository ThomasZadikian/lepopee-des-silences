using Godot;

public partial class TempleScene
{
    internal Vector2 AnnexTestFoot=>_player;
    internal void VerifyAnnexEnter(TempleAnnexLinks.Link link)
    {
        if(link.Parent!="temple"||!Grid.Can(link.Return))throw new Exception("Retour au vestibule.");
        WalkTo(link.Threshold);
        for(int i=0;i<2000&&!_arrived;i++)Tick(.05f,false);
        if(!_arrived)throw new Exception("Entrée de l'annexe du vestibule non déclenchée.");
    }
}
public partial class TempleGallery
{
    internal Vector2 AnnexTestFoot=>foot;
    internal void VerifyAnnexEnter(TempleAnnexLinks.Link link)
    {
        if(link.Parent!="gallery"||!connected||!Grid.Can(link.Return))throw new Exception("Retour à la galerie.");
        Go(link.Threshold);
        for(int i=0;i<2000&&!transitioning;i++)Tick(.05f,false);
        if(!transitioning)throw new Exception("Entrée de l'annexe de la galerie non déclenchée.");
    }
}
public partial class TempleLentilles
{
    internal Vector2 AnnexTestFoot=>foot;
    internal void VerifyAnnexEnter(TempleAnnexLinks.Link link)
    {
        if(link.Parent!="lentilles"||!connected||!PuzzleFree||!Grid.Can(link.Return))throw new Exception("Retour aux lentilles.");
        Go(link.Threshold);
        for(int i=0;i<2000&&!transitioning;i++)Tick(.05f,false);
        if(!transitioning)throw new Exception("Entrée de l'annexe des lentilles non déclenchée.");
    }
}
public partial class TempleFolie
{
    internal Vector2 AnnexTestFoot=>foot;
    internal void VerifyAnnexEnter(TempleAnnexLinks.Link link)
    {
        if(link.Parent!="folie"||!connected||!CanExplore||!scenery.Grid.Can(link.Return))throw new Exception("Retour à la Folie.");
        Go(link.Threshold);
        for(int i=0;i<2000&&!transitioning&&!encounterOpening;i++)Tick(.05f,false);
        if(!transitioning||encounterOpening)throw new Exception("Entrée de l'annexe de la Folie non déclenchée.");
    }
}

public partial class TempleFern
{
    internal Vector2 AnnexTestFoot=>foot;
    internal void VerifyAnnexEnter(TempleAnnexLinks.Link link)
    {
        if(link.Parent!="faille"||!CorridorAvailable||!scenery.EntranceBlocked||!scenery.Grid.Can(link.Return))throw new Exception("Retour Faille impossible.");
        // Actual click on the painted entrance, then ordinary movement.
        _UnhandledInput(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=world.Transform*link.Aperture[2]});
        for(int i=0;i<2000&&!transitioning;i++)Tick(.05f,false);
        if(!transitioning)throw new Exception("Entrée de la grotte nord non déclenchée.");
    }
}
