using Godot;
using Track=NoOoluthProgress.Track;

public partial class NoOoluth
{
    static readonly Vector2 RoofTracks=new(3500,8230),BriarTracks=new(3410,7700),
        PoolTracks=new(1400,7590),ForkTracks=new(1380,7110),BankTracks=new(1400,5720);
    static readonly (Track Mark,Vector2 At,string Verb)[] CalfSites=[
        (Track.Roof,RoofTracks,"Examiner la lanterne penchée"),
        (Track.Thorns,BriarTracks,"Comparer les grands pas"),
        (Track.Pool,PoolTracks,"Lire les tiges couchées"),
        (Track.Fork,ForkTracks,"Suivre les deux pistes"),
        (Track.Banks,BankTracks,"Observer la berge")];
    Node2D tracksInk=null!,lanternInk=null!;
    bool CalfVisible=>!LabActive&&!HotelActive&&NativeProfile.NoOoluth.CityLabBriefed&&
        Foot.X<4900&&Foot.Y>4450&&Foot.Y<9650;
    bool PoolRevealed=>veil.Active&&ExplorationVeil.Contains(Foot,PoolTracks);
    bool AtPoolEdge=>Mathf.Abs(Foot.X-PoolTracks.X)>=35;
    bool CalfNear(Track mark,Vector2 at)=>Height==NoOoluthTerrain.Ground&&
        (mark==Track.Pool&&PoolRevealed||Foot.DistanceTo(at)<98)&&terrain.Segment(pose,at,out _,2);
    void DrawCalfHint()
    {
        if(!CanExplore||!CalfVisible||pendingClimate!=null||basinNoticeTimer>0||ShelterNear()!=null)return;
        foreach(var (mark,at,verb) in CalfSites)
        {
            if(!CalfNear(mark,at))continue;
            string text=verb;
            if(mark==Track.Pool)text=PoolRevealed?"Lire les pressions sous les feuilles":
                AtPoolEdge?verb:"Examiner la flaque";
            if(mark==Track.Roof&&NativeProfile.NoOoluth.Tracks.HasFlag(NoOoluthProgress.Crossing))
                text=NativeProfile.NoOoluth.DrawingRead?"Revoir le dessin":"Déplier le dessin";
            NativeUi.DrawBubble(hud,new((hud.Size.X-486)/2,hud.Size.Y-128),486,"E · "+text);
            return;
        }
    }
    const string Hand="Il ne marchait pas entre eux. Regarde où il pose la main. Il lui tenait la tête.";
    bool ReadCalfTrail(Vector2? click=null)
    {
        if(!CanExplore||!CalfVisible||pendingClimate!=null||ShelterNear()!=null)return false;
        foreach(var (mark,at,_) in CalfSites)
        {
            if(click is {} point&&point.DistanceTo(at)>86||!CalfNear(mark,at))continue;
            var p=NativeProfile.NoOoluth;
            bool readable=mark!=Track.Pool||AtPoolEdge||PoolRevealed||p.Tracks.HasFlag(Track.Pool);
            string line=mark switch
            {
                Track.Roof=>"Un enfant sur ce dessin ? Les grands pas vont au nord. Les petits longent la mousse vers l’ouest.",
                Track.Thorns=>"Ces pas reviennent vers nous. Les ronces ferment le gué en toute saison. Suivons les petits vers la clairière, à l’ouest.",
                Track.Pool when !readable=>"Les feuilles cachent le fond. Essaie le Voile, ou déplace-toi sur le bord de la flaque pour voir les tiges.",
                Track.Pool when PoolRevealed=>"Sous les feuilles, les creux se suivent jusqu’à la fourche au nord. Le petit a posé ses pieds dans ceux du meneur.",
                Track.Pool=>"Les tiges sont couchées vers le nord. Là où le géant dormait, un petit a marché dans les pas du meneur.",
                Track.Fork=>"Les grandes empreintes contournent l’eau vers l’est. Les petites continuent tout droit, au nord, jusqu’aux berges.",
                _=>"Les petits pas ressortent de l’eau. En remontant la piste au sud, on retrouve la fourche et la clairière."
            };
            bool first=mark==Track.Roof&&!p.Tracks.HasFlag(Track.Roof);
            bool collected=false;
            if(readable&&p.TraceCalf(mark))
            {
                collected=first&&inventory.Collect(NativePrologueInventory.ScoutCache)!=null;
                RefreshClimateMap();Checkpoint();
            }
            if(mark==Track.Roof&&p.DrawingRead)line=Hand;
            else if(!p.DrawingRead&&p.Tracks.HasFlag(NoOoluthProgress.Crossing)&&mark!=Track.Thorns)
                line+=" Retournons au Premier toit.";
            if(collected)line+="  ·  Une herbe médicinale dans la réserve.";
            StopMovement();arts.CancelContext();basinNoticeTimer=0;
            storyBarrierMessage!.Present(mark is Track.Thorns or Track.Fork?"Satyr":"Mina",NativeUi.Paginate(line).First(),"",null,true);
            storyBarrierMessage.Show();
            return true;
        }
        return false;
    }

    void BuildCalfTrail()
    {
        tracksInk=new Node2D{Name="EmpreintesOreanes",ZIndex=-3300,Visible=false};
        lanternInk=new Node2D{Name="LanterneDesEclaireurs",Position=RoofTracks,Visible=false,
            ZIndex=NoOoluthScenery.ActorDepth(GroundAt(RoofTracks))-1};
        world.AddChild(tracksInk);world.AddChild(lanternInk);
        tracksInk.Draw+=PaintTracks;lanternInk.Draw+=PaintScoutLantern;
    }
    (NoOoluthWeather.Climate Climate,bool Veil,bool Edge) trackStyle;
    void RefreshCalfTrail()
    {
        if(tracksInk==null)return;
        bool visible=CalfVisible;
        var style=(currentClimate,PoolRevealed,AtPoolEdge);
        if(visible&&(!tracksInk.Visible||style!=trackStyle))
        {
            trackStyle=style;tracksInk.QueueRedraw();lanternInk.QueueRedraw();
        }
        tracksInk.Visible=lanternInk.Visible=visible;
    }
    void PaintScoutLantern()
    {
        var c=lanternInk;
        var line=new Color("392919");var light=new Color("ffdb88");
        void Wood(Vector2 a,Vector2 b)
        {
            c.DrawLine(a,b,line,8,true);c.DrawLine(a,b,new Color("af8050"),3,true);
        }
        Wood(new(-8,3),new(-22,-103));Wood(new(-20,-79),new(14,-94));
        c.DrawLine(new(11,-92),new(16,-73),line,3,true);
        c.DrawSetTransform(new(16,-60),-.21f);
        for(int i=1;i<=5;i++)c.DrawCircle(Vector2.Zero,10+6*i,new Color(1,.67f,.18f,.065f));
        c.DrawRect(new(-10,-13,20,26),line);c.DrawRect(new(-7,-10,14,19),light);
        c.DrawLine(new(0,-12),new(0,12),line,2);
        c.DrawLine(new(-13,-12),new(13,-12),line,4);
        c.DrawSetTransform(new(6,-6),.15f);
        c.DrawRect(new(-14,-10,28,17),line);c.DrawRect(new(-12,-8,24,13),new Color("b58048"));
        c.DrawLine(new(-5,-9),new(-5,7),light,2);c.DrawLine(new(5,-9),new(5,7),light,2);
    }
    void PaintTracks()
    {
        var c=tracksInk;
        var rim=trackStyle.Climate switch
        {
            NoOoluthWeather.Climate.Frost=>new Color("c2e8eb"),
            NoOoluthWeather.Climate.Darkness=>new Color("b0dec7"),
            NoOoluthWeather.Climate.Drought=>new Color("edc599"),
            _=>new Color("e2d29a")
        };
        bool rain=trackStyle.Climate==NoOoluthWeather.Climate.Storm;
        void Path(Vector2 origin,Vector2 step,int count,float radius,bool gold=false)
        {
            for(int i=0;i<count;i++)
            {
                var at=origin+i*step+step.Orthogonal().Normalized()*(i%2==0?radius:-radius);
                c.DrawSetTransform(at,step.Angle(),new Vector2(radius,radius*.74f));
                c.DrawCircle(Vector2.Zero,1,new Color("231e18",rain&&!gold?.28f:.69f));
                var edge=gold?new Color("ffd66c"):rim;
                c.DrawArc(Vector2.Zero,.99f,.94f,4.2f,12,new Color(edge,.76f),.16f,true);
                for(int n=-1;n<=1;n++)c.DrawCircle(new(.68f,n*.42f),.18f,edge);
            }
        }
        Path(RoofTracks+new Vector2(-72,-12),new(-44,-6),10,8);
        foreach(int sign in new[]{-1,1})Path(RoofTracks+new Vector2(-68,sign*52),new(-42,-9),5,16);
        Path(RoofTracks+new Vector2(16,-72),new(-8,-55),9,15);
        Path(BriarTracks+new Vector2(-30,0),new(-12,46),6,16);
        Path(ForkTracks,new(0,-37),6,9);Path(ForkTracks+new Vector2(47,4),new(47,1),6,16);
        Path(BankTracks+new Vector2(0,96),new(2,-39),6,9);
        c.DrawSetTransform(PoolTracks,0,new(1,.6f));
        c.DrawCircle(Vector2.Zero,68,new Color("17393788"));
        c.DrawArc(Vector2.Zero,67,.2f,2.7f,25,rim,2,true);
        for(int i=-3;i<=3;i++)
        {
            var a=new Vector2(i*15,29-Mathf.Abs(i)*6);
            c.DrawLine(a,a+new Vector2(8,-53),new Color("446238"),6,true);
            c.DrawLine(a,a+new Vector2(8,-53),new Color(rim,trackStyle.Edge||rain?.95f:.48f),2,true);
        }
        Path(PoolTracks+new Vector2(0,130),new(1,-32),3,9);
        if(trackStyle.Veil)Path(PoolTracks+new Vector2(0,35),new(0,-23),5,9,true);
    }
}
