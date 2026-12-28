using Godot;

internal sealed partial class NoOoluthHotel
{
    sealed class Sleeper
    {
        internal required Sprite2D Sprite;
        internal required Vector2 Foot;
        internal required Queue<Vector2> Route;
        internal required int Id;
        internal float Distance;
    }
    readonly List<Sleeper> sleepers=[];
    readonly List<Sprite2D> sleepingHeads=[];
    ColorRect? sleepingFade;
    Action? sleepBlackout;
    int sleepPhase;
    float sleepTime;
    internal bool Sleeping=>sleepPhase>0;
    internal int SleepHeadsVisible=>sleepingHeads.Count(s=>s.Visible);
    internal float SleepFadeAlpha=>sleepingFade?.Color.A??0;
    static readonly Vector2[] BedFeet=[new(1050,600),new(1230,600),new(1415,600)];
    static readonly Vector2[] BedPillows=[new(1050,714),new(1230,714),new(1415,714)];
    internal void BeginSleep(Action blackout)
    {
        if(Sleeping||CurrencyBusy)return;
        StopPath();EndConversation();SetVeil(false);sleepBlackout=blackout;sleepPhase=1;sleepTime=0;
        sleepingFade=new ColorRect{Color=new Color(0,0,0,0),Size=NoOoluthHotelLayout.Extent,ZIndex=3000,MouseFilter=Control.MouseFilterEnum.Ignore};AddChild(sleepingFade);
    }
    void PrepareSleepWalk()
    {
        Mount(1,NoOoluthHotelLayout.UpperStairs+new Vector2(0,42));hero.Hide();heroShadow.Hide();
        string[] keys=["porteur","thomas","mina"];
        for(int i=0;i<3;i++)
        {
            var from=new Vector2(1470-55*i,421+9*i);var route=grid.Path(from,BedFeet[i]);
            if(route.Length==0)throw new InvalidOperationException("Lit hôtel inaccessible.");
            var sprite=new Sprite2D{Centered=false,Texture=new AtlasTexture{Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath(keys[i])),Region=new(0,0,128,128)}};
            ExplorationCharsets.Configure(sprite);layers[8].AddChild(sprite);var sleeper=new Sleeper{Sprite=sprite,Foot=from,Route=new(route),Id=i};sleepers.Add(sleeper);
            PlaceSleeper(sleeper,Vector2.Zero);
        }
        var heads=GD.Load<Texture2D>("res://assets/noooluth-hotel/sleep-heads.png");
        for(int i=0;i<3;i++)
        {
            var head=new Sprite2D{Texture=new AtlasTexture{Atlas=heads,Region=new Rect2(i*96,0,96,96),FilterClip=true},Centered=true,Position=BedPillows[i],Scale=Vector2.One*.34f,Rotation=Mathf.Pi,TextureFilter=CanvasItem.TextureFilterEnum.Nearest,ZIndex=950,Visible=false,Modulate=WindowTint(BedPillows[i],PersonBaseTint)};
            layers[8].AddChild(head);sleepingHeads.Add(head);
        }
    }
    void PlaceSleeper(Sleeper sleeper,Vector2 motion)
    {
        var d=motion.LengthSquared()>.0001f?motion:Vector2.Down;
        int facing=new[]{0,1,2,4,3}[Mathf.RoundToInt(Mathf.Atan2(Mathf.Abs(d.X),d.Y)*4/Mathf.Pi)];
        ExplorationCharsets.Place(sleeper.Sprite,sleeper.Foot,NoOoluthHotelProps.ActorCell,facing,ExplorationCharsets.Frame(sleeper.Distance,motion.LengthSquared()>.0001f),d.X<0);
        sleeper.Sprite.ZIndex=(int)sleeper.Foot.Y+120;sleeper.Sprite.Modulate=WindowTint(sleeper.Foot,PersonBaseTint);
    }
    // Reconstruct the same bed arrangement on a fresh load of the dream
    // checkpoint. No sleep state or disposable nodes survive the remount.
    internal bool WakeMinaReady=>sleepPhase==7;
    internal bool WakeSatyrReady=>sleepPhase==11;
    internal bool WakePorteurReady=>sleepPhase==9;
    internal void BeginWake()
    {
        sleepingFade?.QueueFree();sleepers.Clear();sleepingHeads.Clear();
        Mount(1,BedFeet[0]);hero.Hide();heroShadow.Hide();
        string[] keys=["porteur","thomas","mina"];
        var heads=GD.Load<Texture2D>("res://assets/noooluth-hotel/sleep-heads.png");
        for(int i=0;i<3;i++)
        {
            var sprite=new Sprite2D{Centered=false,Texture=new AtlasTexture{Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath(keys[i])),Region=new(0,0,128,128)},Visible=false};
            ExplorationCharsets.Configure(sprite);layers[8].AddChild(sprite);
            var sleeper=new Sleeper{Sprite=sprite,Foot=BedFeet[i],Route=new(),Id=i};sleepers.Add(sleeper);PlaceSleeper(sleeper,Vector2.Zero);
            var head=new Sprite2D{Texture=new AtlasTexture{Atlas=heads,Region=new Rect2(i*96,0,96,96),FilterClip=true},Centered=true,Position=BedPillows[i],Scale=Vector2.One*.34f,Rotation=Mathf.Pi,TextureFilter=CanvasItem.TextureFilterEnum.Nearest,ZIndex=950,Modulate=WindowTint(BedPillows[i],PersonBaseTint)};
            layers[8].AddChild(head);sleepingHeads.Add(head);
        }
        sleepingFade=new ColorRect{Color=Colors.Black,Size=NoOoluthHotelLayout.Extent,ZIndex=3000,MouseFilter=Control.MouseFilterEnum.Ignore};AddChild(sleepingFade);
        sleepPhase=6;sleepTime=0;
    }
    void WakeActor(int id,Vector2? destination=null)
    {
        var actor=sleepers[id];sleepingHeads[id].Hide();actor.Sprite.Show();
        if(destination is {} target){var route=grid.Path(actor.Foot,target);if(route.Length==0)throw new InvalidOperationException("Trajet de réveil hôtel inaccessible.");foreach(var point in route)actor.Route.Enqueue(point);}
    }
    bool WalkWakingActor(int id,float dt)
    {
        var a=sleepers[id];var before=a.Foot;
        a.Foot=ExplorationMovement.Follow(a.Foot,a.Route,145*dt,grid.Can,out float moved);a.Distance+=moved;PlaceSleeper(a,a.Foot-before);
        if(a.Route.Count==0){PlaceSleeper(a,BedFeet[2]-a.Foot);return true;}
        return false;
    }
    internal void WakeSatyr()
    {
        if(sleepPhase!=7)throw new InvalidOperationException("Mina ne s’est pas encore réveillée.");
        WakeActor(1,new Vector2(1350,620));sleepPhase=10;sleepTime=0;
    }
    internal void WakePorteur()
    {
        if(sleepPhase!=11)throw new InvalidOperationException("Le Porteur ne peut pas se réveiller ici.");
        WakeActor(0,new Vector2(1270,620));sleepPhase=8;sleepTime=0;
    }
    internal void FinishWake()
    {
        if(sleepPhase!=9)throw new InvalidOperationException("Réveil incomplet.");
        Foot=sleepers[0].Foot;
        if(!grid.Can(Foot))throw new InvalidOperationException("Appui du Porteur invalide.");
        foreach(var a in sleepers)a.Sprite.QueueFree();foreach(var h in sleepingHeads)h.QueueFree();sleepers.Clear();sleepingHeads.Clear();
        sleepingFade?.QueueFree();sleepingFade=null;sleepBlackout=null;sleepPhase=0;sleepTime=0;
        row=2;flip=false;hold=true;hero.Show();heroShadow.Show();RenderHero(false);save(Floor,Foot);
    }
    internal void FinishRepeatSleep()
    {
        if(sleepPhase!=5)throw new InvalidOperationException("Repos hors fondu.");
        Foot=BedFeet[0];
        foreach(var a in sleepers)a.Sprite.QueueFree();foreach(var h in sleepingHeads)h.QueueFree();sleepers.Clear();sleepingHeads.Clear();
        sleepBlackout=null;sleepPhase=12;sleepTime=0;row=2;flip=false;hold=true;hero.Show();heroShadow.Show();RenderHero(false);save(Floor,Foot);
    }
    void AdvanceSleep(float dt)
    {
        if(!Sleeping)return;sleepTime+=dt;
        void Fade(float a)=>sleepingFade!.Color=new Color(0,0,0,Mathf.Clamp(a,0,1));
        switch(sleepPhase)
        {
            case 1:
                Fade(sleepTime/.75f);if(sleepTime>=.75f){PrepareSleepWalk();sleepPhase=2;sleepTime=0;}
                break;
            case 2:
                Fade(1-sleepTime/.85f);
                for(int i=0;i<sleepers.Count;i++){
                    var a=sleepers[i];if(sleepTime<.8f+i*.32f)continue;var before=a.Foot;
                    a.Foot=ExplorationMovement.Follow(a.Foot,a.Route,145*dt,grid.Can,out float moved);a.Distance+=moved;PlaceSleeper(a,a.Foot-before);
                }
                if(sleepers.All(s=>s.Route.Count==0)){if(sleepers.Any(s=>s.Foot.DistanceTo(BedFeet[s.Id])>2))throw new InvalidOperationException("Lit non atteint.");sleepPhase=3;sleepTime=0;}
                break;
            case 3:
                // The walk resolves before each separate bed is occupied.
                for(int i=0;i<3;i++)if(sleepTime>.28f+i*.48f){sleepers[i].Sprite.Hide();sleepingHeads[i].Show();}
                if(sleepTime>=2.6f){sleepPhase=4;sleepTime=0;}
                break;
            case 4:
                Fade(sleepTime/1.5f);
                if(sleepTime>=1.5f){sleepPhase=5;sleepTime=0;Foot=BedFeet[0];save(Floor,Foot);sleepBlackout?.Invoke();}
                break;
            case 5:
                // The hotel stays dark while the dream runs.
                Fade(1);
                break;
            case 6:
                Fade(1-sleepTime/.85f);
                if(sleepTime>=1.15f){WakeActor(2);PlaceSleeper(sleepers[2],Vector2.Left);sleepPhase=7;sleepTime=0;}
                break;
            case 7:
                break;
            case 8:
                if(WalkWakingActor(0,dt)){if(sleepers[0].Foot.DistanceTo(new Vector2(1270,620))>2)throw new InvalidOperationException("Le Porteur ne rejoint pas le groupe.");sleepPhase=9;sleepTime=0;}
                break;
            case 9:
                break;
            case 10:
                if(WalkWakingActor(1,dt)){if(sleepers[1].Foot.DistanceTo(new Vector2(1350,620))>2)throw new InvalidOperationException("Satyr ne rejoint pas Mina.");PlaceSleeper(sleepers[2],sleepers[1].Foot-sleepers[2].Foot);sleepPhase=11;sleepTime=0;}
                break;
            case 11:
                break;
            case 12:
                Fade(1-sleepTime/.9f);
                if(sleepTime>=.9f){sleepingFade?.QueueFree();sleepingFade=null;sleepPhase=0;sleepTime=0;}
                break;
        }
    }
}
