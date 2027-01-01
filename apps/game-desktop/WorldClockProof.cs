using Godot;

// Pure time rules, actual save data, scene handoffs and live render adapter.
public partial class WorldClockProof : Node
{
    static void Check(bool value,string message){if(!value)throw new InvalidOperationException(message);}
    public override void _Ready()=>CallDeferred(nameof(Begin));
    void Begin()=>Run(GetTree());
    static void VerifyCore()
    {
        var clock=new WorldClock();
        Check(clock.Day==1&&WorldClock.Clock(clock.Elapsed)=="06:00","Départ aube à 6 h.");
        clock.Advance(WorldClock.HourSeconds*6);
        Check(WorldClock.Clock(clock.Elapsed)=="12:00"&&WorldClock.Night(clock.Elapsed)==0,"Midi sans filtre.");
        clock.Advance(WorldClock.HourSeconds*6);
        Check(WorldClock.IsNight(clock.Elapsed)&&WorldClock.Clock(clock.Elapsed)=="18:00","Demi-journée de 37 min 30.");
        clock.Advance(WorldClock.HourSeconds*6);
        Check(WorldClock.Clock(clock.Elapsed)=="00:00"&&WorldClock.Night(clock.Elapsed)>.99f,"Nuit complète.");
        clock.Advance(WorldClock.HourSeconds*6);
        Check(clock.Day==2&&clock.Elapsed==0&&WorldClock.Clock(clock.Elapsed)=="06:00","Un jour de 75 minutes.");
        clock.Set(2,4499);Check(clock.Advance(2)==1&&clock.Day==3&&clock.Elapsed==1,"Franchissement à la seconde exacte.");
        Check(WorldClock.Dawn(0)==1&&WorldClock.Dusk(2100)>0&&WorldClock.Night(4499)<.01f,"Transitions aube/crépuscule.");
        Check(!WorldClock.Valid(0,0)&&!WorldClock.Valid(1,float.NaN)&&!WorldClock.Valid(1,4500),"Dates invalides refusées.");
        var preview=clock.PreviewAdvance(4500);Check(preview.Day==4&&preview.Elapsed==1&&clock.Day==3,"Prévision sans mutation.");
        NoOoluthSeasonClock.Verify();
        var legacyForest=new NoOoluthProgress();legacyForest.Time.Restore(clock.Export());
        Check(legacyForest.SeasonDay==clock.Day&&legacyForest.SeasonElapsed==clock.Elapsed,"Même type de temps pour le climat.");
        Check(NoOoluthProgress.Restore(legacyForest.Export()).Time.Export()==clock.Export(),"Horloge No’Ooluth existante migrée.");
        GD.Print("WORLD_CLOCK_CORE_OK : 75 minutes, 12 h de jour, 12 h de nuit, aube, crépuscule, prévisions et débordement.");
    }
    static void ReadyInventory()
    {
        NativeProfile.Name="Contrôle";
        NativeProfile.Inventory=new NativePrologueInventory();
        var bag=NativeProfile.Inventory;
        bag.MarkTemplePresented();bag.IntroduceArtsFromStory();
        bag.ObserveLensNote();bag.ReadLensNote();bag.ObserveLensRock();
        Check(bag.MoveLensRock(),"Précondition Lens.");
        bag.FolieEncounters.MarkPresented();bag.Grotto.Present();bag.Grotto.Begin();bag.Grotto.Complete();bag.Grotto.FinishAftermath();
        bag.CompleteFernIntro();
    }
    static void VerifySaves()
    {
        NativeProfile.WorldTime=new();NativeProfile.WorldTime.Set(4,3210);
        var save=NativePrologueTravel.Destination("temple",NativePrologueTravel.TempleEntrance,4,2);
        Check(save.WorldTime==new WorldClock.Snapshot(4,3210)&&NativePrologueSave.Valid(save),"Temps sauvegardé.");
        string tmp=System.IO.Path.Combine(System.IO.Path.GetTempPath(),Guid.NewGuid()+".json");
        try
        {
            Check(NativePrologueSave.Write(save,tmp)&&NativePrologueSave.Read(tmp)?.WorldTime==save.WorldTime,"Sérialisation exacte.");
            Check(!NativePrologueSave.Write(save with{WorldTime=new(0,0)},tmp),"Date invalide acceptée.");
            var old=System.Text.Json.Nodes.JsonNode.Parse(System.Text.Json.JsonSerializer.Serialize(save))!.AsObject();
            old.Remove("WorldTime");System.IO.File.WriteAllText(tmp,old.ToJsonString());
            Check(NativePrologueSave.Read(tmp)?.WorldTime==null&&NativePrologueSave.Valid(NativePrologueSave.Read(tmp)),"Ancienne sauvegarde doit rester compatible.");
            NativeProfile.Resume=save;Check(NativeProfile.WorldTime.Export()==save.WorldTime,"Reprise exacte.");
            NativeProfile.Resume=null;
        }
        finally{System.IO.File.Delete(tmp);}
        var corridor=NativePrologueTravel.Destination("corridor",new Vector2(2928,682),4,2) with{Completed=true};
        Check(NativePrologueSave.Valid(corridor),"Fin de prologue valide.");
        var forest=NativePrologueTravel.ContinueCompletedCorridor(corridor,new(100,100));
        Check(forest!=null&&forest.WorldTime==null&&forest.NoOoluth?.SeasonDay==4&&forest.NoOoluth.SeasonElapsed==3210,"Le passage vers No’Ooluth garde la date et l'heure ; pas de doublon persisté.");
        GD.Print("WORLD_CLOCK_SAVE_OK : historique, manuel, reprise, continuité vers No’Ooluth et absence de duplication.");
    }
    static async void Run(SceneTree tree)
    {
        try
        {
            VerifyCore();ReadyInventory();VerifySaves();
            var rooms=new List<(string Key,Vector2 Foot,WorldTimePresentation.Exposure Exposure)>{
                ("clearing",NativePrologueTravel.ClearingEast,WorldTimePresentation.Exposure.Outdoor),
                ("camp",NativePrologueTravel.CampWest,WorldTimePresentation.Exposure.Outdoor),
                ("temple",NativePrologueTravel.TempleGalleryReturn,WorldTimePresentation.Exposure.Windowed),
                ("gallery",NativePrologueTravel.GalleryEntrance,WorldTimePresentation.Exposure.Windowed),
                ("lentilles",NativePrologueTravel.LentillesEntrance,WorldTimePresentation.Exposure.None),
                ("folie",NativePrologueTravel.FolieReentry,WorldTimePresentation.Exposure.None),
                ("grotte",NativePrologueTravel.GrottoReentry,WorldTimePresentation.Exposure.None),
                ("faille",NativePrologueTravel.FernArrival,WorldTimePresentation.Exposure.None),
                ("corridor",NativePrologueTravel.CorridorEntrance,WorldTimePresentation.Exposure.None)
            };
            rooms.AddRange(TempleAnnexLinks.All.Select(l=>(l.Key,l.Entry,l.Parent is "temple" or "gallery"?WorldTimePresentation.Exposure.Windowed:WorldTimePresentation.Exposure.None)));
            int active=0,gradeCount=0;
            foreach(var room in rooms)
            {
                ReadyInventory();
                NativeProfile.WorldTime=new();NativeProfile.WorldTime.Set(4,3210);
                var save=NativePrologueTravel.Destination(room.Key,room.Foot,4,2);
                NativePrologueTravel.Pass(tree,save);
                await tree.ToSignal(tree,SceneTree.SignalName.SceneChanged);
                var scene=tree.CurrentScene;
                Check(scene?.SceneFilePath==NativePrologueTravel.ScenePath(room.Key),"Mauvaise scène : "+room.Key);
                var presenter=scene!.GetNodeOrNull<WorldTimePresentation>("HorlogeDuMonde");
                Check(presenter!=null&&presenter.Profile==room.Exposure,"Profil de lumière absent : "+room.Key);
                Check(presenter!.GetNodeOrNull<HorizonLocalRadar>("HorizonRadarLayer/HorizonMinicarteLocale")!=null,
                    "Minicarte locale commune absente : "+room.Key);
                Check(NativeProfile.WorldTime.Export()==save.WorldTime,"Reprise temporelle exacte "+room.Key);
                if(room.Exposure!=WorldTimePresentation.Exposure.None)
                {
                    gradeCount++;
                    Check(presenter!.Grade!=null&&presenter.Grade.GetShaderParameter("night_amount").AsSingle()>.99f,"Nuit absente : "+room.Key);
                    foreach(float time in new[]{0f,1125f,2100f,3400f,4499f})
                    {
                        NativeProfile.WorldTime.Set(4,time);presenter.Refresh();
                        Check(Math.Abs(presenter.Grade!.GetShaderParameter("night_amount").AsSingle()-WorldClock.Night(time))<.001f&&
                            Math.Abs(presenter.Grade.GetShaderParameter("dawn").AsSingle()-WorldClock.Dawn(time))<.001f&&
                            Math.Abs(presenter.Grade.GetShaderParameter("dusk").AsSingle()-WorldClock.Dusk(time))<.001f,"Paramètres réels d'éclairage "+room.Key);
                    }
                    var layers=scene.GetChildren().OfType<CanvasLayer>();
                    Check(layers.Any(l=>l.Layer>=2),"HUD au-dessus du filtre : "+room.Key);
                    if(room.Key=="camp")Check(presenter.Grade!.GetShaderParameter("local_count").AsInt32()>=5,"Lumières locales du camp perdues.");
                }
                else Check(presenter!.Grade==null,"Une grotte ne reçoit pas de soleil : "+room.Key);
                NativeProfile.WorldTime.Set(4,3210);
                var before=NativeProfile.WorldTime.Export();presenter!.Tick(1);
                var after=NativeProfile.WorldTime.Export();
                if(after.Elapsed>before.Elapsed)active++;
                // Clock ticks even when standing still, but authored arrival
                // locks and menus legitimately keep the same timestamp.
                Check(after.Day==before.Day&&after.Elapsed is >=3210 and <=3211,"Vitesse du temps incorrecte : "+room.Key);
                if(room.Key is "camp" or "annexe-bibliotheque")
                {
                    if(scene is Camp camp)camp._Input(new InputEventKey{Keycode=Key.Escape,Pressed=true});
                    else if(scene is TempleAnnex annex)annex._UnhandledInput(new InputEventKey{Keycode=Key.Escape,Pressed=true});
                    var frozen=NativeProfile.WorldTime.Export();presenter.Tick(15);
                    Check(NativeProfile.WorldTime.Export()==frozen,"Le menu réel doit suspendre l'heure : "+room.Key);
                    GD.Print("WORLD_CLOCK_MENU_PAUSE_OK : "+room.Key);
                }
                GD.Print($"WORLD_CLOCK_MAP_OK : {room.Key} {room.Exposure}, temps {WorldClock.Clock(after.Elapsed)}.");
            }
            Check(active>=12&&gradeCount==7,"Couverture effective du temps/par défaut : "+active+" / "+gradeCount);
            // Direct native lifecycle for the clock adapter: no elapsed time
            // while locked; no duplicate consumer. The actual scenes above
            // use the very same Tick entry point.
            var testHost=new Node2D();tree.Root.AddChild(testHost);
            bool free=false;int saved=0;
            WorldTimePresentation.Attach(testHost,testHost,WorldTimePresentation.Exposure.None,()=>Vector2.Zero,()=>free,()=>saved++);
            var driver=testHost.GetNode<WorldTimePresentation>("HorlogeDuMonde");
            NativeProfile.WorldTime.Set(2,WorldClock.HourSeconds-1);
            driver.Tick(10);Check(NativeProfile.WorldTime.Elapsed==WorldClock.HourSeconds-1&&saved==0,"Temps pendant pause.");
            free=true;driver.Tick(2);Check(NativeProfile.WorldTime.Elapsed==WorldClock.HourSeconds+1&&saved==1,"Checkpoint à l'heure.");
            testHost.QueueFree();
            GD.Print($"WORLD_CLOCK_PRESENTATION_OK : {rooms.Count} cartes, {gradeCount} éclairages naturels, {active} horloges libres, sous-sols indépendants et pause exacte.");
            tree.Quit();
        }
        catch(Exception ex){GD.PushError(ex.ToString());tree.Quit(1);}
    }
}
