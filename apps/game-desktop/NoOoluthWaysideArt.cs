using Godot;
using Sky=NoOoluthWeather.Climate;

// One outline in the chalk, on the living membrane and on Satyr's two tracings.
internal static class FieldInk
{
    static readonly Vector2[] Edge=[new(-48,16),new(-39,1),new(-30,-9),new(-18,-16),new(-4,-18),
        new(1,-16),new(-7,-6),new(10,-15),new(24,-14),new(38,-12),new(54,-18),
        new(43,-5),new(28,6),new(9,14),new(-8,17),new(-26,12),new(-35,11),new(-48,16)];
    internal static void Leaf(CanvasItem c,Vector2 at,float scale,float angle,bool chalk,bool drawing=false)
    {
        c.DrawSetTransform(at,angle,Vector2.One*scale);
        var edge=chalk?new Color("d9b581"):new Color("f5ac68");
        var mid=chalk?new Color("ad8055"):new Color("ffce88");
        c.DrawColoredPolygon(Edge[..^1],chalk?new Color("f6dfb1",drawing?.16f:.88f):new Color("903433",drawing?.54f:.95f));
        c.DrawPolyline(Edge,new Color("331c20",.75f),2.6f,true);
        c.DrawPolyline(Edge,edge,1.05f,true);
        c.DrawPolyline([new(-57,22),new(-35,10),new(-10,1),new(23,-5),new(48,-15)],mid,1.4f,true);
        for(int i=0;i<5;i++)
        {
            var a=new Vector2(-33+13*i,9-3.5f*i);
            c.DrawLine(a,a+new Vector2(9,7-i),edge,.85f,true);
            if(i!=2)c.DrawLine(a,a+new Vector2(6,-(i<3?15:7)),mid,1,true);
        }
        c.DrawSetTransform(Vector2.Zero);
    }
    internal static void Hand(CanvasItem c,Vector2 at,float scale,Color ink)
    {
        c.DrawSetTransform(at,-.18f,Vector2.One*scale);
        c.DrawCircle(Vector2.Zero,5,ink);
        for(int i=-2;i<2;i++)c.DrawLine(new(i*2+1,-2),new(i*3+1,-11+Mathf.Abs(i+1)*1.6f),ink,1.8f,true);
        c.DrawLine(new(-3,1),new(-8,-4),ink,2.4f,true);
        c.DrawSetTransform(Vector2.Zero);
    }
}

public partial class NoOoluth
{
    readonly Dictionary<Wayside,Node2D> waysideArt=[];
    void BuildWaysides()
    {
        foreach(var (site,at,_) in Waysides)
        {
            var ink=new Node2D{Name="Field"+site,Position=at,Visible=false,
                ZIndex=site==Wayside.Slab?-3300:NoOoluthScenery.ActorDepth(GroundAt(at))-1};
            waysideArt.Add(site,ink);world.AddChild(ink);
            ink.Draw+=()=>
            {
                float t=reduced?0:clock;
                switch(site)
                {
                    case Wayside.Slab:PaintSlab(ink);break;
                    case Wayside.Pump:PaintPump(ink,t);break;
                    case Wayside.Chalk:PaintSporePrint(ink,currentClimate==Sky.Frost?0:t);break;
                    case Wayside.Leaf:
                        ink.DrawPolyline([new(-27,6),new(-42,-3),new(-43,-31),new(-32,-42)],new Color("452e21"),6,true);
                        ink.DrawLine(new(-40,-31),new(-31,-41),new Color("e2ad77"),2,true);
                        FieldInk.Leaf(ink,new(6,-65),1.08f,-.21f+.045f*Mathf.Sin(t*1.6f),false);
                        break;
                }
            };
        }
    }
    void RefreshWaysides()
    {
        foreach(var ink in waysideArt.Values)
        {
            ink.Visible=FieldOpen&&Foot.DistanceSquaredTo(ink.Position)<1500*1500;
            if(ink.Visible)ink.QueueRedraw();
        }
    }
    void PaintSlab(Node2D c)
    {
        var line=new Color("422825");
        var gold=SlabLit?new Color("fff5af"):new Color("edc285");
        Vector2[] rim=[new(-55,-7),new(-16,-32),new(52,-19),new(58,-5),new(15,21),new(-47,12)];
        c.DrawColoredPolygon(rim,line);
        c.DrawColoredPolygon([new(-55,-9),new(-17,-34),new(52,-19),new(14,6),new(-48,1)],new Color("cda46b",.78f));
        c.DrawPolyline([new(-49,-10),new(-15,-29),new(44,-19)],gold,2,true);
        for(int n=0;n<34;n++)
        {
            var fleck=new Vector2(-32+n*13%65,-20+n*7%16);
            c.DrawLine(fleck,fleck+new Vector2(4,1),new Color(n%2==0?line:gold,.34f),1.2f,true);
        }
        for(int i=0;i<5;i++)
        {
            Vector2 a=new(-26+i*9,-11+i*1.2f);
            c.DrawLine(a,a+new Vector2(7,-7),line,3,true);
            c.DrawLine(a+Vector2.Right,a+new Vector2(8,-6),gold,1.4f,true);
        }
        if(CacheEmpty)
        {
            c.DrawPolyline([new(-18,-17),new(-4,-4),new(20,-12)],gold,3,true);
            c.DrawLine(new(-6,-18),new(-7,-6),gold,2,true);
        }
        else
        {
            c.DrawLine(new(-12,10),new(13,13),gold,4,true);
            c.DrawCircle(new(1,11),5,line);
            c.DrawArc(new(1,13),5,0,Mathf.Tau,14,gold,2,true);
        }
        if(SlabLit)for(int i=1;i<=5;i++)c.DrawPolyline([..rim,rim[0]],new Color(gold,.12f),i*2,true);
    }
    void PaintPump(Node2D c,float t)
    {
        bool solved=GaugeRead;
        float level=solved||pumpLeverDown?26:0;
        var shade=new Color("2c2222");var copper=new Color("874328");var glint=new Color("efbd76");
        // A small isolated puddle below the lip, independent of global water and collision masks.
        c.DrawSetTransform(new(-17,42+level*.38f),-.08f,new(1,.32f));
        c.DrawCircle(Vector2.Zero,110,new Color("422b1f",.67f));
        c.DrawCircle(Vector2.Zero,105,new Color("986038",.72f));
        for(int i=0;i<5;i++)c.DrawCircle(Vector2.Zero,103-i*6-level,new Color("124549",.48f));
        c.DrawArc(Vector2.Zero,100-level,.55f,2.4f,30,new Color("eccf94",.76f),2,true);
        for(int i=0;i<3;i++)c.DrawArc(Vector2.Zero,58-i*14+Mathf.Sin(t*2+i)*4,.3f+i,1.9f+i,20,new Color("eddb9b",.66f),2,true);
        c.DrawSetTransform(Vector2.Zero);
        if(solved&&currentClimate==Sky.Transition)
            c.DrawPolyline([new(-52,61),new(-29,61),new(-29,53),new(-6,53),new(-6,45),new(16,45)],glint,3,true);
        void Rod(Vector2 a,Vector2 b,float w)
        {
            c.DrawLine(a,b,shade,w+4,true);c.DrawLine(a,b,copper,w,true);
            c.DrawLine(a+Vector2.Left*w*.22f,b+Vector2.Left*w*.22f,glint,1.7f,true);
        }
        // The iron foot and gauge share a masonry plinth.
        c.DrawColoredPolygon([new(-67,5),new(-10,-8),new(79,12),new(89,31),new(37,39),new(-53,25)],shade);
        c.DrawColoredPolygon([new(-67,4),new(-10,-9),new(78,9),new(34,24),new(-53,14)],new Color("987252"));
        c.DrawPolyline([new(-51,14),new(34,24),new(78,9)],glint,2,true);
        Rod(new(-33,4),new(-33,-95),24);
        Rod(new(-54,5),new(-11,5),7);
        c.DrawLine(new(-25,-85),new(-25,-1),new Color(shade,.56f),6,true);
        c.DrawArc(new(-33,-93),12,Mathf.Pi,Mathf.Tau,14,copper,9,true);
        for(int y=-85;y<=0;y+=36)Rod(new(-51,y),new(-16,y),5);
        Rod(new(-38,-60),new(-79,-60),11);Rod(new(-76,-63),new(-76,-43),10);
        Rod(new(-34,-91),new(38,level>0?-56:-116),6);
        Vector2 knob=new(38,level>0?-56:-116);
        c.DrawCircle(knob,7,shade);c.DrawCircle(knob,5,copper);
        c.DrawArc(knob,4,Mathf.Pi,Mathf.Tau,9,glint,1.3f,true);
        c.DrawCircle(new(-34,-91),8,shade);c.DrawCircle(new(-34,-91),5,glint);
        c.DrawRect(new(41,-101,37,130),shade);c.DrawRect(new(44,-99,30,125),new Color("986744"));
        for(int i=0;i<9;i++)
        {
            float x=47+3*i;
            c.DrawLine(new(x,-96+i%4*3),new(x,18-i%3*13),new Color(i%2==0?shade:glint,.23f),1.5f,true);
        }
        Rod(new(41,-99),new(77,-99),4);
        for(int i=0;i<3;i++)
        {
            int y=-79+37*i;
            c.DrawLine(new(42,y),new(72,y),i==1?glint:shade,i==1?4:2,true);
            if(solved)FieldInk.Hand(c,new(58,y+19),1.12f-.22f*i,new Color("ffdfaa"));
        }
        int fy=level>0?-42:-79;
        c.DrawLine(new(34,-100),new(34,25),shade,2,true);
        c.DrawCircle(new(34,fy),9,shade);c.DrawCircle(new(34,fy),7,glint);
        if(pumpLeverDown&&!solved)c.DrawLine(new(-77,-41),new(-80,36),new Color("b0e2d7",.72f),3,true);
    }
    void PaintSporePrint(Node2D c,float t)
    {
        bool clear=SideView||NativeProfile.NoOoluth.Studies.HasFlag(NoOoluthProgress.FieldStudy.Chalk);
        var center=new Vector2(8,-204);
        c.DrawSetTransform(center,-.22f,new(1,.48f));
        for(int i=0;i<7;i++)c.DrawCircle(Vector2.Zero,91-6*i,new Color("9b3325",.13f));
        c.DrawSetTransform(Vector2.Zero);
        FieldInk.Leaf(c,center,clear?1.18f:.86f,-.21f,true);
        for(int i=0;i<58;i++)
        {
            float a=Mathf.PosMod(i*.618f+t*.21f,1);
            float x=210-348*a,y=-148+99*Mathf.Sin(i*31.8f+a*1.2f)+67*a;
            c.DrawCircle(new(x,y),1.6f+i%3,new Color(i%4==0?"ffce77":"e66a43",Mathf.Sin(a*Mathf.Pi)*.87f));
        }
        for(int i=0;i<15;i++)c.DrawCircle(new(42*Mathf.Sin(i*2.7f),-11-3*(i%6)),1.6f+i%3,new Color("ffdda5",.8f));
    }
}
