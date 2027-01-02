using Godot;

// One health vocabulary for battle, summons and the notebook. Resource values
// remain the caller's responsibility, particularly the replayed combat life.
internal static class HealthGauge
{
    internal static readonly Color Green=new("8edab5"), Yellow=new("ecc75f"),
        Orange=new("ed9b58"), Red=new("ff785e");
    internal static float Fraction(int value,int maximum)
        =>maximum<=0?0:Math.Clamp(value/(float)maximum,0,1);
    internal static Color Ink(int value,int maximum)
    {
        if(value<=0||maximum<=0)return Red;
        // Exact inclusive thresholds; no float rounding around the edges.
        long scaled=(long)value*4;
        return scaled>=3L*maximum?Green:scaled>=2L*maximum?Yellow:scaled>=maximum?Orange:Red;
    }

    static StyleBoxFlat Surface(Color fill,Color? border=null)
    {
        var style=new StyleBoxFlat{BgColor=fill,AntiAliasing=true};
        style.SetCornerRadiusAll(2);
        if(border is {} color){style.BorderColor=color;style.SetBorderWidthAll(1);}
        return style;
    }
    static StyleBoxFlat? track,empty;
    static readonly Dictionary<Color,StyleBoxFlat> fills=[];
    static StyleBoxFlat Track(int value,int maximum)=>value<=0||maximum<=0
        ?(empty??=Surface(new Color("3b2937"),new Color(Red,.65f)))
        :(track??=Surface(new Color("344053"),new Color("77809295")));
    static StyleBoxFlat Fill(int value,int maximum)
    {
        var color=Ink(value,maximum);
        if(!fills.TryGetValue(color,out var style))fills[color]=style=Surface(color);
        return style;
    }
    static Rect2 FillRect(Rect2 rect,int value,int maximum)
    {
        float inset=Math.Min(.6f,rect.Size.Y/4);
        return new Rect2(rect.Position+Vector2.One*inset,
            new Vector2(Math.Max(0,rect.Size.X-inset*2)*Fraction(value,maximum),Math.Max(0,rect.Size.Y-inset*2)));
    }
    internal static void Paint(CanvasItem canvas,Rect2 rect,int value,int maximum)
    {
        canvas.DrawStyleBox(Track(value,maximum),rect);
        var fill=FillRect(rect,value,maximum);
        if(fill.Size.X>0)canvas.DrawStyleBox(Fill(value,maximum),fill);
    }
    internal static void Attach(Control parent,Rect2 rect,int value,int maximum)
    {
        void PanelAt(Rect2 area,StyleBoxFlat style)
        {
            var panel=new Panel{Position=area.Position,Size=area.Size,MouseFilter=Control.MouseFilterEnum.Ignore};
            panel.AddThemeStyleboxOverride("panel",style);parent.AddChild(panel);
        }
        PanelAt(rect,Track(value,maximum));
        var fill=FillRect(rect,value,maximum);
        if(fill.Size.X>0)PanelAt(fill,Fill(value,maximum));
    }

    internal static void Verify()
    {
        var cases=new[]{(100,100,Green),(75,100,Green),(74,100,Yellow),(50,100,Yellow),
            (49,100,Orange),(25,100,Orange),(24,100,Red),(1,100,Red),(0,100,Red),
            (3,4,Green),(2,4,Yellow),(1,4,Orange),(1,5,Red),(1,0,Red)};
        if(cases.Any(c=>Ink(c.Item1,c.Item2)!=c.Item3)||
            Fraction(-1,100)!=0||Fraction(150,100)!=1||Fraction(25,100)!=.25f||Fraction(1,0)!=0)
            throw new InvalidOperationException("Les seuils communs des jauges de vie ont régressé.");
        if(FillRect(new Rect2(0,0,100,6),0,100).Size.X!=0||
           FillRect(new Rect2(0,0,100,6),100,100).Size.X<=98)
            throw new InvalidOperationException("Remplissage des PV vide ou plein incorrect.");
        GD.Print("HEALTH_GAUGE_PALETTE_OK : seuils 75/50/25 %, PV nuls, maximum et fractions bornées.");
    }
}
