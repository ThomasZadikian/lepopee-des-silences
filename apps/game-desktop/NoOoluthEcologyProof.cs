using Godot;

internal static class NoOoluthEcologyProof
{
    static void Require(bool good,string message){if(!good)throw new InvalidOperationException(message);}
    internal static void VerifyAll(NoOoluthRegionalClimate registry)
    {
        NoOoluthMotionProof.Verify();
        var catalog=NoOoluthEcology.Catalog.Load();
        Require(catalog.Atlases.Count==13&&catalog.Habitats.Select(h=>h.Species.Id).Distinct().Count()==15,"Chaque espèce doit disposer d'un habitat et d'un atlas.");
        foreach(var atlas in catalog.Atlases.Values)
        {
            var texture=GD.Load<Texture2D>(atlas.Texture);
            Require(texture!=null,"Texture de faune manquante.");
            foreach(var frame in atlas.Clips.Values.SelectMany(c=>c.Frames))
                Require(new Rect2(Vector2.Zero,texture!.GetSize()).Encloses(frame.Rect)&&new Rect2(Vector2.Zero,frame.Rect.Size).HasPoint(frame.Pivot),"Cadre d'atlas hors limites : "+atlas.Id);
        }
        var unfrozen=registry.Load("calm").PlayableById["basin"];
        foreach(var key in NoOoluthRegionalClimate.States)
        {
            var climate=NoOoluthWeather.FromKey(key);var t=registry.Load(key);
            foreach(var h in catalog.Habitats.Where(h=>h.Climates.Contains(climate)))
            {
                var s=t.PlayableSectors.Single(s=>s.Id==h.Sector);
                Require(s.RegionId!="city"&&h.Species.Biomes.Contains(s.RegionId),"Habitat incompatible : "+h.Id);
                if(h.Species.Id is "oreanes" or "veloceres")VerifyHerd(catalog,h,t,climate,s.Origin);
                if(h.Id=="fouisseurs-craie-fossiles")
                {
                    var burrow=new NoOoluthEcology.Simulation(catalog);
                    bool cloud=false;
                    for(int i=0;i<100;i++)
                    {
                        burrow.Advance(h.Period/100f,climate);
                        var a=burrow.Sample(h,0,Vector2.Zero,false);
                        if(a.Dust>0){Require(a.Action=="special","Poussière pendant la marche.");cloud=true;}
                    }
                    Require(cloud&&burrow.Sample(h,0,Vector2.Zero,false,true).Dust==0,"Poussière des Fouisseurs.");
                }
                if(NoOoluthEcologyView.UnderIce(h,key))
                {
                    Require(h.Waypoints.Length>0&&h.Waypoints.All(p=>unfrozen.ContainsWater(unfrozen.Origin+p)&&
                        ((p-h.Center)/h.Radius).LengthSquared()<=1),"Circuit sous la glace hors de la vasque");
                    continue;
                }
                foreach(var local in h.Waypoints)
                    Require(h.Species.Motion=="aerial"||h.Species.Motion=="aquatic"&&s.ContainsWater(s.Origin+local)||
                        h.Species.Motion=="terrestrial"&&t.Can(s.Origin+local,h.Height),$"Faune hors appui {h.Id}/{key} {local}");
            }
        }
        // Exercise the GDScript render-only swimmers against the actual
        // four nightly water masks, including every avoidance direction.
        var script=GD.Load<GDScript>("res://assets/noooluth-bassin/habitat.gd");
        foreach(int mask in Enumerable.Range(0,4))
        {
            var basin=registry.Load("dark",mask).PlayableSectors.Single(s=>s.Id=="basin");
            var layer=new Node2D();layer.SetScript(script);
            foreach(var polygon in basin.Water)layer.Call("add_water_mask",polygon.Select(p=>p/basin.Size*new Vector2(1672,941)).ToArray());
            Require(layer.Call("verify_water_tracks").AsBool(),"Salamandres hors eau (masque "+mask+")");layer.Free();
        }
        GD.Print("NOOOLUTH_HERDS_OK : cycles complets, haltes, appuis et fuite.");
        GD.Print("NOOOLUTH_SPECIES_HABITATS_OK : 15 espèces, 13 atlas supplémentaires, 25 habitats, supports et climats.");
    }
    static void VerifyHerd(NoOoluthEcology.Catalog catalog,NoOoluthEcology.Habitat h,NoOoluthTerrain terrain,
        NoOoluthWeather.Climate climate,Vector2 origin)
    {
        var sim=new NoOoluthEcology.Simulation(catalog);
        bool Land(Vector2 at)=>terrain.Can(origin+at,h.Height);
        Vector2[] feet=new Vector2[h.Count];
        float[] walked=new float[h.Count];
        bool flight=false,rest=false;
        int n=Mathf.CeilToInt(h.Period*10);
        var viewer=h.Center+Vector2.One*5000;
        for(int step=0;step<n+80;step++)
        {
            if(step==n)viewer=feet[0]+Vector2.Left*10;
            sim.Advance(.1f,climate);
            for(int i=0;i<h.Count;i++)
            {
                var a=sim.Sample(h,i,viewer,true,false,Land);
                Require(a.Alpha>0&&Land(a.Position),"Appui perdu "+h.Id);
                float distance=step==0?0:feet[i].DistanceTo(a.Position);
                Require(distance<=16.15f,"Saut de position "+h.Id);
                feet[i]=a.Position;
                walked[i]+=distance;
                if(step>=n&&a.Action=="flight")flight=true;
                if(step>=n+50)Require(a.Action!="flight","Panique répétée devant un joueur immobile "+h.Id);
                if(a.Action=="special"&&distance<.01f)rest=true;
            }
        }
        GD.Print($"HERD {h.Id} {climate} {walked.Min():0}..{walked.Max():0} repos={rest} fuite={flight}");
        if(h.Id=="veloceres-plateau")
        {
            var herd=new NoOoluthHerd(h,.33f);
            for(int i=0;i<45;i++)herd.Update(i*.1,h.Center+Vector2.One*5000,true,false,0,Land);
            Require(herd.Lookout(0,false)&&!herd.Lookout(1,false),"La sentinelle ne précède pas le groupe.");
            for(int i=45;i<=50;i++)herd.Update(i*.1,h.Center+Vector2.One*5000,true,false,0,Land);
            var line=Enumerable.Range(0,h.Count).Select(i=>herd.Pose(i,1,false)).ToArray();
            herd.Update(5.1,h.Center+Vector2.One*5000,true,false,0,Land);
            Require(line.All(a=>a.Action=="idle"&&a.Frame==4)&&line.Select((a,i)=>herd.Pose(i,1,false).Position==a.Position).All(x=>x)
                &&!herd.Lookout(0,true),"Arrêt du troupeau ou réduction des animations.");
        }
        if(h.Id=="oreanes-gue")
        {
            var herd=new NoOoluthHerd(h,.33f);
            herd.Update(0,Vector2.Zero,true,false,0,Land);
            var young=herd.Pose(1,1,false).Position;
            for(int i=1;i<=35;i++)herd.Update(i*.05,young+Vector2.Right*(260-6*i),true,false,0,Land);
            Require(herd.Protecting,"Les Oréanes ne protègent pas le petit à l’approche du marcheur.");
            for(int i=36;i<=260;i++)herd.Update(i*.05,young+Vector2.Right*50,true,false,0,Land);
            Require(!herd.Protecting,"Alerte entretenue par un observateur immobile.");
        }
        Require(walked.Min()>(h.Species.Id=="oreanes"?h.Period*21:120)&&rest,"Troupeau figé ou sans halte "+h.Id);
        Require(h.Species.Id!="veloceres"||flight,"Fuite absente "+h.Id);
    }
    internal static void VerifyScene(NoOoluth scene)
    {
        Verify(scene.Terrain);
        Require(scene.EcologyTestClimate(NoOoluthWeather.Climate.Darkness),"Climat nocturne au marais.");
        VerifyWater(scene.Terrain,NoOoluthEcology.Catalog.Load());
        for(int i=0;i<32;i++)scene.EcologyTestTick(.1f);
        Require(scene.EcologySpritesFor("marsh3-salamanders")>0&&scene.EcologySprites<=48,"Faune visible dans la vraie scène et budget borné : "+scene.EcologySprites);
        var beforePause=scene.EcologySpritesFor("marsh3-salamanders");
        scene.EcologyTestPause();
        Require(scene.EcologySpritesFor("marsh3-salamanders")==beforePause,"Une pause ne doit pas détruire les habitants visibles.");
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
        for(int i=0;i<32;i++)scene.EcologyTestTick(.1f);
        Require(scene.EcologySpritesFor("marsh3-salamanders")==0&&scene.EcologySprites<=48,"Population adaptée après fondu climatique.");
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
        sim.Advance(1,NoOoluthWeather.Climate.Frost);
        Require(sim.Sample(habitat,0,habitat.Center,true).Alpha is >0 and <1,"Fondu de la colonie, pas de disparition immédiate.");
        sim.Advance(2,NoOoluthWeather.Climate.Frost);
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

public partial class NoOoluth
{
    internal void EcologyTestPause()=>scenery.EcologyTestPause();
}
