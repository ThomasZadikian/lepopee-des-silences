using Godot;
using System.Text.Json;

internal static class NoOoluthRuntimeProof
{
    static void Require(bool good,string message){if(!good)throw new InvalidOperationException(message);}
    static void VerifyHeight()
    {
        using var doc=JsonDocument.Parse("""
        {"width":500,"height":420,"arrival":[25,140],"sectors":[
          {"id":"canopy","name":"Fixture de passage","origin":[0,0],"size":[500,420],
           "plate":"res://fixture.webp",
           "walkable":[[[0,10],[200,10],[200,410],[0,410]]],
           "obstacles":[[[50,200],[70,200],[70,240],[50,240]]],
           "upper":[[[100,100],[400,100],[400,180],[100,180]]],
           "ramps":[[[140,100],[235,100],[235,180],[140,180]]]}
        ]}
        """);
        var t=new NoOoluthTerrain(doc.RootElement);
        var lower=new NoOoluthTerrain.Pose(new(80,140),NoOoluthTerrain.Ground);
        Require(t.Segment(lower,new(125,140),out var same,2)&&same.Height==NoOoluthTerrain.Ground,"On reste sous la racine sur voie superposée.");
        Require(t.Segment(lower,new(350,140),out var above,2)&&above.Height==NoOoluthTerrain.Upper,"Montée uniquement par la rampe.");
        Require(t.Segment(above,new(80,140),out var returned,2)&&returned.Height==NoOoluthTerrain.Ground,"Descente de la rampe.");
        Require(!t.Segment(new(new(160,220),NoOoluthTerrain.Ground),new(320,220),out _,1),"Aucune traversée du vide sous le pont.");
        Require(t.Can(new(350,140),NoOoluthTerrain.Upper)&&!t.Can(new(350,140)),"Collision indépendante des hauteurs.");
        Require(!t.Segment(new(new(40,220),NoOoluthTerrain.Ground),new(90,220),out _,1),"Obstacle traversé par saut de position.");
        var route=t.Path(lower,new(350,140));
        Require(route.Length>0&&route[^1].Height==NoOoluthTerrain.Upper,"Le clic respecte la transition de hauteur.");
        Require(!t.Can(new(-1,30))&&!t.Can(new(530,30)),"Bord du territoire franchissable.");
        GD.Print("NOOOLUTH_HEIGHT_OK : deux voies superposées, rampe, retour et balayage.");
    }

    internal static void Verify(NoOoluth scene)
    {
        VerifyHeight();
        NoOoluthWeather.Verify();
        var terrain=scene.Terrain;
        CampaignPerformanceProof.VerifyRegionLookup(terrain);
        Require(terrain.Can(scene.Foot,scene.Height),"Arrivée non praticable.");
        Require(scene.RenderLayers.Count==16,"Seize groupes picturaux requis.");
        var ids=terrain.Regions.Select(s=>s.RegionId).Order().ToArray();
        Require(ids.SequenceEqual(new[]{"canopy","city","crags","marsh","massif","red","roots"}),"Régions métier manquantes : "+string.Join(",",ids));
        Require(terrain.PlayableSectors.Length==34&&terrain.Sectors.Count(s=>s.Decorative)==15,"Le territoire étendu doit contenir 33 lieux, une extension technique de la capitale et 15 reliefs non jouables.");
        Require(terrain.Connections.Length==38,"Les 38 raccords naturels sont requis.");
        foreach(var sector in terrain.Sectors)
        {
            Require(ResourceLoader.Exists(sector.Plate),"Peinture absente : "+sector.Id);
            foreach(var prop in sector.Props)Require(ResourceLoader.Exists(prop.Texture),"Prop absent : "+prop.Texture);
            if(!sector.Decorative)Require(terrain.Can(scene.Stand(sector))&&sector.Can(scene.Stand(sector),NoOoluthTerrain.Ground),"Aucun appui praticable dans "+sector.Id);
            else Require(!sector.Can(sector.Center,NoOoluthTerrain.Ground),"Relief décoratif traversable.");
        }
        var seen=new HashSet<string>{scene.RegionId};var observed=new HashSet<string>();
        void Observe()
        {
            foreach(var group in scene.RenderLayers)
                if(group.GetChildCount()>0)observed.Add(group.Name.ToString());
            Require(scene.ActiveChunks>0&&scene.ActiveChunks<terrain.Sectors.Length,"Les secteurs doivent rester limités autour de la caméra.");
            seen.Add(scene.RegionId);
        }
        Observe();scene.VerifyControls();
        var byId=terrain.PlayableSectors.ToDictionary(s=>s.Id);
        // Every socket is real paint and real collision. Verify each direct
        // centre lane independently, in BOTH directions, and its membership
        // in the actual native sector, not only the union of connection masks.
        foreach(var c in terrain.Connections)
        {
            Require(byId[c.From].Can(c.Start,NoOoluthTerrain.Ground)&&byId[c.To].Can(c.End,NoOoluthTerrain.Ground),
                "Appui manquant au raccord "+c.From+" / "+c.To+" "+c.Start+" "+c.End);
            Require(terrain.Segment(new(c.Start,NoOoluthTerrain.Ground),c.End,out var forward,2)&&forward.Height==NoOoluthTerrain.Ground&&
                terrain.Segment(new(c.End,NoOoluthTerrain.Ground),c.Start,out var back,2)&&back.Height==NoOoluthTerrain.Ground,
                "Raccord non franchissable "+c.From+" / "+c.To);
            GD.Print($"NOOOLUTH_SOCKET_OK {c.From} ↔ {c.To}");
        }
        // Depth-first walk: traverse every real sector without asking A*
        // for an unseen target several kilometres away. Every branch
        // returns through exactly the same legal socket.
        var visited=new HashSet<string>();
        void Walk(string id)
        {
            if(!visited.Add(id))return;
            var sector=byId[id];
            scene.TestWalk(scene.Stand(sector));Observe();
            if(sector.Belvedere!=null){scene.VerifyBelvedere(sector);Observe();}
            if(id=="roots-2"){scene.VerifyActualUpper();Observe();scene.TestWalk(scene.Stand(sector));}
            GD.Print($"NOOOLUTH_VISIT_OK {id} => {scene.RegionId} {scene.Foot} {scene.Height} chunks={scene.ActiveChunks}");
            foreach(var c in terrain.Connections.Where(c=>c.From==id||c.To==id))
            {
                bool outbound=c.From==id;string next=outbound?c.To:c.From;
                if(visited.Contains(next))continue;
                var src=outbound?c.Start:c.End;var dst=outbound?c.End:c.Start;
                scene.TestWalk(src);scene.TestWalk(dst);Observe();
                Walk(next);
                scene.TestWalk(dst);scene.TestWalk(src);Observe();
            }
        }
        Walk(terrain.Region(terrain.Arrival).Id);
        Require(visited.Count==34,"Tous les lieux n’ont pas été traversés : "+string.Join(",",byId.Keys.Except(visited)));
        Require(ids.All(seen.Contains),"Les sept biomes n’ont pas tous été traversés : "+string.Join(",",seen));
        Require(scene.Discovered.Count>=7,"La traversée n’a pas révélé tous les biomes.");
        scene.TestWalk(terrain.Arrival);Observe();
        Require(scene.Foot.DistanceTo(terrain.Arrival)<6,"Retour à l’arrivée impossible.");
        bool reduced=PlayerPreferences.Current.Reduced;
        Require(observed.Count>= (reduced?14:16),"Les groupes picturaux réellement peuplés : "+string.Join(",",observed));
        GD.Print($"NOOOLUTH_CONTINUOUS_WORLD_OK : 33 lieux / {terrain.PlayableSectors.Length} plaques jouables, {terrain.Connections.Length} raccords, {seen.Count} biomes, {observed.Count} groupes actifs, retour à l’arrivée.");
    }
}
