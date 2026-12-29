using Piece=FieldPiece;
using Godot;
using Sky=NoOoluthWeather.Climate;

public partial class NoOoluth
{
    readonly Dictionary<Wayside,Node2D> waysideArt=[];
    void BuildWaysides()
    {
        foreach(var (site,at,_) in Waysides)
        {
            var ink=new Node2D{TextureFilter=TextureFilterEnum.LinearWithMipmaps,Name="Field"+site,Position=at,Visible=false,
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
                        FieldArt.Paint(ink,Piece.Foliage,new(-17,5),110,49,.92f,tint:new Color("ae967f"));
                        FieldArt.Paint(ink,Piece.Leaf,new(4,3),113,115,.96f,.045f*Mathf.Sin(t*1.6f));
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
        var stone=CacheEmpty?Piece.Opened:Piece.Slab;
        var tint=SlabLit?new Color(1.48f,1.31f,1.06f):Colors.White;
        FieldArt.Paint(c,stone,new(0,23),128,CacheEmpty?118:89,.95f,tint:tint);
        if(SlabLit&&!CacheEmpty)FieldArt.Paint(c,Piece.Glint,new(0,14),43,43);
    }
    void PaintPump(Node2D c,float t)
    {
        bool low=GaugeRead||pumpLeverDown;
        Vector2 water=new(-25,low?48:38);
        FieldArt.Paint(c,Piece.Pool,water,low?149:195,low?74:97,angle:-.06f);
        if(GaugeRead&&currentClimate==Sky.Transition)
            FieldArt.Paint(c,Piece.Steps,water+new Vector2(3,3),64,57,angle:.03f*Mathf.Sin(t*2),tint:new Color("fff1b7c9"));
        // The three silhouettes share the same ground line, including the shortened lever.
        var state=GaugeRead?Piece.Hands:pumpLeverDown?Piece.Flowing:Piece.Pump;
        FieldArt.Paint(c,state,new(low?0:-4,16),157,low?149:168,.94f);
        if(!GaugeRead)FieldArt.Paint(c,Piece.Float,new(33,low?-74:-116),19,32,.06f);
    }
    void PaintSporePrint(Node2D c,float t)
    {
        bool clear=SideView||NativeProfile.NoOoluth.Studies.HasFlag(NoOoluthProgress.FieldStudy.Chalk);
        FieldArt.Paint(c,Piece.Imprint,new(8,-204),115,112,tint:clear?Colors.White:new Color("c8917ad1"));
        for(int i=0;i<58;i++)
        {
            float a=Mathf.PosMod(i*.618f+t*.21f,1);
            float x=210-348*a,y=-148+99*Mathf.Sin(i*31.8f+a*1.2f)+67*a;
            c.DrawCircle(new(x,y),1.6f+i%3,new Color(i%4==0?"ffce77":"e66a43",Mathf.Sin(a*Mathf.Pi)*.87f));
        }
        for(int i=0;i<15;i++)c.DrawCircle(new(42*Mathf.Sin(i*2.7f),-11-3*(i%6)),1.6f+i%3,new Color("ffdda5",.8f));
    }
}
