using Godot;
using Convoy=NoOoluthProgress.Convoy;
using Sky=NoOoluthWeather.Climate;

public partial class NoOoluth
{
    internal const string ConvoyPlate="res://assets/notebook/convoi.webp";
    static readonly Vector2 WakeAt=new(14456,7886),CleftAt=new(12815,6819),WingsAt=new(9180,6600);
    static readonly (Convoy Mark,Vector2 At,string Verb)[] ConvoySites=[
        (Convoy.Wake,WakeAt,"Observer les sillages"),
        (Convoy.Cleft,CleftAt,"Guetter la fissure"),
        (Convoy.Wings,WingsAt,"Suivre les ailes dorées")];
    readonly Dictionary<Convoy,Node2D> convoys=[];
    float startledAt=-10;
    bool ConvoyOutside=>SeasonGuidanceUnlocked&&!HotelActive&&!LabActive&&pendingClimate==null&&currentClimate==Sky.Darkness;
    static bool ConvoyRoute(NoOoluthTerrain map,Convoy mark)=>
        TemporaryCrossingOpen(map,mark==Convoy.Wings?"traversee-dark-2":"traversee-dark-1");
    void DrawConvoyHint()
    {
        if(!CanExplore||!ConvoyOutside||basinNoticeTimer>0)return;
        foreach(var (mark,at,verb) in ConvoySites)
            if(SurveyNear(at)&&ConvoyRoute(terrain,mark))
                NativeUi.DrawBubble(hud,new((hud.Size.X-478)/2,hud.Size.Y-128),478,"E · "+verb);
    }
    void NoteConvoy(Convoy mark)
    {
        var p=NativeProfile.NoOoluth;
        bool fresh=p.ObserveConvoy(mark);
        if(fresh)Checkpoint();
        string note=mark switch
        {
            Convoy.Wake=>"Regarde la dernière ! Deux éclats brefs, un long… et elle rejoint les autres. Leurs sillages remontent vers la Voûte.",
            Convoy.Cleft=>"La petite a attendu que la grande passe. Elles se glissent dans le sol. Les ailes, elles, filent vers l’ouest, au-dessus des racines.",
            _=>"Ça y est, je vois les marches derrière les ailes. Les papillons ressortent en hauteur. Les salamandres, je les ai perdues de vue."
        };
        if(p.RecognizedYoung)note+=" Les petits du Bassin font pareil ! Deux éclats brefs, un long. Tu crois qu’ils sont de la même famille ?";
        else if(p.ConvoyKnown)note+=" J’aimerais voir comment brillent les petits du Bassin suspendu.";
        else if(fresh)note+=" Carnet · Pistes · Expéditions";
        GroveTalk("Mina",note);
    }
    void WatchCleft()
    {
        GroveTalk("Mina","La plus petite s’est arrêtée au bord de la fissure. Elle nous regarde. Qu’est-ce qu’on fait ?",
            ("L’éclairer",()=>
            {
                startledAt=clock;
                GroveTalk("Mina","Ses points se sont éteints. Baisse la lampe… On peut attendre qu’elle ose revenir.",
                    ("Attendre",LetPass),("Repartir",CloseGrove));
            }),
            ("Rester en retrait",LetPass),("Repartir",CloseGrove));
        void LetPass(){startledAt=-10;NoteConvoy(Convoy.Cleft);}
    }
    bool InspectConvoy(Vector2? click=null)
    {
        if(!CanExplore||!ConvoyOutside)return false;
        foreach(var (mark,at,_) in ConvoySites)
        {
            if(click is {} point&&point.DistanceTo(at)>92||!SurveyNear(at)||!ConvoyRoute(terrain,mark))continue;
            StopMovement();arts.CancelContext();basinNoticeTimer=0;
            if(mark==Convoy.Cleft&&!NativeProfile.NoOoluth.ConvoyNotes.HasFlag(mark))WatchCleft();
            else NoteConvoy(mark);
            return true;
        }
        return false;
    }

    // Local paths run along the wet floor. Only the two painted groups move.
    // The existing moths over the stairs are the third observation.
    static Vector2 SwimAt(Convoy mark,float u)
    {
        float s=Mathf.Sin(Mathf.Pi*u);
        return mark==Convoy.Wake?new(-67+103*u+20*s,101-198*u+6*s):
            new(117-188*u,-91+106*u+25*s);
    }
    void RefreshConvoy()
    {
        foreach(var (mark,at,_) in ConvoySites)
        {
            if(mark==Convoy.Wings)continue;
            bool show=ConvoyOutside&&Foot.DistanceSquaredTo(at)<1350*1350&&ConvoyRoute(terrain,mark);
            if(!convoys.TryGetValue(mark,out var group))
            {
                if(!show)continue;
                group=new Node2D{Name="Convoy"+mark,Position=at,ZIndex=NoOoluthScenery.ActorDepth(GroundAt(at))-1};
                world.AddChild(group);convoys.Add(mark,group);
                var texture=GD.Load<Texture2D>("res://assets/noooluth-bassin/faune.webp");
                for(int i=0;i<3;i++)
                {
                    var animal=new NoOoluthFlutter();
                    group.AddChild(animal);animal.Setup(texture,true);
                }
                group.Draw+=()=>PaintWake(group,mark);
            }
            group.Visible=show;
            if(!show)continue;
            bool hiding=mark==Convoy.Cleft&&clock-startledAt<2;
            for(int i=0;i<3;i++)
            {
                var animal=group.GetChild<NoOoluthFlutter>(i);
                float u=reduced?.83f-i*.3f:Mathf.PosMod(clock*.142f-i*.24f,1);
                animal.Position=SwimAt(mark,u);
                animal.Rotation=(SwimAt(mark,u+.01f)-animal.Position).Angle();
                animal.Animate(72-13*i,clock*6.8f+i*2,reduced);
                animal.LightSpots(clock,reduced);
                float alpha=Mathf.SmoothStep(0,.1f,u)*(1-Mathf.SmoothStep(.86f,1,u));
                animal.Modulate=hiding?new Color(.31f,.33f,.38f,alpha):new Color(1,1,1,alpha);
            }
            group.QueueRedraw();
        }
    }
    void PaintWake(Node2D c,Convoy mark)
    {
        if(mark==Convoy.Cleft)
        {
            var end=SwimAt(mark,1);
            Vector2[] crack=[end+new Vector2(-32,-13),end,end+new Vector2(17,21),end+new Vector2(45,28)];
            c.DrawPolyline(crack,new Color("89bda483"),15,true);
            c.DrawPolyline(crack,new Color("0d1323"),10,true);
        }
        for(int i=0;i<3;i++)
        {
            var animal=c.GetChild<NoOoluthFlutter>(i);
            c.DrawSetTransform(animal.Position,animal.Rotation);
            float a=animal.Modulate.A*animal.Modulate.R;
            for(int j=0;j<3;j++)
            {
                float age=reduced?.26f*j:(clock*.85f+j/3f)%1;
                c.DrawArc(new(-12-34*age,0),12+19*age,1.9f,4.38f,15,new Color(.42f,.93f,1,a*(1-age)*.53f),2,true);
            }
        }
        c.DrawSetTransform(Vector2.Zero);
    }
}
