using Godot;

// Only references to the real passage constants live here. The scene keeps
// ownership of navigation, story locks, and transition choreography.
public partial class Camp
{
    ExplorationPassageMarker campTempleMarker=null!,campClearingMarker=null!;
    void MountCampPassages()
    {
        var entry=P(data.GetProperty("entrance"));
        campTempleMarker=new(world,"Temple",entry,Stand(sites["ruin"]),grid,reducedTutorialMotion);
        campClearingMarker=new(world,"Clairiere",entry,WestEntryFromClearing,grid,reducedTutorialMotion);
    }
    void LayoutCampPassages()
    {
        bool free=!arrivalInputLocked&&!stageTransition&&!ConversationActive&&dialog==""&&!notebook.IsOpen&&!traveling&&!quickCampArts.BlocksMovement;
        if(campTempleMarker!=null)
        {
            // The camp has its own compact depth sorter. The stairs are an
            // actual painted ground asset, so the cue must be above it but
            // below the actors and solid scenery.
            int ground=all.Where(a=>a.Key<=0).Select(a=>a.Sprite.ZIndex).DefaultIfEmpty(-1996).Max();
            campTempleMarker.Node.ZIndex=campClearingMarker.Node.ZIndex=ground+1;
        }
        campTempleMarker?.Update(elapsed,free&&phase==4);
        campClearingMarker?.Update(elapsed,free&&arrivalStage==ArrivalCompleted);
    }
    void VerifyCampPassageMarkers()
    {
        campTempleMarker.Verify(grid);campClearingMarker.Verify(grid);
        if(campTempleMarker.Threshold!=Stand(sites["ruin"])||campClearingMarker.Threshold!=WestEntryFromClearing)
            throw new InvalidOperationException("Repères du camp sur un faux seuil.");
        GD.Print("CAMP_PASSAGE_MARKERS_TOUCH_OK");
    }
}
public partial class TempleScene
{
    ExplorationPassageMarker[] atriumPassages=[];
    void MountAtriumPassages()
    {
        atriumPassages=[new(_world,"Camp",_exit,_start,Grid,_reduced),
            new(_world,"Galerie",_threshold,_exit,Grid,_reduced),
            ..TempleAnnexLinks.Mount(_world,"temple",Grid,_start,_reduced)];
    }
    void LayoutAtriumPassages(bool free)
    {
        foreach(var marker in atriumPassages)marker.Update(_elapsed,free&&!quickTempleArts.BlocksMovement);
    }
}
public partial class TempleGallery
{
    ExplorationPassageMarker[] galleryPassages=[];
    float passageTime;
    void MountGalleryPassages()
    {
        galleryPassages=[new(world,"Vestibule",entrance,returnPoint,Grid,reduced),
            new(world,"Lentilles",NativePrologueTravel.GalleryLensReturn,stairs,Grid,reduced),
            ..TempleAnnexLinks.Mount(world,"gallery",Grid,entrance,reduced)];
    }
    void LayoutGalleryPassages(float dt,bool free)
    {
        passageTime+=dt;
        foreach(var marker in galleryPassages)marker.Update(passageTime,free&&connected&&!quickGalleryArts.BlocksMovement);
    }
}
public partial class TempleLentilles
{
    ExplorationPassageMarker lensBackMarker=null!;
    ExplorationPassageMarker[] lensAnnexMarkers=[];
    void MountLensPassages()
    {
        lensBackMarker=new(world,"Galerie",new(2016,608),entrance,scenery.Grid,reduced);
        lensAnnexMarkers=TempleAnnexLinks.Mount(world,"lentilles",Grid,entrance,reduced);
    }
    void LayoutLensPassages()
    {
        bool free=connected&&PuzzleFree&&!quickArts.BlocksMovement;
        lensBackMarker?.Update(arrivalClock,free);
        foreach(var marker in lensAnnexMarkers)marker.Update(arrivalClock,free&&NativeProfile.ArtsIntroduced);
    }
}
public partial class TempleFern
{
    ExplorationPassageMarker[] fernAnnexMarkers=[];
    float fernPassageTime;
    void MountFernAnnexPassages()
        =>fernAnnexMarkers=TempleAnnexLinks.Mount(world,"faille",scenery.Grid,foot,reduced);
    void LayoutFernAnnexPassages(float dt)
    {
        fernPassageTime+=dt;
        foreach(var marker in fernAnnexMarkers)marker.Update(fernPassageTime,CorridorAvailable);
    }
}
public partial class TempleFolie
{
    ExplorationPassageMarker[] folieAnnexMarkers=[];
    void LayoutFolieAnnexPassages()
    {
        // The withdrawn room is intentionally unknown until the library has
        // supplied its clue or the party has already found the room.
        foreach(var marker in folieAnnexMarkers)marker.Update(elapsed,!arriving&&!arrivalDialogue.Active&&!transitioning&&!encounterOpening&&
            CanExplore&&!arts.BlocksMovement&&(inventory.LibraryBooksRead>=3||inventory.HasVisitedPassageRoom("annexe-chambre-cachee")));
    }
}

internal sealed partial class NativePrologueInventory
{
    internal bool HasVisitedPassageRoom(string room)=>templeRooms.Contains(room);
}
