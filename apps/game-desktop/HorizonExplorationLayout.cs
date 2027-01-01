using Godot;

// Common logical HUD anchors. No scene owns an alternative positioning scheme.
internal static class HorizonExplorationLayout
{
    internal static readonly Rect2 MiniMap=new(1435,24,198,198);
    internal static readonly Rect2 Clock=new(1428,218,212,37);
    internal static readonly Rect2 Quest=new(1428,263,212,0);
    internal static readonly Vector2 ToastBottom=new(25,914);
    internal static void DrawClock(CanvasItem c,float elapsed,NoOoluthWeather.Climate? current=null,NoOoluthWeather.Climate? next=null)
    {
        NativeUi.DrawPanel(c,Clock,.90f);
        string time=WorldClock.Clock(elapsed);
        c.DrawString(Veilles.Title,Clock.Position+new Vector2(57,27),time,HorizontalAlignment.Center,98,25,NativeUi.Gold);
        if(current is {} climate)DrawClimate(c,Clock.Position+new Vector2(25,18),climate);
        else DrawClimate(c,Clock.Position+new Vector2(25,18),WorldClock.IsNight(elapsed)?NoOoluthWeather.Climate.Darkness:NoOoluthWeather.Climate.Calm);
        if(next is {} forecast)DrawClimate(c,Clock.Position+new Vector2(188,18),forecast);
    }
    static void DrawClimate(CanvasItem c,Vector2 at,NoOoluthWeather.Climate climate)
    {
        Color color=climate switch {NoOoluthWeather.Climate.Frost=>new("b4dff2"),NoOoluthWeather.Climate.Storm=>new("98c4ff"),NoOoluthWeather.Climate.Darkness=>new("bcb3ed"),NoOoluthWeather.Climate.Drought=>new("e6a16c"),NoOoluthWeather.Climate.Transition=>new("9bd4b6"),_=>NativeUi.Gold};
        switch(climate)
        {
            case NoOoluthWeather.Climate.Frost:
                for(int i=0;i<6;i++){var d=Vector2.FromAngle(i*Mathf.Tau/6);c.DrawLine(at,at+d*11,color,2,true);c.DrawLine(at+d*7,at+d*10+d.Orthogonal()*3,color,1.3f,true);c.DrawLine(at+d*7,at+d*10-d.Orthogonal()*3,color,1.3f,true);}break;
            case NoOoluthWeather.Climate.Storm:
                c.DrawArc(at-new Vector2(0,4),9,Mathf.Pi,Mathf.Tau,18,color,2,true);
                c.DrawLine(at-new Vector2(9,4),at+new Vector2(10,-4),color,2,true);
                c.DrawColoredPolygon([at+new Vector2(1,-2),at+new Vector2(-4,6),at+new Vector2(1,6),at+new Vector2(-1,13),at+new Vector2(7,3),at+new Vector2(2,3)],color);break;
            case NoOoluthWeather.Climate.Darkness:
                c.DrawCircle(at,10,color);c.DrawCircle(at+new Vector2(4,-4),9,new Color("111525"));break;
            case NoOoluthWeather.Climate.Transition:
                c.DrawArc(at,10,.4f,Mathf.Pi*1.35f,28,color,2,true);c.DrawArc(at,10,Mathf.Pi*1.4f,Mathf.Tau+.25f,22,color,2,true);
                c.DrawColoredPolygon([at+new Vector2(9,4),at+new Vector2(11,-1),at+new Vector2(5,2)],color);break;
            default:
                c.DrawCircle(at,5,color);for(int i=0;i<8;i++){var d=Vector2.FromAngle(i*Mathf.Tau/8);c.DrawLine(at+d*8,at+d*12,color,1.7f,true);}break;
        }
    }
    internal static void Verify()
    {
        if(MiniMap.Position.Y>25||MiniMap.End.Y>Clock.End.Y||Clock.End.Y>=Quest.Position.Y||NativeUi.MenuSlot.Position.Y<800||
            NativeUi.MenuSlot.Intersects(Clock)||NativeUi.ExplorationTitle.Position.Y>5||NativeUi.ExplorationTitle.End.Y>MiniMap.Position.Y+5)
            throw new InvalidOperationException("Ancres du HUD Horizon incohérentes.");
        GD.Print("HORIZON_EXPLORATION_LAYOUT_OK");
    }
}
