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
        knock=new AudioStreamPlayer{Stream=GD.Load<AudioStreamWav>("res://assets/audio/cues/impact.wav"),VolumeDb=-12};
        AddChild(knock);
        foreach(var (mark,at,level,_) in BellSites)
        {
            var node=new Node2D{Name="Knots"+mark,Position=at,Visible=false,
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
        Color ink=new("302022"),wood=new("ad7042"),brass=new("e8b465"),silk=new("c8ede7");
        bool reveal=veil.Active&&ExplorationVeil.Contains(Foot,c.Position)&&mark is Bell.Below or Bell.Above or Bell.Ravine;
        if(reveal||winch&&LiftStriker)silk=new("ffe088");
        void Stroke(Vector2 start,Vector2 end,Color color,float width)
        {
            c.DrawLine(start,end,ink,width+3,true);c.DrawLine(start,end,color,width,true);
        }
        Vector2 knot=new(-42,-40);
        if(mark==Bell.Striker||winch)
        {
            Stroke(new(-49,2),new(-48,-124),wood,12);
            Stroke(new(-64,-115),new(49,-115),wood,10);
            Stroke(new(-44,-80),new(-12,-114),wood,6);
            Vector2 tongue=new(28+(winch&&live&&heldStill?0:vibration),-65);
            Stroke(new(28,-114),tongue,brass,4);
            c.DrawColoredPolygon([new(14,-109),new(40,-109),new(49,-79),new(5,-79)],ink);
            Stroke(new(6,-80),new(48,-80),brass,5);
            c.DrawCircle(tongue,7,brass);
            c.DrawCircle(knot,17,ink);c.DrawArc(knot,14,0,Mathf.Tau,28,brass,4,true);
            Stroke(knot,knot+new Vector2(17,12),wood,5);
            if(!winch&&HasPin)
            {
                Stroke(knot,new(86,-16),brass,3);Stroke(new(86,-16),new(179,3),brass,3);
                for(int i=0;i<3;i++)Stroke(new(100+24*i,-15+i*5),new(87+24*i,-1+i*5),silk,5);
            }
            if(winch||HasPin)
            {
                float drop=HasPin?(reduced?1:Mathf.SmoothStep(0,.95f,clock-basketStart)):0;
                Vector2 basket=new(63,-65+61*drop);
                Stroke(new(44,-115),basket,wood,3);
                c.DrawColoredPolygon([basket+new Vector2(-24,-8),basket+new Vector2(24,-8),basket+new Vector2(18,16),basket+new Vector2(-18,16)],ink);
                for(int i=0;i<3;i++)Stroke(basket+new Vector2(-22+i*2,-6+i*8),basket+new Vector2(22-i*2,-6+i*8),wood,4);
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
            Stroke(new(-58,3),new(-42,-69),wood,10);
            if(mark==Bell.Ravine&&dry)Stroke(new(-60,-9),new(-28,-1),brass,8);
            for(int i=0;i<3;i++)Stroke(knot+new Vector2(-13,-7+i*8),knot+new Vector2(9,-12+i*8),brass,3);
            if(mark is Bell.Below or Bell.Above)
            {
                Vector2 end=mark==Bell.Above?new(-42,331):new(-42,-412);
                c.DrawLine(knot,end,new(silk,live?.9f:.55f),live?3:1.6f,true);
                for(int j=0;j<3;j++)c.DrawCircle(knot.Lerp(end,((mark==Bell.Above?phase:1-phase)+j)/3),live?5:3,silk);
            }
        }
        Vector2 bend=new(26,-15+vibration),tip=new(132,-37);
        Stroke(knot,bend,silk,live?4:2);Stroke(bend,tip,silk,live?4:2);
        if(reveal||currentClimate==NoOoluthWeather.Climate.Transition)
            for(int i=1;i<=6;i++)
            {
                var drop=bend.Lerp(tip,i/7f);
                if(reveal)Stroke(knot+new Vector2(0,-29),drop,silk,1);
                c.DrawCircle(drop,3,silk);
            }
        if(frozen)
            for(int i=0;i<6;i++)c.DrawLine(bend+new Vector2(i*12,phase*49),bend+new Vector2(i*12-3,phase*49+7),silk,3,true);
        if(mark==Bell.Terrace||live)
        {
            c.DrawSetTransform(new(56,15),0,new(1,.32f));
            c.DrawCircle(Vector2.Zero,65,new Color("20383788"));
            for(int j=0;j<(live?beatIndex+1:1);j++)
                c.DrawArc(Vector2.Zero,15+17*j+(reduced?0:phase*16),0,Mathf.Tau,40,live?silk:new(silk,.62f),live?4:2,true);
        }
    }
}
