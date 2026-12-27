using Godot;

// Diagnostic positions on opposite sides of the very same painted silhouette.
// Keep the camera proof independent of ordinary save/gameplay progression.
public partial class NoOoluth
{
    static readonly (string Sector,Vector2 Anchor,Vector2 Back,Vector2 Front)[] PaintedDepthPairs=[
        ("marsh",new(1720,1083),new(1719,5355),new(1718,5583)),
        ("massif-3",new(750,868),new(11078,5287),new(11078,5328)),
        ("massif-2",new(946,1116),new(8768,5535),new(8768,5576)),
        ("canopy-4",new(792,652),new(3474,8031),new(3474,8072))
    ];
    (Vector2 Back,Vector2 Front)? PaintedDepthApproaches(NoOoluthTerrain t,string state,
        (string Sector,Vector2 Anchor,Vector2 Back,Vector2 Front) pair)
    {
        var s=t.PlayableById[pair.Sector];
        var cuts=s.Cuts.Where(c=>c.Anchor==pair.Anchor&&c.Layer is 7 or 10).ToArray();
        CheckClimate(cuts.Length>0,$"Coupe peinte absente {state}/{pair.Sector}");
        var z=NoOoluthScenery.CutDepth(cuts[0],s.Origin);
        CheckClimate(cuts.All(c=>NoOoluthScenery.CutDepth(c,s.Origin)==z),$"Tronc et couronne incohérents {state}/{pair.Sector}");
        Vector2[] Points(Vector2 expected,bool back)=>Enumerable.Range(-14,29).SelectMany(x=>Enumerable.Range(-14,29).Select(y=>expected+new Vector2(6*x,6*y)))
            .Where(q=>s.Can(q,NoOoluthTerrain.Ground)&&t.Can(q)&&
                (back?NoOoluthScenery.ActorDepth(GroundAt(q))<z:NoOoluthScenery.ActorDepth(GroundAt(q))>z)&&
                (!back||cuts.Any(c=>Geometry2D.IsPointInPolygon(q-s.Origin-new Vector2(0,38),c.Poly))))
            .OrderBy(q=>q.DistanceSquaredTo(expected)).GroupBy(q=>Mathf.RoundToInt((q.X-expected.X)/24))
            .Select(g=>g.First()).Take(4).ToArray();
        var behind=Points(pair.Back,true);var ahead=Points(pair.Front,false);
        if(behind.Length==0||ahead.Length==0)return null;
        var local=regionalRegistry.LoadLocal(s.Id,state,behind[0]-s.Origin);
        foreach(var back in behind)
            foreach(var front in ahead)
                if(local.Path(GroundAt(back-s.Origin),front-s.Origin).Length>0)return(back,front);
        return null;
    }
    void VerifyPaintedDepth(Dictionary<string,NoOoluthTerrain> all)
    {
        foreach(var (state,t) in all)
            foreach(var pair in PaintedDepthPairs)
            {
                var approaches=PaintedDepthApproaches(t,state,pair);
                if(state=="calm")CheckClimate(approaches.HasValue,$"Appui de contrôle inaccessible {pair.Sector}");
                // Weather can deliberately close one standing surface. Never
                // teleport into that surface or change climate gates to pass QA.
                if(approaches is not {} p){GD.Print($"NOOOLUTH_PAINTED_DEPTH_CLIMATE_GATE {state}/{pair.Sector}");continue;}
                GD.Print($"NOOOLUTH_PAINTED_DEPTH_OK {state}/{pair.Sector} {p.Back} {p.Front}");
            }
    }
    async void CapturePaintedDepth(string folder)
    {
        try
        {
            if(connected||DisplayServer.GetName()=="headless")throw new InvalidOperationException("Capture isolée graphique obligatoire.");
            Directory.CreateDirectory(folder);
            foreach(var state in new[]{NoOoluthWeather.Climate.Calm,NoOoluthWeather.Climate.Frost,NoOoluthWeather.Climate.Storm})
            {
                pose=GroundAt(terrain.Arrival);focus=Foot;StopMovement();
                if(currentClimate!=state&&!ApplyClimate(state))throw new InvalidOperationException("État de contrôle inaccessible.");
                foreach(var pair in PaintedDepthPairs.Where(p=>state==NoOoluthWeather.Climate.Calm||state==NoOoluthWeather.Climate.Frost&&p.Sector=="marsh"||state==NoOoluthWeather.Climate.Storm&&p.Sector.StartsWith("massif")))
                {
                    if(PaintedDepthApproaches(terrain,ClimateKey(state),pair) is not {} approaches)continue;
                    foreach(var (side,q) in new[]{("derriere",approaches.Back),("devant",approaches.Front)})
                    {
                        pose=GroundAt(q);focus=Foot;StopMovement();UpdateProgress(false);RefreshClimateMap();Layout(0,0);
                        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                        using var image=GetViewport().GetTexture().GetImage();
                        if(image.IsEmpty()||image.SavePng(Path.Combine(folder,$"{ClimateKey(state)}-{pair.Sector}-{side}.png"))!=Error.Ok)
                            throw new IOException("Capture de profondeur impossible.");
                    }
                }
            }
            GD.Print("NOOOLUTH_PAINTED_DEPTH_CAPTURE_OK");GetTree().Quit();
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
}
