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
            var c=new Node2D{Name="Calcite"+mark,Position=at,Visible=false,ZIndex=NoOoluthScenery.ActorDepth(GroundAt(at))-1};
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
        Color umber=new("493629ac"),chalk=new("ffefbedd");
        c.DrawSetTransform(Vector2.Zero,mark==Sea.Rift?-.28f:.16f,new(1,.64f));
        if(mark==Sea.Stair)
        {
            for(int j=-1;j<=1;j++)
            {
                int y=j*23;
                Vector2[] edge=[new(-52,y+4),new(-24,y-2),new(13,y+1),new(52,y-3)];
                c.DrawPolyline(edge,umber,8,true);
                c.DrawPolyline(edge,chalk,2,true);
            }
            var shell=Enumerable.Range(0,66).Select(i=>Vector2.Right.Rotated(.22f*i)*(.37f*i)+new Vector2(17,0)).ToArray();
            c.DrawPolyline(shell,umber,6,true);c.DrawPolyline(shell,chalk,3,true);
        }
        else c.DrawPolyline([new(-17,58),new(1,20),new(-9,6),new(7,-24),new(4,-63)],umber,8,true);
        Vector2[] line=[new(-69,22),new(-40,11),new(-35,14),new(-13,4),new(9,1),new(19,-8),new(64,-18)];
        c.DrawPolyline(line,new Color("bb935570"),15,true);
        c.DrawPolyline(line,chalk,4,true);
        if(reduced||NativeProfile.NoOoluth.Rubbings.HasFlag(mark))return;
        for(int i=0;i<8;i++)
        {
            float t=(clock*.47f+i*.29f)%1;
            c.DrawCircle(new(-44+i*12+16*t,14-i*4-30*t),1.8f,new Color(chalk,Mathf.Sin(Mathf.Pi*t)*.78f));
        }
    }
}
