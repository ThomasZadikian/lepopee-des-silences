using Godot;

public partial class NoOoluth
{
    // Diagnostic output only, on the production rendered scene. Start points
    // are explicit legal showcase fixtures; no save or narrative is written.
    async Task SampleFrame(string path,float seconds=0)
    {
        if(seconds>0)Layout(0,seconds);
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        using var img=GetViewport().GetTexture().GetImage();
        if(img.IsEmpty()||img.SavePng(path)!=Error.Ok)throw new IOException("Capture de No’Ooluth : "+path);
    }
    void GalleryClimate(NoOoluthWeather.Climate c)
    {
        StopMovement();pose=GroundAt(terrain.Arrival);focus=Foot;UpdateProgress(false);Layout(0,0);
        if(!ApplyClimate(c))throw new InvalidOperationException("Capture de climat sur l'arrivage sûr : "+c);
    }
    void GalleryPose(NoOoluthTerrain.Pose target)
    {
        if(!terrain.Can(target.Foot,target.Height))throw new InvalidOperationException("Point de capture sans appui "+target);
        pose=target;focus=Foot;StopMovement();UpdateProgress(false);Layout(0,0);
    }
    NoOoluthTerrain.Pose HabitatView(NoOoluthEcology.Habitat h)
    {
        var owner=terrain.PlayableSectors.Single(s=>s.Id==h.Sector);
        Vector2 center=owner.Origin+h.Center;
        if(h.Species.Id=="oreanes")center=owner.Origin+scenery.Ecology.Sample(h,0,h.Center,false).Position+new Vector2(130,210);
        var fallback=Stand(owner);
        var recovered=terrain.RecoverPose(new(center,NoOoluthTerrain.Ground),fallback);
        if(recovered.Foot.DistanceTo(center)<700)return recovered;
        return new(fallback,NoOoluthTerrain.Ground);
    }
    async void CaptureForestGallery(string directory)
    {
        try
        {
            if(connected)throw new InvalidOperationException("Galerie de validation non isolée.");
            SetProcess(false);Directory.CreateDirectory(directory);
            // Six climatic paintings per biome, including the two authored
            // extensions and the sheltered capital.
            string[] areas=["canopy","marsh","crags","red","roots","massif","city","ammonites","living-vault"];
            foreach(var key in NoOoluthRegionalClimate.States)
            {
                GalleryClimate(ParseClimate(key));
                foreach(var area in areas)
                {
                    bool specific=area is "ammonites" or "living-vault";
                    var sectorList=terrain.PlayableSectors.Where(s=>specific?s.Id==area:s.RegionId==area).ToArray();
                    var sector=sectorList.FirstOrDefault(s=>s.Discoveries.Any(d=>d.Climate==key))??sectorList.FirstOrDefault(s=>s.Id==area)??sectorList.First();
                    var discovery=sector.Discoveries.FirstOrDefault(d=>d.Climate==key);
                    var target=discovery!=null?new NoOoluthTerrain.Pose(discovery.At,discovery.Height):new(Stand(sector),NoOoluthTerrain.Ground);
                    GalleryPose(target);
                    for(int i=0;i<8;i++){Layout(0,.35f);await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
                    var file=Path.Combine(directory,area+"-"+key+".png");await SampleFrame(file);
                    GD.Print($"NOOOLUTH_GALLERY_FRAME_OK {area} {key} {sector.Id} {Foot}");
                }
            }
            // Each actual species at an authored active habitat, game scale,
            // not a contact sheet pasted onto a synthetic background.
            var catalog=scenery.Ecology.Catalog;
            foreach(var species in catalog.Species.Values)
            {
                var h=catalog.Habitats.First(h=>h.Species.Id==species.Id);
                GalleryClimate(h.Climates[0]);GalleryPose(HabitatView(h));
                for(int i=0;i<12;i++){Layout(0,.35f);await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
                if(EcologySpritesFor(h.Id)==0)throw new InvalidOperationException("Espèce non visible dans la scène : "+h.Id);
                await SampleFrame(Path.Combine(directory,"faune-"+species.Id+".png"));
                GD.Print($"NOOOLUTH_GALLERY_FAUNA_OK {species.Id} {EcologySpritesFor(h.Id)}");
            }
            // Cartographic overview is explicitly a full-reveal developer
            // fixture, not a player's discoveries. The individual biome
            // pictures above retain only actual sample locations.
            cartography.RevealAllForPreview();knownClimateRoutes.UnionWith(terrain.Routes.Select(r=>r.Id));
            foreach(var key in NoOoluthRegionalClimate.States)
            {
                GalleryClimate(ParseClimate(key));RefreshClimateMap();cartography.OpenMap();
                await SampleFrame(Path.Combine(directory,"atlas-"+key+".png"));
                cartography.CloseMap();GD.Print("NOOOLUTH_GALLERY_ATLAS_OK "+key);
            }
            GetTree().Quit();
        }
        catch(Exception ex){GD.PushError("Galerie native : "+ex);GetTree().Quit(1);}
    }
    async void CaptureForestClips(string directory)
    {
        try
        {
            if(connected)throw new InvalidOperationException("Vidéo de validation non isolée.");
            SetProcess(false);Directory.CreateDirectory(directory);
            const int fps=20;
            async Task Frame(string clip,int frame)
            {
                string folder=Path.Combine(directory,clip);Directory.CreateDirectory(folder);
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                using var img=GetViewport().GetTexture().GetImage();if(img.IsEmpty()||img.SavePng(Path.Combine(folder,$"{frame:D4}.png"))!=Error.Ok)
                    throw new IOException("Image vidéo native.");
            }
            // Each clip follows actual authored route coordinates with swept
            // movement. Sample a contiguous portion of a longer traversal.
            foreach(var id in new[]{"calm-1","frost-1","dry-1","storm-1","dark-1","transition-2"})
            {
                var p=regionalRegistry.Traversals.Passages.Single(x=>x.Id==id);GalleryClimate(ParseClimate(p.Climate));
                var route=terrain.Routes.Single(r=>r.Id==p.RouteId);
                var points=route.Points;
                // Find the actual starting height (some new paths start on a deck).
                string height=terrain.Can(points[0])?NoOoluthTerrain.Ground:NoOoluthTerrain.Upper;
                var start=new NoOoluthTerrain.Pose(points[0],height);GalleryPose(start);
                var prior=start;
                foreach(var q in points.Skip(1))
                {
                    if(!terrain.Segment(prior,q,out var step,1.3f))throw new InvalidOperationException("Vidéo de traversée interrompue "+id);
                    path.Enqueue(step);prior=step;
                }
                // Follow five seconds of real footsteps.
                for(int i=0;i<100;i++){Tick(1f/fps,false);await Frame("passage-"+id,i);}
                GD.Print("NOOOLUTH_NATIVE_CLIP_OK "+id);
            }
            foreach(var id in new[]{"oreanes","veloceres","cuirasses-tuf","leviathins","papillons-lunaires","salamandres-luminescentes","ecorchebrumes","noctaires"})
            {
                var h=scenery.Ecology.Catalog.Habitats.First(x=>x.Species.Id==id);
                GalleryClimate(h.Climates[0]);GalleryPose(HabitatView(h));Layout(0,3);
                for(int i=0;i<80;i++){Tick(1f/fps,false);await Frame("faune-"+id,i);}
                GD.Print("NOOOLUTH_NATIVE_CLIP_OK "+id);
            }
            GetTree().Quit();
        }
        catch(Exception ex){GD.PushError("Vidéos natives : "+ex);GetTree().Quit(1);}
    }
}
