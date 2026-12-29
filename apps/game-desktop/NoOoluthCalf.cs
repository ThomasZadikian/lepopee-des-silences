using Piece=FieldPiece;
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
        tracksInk=new Node2D{TextureFilter=TextureFilterEnum.LinearWithMipmaps,Name="EmpreintesOreanes",ZIndex=-3300,Visible=false};
        lanternInk=new Node2D{TextureFilter=TextureFilterEnum.LinearWithMipmaps,Name="LanterneDesEclaireurs",Position=RoofTracks,Visible=false,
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
    void PaintScoutLantern()=>FieldArt.Paint(lanternInk,Piece.Lantern,new(0,9),106,134,.94f);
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
                var tint=gold?new Color(2.1f,1.86f,1.1f):new Color(rim.Lerp(Colors.White,.55f),rain?.48f:.80f);
                FieldArt.Paint(c,Piece.Print,at,radius*2.15f,radius*2.15f,angle:step.Angle()+Mathf.Pi/2+.13f*Mathf.Sin(3.55f*i),tint:tint);
            }
        }
        Path(RoofTracks+new Vector2(-72,-12),new(-44,-6),10,8);
        foreach(int sign in new[]{-1,1})Path(RoofTracks+new Vector2(-68,sign*52),new(-42,-9),5,16);
        Path(RoofTracks+new Vector2(16,-72),new(-8,-55),9,15);
        Path(BriarTracks+new Vector2(-30,0),new(-12,46),6,16);
        Path(ForkTracks,new(0,-37),6,9);Path(ForkTracks+new Vector2(47,4),new(47,1),6,16);
        Path(BankTracks+new Vector2(0,96),new(2,-39),6,9);
        FieldArt.Paint(c,Piece.Wake,PoolTracks,169,102);
        FieldArt.Paint(c,Piece.Reeds,PoolTracks+new Vector2(-14,-16),122,89,
            tint:trackStyle.Edge||rain?Colors.White:new Color("c5be9fcc"));
        Path(PoolTracks+new Vector2(0,130),new(1,-32),3,9);
        if(trackStyle.Veil)Path(PoolTracks+new Vector2(0,35),new(0,-23),5,9,true);
    }
}
