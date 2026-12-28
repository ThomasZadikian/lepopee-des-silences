using Godot;
using Access=NoOoluthCartography.Access;
using Marker=NoOoluthCartography.EventMarker;

internal enum TrailKind { Observation, Crossing, Shelter }
internal sealed record Trail(TrailKind Kind,Marker Marker,string Status,string Note,string? SeasonChange=null)
{
    internal string Id=>Marker.Id;
    internal string Title=>Marker.Name;
}

public partial class NoOoluth
{
    readonly List<Trail> trails=[];
    Trail? pinnedTrail;
    string objectiveLine="",trailShortcut="";
    Vector2? ObservedPoint(Vector2[] points)
    {
        for(int i=1;i<points.Length;i++)
        {
            var a=points[i-1];var b=points[i];
            int n=Math.Max(1,Mathf.CeilToInt(a.DistanceTo(b)/95));
            for(int j=0;j<=n;j++)
            {
                var point=a.Lerp(b,j/(float)n);
                if(cartography.IsObserved(point))return point;
            }
        }
        return null;
    }

    // Only the already revealed portion of a crossing can carry a pin.
    // No new map cell, event or path is unlocked by reading the notebook.
    void RefreshTrails(List<Marker> markers)
    {
        trails.Clear();pinnedTrail=null;
        if(!SeasonGuidanceUnlocked){cartography.SetEvents(markers);return;}
        var progress=NativeProfile.NoOoluth;
        var visible=markers.Where(cartography.EventVisible).ToDictionary(m=>m.Id);
        void Add(Trail trail)
        {
            if(progress.Pin is {} pin&&pin.Id==trail.Id)
            {
                if(pin.Climate!=progress.Climate)
                    trail=trail with{SeasonChange=$"Saison modifiée · {SeasonLabel(NoOoluthWeather.FromKey(pin.Climate))} → {SeasonLabel(currentClimate)}"};
                pinnedTrail=trail;
            }
            trails.Add(trail);
        }
        // Older saves recorded a set of facts, not their order. Never
        // present an arbitrary alphabetical entry as the last observation.
        if(visible.TryGetValue(NoOoluthLabLocation.MarkerId,out var lab))
            Add(new(TrailKind.Observation,lab,"Conseil de Moteno",
                "Commencer par les abris de la forêt, examiner les traces et interroger les personnes rencontrées. Les saisons peuvent modifier le chemin du retour."));
        foreach(var id in climateDiscoveries.OrderBy(id=>id,StringComparer.Ordinal))
        {
            if(!visible.TryGetValue(id,out var m))continue;
            var d=regionalRegistry.Discoveries[id];
            string season=SeasonLabel(NoOoluthWeather.FromKey(d.Climate));
            string note=d.Note??(d.Kind=="biology"?"Revenir observer la flore quand la saison aura changé.":
                "Relever les changements du terrain au retour de cette saison.");
            Add(new(TrailKind.Observation,m,m.State==Access.Closed?"Observation passée · "+season:"Observable · "+season,note));
            if(id==progress.LatestObservation)
            {
                var latest=trails[^1];trails.RemoveAt(trails.Count-1);trails.Insert(0,latest);
            }
        }
        foreach(var passage in regionalRegistry.Traversals.Passages)
        {
            var state=cartography.RouteAccess(passage.RouteId);
            if(!knownClimateRoutes.Contains(passage.RouteId)||state is not (Access.Temporary or Access.Closed)||
               ObservedPoint(passage.Points) is not {} point)continue;
            string season=SeasonLabel(NoOoluthWeather.FromKey(passage.Climate));
            var m=new Marker(passage.RouteId,passage.Name,point,true,null,state.Value);
            string note=NoOoluthStoryBarriers.IsClosedRoute(passage.RouteId,terrain)?"Les grands pas font demi-tour. Les ronces ferment le gué en toute saison.":
                state==Access.Closed?"Consulter le calendrier des saisons avant de revenir.":"Le passage peut se refermer. Prévoir le retour avant de traverser.";
            if(passage.Id=="calm-2"&&progress.DrawingRead)
                note=state==Access.Closed?"Les traces continuent sur l’autre rive. Le passage exige l’accalmie.":
                    "Les pas gardent le même sens. Comme au Premier toit, la piste traverse. Prévoir le retour.";
            Add(new(TrailKind.Crossing,m,(state==Access.Closed?"Fermé":"Ouvert temporairement")+" · "+season,note));
        }
        foreach(var shelter in NoOoluthShelters.All)
            if(visible.TryGetValue(shelter.Id,out var m))
                Add(new(TrailKind.Shelter,m with{Name=shelter.Name},"Abri découvert",
                    "On peut y laisser passer deux, six ou douze heures. Consulter le calendrier avant de se reposer."));
        if(pinnedTrail is {Kind:TrailKind.Crossing} crossing)markers.Add(crossing.Marker);
        cartography.SetEvents(markers,pinnedTrail?.Id);
        UpdateTrailObjective();
    }

    void ChooseTrail(string? id)
    {
        if(!SeasonGuidanceUnlocked||id!=null&&!trails.Any(t=>t.Id==id))return;
        NativeProfile.NoOoluth.PinTrail(id);
        RefreshClimateMap();hud.QueueRedraw();Checkpoint();
    }

    void UpdateTrailObjective()
    {
        var font=ThemeDB.FallbackFont;
        trailShortcut=$"{GameControls.Label(GameControls.Book)} · Carnet › Pistes";
        var trail=pinnedTrail??trails.FirstOrDefault(t=>t.Id==NativeProfile.NoOoluth.LatestObservation);
        string text=trail==null?"Explorer les abris et observer les traces":
            (trail.Marker.State==Access.Closed?"Indisponible":trail.SeasonChange!=null?"Saison modifiée":pinnedTrail!=null?"Piste":"Indice")+" · "+trail.Title;
        if(font.GetStringSize(text,HorizontalAlignment.Left,-1,21).X>472)
        {
            while(text.Length>1&&font.GetStringSize(text,HorizontalAlignment.Left,-1,21).X>447)text=text[..^1];
            text+="…";
        }
        objectiveLine=text;
    }

    void DrawTrailObjective()
    {
        var box=NativeUi.ExplorationObjective;
        NativeUi.DrawPanel(hud,box);
        var font=ThemeDB.FallbackFont;
        var at=box.Position+new Vector2(21,29);
        hud.DrawString(font,at,"CHERCHER HIZUMI",HorizontalAlignment.Left,-1,17,NativeUi.Gold);
        hud.DrawString(font,at,trailShortcut,HorizontalAlignment.Right,472,17,NativeUi.Gold);
        hud.DrawString(font,at+Vector2.Down*29,objectiveLine,HorizontalAlignment.Left,472,21,NativeUi.Text);
    }
}
