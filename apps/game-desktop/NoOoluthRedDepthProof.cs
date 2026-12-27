using Godot;

// Authored rock silhouettes and independent ground contacts. The tests sample
// each legal approach, not the rectangular bounds of the underlying painting.
public partial class NoOoluth
{
    static readonly (string Sector, string Id, Vector2 Anchor, Vector2 Solid)[] RedOcclusionMarks =
    [
        ("red-2","rocher-ouest",new(1136,796),new(1140,786)),
        ("red-2","rocher-nord",new(1766,690),new(1760,680)),
        ("red-2","rocher-est",new(2380,926),new(2380,910)),
        ("red-2","rocher-mousse",new(1768,1244),new(1770,1230)),
        ("red-3","rocher-vegetation",new(1842,1296),new(1840,1280)),
        ("red-4","rocher-bas",new(564,1060),new(552,1040))
    ];
    static Vector2[] RedDepthApproaches(NoOoluthRegionalClimate registry,string state,NoOoluthTerrain t,NoOoluthTerrain.Sector s,NoOoluthTerrain.Cut cut)
    {
        var anchor=s.Origin+cut.Anchor;
        var bounds=NoOoluthTerrain.PolyBounds(cut.Poly);
        var candidates=new List<Vector2>();
        var port=t.Connections.Where(c=>c.From==s.Id||c.To==s.Id).Select(c=>c.From==s.Id?c.Start:c.End).OrderBy(q=>q.DistanceSquaredTo(anchor)).First();
        var local=registry.LoadLocal(s.Id,state,port-s.Origin);
        for(int side=-1;side<=1;side+=2)
        {
            // Search the genuine walkable area immediately around the contact.
            // Behind, favour a foot projected onto the silhouette; in front,
            // favour an overlap at the torso. Boundary rocks can lack a side.
            var options=Enumerable.Range(1,30).SelectMany(y=>Enumerable.Range(-18,37)
                .Select(x=>anchor+new Vector2(x*6,side*y*6)))
                .Where(q=>s.Can(q,NoOoluthTerrain.Ground)&&t.Can(q,NoOoluthTerrain.Ground))
                .Where(q=>side<0?NoOoluthScenery.ActorDepth(GroundAt(q))<NoOoluthScenery.CutDepth(cut,s.Origin)
                    :NoOoluthScenery.ActorDepth(GroundAt(q))>NoOoluthScenery.CutDepth(cut,s.Origin))
                .OrderBy(q=>side<0&&!Geometry2D.IsPointInPolygon(q-s.Origin,cut.Poly)?1:
                    side>0&&!bounds.HasPoint(q-s.Origin-new Vector2(0,40))?1:0)
                .ThenBy(q=>q.DistanceSquaredTo(anchor)).ToArray();
            // A legal isolated strip along a border is not an approach.
            // Test the actual pathfinder from a known connected port and from
            // the first side rather than teleporting into that strip.
            var origin=candidates.Count==0?port:candidates[0];
            foreach(var q in options.GroupBy(q=>Mathf.RoundToInt((q.X-anchor.X)/30)).Select(g=>g.First()).Take(5))
            {
                if(local.Path(GroundAt(origin-s.Origin),q-s.Origin).Length==0)continue;
                candidates.Add(q);break;
            }
        }
        return candidates.ToArray();
    }
    void VerifyRedOcclusion(Dictionary<string,NoOoluthTerrain> all)
    {
        foreach(var (state,t) in all)
        {
            foreach(var mark in RedOcclusionMarks)
            {
                var s=t.PlayableById[mark.Sector];
                var cut=s.Cuts.Single(c=>c.Anchor==mark.Anchor&&c.Layer is 7 or 9);
                var solid=s.Origin+mark.Solid;
                CheckClimate(s.Obstructs(solid,NoOoluthTerrain.Ground)&&!t.Can(solid),$"Rocher traversable {state}/{mark.Id}");
                CheckClimate(cut.Poly.Length>=12,$"Détourage manquant {state}/{mark.Id}");
                var approaches=RedDepthApproaches(regionalRegistry,state,t,s,cut);
                CheckClimate(approaches.Length>0,$"Aucun appui autour de {state}/{mark.Id}");
                // RedDepthApproaches checked the local native path between both sides.
                GD.Print($"NOOOLUTH_RED_OCCLUSION_OK {state}/{mark.Sector}/{mark.Id} ; {approaches.Length} côtés praticables, profondeur recalée.");
            }
            // The old 'obstacle' was an ordinary flat paving stone.
            var flat=t.PlayableById["red-2"].Origin+new Vector2(1826,1244);
            CheckClimate(t.Can(flat),$"Pavé plat encore bloqué en {state}");
        }
    }
    async void CaptureRedDepth(string folder)
    {
        try
        {
            if(connected||DisplayServer.GetName()=="headless")throw new InvalidOperationException("Capture isolée et graphique obligatoire.");
            Directory.CreateDirectory(folder);
            // Calm and the authored variants that change colour materially.
            foreach(var state in new[]{NoOoluthWeather.Climate.Calm,NoOoluthWeather.Climate.Drought,NoOoluthWeather.Climate.Storm,NoOoluthWeather.Climate.Darkness,NoOoluthWeather.Climate.Transition})
            {
                pose=GroundAt(terrain.Arrival);focus=Foot;StopMovement();
                if(currentClimate!=state&&!ApplyClimate(state))throw new InvalidOperationException("Climat de contrôle inaccessible.");
                foreach(var mark in RedOcclusionMarks.Where(m=>state==NoOoluthWeather.Climate.Calm||
                    state is NoOoluthWeather.Climate.Drought or NoOoluthWeather.Climate.Storm&&m.Sector=="red-2"&&m.Id=="rocher-mousse"||
                    state==NoOoluthWeather.Climate.Darkness&&m.Sector=="red-3"||
                    state==NoOoluthWeather.Climate.Transition&&m.Sector=="red-4"))
                {
                    var s=terrain.PlayableById[mark.Sector];
                    var cut=s.Cuts.Single(c=>c.Anchor==mark.Anchor&&c.Layer is 7 or 9);
                    foreach(var q in RedDepthApproaches(regionalRegistry,ClimateKey(state),terrain,s,cut))
                    {
                        pose=GroundAt(q);focus=Foot;StopMovement();UpdateProgress(false);RefreshClimateMap();Layout(0,0);
                        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                        using var image=GetViewport().GetTexture().GetImage();
                        string side=q.Y<s.Origin.Y+cut.Anchor.Y?"derriere":"devant";
                        if(image.IsEmpty()||image.SavePng(Path.Combine(folder,$"{ClimateKey(state)}-{mark.Sector}-{mark.Id}-{side}.png"))!=Error.Ok)
                            throw new IOException("Capture de profondeur impossible.");
                    }
                }
            }
            GD.Print("NOOOLUTH_RED_OCCLUSION_CAPTURE_OK");GetTree().Quit();
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
}
