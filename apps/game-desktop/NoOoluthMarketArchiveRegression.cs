using Godot;
public partial class NoOoluthMarketArchiveRegression: Node
{
    // The test archive uses legal positions from before the stalls were placed.
    static void Check(bool ok,string detail){if(!ok)throw new Exception(detail);}
    public override async void _Ready()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var tmp=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"iw-market-archive-"+Guid.NewGuid().ToString("N"));
        var archive=new NativeSaveArchive(tmp);
        int failed=0;
        try
        {
            var bag=NativePrologueInventory.Restore(NoOoluthSaveProof.CompletedFixture().Bag);
            bag.CollectHotelCrystal();var bazaar=NoOoluthTownShops.For("amani")!;
            foreach(var (where,layer,wake,label) in new[]{
                (bazaar.FrontCollision.GetCenter(),NoOoluthTerrain.Ground,true,"counter-after-wake"),
                (new Vector2(10050,9310),NoOoluthTerrain.Upper,true,"upper-landing"),
                (bazaar.FrontCollision.GetCenter(),NoOoluthTerrain.Ground,false,"counter-before-wake")})
            {
                NoOoluth? map=null;
                try
                {
                    var p=new NoOoluthProgress();p.FinishOpening();p.RememberCityArrival(2);p.EnterRegion("city",layer);
                    if(wake){p.RememberHotelNight(true);p.RememberMinaDreamDuel();p.RememberMinaDreamWake();}
                    var s=new NativePrologueSave.Snapshot(NativePrologueSave.NoOoluthVersion,"noooluth","Alix",where.X,where.Y,false,4,
                        CampArrival:2,Bag:bag.Export(),NoOoluth:p.Export());
                    var entry=archive.CreateManual(s,73)!;
                    NativeProfile.Resume=NativePrologueTravel.PrepareResume(archive.Manual(entry.Id).Entry?.Snapshot);
                    Check(NativeProfile.Resume!=null,"Archive illisible.");
                    map=GD.Load<PackedScene>(NativeProfile.NoOoluthScene).Instantiate<NoOoluth>();
                    AddChild(map);map.SetProcess(false);
                    Check(map.ConnectedToCampaign&&map.RegionId=="city"&&map.Height==layer,"Lieu ou niveau perdu : "+map.Foot);
                    Check(map.Terrain.Can(map.Foot,layer),"Appui initial bloqué : "+map.Foot);
                    Check( (layer==NoOoluthTerrain.Upper ? map.Foot==where : map.Foot!=where&&map.Foot.DistanceTo(where)<80),"Pose inattendue : "+map.Foot);
                    Check(NativePrologueInventory.Equivalent(NativeProfile.Inventory.Export(),s.Bag)
                        &&NativeProfile.NoOoluth.Events.SequenceEqual(p.Events.OrderBy(e=>e.Scope).ThenBy(e=>e.Id,StringComparer.Ordinal)),"Progression, sac ou quêtes altérés.");
                    var old=map.Foot;
                    // Key goes away from the restored collision (or along the raised terrace).
                    var key=layer==NoOoluthTerrain.Upper?Key.Right:(map.Foot.Y<where.Y?Key.Up:Key.Down);
                    using(var press=new InputEventKey{Keycode=key,Pressed=true}) Input.ParseInputEvent(press);
                    Input.FlushBufferedEvents();
                    for(var i=0;i<15;i++)map.Tick(.05f);
                    using(var release=new InputEventKey{Keycode=key,Pressed=false}) Input.ParseInputEvent(release);
                    Input.FlushBufferedEvents();
                    Check(map.Foot.DistanceTo(old)>12,"Pas de déplacement au clavier.");
                    var footOfStairs=new Vector2(9725,9740);
                    var landing=new Vector2(10050,9310);
                    var world=map.GetNode<Node2D>("NoOoluthContinu");
                    // Reach the foot of the stairs on its visible side first.
                    // Residents still move during Tick.
                    foreach(var (dest,height) in layer==NoOoluthTerrain.Upper
                        ?new[]{(footOfStairs,NoOoluthTerrain.Ground)}
                        :new[]{(footOfStairs,NoOoluthTerrain.Ground),(landing,NoOoluthTerrain.Upper)})
                    {
                        using(var click=new InputEventMouseButton{ButtonIndex=MouseButton.Left,Pressed=true,Position=world.GetGlobalTransformWithCanvas()*dest})
                            map._UnhandledInput(click);
                        Check(map.PendingPath>0,$"Aucun parcours au clic : {map.Foot} vers {dest}.");
                        for(int i=0;i<400&&map.PendingPath>0;i++)map.Tick(.05f);
                        Check(map.Foot.DistanceTo(dest)<5&&map.Height==height,
                            "Le trajet ne rejoint pas la cible : "+map.Foot+" "+map.Height);
                    }
                    var unchanged=archive.Manual(entry.Id).Entry!.Snapshot;
                    Check(unchanged.X==s.X&&unchanged.Y==s.Y&&NativePrologueInventory.Equivalent(unchanged.Bag,s.Bag),"Archive source réécrite.");
                    GD.Print($"NOOOLUTH_MARKET_ARCHIVE_OK {label} : clavier, clic, progression et fichier source.");
                }
                catch(Exception e){failed++;GD.PushError($"{label}: {e.Message}");}
                finally{if(map!=null){RemoveChild(map);map.QueueFree();await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}}
            }
        }
        catch(Exception e){failed++;GD.PushError(e.ToString());}
        finally{if(Directory.Exists(tmp))Directory.Delete(tmp,true);}
        GetTree().Quit(failed==0?0:1);
    }
}
