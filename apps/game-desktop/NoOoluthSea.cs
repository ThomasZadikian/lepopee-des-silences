using Piece=FieldPiece;
using Godot;
using Sea=NoOoluthProgress.Sea;
using Sky=NoOoluthWeather.Climate;

public partial class NoOoluth
{
    internal const string SeaPlate="res://assets/notebook/ancienne-mer.webp";
    static readonly Vector2 RiftAt=new(6359,3754),StairAt=new(3980,2750);
    static readonly (Sea Mark,Vector2 At,string Route,string Label)[] SeaSites=[
        (Sea.Rift,RiftAt,"traversee-dry-2","Décalquer la veine blanche"),
        (Sea.Stair,StairAt,"traversee-dry-1","Relever la marche fendue")];
    readonly Dictionary<Sea,Node2D> seaInk=[];
    static bool TemporaryCrossingOpen(NoOoluthTerrain map,string route)=>
        map.Routes.Any(r=>r.Id==route&&r.State==NoOoluthCartography.Access.Temporary);
    bool SeaOutside=>SeasonGuidanceUnlocked&&!HotelActive&&!LabActive&&pendingClimate==null&&currentClimate==Sky.Drought;
    void DrawSeaHint()
    {
        if(!SeaOutside||!CanExplore||basinNoticeTimer>0)return;
        foreach(var (mark,at,route,label) in SeaSites)
            if(SurveyNear(at)&&TemporaryCrossingOpen(terrain,route))
            {
                string verb=NativeProfile.NoOoluth.Rubbings.HasFlag(mark)?"Revoir le relevé":label;
                NativeUi.DrawBubble(hud,new((hud.Size.X-478)/2,hud.Size.Y-128),478,"E · "+verb);
            }
    }
    bool InspectSea(Vector2? click=null)
    {
        if(!SeaOutside||!CanExplore)return false;
        foreach(var (mark,at,route,_) in SeaSites)
        {
            if(click is {} point&&point.DistanceTo(at)>86||!SurveyNear(at)||!TemporaryCrossingOpen(terrain,route))continue;
            StopMovement();arts.CancelContext();basinNoticeTimer=0;
            var p=NativeProfile.NoOoluth;
            if(p.ReadSea(mark)){seaInk[mark].QueueRedraw();Checkpoint();}
            string note=mark==Sea.Rift?
                "La poussière s’envole, le trait reste. Tiens le papier, je vais le frotter au fusain. Il remonte vers les fossiles.":
                "J’ai cru que le tailleur avait raté sa marche. La cassure suit une spirale, comme celles du Lit des ammonites.";
            string hint=p.SeaMatched?"Le dessin est dans le carnet.":p.CanCompareSea?
                "On a les deux bords. Rapprochons les feuillets dans le carnet, sous Pistes · Expéditions.":
                "Carnet · Pistes · Expéditions";
            GroveTalk(mark==Sea.Rift?"Mina":"Satyr",note+" "+hint);
            return true;
        }
        return false;
    }
    void BuildSea()
    {
        foreach(var (mark,at,_,_) in SeaSites)
        {
            var c=new Node2D{TextureFilter=TextureFilterEnum.LinearWithMipmaps,Name="Calcite"+mark,Position=at,Visible=false,ZIndex=NoOoluthScenery.ActorDepth(GroundAt(at))-1};
            c.Draw+=()=>PaintSea(c,mark);
            seaInk.Add(mark,c);world.AddChild(c);
        }
    }
    void RefreshSea()
    {
        foreach(var (mark,at,route,_) in SeaSites)
        {
            var c=seaInk[mark];
            c.Visible=SeaOutside&&Foot.DistanceSquaredTo(at)<1350*1350&&TemporaryCrossingOpen(terrain,route);
            if(c.Visible&&!reduced&&!NativeProfile.NoOoluth.Rubbings.HasFlag(mark))c.QueueRedraw();
        }
    }
    void PaintSea(Node2D c,Sea mark)
    {
        Color chalk=new("ffefbedd");
        if(mark==Sea.Stair)FieldArt.Paint(c,Piece.Stairs,Vector2.Zero,138,116);
        else FieldArt.Paint(c,Piece.Vein,Vector2.Zero,154,99);
        if(reduced||NativeProfile.NoOoluth.Rubbings.HasFlag(mark))return;
        for(int i=0;i<8;i++)
        {
            float t=(clock*.47f+i*.29f)%1;
            c.DrawCircle(new(-44+i*12+16*t,14-i*4-30*t),1.8f,new Color(chalk,Mathf.Sin(Mathf.Pi*t)*.78f));
        }
    }
}
