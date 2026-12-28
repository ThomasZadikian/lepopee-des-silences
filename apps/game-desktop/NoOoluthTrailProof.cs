using Godot;

internal sealed partial class ExplorerNotebook
{
    internal void VerifyTrailPage(bool unlocked)
    {
        Open();
        var tab=(Button)chapters.GetChild(TrailsPage);
        if(!IsOpen||tab.Visible!=unlocked)throw new Exception("Le chapitre Pistes ne suit pas le briefing.");
        if(unlocked)
        {
            tab.EmitSignal(Button.SignalName.Pressed);
            if(page!=TrailsPage||chapters.GetCombinedMinimumSize().X>1232||
               journal.GetNodeOrNull<Button>("TrailObservation")==null)
                throw new Exception($"Onglets du carnet ou piste de Moteno invalides ({chapters.GetCombinedMinimumSize().X}).");
            for(int i=0;i<3;i++)
            {
                var button=journal.GetNode<Button>("PinTrail");
                button.EmitSignal(Button.SignalName.Pressed);
                if(NativeProfile.NoOoluth.Pin?.Id!=(i==1?null:NoOoluthLabLocation.MarkerId))
                    throw new Exception("Épinglage ou retrait du conseil de Moteno impossible.");
            }
        }
        motion?.Kill();FinishClose();
    }
}

public partial class NoOoluth
{
    void VerifyFieldTrails()
    {
        // Fixture positions exercise the real reveal mask, observation and
        // seasonal transitions without assuming a route through hidden terrain.
        void Visit(Vector2 point,string height=NoOoluthTerrain.Ground)
        {
            CheckClimate(terrain.Can(point,height),"Appui témoin invalide.");
            pose=new(point,height);focus=point;UpdateProgress(false);RefreshClimateMap();
        }
        Visit(NoOoluthLabLocation.DoorFoot);
        if(currentClimate!=NoOoluthWeather.Climate.Calm)CheckClimate(ApplyClimate(NoOoluthWeather.Climate.Calm),"Accalmie impossible.");
        var hidden=NoOoluthShelters.All.First(h=>!cartography.IsObserved(NoOoluthShelters.At(h,terrain)));
        ChooseTrail(hidden.Id);
        CheckClimate(cartography.PinnedMarker!=hidden.Id&&!trails.Any(t=>t.Id==hidden.Id),"Abri inconnu révélé.");
        Visit(NoOoluthShelters.At(hidden,terrain));
        ChooseTrail(hidden.Id);
        CheckClimate(cartography.PinnedMarker==hidden.Id,"Abri exploré absent.");
        var discovery=terrain.PlayableSectors.Where(s=>s.Id!=BasinId).SelectMany(s=>s.Discoveries)
            .First(d=>d.Climate=="calm"&&terrain.Can(d.At,d.Height)&&!climateDiscoveries.Contains(d.Id));
        Visit(discovery.At,discovery.Height);DiscoverClimateFeature();
        CheckClimate(NativeProfile.NoOoluth.LatestObservation==discovery.Id&&cartography.PinnedMarker==hidden.Id,
            "Une nouvelle observation ne doit pas déplacer l’épingle.");
        ChooseTrail(discovery.Id);
        CheckClimate(cartography.PinnedMarker==discovery.Id,"Observation absente de la carte.");
        var crossing=regionalRegistry.Traversals.Passages.Single(p=>p.Id=="calm-2");
        Visit(crossing.Points[0]);
        int revision=cartography.RevealRevision;
        ChooseTrail(crossing.RouteId);
        CheckClimate(cartography.RevealRevision==revision&&cartography.PinnedMarker==crossing.RouteId&&
            pinnedTrail?.Marker.State==NoOoluthCartography.Access.Temporary,"Épingle de traversée ou brouillard incorrect.");
        Visit(NoOoluthLabLocation.DoorFoot);
        CheckClimate(ApplyClimate(NoOoluthWeather.Climate.Drought)&&pinnedTrail?.SeasonChange!=null&&
            pinnedTrail.Marker.State==NoOoluthCartography.Access.Closed,"Le passage fermé reste annoncé ouvert.");
        var saved=NativeProfile.NoOoluth.Export();
        CheckClimate(NoOoluthProgress.Equivalent(saved,NoOoluthProgress.Restore(saved).Export())&&
            saved.LatestObservation==discovery.Id&&saved.Pin?.Id==crossing.RouteId,"Piste perdue en sauvegarde.");
        ChooseTrail(null);
        CheckClimate(cartography.PinnedMarker==null&&cartography.EventAccess(crossing.RouteId)==null,"Épingle résiduelle.");
        GD.Print("NOOOLUTH_TRAILS_OK observation, abri, traversée, brouillard et changement de saison");
    }
}
