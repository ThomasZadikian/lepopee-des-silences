using Piece=FieldPiece;
using Godot;
using Leds.GameEngine.Domain.Combats.Tactical;

public partial class NoOoluth
{
    static readonly Vector2 Lookout=new(1040,3450),Molt=new(534,3420);
    NativeConversationOverlay? hunterDialog;
    bool HunterPrompt=>hunterDialog?.Visible==true;
    bool MarshActive=>NativeProfile.NoOoluth.CityLabBriefed&&currentClimate is NoOoluthWeather.Climate.Calm or NoOoluthWeather.Climate.Transition
        &&pendingClimate==null&&Foot.DistanceSquaredTo(Lookout)<1450*1450;
    bool NearMarsh(Vector2 point)=>Foot.DistanceTo(point)<105&&Height==NoOoluthTerrain.Ground&&terrain.Segment(pose,point,out _,2);
    static readonly Vector2 SnoutAt=Lookout+new Vector2(112,126);
    Node2D nestArt=null!,snoutArt=null!;
    void BuildMarsh()
    {
        nestArt=new Node2D{TextureFilter=TextureFilterEnum.LinearWithMipmaps,Name="Mue",Position=Molt,ZIndex=NoOoluthScenery.ActorDepth(GroundAt(Molt))-1,Visible=false};
        snoutArt=new Node2D{TextureFilter=TextureFilterEnum.LinearWithMipmaps,Name="Remous",Position=SnoutAt,ZIndex=-3300,Visible=false};
        world.AddChild(nestArt);world.AddChild(snoutArt);
        nestArt.Draw+=()=>FieldArt.Paint(nestArt,Piece.Shed,Vector2.Zero,104,86,.74f);
        snoutArt.Draw+=()=>FieldArt.Paint(snoutArt,Piece.Snout,Vector2.Zero,137,79);
    }
    void RefreshMarsh()
    {
        if(nestArt==null)return;
        nestArt.Visible=MarshActive&&!HotelActive&&!LabActive;
        snoutArt.Visible=nestArt.Visible&&!NativeProfile.NoOoluth.HunterGone;
        if(snoutArt.Visible)snoutArt.Position=SnoutAt+Vector2.Down*(reduced?0:Mathf.Sin(clock*2)*2);
    }
    void DrawHunter()
    {
        if(!CanExplore||!MarshActive)return;
        bool here=!NativeProfile.NoOoluth.HunterGone;
        string? hint=NearMarsh(Molt)?"E · Examiner le nid de mue":here&&NearMarsh(Lookout)?"E · Observer les remous":null;
        if(hint!=null&&basinNoticeTimer<=0)NativeUi.DrawBubble(hud,new((hud.Size.X-394)/2,hud.Size.Y-128),394,hint);
    }
    bool ObserveHunter(Vector2? click=null)
    {
        if(!CanExplore||!MarshActive)return false;
        bool Hit(Vector2 at)=>NearMarsh(at)&&(click==null||click.Value.DistanceTo(at)<80||at==Lookout&&click.Value.DistanceTo(SnoutAt)<65);
        if(Hit(Molt))
        {
            StopMovement();arts.CancelContext();
            var progress=NativeProfile.NoOoluth;
            if(!progress.MoltRead){progress.RememberMarsh(false);Checkpoint();}
            storyBarrierMessage!.Present("Satyr",NativeUi.Paginate("La peau s’est fendue sous la gorge. Quand il surgit, les plaques s’écartent à cet endroit. C’est là qu’il faut frapper.").First(),"",null,true);
            storyBarrierMessage.Show();return true;
        }
        if(NativeProfile.NoOoluth.HunterGone||!Hit(Lookout))return false;
        StopMovement();arts.CancelContext();
        if(hunterDialog==null)
        {
            hunterDialog=new NativeConversationOverlay(GetViewportRect().Size);
            hud.AddChild(hunterDialog);
            hunterDialog.AddChoice("S’écarter",()=>hunterDialog.Hide());
            hunterDialog.AddChoice("Affronter",EngageHunter);
        }
        hunterDialog.Present("Mina",NativeUi.Paginate("Les oiseaux ne plongent plus… Deux narines, à contre-courant ! On peut rejoindre le nid par les roseaux à l’ouest.").First(),"",null,true);
        hunterDialog.Show();hunterDialog.Choices.GetChild<Button>(0).GrabFocus();
        return true;
    }
    void HunterInput(InputEvent e)
    {
        if(e is not InputEventKey{Pressed:true,Echo:false} k)return;
        var row=hunterDialog!.Choices;
        if(k.Keycode==Key.Escape)hunterDialog.Hide();
        else if(k.Keycode is Key.Left or Key.Right)row.GetChild<Button>(k.Keycode==Key.Left?0:1).GrabFocus();
        else if(GameControls.Advance(k))
        {
            if(row.GetChild<Button>(1).HasFocus())EngageHunter();else hunterDialog.Hide();
        }
        GetViewport().SetInputAsHandled();
    }
    void EngageHunter()
    {
        if(!HunterPrompt)return;
        hunterDialog!.Hide();
        if(!connected||!MarshActive||!NearMarsh(Lookout)||NativeProfile.NoOoluth.HunterGone||!TryCheckpoint())return;
        var encounter=CampaignBattleTransaction.Begin(NativePrologueTravel.DestinationNoOoluth(Foot,campArrival),CampaignEncounters.Marsh);
        var battle=BattleScreen.CreateHunter(encounter);
        var tree=GetTree();
        battle.Finished+=status=>NativePrologueTravel.ResumeEncounter(tree,encounter.Finish(status)??throw new InvalidOperationException("La rencontre du Marécage doit reprendre."));
        if(tree.ChangeSceneToNode(battle)!=Error.Ok){battle.Free();GD.PushError("Combat du Marécage indisponible.");}
    }
}
