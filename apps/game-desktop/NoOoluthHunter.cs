using Godot;
using Leds.GameEngine.Domain.Combats.Tactical;

// A failed encounter resumes the unchanged expedition. Only victory commits the
// private combat inventory, its XP receipt and the disappearance of the hunter.
internal sealed class MarshEncounter
{
    readonly NativePrologueSave.Snapshot start;
    readonly NativePrologueInventory bag;
    bool closed;
    internal SideBattleSession Session {get;}
    internal MarshEncounter(NativePrologueSave.Snapshot checkpoint)
    {
        if(checkpoint.Scene!="noooluth"||checkpoint.Bag==null||!NativePrologueSave.Valid(checkpoint)||
           NoOoluthProgress.Restore(checkpoint.NoOoluth) is not {CityLabBriefed:true,HunterGone:false,RegionId:"marsh"})
            throw new InvalidOperationException("Rencontre du Marécage indisponible.");
        start=checkpoint;
        bag=NativePrologueInventory.Restore(start.Bag);
        Session=SideBattleSession.StartScenario(PrologueFollyEncounter.StartHunter(start.Name??"Porteur",DateTimeOffset.UtcNow,bag),bag);
    }
    internal NativePrologueSave.Snapshot Finish(string status)
    {
        if(closed||status=="Active"||Session.View.Status!=status)throw new InvalidOperationException("Verdict du Marécage invalide.");
        closed=true;
        if(status!="Completed")return start;
        var progress=NoOoluthProgress.Restore(start.NoOoluth);
        progress.RememberMarsh(true);
        bag.CommitExperience(Session,MarshHunter.Key);
        bag.GrantForestReward("marsh-plate");
        var result=start with{NoOoluth=progress.Export(),Bag=bag.Export()};
        if(!NativePrologueSave.Valid(result))throw new InvalidOperationException("Reprise du Marécage invalide.");
        return result;
    }
}

public partial class NoOoluth
{
    static readonly Vector2 Lookout=new(1040,3450),Molt=new(534,3420);
    NativeConversationOverlay? hunterDialog;
    bool HunterPrompt=>hunterDialog?.Visible==true;
    bool MarshActive=>NativeProfile.NoOoluth.CityLabBriefed&&currentClimate is NoOoluthWeather.Climate.Calm or NoOoluthWeather.Climate.Transition
        &&pendingClimate==null&&Foot.DistanceSquaredTo(Lookout)<1450*1450;
    bool NearMarsh(Vector2 point)=>Foot.DistanceTo(point)<105&&Height==NoOoluthTerrain.Ground&&terrain.Segment(pose,point,out _,2);
    void DrawHunter()
    {
        if(!CanExplore||!MarshActive)return;
        var site=world.Transform*Lookout;
        var nest=world.Transform*Molt;
        var dark=new Color("242e27");var amber=new Color("d9b677");
        for(int i=0;i<5;i++)
        {
            var p=nest+new Vector2(i*6-12,-Mathf.Sin(i*.8f)*5);
            hud.DrawArc(p,9,0,Mathf.Pi,10,dark,5,true);
            hud.DrawArc(p,9,0,Mathf.Pi,10,amber,2,true);
        }
        bool here=!NativeProfile.NoOoluth.HunterGone;
        if(here)
        {
            var water=site+Vector2.Down*35;
            float wave=reduced?0:Mathf.Sin(clock*2);
            for(int i=0;i<3;i++)
            {
                var off=new Vector2(26+i*7+wave*2,4+i*3);
                hud.DrawPolyline([water-new Vector2(off.X,-off.Y),water+Vector2.Up*(6+i*2),water+off],new Color(.83f,.95f,.84f,.5f-i*.1f),1.5f,true);
            }
            foreach(float x in new[]{-10f,10f})
            {
                var p=water+new Vector2(x,0);
                hud.DrawCircle(p,6,dark);hud.DrawArc(p,6,Mathf.Pi,Mathf.Tau,12,amber,1.8f,true);
            }
        }
        string? hint=NearMarsh(Molt)?"E · Examiner le nid de mue":here&&NearMarsh(Lookout)?"E · Observer les remous":null;
        if(hint!=null&&basinNoticeTimer<=0)NativeUi.DrawBubble(hud,new((hud.Size.X-394)/2,hud.Size.Y-128),394,hint);
    }
    bool ObserveHunter(Vector2? click=null)
    {
        if(!CanExplore||!MarshActive)return false;
        bool Hit(Vector2 at)=>NearMarsh(at)&&(click==null||click.Value.DistanceTo(at)<80);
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
        var encounter=new MarshEncounter(NativePrologueTravel.DestinationNoOoluth(Foot,campArrival));
        var battle=BattleScreen.CreateHunter(encounter);
        var tree=GetTree();
        battle.Finished+=status=>NativePrologueTravel.Pass(tree,encounter.Finish(status));
        if(tree.ChangeSceneToNode(battle)!=Error.Ok){battle.Free();GD.PushError("Combat du Marécage indisponible.");}
    }
}
