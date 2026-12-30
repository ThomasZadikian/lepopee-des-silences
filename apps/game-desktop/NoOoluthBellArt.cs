using Piece=FieldPiece;
using Godot;
using Bell=NoOoluthProgress.Bell;

public partial class NoOoluth
{
    readonly Dictionary<Bell,Node2D> bellNodes=[];
    AudioStreamPlayer knock=null!;
    Texture2D? spinner;
    Action? afterBell;
    Bell ringing;
    bool heardApproach,scattering,heldStill;
    float beatTime,basketStart=-2;
    int beatIndex;
    const float Interval=.59f;
    void BuildBell()
    {
        knock=new AudioStreamPlayer{Bus=GameAudio.Effects,Stream=GD.Load<AudioStreamWav>("res://assets/audio/cues/impact.wav"),VolumeDb=-12};
        AddChild(knock);
        foreach(var (mark,at,level,_) in BellSites)
        {
            var node=new Node2D{TextureFilter=TextureFilterEnum.LinearWithMipmaps,Name="Knots"+mark,Position=at,Visible=false,
                ZIndex=NoOoluthScenery.ActorDepth(new(at,level))-1};
            bellNodes[mark]=node;world.AddChild(node);
            node.Draw+=()=>PaintBell(node,mark);
        }
    }
    void PlayBell(Bell mark,bool flee,bool held,Action? done)
    {
        CloseGrove();ringing=mark;scattering=flee;heldStill=held;
        beatTime=0;beatIndex=-1;afterBell=done;
        if(mark==Bell.Striker)heardApproach=true;
        AdvanceBell(0);
    }
    void AdvanceBell(float dt)
    {
        if(ringing==0)
        {
            float distance=Foot.DistanceSquaredTo(PostAt);
            if(distance>600*600)heardApproach=false;
            if(!heardApproach&&distance<285*285&&SeasonGuidanceUnlocked&&CanExplore&&pendingClimate==null&&!HasPin)
                PlayBell(Bell.Striker,false,false,null);
            return;
        }
        if(afterBell==null&&!CanExplore){FinishBell();return;}
        beatTime+=dt;
        int phase=(int)(beatTime/Interval);
        if(phase>=3){FinishBell();return;}
        if(phase==beatIndex)return;
        beatIndex=phase;knock.PitchScale=phase==2?.64f:.77f;knock.Play();
    }
    void FinishBell()
    {
        var complete=afterBell;afterBell=null;ringing=0;complete?.Invoke();
    }
    void DrawBeats()
    {
        string line=heldStill?"Battant immobile":ringing==Bell.Below?"Sous l’arche":ringing==Bell.Above?"Au-dessus de l’arche":"Dans les racines";
        NativeUi.DrawBubble(hud,new((hud.Size.X-470)/2,hud.Size.Y-119),470,line+"     "+string.Join("    ",Enumerable.Range(0,3).Select(i=>i<=beatIndex?"◆":"◇")));
    }
    void DrawBellHint()
    {
        if(!SeasonGuidanceUnlocked||!CanExplore||pendingClimate!=null||basinNoticeTimer>0)return;
        foreach(var (mark,at,level,verb) in BellSites)
        {
            if(!AtBell(mark,at,level))continue;
            string label=mark==Bell.Weaver&&Heard.HasFlag(Bell.Held)&&ReadyBasket?"Libérer le contrepoids":
                mark==Bell.Weaver&&LiftStriker?"Immobiliser le battant · Télékinésie":
                mark==Bell.Striker&&ReadyBasket?"Tourner la manivelle":
                mark==Bell.Weaver&&Heard.HasFlag(Bell.Fled)?"Examiner le fil abandonné":verb;
            NativeUi.DrawBubble(hud,new((hud.Size.X-500)/2,hud.Size.Y-128),500,"E · "+label);
            return;
        }
    }
    void RefreshBell()
    {
        foreach(var (mark,node) in bellNodes)
        {
            node.Visible=SeasonGuidanceUnlocked&&!HotelActive&&!LabActive&&Foot.DistanceSquaredTo(node.Position)<1600*1600;
            if(!node.Visible)continue;
            if(mark==Bell.Weaver)spinner??=GD.Load<Texture2D>(scenery.Ecology.Catalog.Atlases["tisseurs-racines"].Texture);
            node.QueueRedraw();
        }
    }
    void PaintBell(Node2D c,Bell mark)
    {
        bool live=mark==ringing,winch=mark==Bell.Weaver;
        bool dry=currentClimate==NoOoluthWeather.Climate.Drought,frozen=currentClimate==NoOoluthWeather.Climate.Frost;
        float t=reduced?0:clock,phase=live?beatTime/Interval-beatIndex:t*.62f%1;
        float vibration=reduced?0:live?Mathf.Sin(phase*14)*(1-phase)*15:Mathf.Sin(t*3)*2;
        Color silk=new("c8ede7");
        bool reveal=veil.Active&&ExplorationVeil.Contains(Foot,c.Position)&&mark is Bell.Below or Bell.Above or Bell.Ravine;
        if(reveal||winch&&LiftStriker)silk=new("ffe088");
        if(mark==Bell.Terrace||live)
        {
            FieldArt.Paint(c,Piece.Wake,new(56,15),156,69);
            c.DrawSetTransform(new(56,15),0,new(1,.32f));
            for(int j=0;j<(live?beatIndex+1:1);j++)
                c.DrawArc(Vector2.Zero,15+17*j+(reduced?0:phase*16),0,Mathf.Tau,40,live?silk:new(silk,.62f),live?3:1.5f,true);
            c.DrawSetTransform(Vector2.Zero);
        }
        Vector2 knot=new(-42,-40);
        if(mark==Bell.Striker||winch)
        {
            knot=new(40,-132);
            if(!winch&&HasPin)
                FieldArt.Paint(c,Piece.Bridge,new(124,4),141,88,.84f);
            FieldArt.Paint(c,Piece.Bell,new(-16,9),191,169,.94f);
            if(winch||HasPin)
            {
                float drop=HasPin?(reduced?1:Mathf.SmoothStep(0,.95f,clock-basketStart)):0;
                Vector2 basket=new(91,-119+61*drop);
                FieldArt.Cord(c,knot,basket,5,Colors.White);
                FieldArt.Paint(c,Piece.Basket,basket,56,77,.05f,live&&!heldStill?vibration*.009f:0);
            }
            if(winch&&!Heard.HasFlag(Bell.Fled))
            {
                bool flee=live&&scattering;
                int frame=flee?1+beatIndex%2:live&&phase<.58f?3:0;
                float shift=flee?(reduced?150:beatTime*93):0;
                c.DrawTextureRectRegion(spinner!,new(-166-shift,-58,113,85),new(frame%2*512,frame/2*384,512,384));
            }
        }
        else
        {
            FieldArt.Paint(c,Piece.Ring,new(-42,6),84,83,.92f);
            if(mark==Bell.Ravine&&dry)FieldArt.Paint(c,Piece.Rope,new(-47,-9),61,12,angle:.25f);
            if(mark is Bell.Below or Bell.Above)
            {
                Vector2 end=mark==Bell.Above?new(-42,331):new(-42,-412);
                c.DrawLine(knot,end,new(silk,live?.9f:.55f),live?3:1.6f,true);
                for(int j=0;j<3;j++)c.DrawCircle(knot.Lerp(end,((mark==Bell.Above?phase:1-phase)+j)/3),live?5:3,silk);
            }
        }
        if(winch&&live&&heldStill)vibration=0;
        Vector2 bend=new(26,-15+vibration),tip=new(132,-37);
        var strand=new Color(silk.R*1.6f,silk.G*2.15f,silk.B*3.25f,live||reveal?1:.8f);
        FieldArt.Cord(c,knot,bend,live?5:3,strand);
        FieldArt.Cord(c,bend,tip,live?5:3,strand);
        if(reveal||currentClimate==NoOoluthWeather.Climate.Transition)
            for(int i=1;i<=6;i++)
            {
                var drop=bend.Lerp(tip,i/7f);
                if(reveal)FieldArt.Cord(c,knot+new Vector2(0,-29),drop,2,strand);
                if(i==3)FieldArt.Paint(c,Piece.Dew,drop,80,31,.12f,-.2f,silk);
            }
        if(frozen)
            for(int i=0;i<6;i++)c.DrawLine(bend+new Vector2(i*12,phase*49),bend+new Vector2(i*12-3,phase*49+7),silk,3,true);
    }
}
