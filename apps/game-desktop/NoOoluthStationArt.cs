using Piece=FieldPiece;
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
        windChime=new AudioStreamPlayer{Bus=GameAudio.Effects,Stream=GD.Load<AudioStreamWav>("res://assets/audio/cues/rune.wav"),VolumeDb=-13};
        AddChild(windChime);
        foreach(var (mark,at,_) in WindSites)
        {
            var c=new Node2D{TextureFilter=TextureFilterEnum.LinearWithMipmaps,Name="Station"+mark,Position=at,Visible=false,ZIndex=NoOoluthScenery.ActorDepth(GroundAt(at))-1};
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
        Color copper=new("c27e48"),shine=new("ffd893"),oxide=new("5e9886"),air=new("ccebf0");
        float t=reduced?0:clock;
        bool dry=currentClimate==Sky.Drought,storm=currentClimate==Sky.Storm;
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
            FieldArt.Paint(c,Piece.Vents,new(-38,1),129,106,.81f,tint:awake?Colors.White:new Color("a6a4af"));
            if(awake)Vapor(new(-54,-24),new(-36,-101),shine);
            return;
        }
        if(mark==Station.Lift||mark==Station.Fissure)
        {
            bool lift=mark==Station.Lift;
            Vector2 crack=new(-41,-7);
            FieldArt.Paint(c,Piece.Fissure,crack,155,83);
            if(lift)
            {
                FieldArt.Paint(c,Piece.Gouges,crack+new Vector2(38,-24),84,68);
                Vapor(crack,crack+new Vector2(35,-140),air);
            }
            else
            {
                Vector2 source=currentClimate==Sky.Frost?new(-148,51):new(-94,-72);
                Vapor(source,crack,dry?shine:air);
                if(veil.Active&&ExplorationVeil.Contains(Foot,c.Position))
                {
                    FieldArt.Paint(c,Piece.Pipe,new(70,-39),222,59,angle:-.27f,tint:new Color(1.6f,1.46f,1.1f));
                }
            }
            return;
        }
        bool fixedPost=mark==Station.Repaired&&StationFixed;
        float tremor=storm?Mathf.Sin(t*21)*.015f:0;
        if(mark==Station.Plate)
        {
            FieldArt.Paint(c,Piece.Horns,new(0,8),185,147,.95f,tremor);
            return;
        }
        FieldArt.Paint(c,fixedPost?Piece.Restored:Piece.Organ,new(0,8),197,170,.94f,tremor);
        if(fixedPost||storm)Vapor(new(63,-51),new(4,-140),air);
        if(currentClimate==Sky.Transition)Vapor(new(73,5),new(159,52),oxide);
        if(clock-tuneStarted<1.6f)
            for(int i=0;i<(clearNote?3:1);i++)
                c.DrawArc(new(-45,-31),20+i*14+(reduced?0:12*(clock-tuneStarted)),.1f,2.7f,25,clearNote?air:copper,3,true);
    }
}
