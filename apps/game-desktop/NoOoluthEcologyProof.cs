using Godot;

internal static class NoOoluthEcologyProof
{
    static void Require(bool good,string message){if(!good)throw new InvalidOperationException(message);}
    internal static void VerifyAll(NoOoluthRegionalClimate registry)
    {
        var catalog=NoOoluthEcology.Catalog.Load();
        Require(catalog.Atlases.Count==13&&catalog.Habitats.Select(h=>h.Species.Id).Distinct().Count()==15,"Chaque espèce doit disposer d'un habitat et d'un atlas.");
        foreach(var atlas in catalog.Atlases.Values)
        {
            var texture=GD.Load<Texture2D>(atlas.Texture);
            Require(texture!=null,"Texture de faune manquante.");
            foreach(var frame in atlas.Clips.Values.SelectMany(c=>c.Frames))
                Require(new Rect2(Vector2.Zero,texture!.GetSize()).Encloses(frame.Rect)&&new Rect2(Vector2.Zero,frame.Rect.Size).HasPoint(frame.Pivot),"Cadre d'atlas hors limites : "+atlas.Id);
        }
        foreach(var key in NoOoluthRegionalClimate.States)
        {
            var climate=NoOoluthWeather.FromKey(key);var t=registry.Load(key);
            foreach(var h in catalog.Habitats.Where(h=>h.Climates.Contains(climate)))
            {
                var s=t.PlayableSectors.Single(s=>s.Id==h.Sector);
                Require(s.RegionId!="city"&&h.Species.Biomes.Contains(s.RegionId),"Habitat incompatible : "+h.Id);
                foreach(var local in h.Waypoints)
                    Require(h.Species.Motion=="aerial"||h.Species.Motion=="aquatic"&&s.ContainsWater(s.Origin+local)||
                        h.Species.Motion=="terrestrial"&&t.Can(s.Origin+local,h.Height),$"Faune hors appui {h.Id}/{key} {local}");
            }
        }
        GD.Print("NOOOLUTH_SPECIES_HABITATS_OK : 15 espèces, 13 atlas supplémentaires, 24 habitats, supports et climats.");
    }
    internal static void VerifyScene(NoOoluth scene)
    {
        Verify(scene.Terrain);
        Require(scene.EcologyTestClimate(NoOoluthWeather.Climate.Darkness),"Climat nocturne au marais.");
        VerifyWater(scene.Terrain,NoOoluthEcology.Catalog.Load());
        for(int i=0;i<32;i++)scene.EcologyTestTick(.1f);
        Require(scene.EcologySpritesFor("marsh3-salamanders")>0&&scene.EcologySprites<=48,"Faune visible dans la vraie scène et budget borné : "+scene.EcologySprites);
        var start=scene.Foot;
        var link=scene.Terrain.Connections.Single(c=>c.From=="marsh-3"&&c.To=="t3");
        scene.TestWalk(link.Start);scene.TestWalk(link.End);
        scene.TestWalk(scene.Stand(scene.Terrain.PlayableSectors.Single(s=>s.Id=="t3")));
        for(int i=0;i<32;i++)scene.EcologyTestTick(.1f);
        Require(scene.EcologySpritesFor("marsh3-salamanders")==0&&scene.EcologySprites<=48,"Les populations hors cadre ne conservent pas de sprites.");
        scene.TestWalk(link.End);scene.TestWalk(link.Start);scene.TestWalk(start);
        for(int i=0;i<32;i++)scene.EcologyTestTick(.1f);
        Require(scene.EcologySpritesFor("marsh3-salamanders")>0,"Les populations reviennent après le streaming.");
        Require(scene.EcologyTestClimate(NoOoluthWeather.Climate.Calm),"Retour à l’accalmie.");
        scene.EcologyTestTick(.1f);Require(scene.EcologySpritesFor("marsh3-salamanders")==0&&scene.EcologySprites<=48,"Population adaptée après changement de climat.");
        GD.Print("NOOOLUTH_ECOLOGY_SCENE_OK : vraie scène, faune visible, météo et culling.");
    }
    internal static void Verify(NoOoluthTerrain terrain)
    {
        var catalog=NoOoluthEcology.Catalog.Load();
        Require(catalog.Species.Count==15 && catalog.Species.ContainsKey("noctaires") && !catalog.Species.ContainsKey("veilleurs"),"Catalogue distinct des Veilleurs du temple.");
        var habitat=catalog.Habitats.Single(h=>h.Id=="marsh3-salamanders");
        var sim=new NoOoluthEcology.Simulation(catalog);
        var s=terrain.PlayableSectors.Single(s=>s.Id==habitat.Sector);
        Vector2 viewer=s.Origin+habitat.Center;
        sim.Advance(3,NoOoluthWeather.Climate.Darkness);
        var first=sim.Sample(habitat,0,habitat.Center,true);
        Require(first.Alpha>0&&first.Position!=Vector2.Zero,"Colonie présente dans l'obscurité.");
        sim.Advance(3,NoOoluthWeather.Climate.Darkness);
        var next=sim.Sample(habitat,0,habitat.Center,true);
        Require(first.Position.DistanceTo(next.Position)>1,"Nage animée.");
        var reduced=sim.Sample(habitat,0,habitat.Center,true,true);
        sim.Advance(1,NoOoluthWeather.Climate.Darkness);
        Require(sim.Sample(habitat,0,habitat.Center,true,true).Position==reduced.Position,"Mouvement réduit stable.");
        Require(sim.Level(habitat,s.Origin,viewer)==NoOoluthEcology.Detail.Near &&
            sim.Level(habitat,s.Origin,viewer+Vector2.One*5000)==NoOoluthEcology.Detail.Offscreen,"Niveaux de simulation.");
        sim.Advance(3,NoOoluthWeather.Climate.Frost);
        Require(sim.Sample(habitat,0,habitat.Center,true).Alpha==0,"Colonie cachée au gel.");
        VerifyWater(terrain,catalog);
        GD.Print("NOOOLUTH_ECOLOGY_OK : 15 espèces, noms, habitat, trois niveaux, activité par climat et mouvement réduit.");
    }
    static void VerifyWater(NoOoluthTerrain terrain,NoOoluthEcology.Catalog catalog)
    {
        foreach(var h in catalog.Habitats)
        {
            var owner=terrain.PlayableSectors.Single(v=>v.Id==h.Sector);
            Require(owner.Bounds.HasPoint(owner.Origin+h.Center),"Habitat hors secteur.");
            if(h.Species.Render=="newt")for(int i=0;i<64;i++){float angle=i*Mathf.Tau/64;var p=owner.Origin+h.Center+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*h.Radius;Require(owner.ContainsWater(p),"Trajet aquatique hors eau : "+h.Id+" "+p);}
        }
    }
}
