using Godot;
using Station=NoOoluthProgress.Station;
using Sky=NoOoluthWeather.Climate;

public partial class NoOoluth
{
    readonly Dictionary<Station,Node2D> instruments=[];
    readonly List<NoOoluthFlutter> wingTrail=[];
    static readonly Vector2 WingStart=new(8990,6510),WingEnd=new(9270,6638);
    AudioStreamPlayer windChime=null!;
    float tuneStarted=-10;
    bool clearNote;
    void BuildStation()
    {
        windChime=new AudioStreamPlayer{Stream=GD.Load<AudioStreamWav>("res://assets/audio/cues/rune.wav"),VolumeDb=-13};
        AddChild(windChime);
        foreach(var (mark,at,_) in WindSites)
        {
            var c=new Node2D{Name="Station"+mark,Position=at,Visible=false,ZIndex=NoOoluthScenery.ActorDepth(GroundAt(at))-1};
            c.Draw+=()=>PaintStation(c,mark);
            instruments.Add(mark,c);world.AddChild(c);
        }
    }
    void SoundPost(bool clear)
    {
        tuneStarted=clock;clearNote=clear;
        windChime.PitchScale=clear?1.17f:.63f;windChime.Play();
    }
    void RefreshStation()
    {
        bool outdoors=SeasonGuidanceUnlocked&&!LabActive&&!HotelActive;
        scenery.Ecology.QuietAtTuff=outdoors&&Foot.DistanceSquaredTo(new Vector2(12196,5136))<650*650&&WindNotes.HasFlag(Station.Breath);
        foreach(var node in instruments.Values)
        {
            node.Visible=outdoors&&node.Position.DistanceSquaredTo(Foot)<1550*1550;
            if(node.Visible)node.QueueRedraw();
        }
        bool dark=outdoors&&currentClimate==Sky.Darkness&&Foot.DistanceSquaredTo(WingStart)<1200*1200&&
            terrain.Routes.Any(r=>r.Id=="traversee-dark-2"&&r.State==NoOoluthCartography.Access.Temporary);
        if(dark&&wingTrail.Count==0)
        {
            var texture=GD.Load<Texture2D>("res://assets/noooluth-bassin/faune.webp");
            for(int i=0;i<5;i++)
            {
                var moth=new NoOoluthFlutter{ZIndex=NoOoluthScenery.ActorDepth(GroundAt(WingEnd))+1};
                world.AddChild(moth);moth.Setup(texture,false);wingTrail.Add(moth);
            }
        }
        for(int i=0;i<wingTrail.Count;i++)
        {
            var moth=wingTrail[i];moth.Visible=dark;if(!dark)continue;
            float t=reduced?0:clock;
            float u=(.09f*t+i*.2f+.1f)%1;
            moth.Position=WingStart.Lerp(WingEnd,u)+Vector2.Up*(35+16*Mathf.Sin(2*t+i*2));
            moth.Animate(34+i*2,t*7+i,reduced);
            moth.Modulate=new Color(1,.92f,.65f,.4f+.6f*Mathf.Sin(u*Mathf.Pi));
        }
    }
    void PaintStation(Node2D c,Station mark)
    {
        Color ink=new("352422"),copper=new("c27e48"),shine=new("ffd893"),oxide=new("5e9886"),air=new("ccebf0");
        float t=reduced?0:clock;
        bool dry=currentClimate==Sky.Drought,storm=currentClimate==Sky.Storm;
        void Stroke(Vector2 a,Vector2 b,Color color,float width)
        {
            c.DrawLine(a,b,ink,width+3,true);c.DrawLine(a,b,color,width,true);
        }
        void Vapor(Vector2 start,Vector2 end,Color color)
        {
            for(int i=0;i<9;i++)
            {
                float f=(t*.39f+i/9f)%1;
                Vector2 pos=start.Lerp(end,f)+Vector2.FromAngle(i*2+t)*7;
                c.DrawCircle(pos,1.8f+i%3,new(color,.24f+.66f*Mathf.Sin(f*Mathf.Pi)));
            }
        }
        if(mark==Station.Breath)
        {
            bool awake=currentClimate is Sky.Drought or Sky.Calm or Sky.Transition;
            for(int i=0;i<2;i++)
            {
                var hole=new Vector2(-54+i*27,-10);
                c.DrawCircle(hole,9,ink);
                c.DrawArc(hole,10,.5f,3.8f,16,copper,3,true);
                if(awake)c.DrawArc(hole,15+6*Mathf.Sin(t*2),3.2f,6.1f,18,new(shine,.75f),2,true);
            }
            return;
        }
        if(mark==Station.Lift||mark==Station.Fissure)
        {
            bool lift=mark==Station.Lift;
            Vector2 crack=new(-41,-7);
            Stroke(crack+new Vector2(-62,4),crack,ink,6);
            Stroke(crack,crack+new Vector2(63,-16),ink,4);
            if(lift)
            {
                for(int i=0;i<3;i++)Stroke(crack+new Vector2(i*12,-6),crack+new Vector2(i*15+13,-35),shine,3);
                Vapor(crack,crack+new Vector2(35,-140),air);
            }
            else
            {
                Vector2 source=currentClimate==Sky.Frost?new(-148,51):new(-94,-72);
                Vapor(source,crack,dry?shine:air);
                if(veil.Active&&ExplorationVeil.Contains(Foot,c.Position))
                {
                    Stroke(crack,new(52,-43),shine,4);Stroke(new(52,-43),new(187,-61),shine,4);
                    for(int i=0;i<5;i++)c.DrawCircle(new(53+i*31,-43-i*4),6,oxide);
                }
            }
            return;
        }
        bool fixedPost=mark==Station.Repaired&&StationFixed;
        float tremor=storm?Mathf.Sin(t*21)*3:0;
        for(int i=0;i<2;i++)Stroke(new(-92+i*110,3),new(-88+i*102,-68),copper,9);
        Stroke(new(-92,-3),new(12,-63),oxide,6);
        Stroke(new(-104,-63),new(23,-63),copper,13);
        for(int i=2;i>=0;i--)
        {
            float x=26+i*30,y=-80-i*16;
            Stroke(new(-56,y),new(x-11,y),copper,10);
            Stroke(new(x-11,y),new(x,y+13),copper,10);
            Stroke(new(x,y+13),new(x+tremor,-52-i*6),oxide,9);
            Vector2 mouth=new(x+tremor,-39-i*6);
            c.DrawColoredPolygon([mouth+new Vector2(-5,-19),mouth+new Vector2(5,-19),mouth+new Vector2(13,0),mouth+new Vector2(-13,0)],copper);
            Stroke(mouth+Vector2.Left*13,mouth+Vector2.Right*13,shine,3);
            if(fixedPost||storm)Vapor(mouth+new Vector2(20,37),mouth,air);
        }
        Stroke(new(-67,-63),new(-67,-145),copper,9);
        c.DrawCircle(new(-67,-145),7,shine);
        Vector2 tail=new(-67,-140);
        for(int i=1;i<=9;i++)
        {
            Vector2 next=new(-67-i*12,-137+i*2+Mathf.Sin(i*.8f-t*4)*6);
            Stroke(tail,next,i%3==1?shine:copper,6);tail=next;
        }
        Stroke(new(-92,-83),new(-42,-83),ink,15);
        Stroke(new(-88,-83),new(-47,-83),shine,2);
        Stroke(new(-47,-83),new(-55,-89),shine,2);
        Stroke(new(-47,-83),new(-55,-77),shine,2);
        if(mark!=Station.Repaired)return;
        Stroke(new(-63,-34),new(-30,-34),fixedPost?shine:ink,5);
        if(currentClimate==Sky.Transition)Vapor(new(73,5),new(159,52),oxide);
        if(clock-tuneStarted<1.6f)
            for(int i=0;i<(clearNote?3:1);i++)
                c.DrawArc(new(-45,-31),20+i*14+(reduced?0:12*(clock-tuneStarted)),.1f,2.7f,25,clearNote?air:copper,3,true);
    }
}
