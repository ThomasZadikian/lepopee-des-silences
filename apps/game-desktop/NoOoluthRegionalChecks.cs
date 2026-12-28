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
    static void VerifyFloodAndDeck(Dictionary<string,NoOoluthTerrain> all)
    {
        var calm=all["calm"];var storm=all["storm"];
        var bank=storm.PlayableSectors.Single(s=>s.Id=="crags-2");
        var wet=bank.Origin+new Vector2(980,1000);
        CheckClimate(calm.Can(wet)&&!storm.Can(wet),"La crue doit fermer la terrasse basse.");
        var safe=storm.RecoverPose(GroundAt(wet),storm.Arrival);
        CheckClimate(bank.Can(safe.Foot,safe.Height)&&storm.Region(safe.Foot)==bank,"Ancienne sauvegarde de crue déplacée hors des crêtes.");
        foreach(var (state,t) in all)
        {
            foreach(var trace in t.Routes.Where(r=>r.State is NoOoluthCartography.Access.Open or NoOoluthCartography.Access.Temporary))
                for(int i=1;i<trace.Points.Length;i++)
                {
                    Vector2 a=trace.Points[i-1],b=trace.Points[i];
                    int count=Math.Max(1,Mathf.CeilToInt(a.DistanceTo(b)/3));
                    for(int j=0;j<=count;j++)
                    {
                        Vector2 q=a.Lerp(b,j/(float)count);
                        if(!t.Can(q)&&!t.Can(q,NoOoluthTerrain.Upper))
                            throw new InvalidOperationException($"Carte sans appui {state}/{trace.Id} {q}");
                    }
                }
            var arch=t.PlayableSectors.Single(s=>s.Id=="roots-2");
            var deck=arch.Cuts.Single(c=>c.Deck);
            int z=NoOoluthScenery.CutDepth(deck,arch.Origin);
            var p=arch.Origin+new Vector2(1438.5f,378);
            CheckClimate(t.Can(p,NoOoluthTerrain.Upper)&&NoOoluthScenery.ActorDepth(GroundAt(p))<z&&
                z<NoOoluthScenery.ActorDepth(new(p,NoOoluthTerrain.Upper)),"Ordre du tablier "+state);
            foreach(var (id,climate) in new[]{("red-3-corolla-loop","dark"),("massif-2-e2-reflux","transition"),("marsh-2-d2-frozen-island","frost")})
            {
                var route=t.Routes.Single(r=>r.Id==id);
                CheckClimate((route.State==NoOoluthCartography.Access.Temporary)==(state==climate)&&
                    (state==climate||route.State==NoOoluthCartography.Access.Closed),"Accès carte "+id);
                if(state!=climate)continue;
                CheckClimate(route.Points.Any(q=>!calm.Can(q)),"Sol temporaire absent "+id);
                for(int i=1;i<route.Points.Length;i++)
                {
                    var a=route.Points[i-1];var b=route.Points[i];
                    CheckClimate(t.Segment(GroundAt(a),b,out _,1)&&t.Segment(GroundAt(b),a,out _,1),"Appui interrompu "+id);
                }
            }
        }
        GD.Print("NOOOLUTH_FLOOD_DECK_OK : reprise, tablier, trois tracés aller-retour et états de carte.");
    }
    // The alpha fern-tree silhouette includes broad soft fronds. Only the
    // rooted trunk is solid, and its contact drives the Y sort independently
    // from the bottom of the texture.
    static void VerifyTrunkContacts(Dictionary<string,NoOoluthTerrain> all)
    {
        foreach(var (state,t) in all)
            foreach(string id in new[]{"roots-2","roots-3","living-vault"})
            {
                var s=t.PlayableSectors.Single(z=>z.Id==id);
                var tree=s.Props.Single(p=>p.Texture.EndsWith("forest-fern-tree.webp",StringComparison.Ordinal));
                var anchor=s.Origin+tree.Contact;
                var fronds=s.Origin+tree.Foot;
                CheckClimate(tree.DepthAnchor.HasValue&&tree.Height==NoOoluthTerrain.Upper&&tree.BlockingRadius==0&&
                    tree.Contact.Y<tree.Foot.Y&&s.Obstructs(anchor,tree.Height)&&!s.Can(anchor,tree.Height),
                    $"Tronc non solide ou ancre incorrecte {id}/{state}");
                CheckClimate(!s.Obstructs(fronds,tree.Height)&&s.Can(fronds,tree.Height),
                    $"Les feuilles au sol ne doivent pas bloquer {id}/{state}");
                // The new upper footprint cannot obstruct the lower route.
                CheckClimate(s.Obstructs(anchor,NoOoluthTerrain.Upper)&&
                    !s.Obstructs(anchor,NoOoluthTerrain.Ground),
                    $"Empreinte de tronc sur le mauvais étage {id}/{state}");
                GD.Print($"NOOOLUTH_TRUNK_CONTACT_OK {state} {id} solid={anchor} fronds={fronds}");
            }
    }
    static void VerifyRigidPropContacts(Dictionary<string,NoOoluthTerrain> all)
    {
        foreach(var (state,t) in all)
        {
            int solids=0;
            foreach(var sector in t.PlayableSectors)
                foreach(var prop in sector.Props.Where(p=>p.DepthAnchor.HasValue&&p.BlockingRadius>0))
                {
                    var q=sector.Origin+prop.Contact;
                    CheckClimate(sector.Obstructs(q,prop.Height)&&!sector.Can(q,prop.Height)&&!t.Can(q,prop.Height),$"Pied solide traversable {state}/{sector.Id}/{prop.Texture}");
                    var z=NoOoluthScenery.PropDepth(prop,sector.Origin);
                    CheckClimate(NoOoluthScenery.ActorDepth(new(q-new Vector2(0,24),prop.Height))<z&&
                        z<NoOoluthScenery.ActorDepth(new(q+new Vector2(0,24),prop.Height)),$"Profondeur d'objet rigide {state}/{sector.Id}/{prop.Texture}");
                    solids++;
                }
            var basin=t.PlayableById["basin"];
            var group=basin.Props.Single(p=>p.Texture.EndsWith("forest-pebbles.webp")&&p.Size.X>200);
            foreach(var q in new[]{group.Foot+new Vector2(-.11f*group.Size.X,-.15f*group.Size.Y),group.Contact})
                CheckClimate(basin.Obstructs(basin.Origin+q,group.Height),$"Rocher du bassin sans empreinte {state}");
            GD.Print($"NOOOLUTH_RIGID_PROPS_OK {state}: {solids} contacts individuels et deux pierres du bassin.");
        }
    }
    // The paint audit also flagged distant anchors. The five marsh tree crowns
    // are intentionally separate from their trunks, paired by the exact root
    // anchor; the living vault's second cut is an upper deck, not a trunk.
    static void VerifyAuthoredOcclusionAnchors(Dictionary<string,NoOoluthTerrain> all)
    {
        foreach(var (state,t) in all)
        {
            foreach(var (id,anchor) in new (string,Vector2)[]{("marsh",new(2116,412)),("marsh",new(1720,1083)),
                ("marsh-2",new(488,1347)),("marsh-3",new(1900,484)),("marsh-3",new(2520,1375))})
            {
                var s=t.PlayableById[id];
                var pair=s.Cuts.Where(c=>c.Layer==10&&c.Anchor==anchor).ToArray();
                var contact=s.Origin+anchor;
                CheckClimate(pair.Length==2&&pair.All(c=>c.Height==NoOoluthTerrain.Ground)&&
                    NoOoluthScenery.CutDepth(pair[0],s.Origin)==NoOoluthScenery.CutDepth(pair[1],s.Origin)&&
                    s.Obstructs(contact,NoOoluthTerrain.Ground),$"Couronne et pied désolidarisés {state}/{id}/{anchor}.");
            }
            var vault=t.PlayableById["living-vault"];
            var deck=vault.Cuts.Single(c=>c.Deck);
            var fixedRoot=vault.Cuts.Single(c=>c.Layer==10&&c.Anchor==new Vector2(563.5f,392f));
            var root=vault.Origin+fixedRoot.Anchor;
            CheckClimate(deck.Height==NoOoluthTerrain.Upper&&NoOoluthScenery.CutDepth(deck,vault.Origin)==150&&
                !vault.Can(root,NoOoluthTerrain.Ground)&&!vault.Can(root,NoOoluthTerrain.Upper),
                $"Tablier et racine sur le mauvais étage {state}.");
            foreach(var id in new[]{"canopy-2","canopy-3"})
            {
                var s=t.PlayableById[id];
                foreach(var cut in s.Cuts.Where(c=>c.Layer==13))
                {
                    var q=s.Origin+cut.Anchor;
                    var z=NoOoluthScenery.CutDepth(cut,s.Origin);
                    CheckClimate(z>NoOoluthScenery.ActorDepth(GroundAt(q))&&z>NoOoluthScenery.ActorDepth(new(q,NoOoluthTerrain.Upper)),
                        $"Premier plan incohérent {state}/{id}.");
                }
            }
        }
        GD.Print("NOOOLUTH_AUTHORED_OCCLUSION_OK : couronnes, tabliers et premier plan sur six climats.");
    }
    // G3 in drought contains a fallen trunk, resting on the ground. The
    // seven interior witnesses used in the audit were all traversable.
    // Neighbouring open trails must stay walkable after adding its footprint.
    static void VerifyFallenTrunk(Dictionary<string,NoOoluthTerrain> all)
    {
        var dry=all["dry"];
        var s=dry.PlayableById["canopy-3"];
        var witnesses=new Vector2[]{new(610,1150),new(660,1175),new(700,1190),new(590,1060),new(620,1020),new(660,1020),new(720,990)};
        var cut=s.Cuts.Single(c=>c.Layer==12&&c.Anchor.IsEqualApprox(new(610.4f,1251.6f)));
        foreach(var point in witnesses)
        {
            var q=s.Origin+point;
            CheckClimate(Geometry2D.IsPointInPolygon(point,cut.Poly)&&s.Obstructs(q,NoOoluthTerrain.Ground)&&
                !s.Exact(q,NoOoluthTerrain.Ground)&&!dry.Can(q),
                $"Tronc tombé de G3 traversable en sécheresse : {point}");
        }
        foreach(var point in new Vector2[]{new(756,946.4f),new(850,1250),new(870,1120),new(500,900)})
            CheckClimate(s.Can(s.Origin+point,NoOoluthTerrain.Ground)&&dry.Can(s.Origin+point),
                $"Passage adjacent au tronc de G3 fermé : {point}");
        GD.Print("NOOOLUTH_FALLEN_TRUNK_OK dry: 7 contacts solides, 4 appuis voisins libres.");
    }
    void VerifyMixedNightGlaze()
    {
        // The global climate remains old during a deferred seasonal switch.
        // Night shading must follow the actual terrain under the player.
        foreach(var (target,held,expected,other) in new[]{("calm","dark",1f,0f),("dark","calm",0f,1f)})
        {
            var mixed=regionalRegistry.Load(target,0,new Dictionary<string,string>{{"canopy",held}});
            CheckClimate(mixed.Region(mixed.Arrival).Id=="canopy","Repère du test mixte hors canopée.");
            var otherSector=mixed.PlayableById["red-2"];
            CheckClimate(mixed.Region(otherSector.Center).Id==otherSector.Id,"Repère du test mixte hors Membranes.");
            CheckClimate(LocalNightDarkness(mixed,mixed.Arrival)==expected&&LocalNightDarkness(mixed,otherSector.Center)==other,
                $"Filtre de nuit du climat local incorrect {held} → {target}.");
        }
        GD.Print("NOOOLUTH_MIXED_NIGHT_GLAZE_OK : obscurité retenue et nouveau climat.");
    }
    async void VerifyRegionalLab()
    {
        try
        {
            if(connected)throw new InvalidOperationException("Vérification régionale non isolée.");
            var regions=regionalRegistry.ChangedSectorIds.ToHashSet();
            CheckClimate(regions.Count==28,"Les vingt-huit registres de variantes doivent être adaptés.");
            var biomes=new[]{"canopy","marsh","crags","red","roots","massif"};
            foreach(string biome in biomes)
                foreach(string state in NoOoluthRegionalClimate.States)
                    CheckClimate(regionalRegistry.Discoveries.Values.Any(d=>d.RegionId==biome&&d.Climate==state),
                        $"Aucune découverte climatique {biome}/{state}.");
            var all=NoOoluthRegionalClimate.States.ToDictionary(state=>state,state=>regionalRegistry.Load(state));
            VerifyFloodAndDeck(all);
            VerifyVisualWeatherMasks(all);
            VerifyTrunkContacts(all);
            VerifyRedOcclusion(all);
            VerifyPaintedDepth(all);
            VerifyRigidPropContacts(all);
            VerifyAuthoredOcclusionAnchors(all);
            VerifyFallenTrunk(all);
            VerifyMixedNightGlaze();
            foreach(var (state,t) in all)
            {
                CheckClimate(t.PlayableSectors.Length==34&&t.Sectors.Count(s=>!s.TechnicalOverlay)==49&&t.Connections.Length==38&&t.Extent==new Vector2(18400,10455),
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
                    if(!byId.ContainsKey(zone))continue; // technical relay is tested in the traversal proof.
                    if(state!="calm"&&!regionalRegistry.HasPhysicalVariant(zone,state))continue;
                    var s=byId[zone];
                    for(int y=7;y<s.Size.Y;y+=19)for(int x=5;x<s.Size.X;x+=19)
                    {
                        var q=s.Origin+new Vector2(x,y);
                        if(s.Can(q,NoOoluthTerrain.Ground)!=s.Exact(q,NoOoluthTerrain.Ground))
                            throw new InvalidOperationException($"Index de collision incorrect {state} {zone} {q}");
                    }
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
                GD.Print($"NOOOLUTH_REGIONAL_STATE_PROOF_OK {state} 38 raccords");
            }
            // Exercise the real world actor and map along one local changed
            // area, in rather than outside the continuous forest. Weather
            // can only be committed on a compatible standing surface.
            sceneProof();
            // The eastern landing on this terrace survives all six states.
            // Test every ordered change via the actual asynchronous loader.
            var anchor=Foot;
            int swaps=0;
            async Task Switch(NoOoluthWeather.Climate next)
            {
                if(currentClimate==next)return;
                QueueRegionalClimate(next);
                for(int frame=0;frame<900&&regionalPreparing!=null;frame++)
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                CheckClimate(currentClimate==next&&pendingClimate==null&&regionalRequests.Count==0&&
                    Foot==anchor&&terrain.Can(Foot,Height)&&NativeProfile.NoOoluth.Climate==ClimateKey(next),
                    $"Préchargement ou reprise incorrecte {next}.");
            }
            foreach(var origin in Enum.GetValues<NoOoluthWeather.Climate>())
                foreach(var target in Enum.GetValues<NoOoluthWeather.Climate>())
                    if(origin!=target){await Switch(origin);await Switch(target);swaps++;}
            GD.Print($"NOOOLUTH_PREWARM_OK : {swaps} changements orientés sur l’appui haut des crêtes.");
            GD.Print($"NOOOLUTH_REGIONAL_CLIMATE_OK six états, {regions.Count} zones adaptées, {regionalRegistry.Discoveries.Count} découvertes, 38 raccords dans chaque état.");
            GetTree().Quit();
        }
        catch(Exception ex){GD.PushError("Laboratoire régional : "+ex);GetTree().Quit(1);}
        void sceneProof()
        {
            CheckClimate(terrain.Can(Foot,Height),"Appui initial de la campagne-laboratoire invalide.");
            VerifyControls();
            var point=terrain.PlayableSectors.First(s=>s.Id=="canopy");
            TestWalk(Stand(point));
            Layout(0,0);scenery.VerifyDepth(point);Layout(0,0);
            if(point.Belvedere!=null)VerifyBelvedere(point);
            TestWalk(terrain.Arrival);
            var position=Foot;var before=cartography.ExploredCells.ToHashSet();
            CheckClimate(ApplyClimate(NoOoluthWeather.Climate.Frost),"Le gel doit pouvoir arriver sur le refuge d’entrée.");
            CheckClimate(Foot==position&&cartography.ExploredCells.ToHashSet().IsSupersetOf(before),"Climat régional : perte de position ou de connaissance.");
            CheckClimate(ApplyClimate(NoOoluthWeather.Climate.Calm),"Retour en accalmie impossible.");
            var river=terrain.PlayableSectors.Single(s=>s.Id=="crags-2");
            pose=GroundAt(river.Origin+new Vector2(980,1000)); // isolated setup on old low terrace
            Vector2 dryFoot=Foot;
            CheckClimate(!ApplyClimate(NoOoluthWeather.Climate.Storm)&&Foot==dryFoot&&currentClimate==NoOoluthWeather.Climate.Calm,
                "La crue doit attendre le retour à pied.");
            TestWalk(river.Origin+new Vector2(1785,948.5f));
            CheckClimate(currentClimate==NoOoluthWeather.Climate.Storm&&pendingClimate==null&&terrain.Can(Foot),
                "La crue doit reprendre après évacuation.");
            GD.Print("NOOOLUTH_EVACUATION_OK : crue différée, évacuation à pied.");
        }
    }
}

internal sealed partial class NoOoluthScenery
{
    internal void VerifyDepth(NoOoluthTerrain.Sector s)
    {
        static void Require(bool ok,string detail)
        {
            if(!ok)throw new InvalidOperationException("Profondeur de la canopée · "+detail);
        }
        var c=chunks[s.Id];
        var mist=c.Mist!;
        var sun=c.Sun!;
        var trunk=c.Nodes[10]!.GetChildren().OfType<Polygon2D>().First();
        var fixedTrunk=trunk.GlobalTransform;
        var fixedSoil=c.Nodes[2]!.GlobalTransform;
        var fern=c.Screens.First(x=>x.Item is Sprite2D&&x.Item.GetParent()==c.Nodes[9]);
        var foot=s.Origin+fern.Bounds.End-new Vector2(fern.Bounds.Size.X*.5f,30);
        var at=s.Origin+s.Size*new Vector2(.25f,.18f);
        void Sample(Vector2 camera,Vector2 pos,float night=0)=>
            UpdateDepth(c,camera,pos,ActorDepth(new(pos,NoOoluthTerrain.Ground)),0,night,0,0);
        Sample(at,foot);
        Require(fern.Item.SelfModulate.A<.5f&&((ShaderMaterial)fern.Item.Material).GetShaderParameter(Torso).AsVector2()
            .IsEqualApprox(foot-Vector2.Down*46),"masque devant le buste");
        Require(sun.Visible&&mist.Visible&&mist.ZIndex<sun.ZIndex&&sun.ZIndex<-1800,"ordre du lavis");
        var origin=mist.Position;
        var beam=sun.Position;
        var before=c.Leaves.Select(l=>l.Sprite.Transform).ToArray();
        Sample(at+Vector2.Right*350,foot+Vector2.Down*42,1);
        Require(!sun.Visible&&fern.Item.SelfModulate.A==1,"nuit et sortie du masque");
        Require(c.Nodes[2]!.GlobalTransform==fixedSoil&&trunk.GlobalTransform==fixedTrunk,"glissement du sol ou du tronc");
        if(parallax)
        {
            Require(mist.Position.X-origin.X>sun.Position.X-beam.X&&sun.Position.X>beam.X,"plans de brume et de lumière");
            Require(c.Canopies.Any(m=>m.GetShaderParameter(CanopyShift).AsVector2().X>0),"lointain immobile");
            Require(c.Leaves.Any(l=>l.Hanging)&&c.Leaves.Any(l=>!l.Hanging),"pivots manquants");
            Require(c.Leaves.Where((l,i)=>l.Sprite.Transform!=before[i]).Any(),"frondes immobiles");
            foreach(var l in c.Leaves)
            {
                var root=l.Hanging?Vector2.Zero:Vector2.Down*l.Sprite.Texture.GetHeight();
                Require((l.Sprite.Transform*root).IsEqualApprox(l.Rest*root),"racine déplacée");
            }
        }
        else Require(c.Canopies.Count==0&&c.Leaves.Count==0&&mist.Position==Vector2.Zero&&sun.Position==Vector2.Zero,"mouvement résiduel");
        Sample(at,foot);
        Require(mist.Position==origin&&sun.Position==beam&&c.Leaves.Select(l=>l.Sprite.Transform).SequenceEqual(before),"dérive au retour");
        GD.Print($"NOOOLUTH_DEPTH_OK parallax={parallax} reduced={reduced} leaves={before.Length}");
    }
}
