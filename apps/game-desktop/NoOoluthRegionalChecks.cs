using Godot;

// Natural regional access is tested against the actual geometry and pathfinder,
// not merely against an atlas line or a decorative sprite.
public partial class NoOoluth
{
    static NoOoluthTerrain.Pose GroundAt(Vector2 p)=>new(p,NoOoluthTerrain.Ground);
    void VerifyRegionalRoute()
    {
        try
        {
            var a=new Vector2(9056.5f,5040.25f);var b=new Vector2(10315,5227.5f);
            CheckClimate(terrain.Can(a)&&terrain.Can(b),"Appuis du massif invalides.");
            CheckClimate(terrain.Path(GroundAt(a),b).Length>0&&terrain.Path(GroundAt(b),a).Length>0,
                "L'appui près du bloc doit rejoindre la sortie dans les deux sens.");
            GD.Print("NOOOLUTH_REGIONAL_ROUTE_OK massif-2 aller-retour près du bloc");GetTree().Quit();
        }
        catch(Exception ex){GD.PushError("Trajet régional : "+ex);GetTree().Quit(1);}
    }
    void VerifyRegionalLab()
    {
        try
        {
            if(connected)throw new InvalidOperationException("Vérification régionale non isolée.");
            var regions=regionalRegistry.ChangedSectorIds.ToHashSet();
            CheckClimate(regions.Count==20,"Les vingt sous-zones des six biomes doivent être adaptées.");
            var biomes=new[]{"canopy","marsh","crags","red","roots","massif"};
            foreach(string biome in biomes)
                foreach(string state in NoOoluthRegionalClimate.States)
                    CheckClimate(regionalRegistry.Discoveries.Values.Any(d=>d.RegionId==biome&&d.Climate==state),
                        $"Aucune découverte climatique {biome}/{state}.");
            var all=NoOoluthRegionalClimate.States.ToDictionary(state=>state,state=>regionalRegistry.Load(state));
            foreach(var (state,t) in all)
            {
                CheckClimate(t.PlayableSectors.Length==31&&t.Sectors.Length==49&&t.Connections.Length==34&&t.Extent==new Vector2(18400,10455),
                    "Volume de la forêt modifié : "+state);
                CheckClimate(t.Can(t.Arrival),"Arrivée non protégée dans "+state);
                var byId=t.PlayableSectors.ToDictionary(s=>s.Id);
                foreach(var c in t.Connections)
                {
                    CheckClimate(byId[c.From].Can(c.Start,NoOoluthTerrain.Ground)&&byId[c.To].Can(c.End,NoOoluthTerrain.Ground)&&
                        t.Segment(GroundAt(c.Start),c.End,out var forward,2)&&forward.Height==NoOoluthTerrain.Ground&&
                        t.Segment(GroundAt(c.End),c.Start,out var backward,2)&&backward.Height==NoOoluthTerrain.Ground,
                        $"Raccord météo cassé {state} {c.From}/{c.To}.");
                }
                // Independent state-specific authoring checks. Validate all
                // base zones and every actual structural variant, not the
                // duplicate palette-only geometry in the remaining states.
                foreach(var zone in regions)
                {
                    if(state!="calm"&&!regionalRegistry.HasPhysicalVariant(zone,state))continue;
                    var s=byId[zone];
                    var ports=t.Connections.Where(c=>c.From==zone||c.To==zone)
                        .Select(c=>c.From==zone?c.Start:c.End).ToArray();
                    CheckClimate(ports.Length>0,"Aucun raccord pour "+zone);
                    // An open world may use a natural height change. The
                    // same native pathfinder must join every actual collar.
                    var local=regionalRegistry.LoadLocal(zone,state,ports[0]-s.Origin);
                    foreach(var q in ports.Skip(1))
                        CheckClimate(local.Path(GroundAt(ports[0]-s.Origin),q-s.Origin).Length>0,
                            $"Ports de {zone}/{state} non reliés {ports[0]} → {q}.");
                    foreach(var d in s.Discoveries)
                    {
                        CheckClimate(d.Climate==state&&s.Can(d.At,d.Height)&&t.Can(d.At,d.Height),
                            $"Découverte hors support {zone}/{state}/{d.Id}.");
                        var start=ports.OrderBy(p=>p.DistanceSquaredTo(d.At)).First();
                        var pathTo=local.Path(GroundAt(start-s.Origin),d.At-s.Origin);
                        CheckClimate(pathTo.Length>0&&pathTo[^1].Height==d.Height,$"Découverte non atteignable {zone}/{state}/{d.Id}.");
                        // A new physical floor and a state-specific observation
                        // on an old floor are both legitimate, but distinguish
                        // them in the evidence instead of calling every
                        // observation a new path.
                        bool newSupport=all.Any(other=>other.Key!=state&&!other.Value.Can(d.At,d.Height));
                        if(newSupport)GD.Print("NOOOLUTH_REGIONAL_SUPPORT_GATE_OK "+d.Id);
                        else GD.Print("NOOOLUTH_REGIONAL_OBSERVATION_OK "+d.Id);
                        foreach(var other in all.Where(other=>other.Key!=state))
                            CheckClimate(other.Value.PlayableSectors.All(os=>os.Discoveries.All(od=>od.Id!=d.Id)),"Découverte disponible hors de son climat : "+d.Id);
                        GD.Print($"NOOOLUTH_REGIONAL_POINT_OK {state} {zone} {d.Id} {d.At} {d.Height}");
                    }
                    if(zone=="roots-2"&&state=="calm")
                    {
                        Vector2 lower=new(1407,1015),upper=new(2411.5f,273);
                        CheckClimate(local.Can(lower,NoOoluthTerrain.Ground)&&!local.Can(lower,NoOoluthTerrain.Upper)&&local.Can(upper,NoOoluthTerrain.Upper),"Appuis distincts des nouvelles arches.");
                        var ascend=local.Path(GroundAt(lower),upper);
                        CheckClimate(ascend.Length>0&&ascend[^1].Height==NoOoluthTerrain.Upper&&local.Path(new(upper,NoOoluthTerrain.Upper),lower).Length>0,"Aller-retour des deux hauteurs.");
                    }
                    if(s.Belvedere is {} look)
                        CheckClimate(s.Can(s.Origin+look,s.BelvedereHeight),"Belvédère inaccessible "+zone+"/"+state);
                    GD.Print($"NOOOLUTH_REGIONAL_SURFACE_OK {state} {zone}");
                }
                GD.Print($"NOOOLUTH_REGIONAL_STATE_PROOF_OK {state} 34 raccords");
            }
            // Exercise the real world actor and map along one local changed
            // area, in rather than outside the continuous forest. Weather
            // can only be committed on a compatible standing surface.
            sceneProof();
            GD.Print($"NOOOLUTH_REGIONAL_CLIMATE_OK six états, {regions.Count} zones adaptées, {regionalRegistry.Discoveries.Count} découvertes, 34 raccords dans chaque état.");
            GetTree().Quit();
        }
        catch(Exception ex){GD.PushError("Laboratoire régional : "+ex);GetTree().Quit(1);}
        void sceneProof()
        {
            CheckClimate(terrain.Can(Foot,Height),"Appui initial de la campagne-laboratoire invalide.");
            VerifyControls();
            var point=terrain.PlayableSectors.First(s=>s.Id=="canopy");
            TestWalk(Stand(point));
            if(point.Belvedere!=null)VerifyBelvedere(point);
            TestWalk(terrain.Arrival);
            var position=Foot;var before=cartography.ExploredCells.ToHashSet();
            CheckClimate(ApplyClimate(NoOoluthWeather.Climate.Frost),"Le gel doit pouvoir arriver sur le refuge d’entrée.");
            CheckClimate(Foot==position&&cartography.ExploredCells.ToHashSet().IsSupersetOf(before),"Climat régional : perte de position ou de connaissance.");
            CheckClimate(ApplyClimate(NoOoluthWeather.Climate.Calm),"Retour en accalmie impossible.");
        }
    }
}
