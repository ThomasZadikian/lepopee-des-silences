using Godot;
using System.Globalization;

// The same gold thread runs through the notebook and the victory ledger.
internal static class ExperienceInk
{
    static readonly Color Leaf=new("f5cb80"), Light=new("fff3bc");
    internal static string Number(long value)=>value.ToString("N0",CultureInfo.InvariantCulture).Replace(',',' ');
    internal static string Balance(long value,int? cost)=>cost is int n?$"{Number(value)}  /  {Number(n)}":$"{Number(value)} en réserve";

    internal static void Star(CanvasItem c,Vector2 p,float r,Color color)
    {
        var a=Vector2.Right*r;
        var b=Vector2.Down*r*1.35f;
        c.DrawColoredPolygon([p-a,p-b,p+a,p+b],color);
        c.DrawColoredPolygon([p-a*1.65f,p-b*.28f,p+a*1.65f,p+b*.28f],color);
    }

    internal static void Ornament(CanvasItem c,Vector2 p,float span,Color gold)
    {
        Star(c,p,10,gold);
        foreach(int sign in new[]{-1,1})
        {
            Vector2 Pt(float x,float y=0)=>p+new Vector2(x*sign,y);
            c.DrawLine(Pt(16),Pt(span),new Color(gold,gold.A*.52f),1,true);
            c.DrawPolyline([Pt(20),Pt(39,-5),Pt(60),Pt(39,5),Pt(20)],gold,1,true);
        }
    }

    internal static void Thread(CanvasItem c,Vector2 start,float width,float prior,float progress,float opacity=1)
    {
        var end=start+Vector2.Right*width;
        var nib=start.Lerp(end,Mathf.Clamp(progress,0,1));
        var old=start.Lerp(end,Mathf.Clamp(prior,0,progress));
        var dim=new Color(Leaf,.39f*opacity);
        var gold=new Color(Leaf,opacity);
        var glow=new Color(Light,opacity);
        c.DrawLine(start,end,new Color(new Color("080718"),opacity),9);
        foreach(int dy in new[]{-5,5})c.DrawLine(start+Vector2.Down*dy,end+Vector2.Down*dy,dim);
        for(int i=1;i<10;i++)
        {
            var tick=start.Lerp(end,i*.1f);
            c.DrawLine(tick+Vector2.Up*7,tick+Vector2.Down*7,dim);
        }
        if(progress<=0)return;
        c.DrawLine(start,nib,dim,7,true);
        c.DrawLine(start,nib,gold,2,true);
        if(nib.X>old.X)c.DrawLine(old,nib,glow,4,true);
        var dir=nib.X>end.X-34?-1:1;
        Vector2 P(float x,float y)=>nib+new Vector2(x*dir,y);
        c.DrawColoredPolygon([nib,P(10,-15),P(21,-22),P(38,-26),P(25,-14),P(15,-9),P(22,-9),P(11,-4)],gold);
        c.DrawLine(nib,P(31,-22),glow,1,true);
        Star(c,nib,6,glow);
        for(int i=0;i<13;i++)
            c.DrawCircle(P(i*17%69-31,i*23%29-14),.6f+i%3*.36f,dim);
    }
}
