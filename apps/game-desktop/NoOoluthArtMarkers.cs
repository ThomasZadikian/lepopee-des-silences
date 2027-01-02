using Godot;
using Grove=NoOoluthProgress.Grove;
using Bell=NoOoluthProgress.Bell;
using Trace=NoOoluthProgress.Trace;

public partial class NoOoluth
{
    // These are already-visible, authored mechanisms which can accept
    // Télékinésie as an optional shortcut. No hidden treasure, Voile clue or
    // climate-only route is disclosed by these markers.
    sealed record VisibleArtSite(Button Marker,Vector2 At,Func<bool> Available,Func<bool> Interact,Func<bool> Started);
    readonly List<VisibleArtSite> fieldArtMarkers=[];
    void BuildFieldArtMarkers()
    {
        void Add(Vector2 at,Func<bool> available,Func<bool> interact,Func<bool> started)
        {
            var marker=ArtInteractionMarker.Create("mina",()=>
            {
                if(!CanExplore||!available()||!FieldArtAccessible(at))return;
                if(!interact()&&!Go(at))RouteBlocked();
            });
            hud.AddChild(marker);fieldArtMarkers.Add(new(marker,at,available,interact,started));
        }
        Add(PumpAt,()=>FieldOpen&&!GaugeRead,()=>InspectWayside(PumpAt),()=>inventory.Quests.Knows("pump"));
        Add(BranchAt,()=>InGrove&&!NativeProfile.NoOoluth.Folds.HasFlag(Grove.Wave),()=>ReadGrove(BranchAt),()=>NativeProfile.NoOoluth.Folds!=0);
        Add(WinchAt,()=>SeasonGuidanceUnlocked&&!HasPin&&!Heard.HasFlag(Bell.Held),()=>ReadBell(WinchAt),()=>Heard!=0);
        var loose=ShoreSites.Single(s=>s.Loose);
        Add(loose.At,()=>ShoreVisible(loose)&&!NativeProfile.NoOoluth.Shore.HasFlag(Trace.Scale),()=>ObserveShore(loose.At),()=>NativeProfile.NoOoluth.Shore!=0);
    }
    bool FieldArtAccessible(Vector2 at)=>Height==NoOoluthTerrain.Ground&&
        Foot.DistanceSquaredTo(at)<1600*1600&&terrain.Can(at,NoOoluthTerrain.Ground)&&
        terrain.Segment(pose,at,out var end,2)&&end.Height==NoOoluthTerrain.Ground;
    void LayoutFieldArtMarkers()
    {
        bool enabled=CanExplore&&inventory.ArtsIntroduced&&pendingClimate==null&&basinNoticeTimer<=0&&BasinObservation==null;
        foreach(var site in fieldArtMarkers)
        {
            // The on-screen test is cheap; don't sweep across the world or
            // reveal a mechanism on an inaccessible seasonal/elevation layer.
            var onScreen=new Rect2(Vector2.Zero,viewport).HasPoint(world.Transform*site.At);
            ArtInteractionMarker.Place(site.Marker,world.Transform,site.At,viewport,
                enabled&&onScreen&&site.Available()&&FieldArtAccessible(site.At),QuestUi.ObjectiveSymbol(site.Started()),offset:24);
        }
    }
}
