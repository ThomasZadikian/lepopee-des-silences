using Godot;

// Approved title design 01: the open gateway stays in the painting on the right,
// while all typography and navigation remain native, selectable controls.
internal static class TitleMenuStyle
{
    internal static readonly Color Ivory=new("f3e5cd"), Gold=new("d9b77f"), Muted=new("a99c91");
    static Texture2D Svg(string svg)
    {
        using var img=new Image();
        if(img.LoadSvgFromString(svg)!=Error.Ok)throw new InvalidOperationException("Impossible de créer un ornement du titre.");
        return ImageTexture.CreateFromImage(img);
    }
    static Texture2D? diamond,highlight;
    static Texture2D Diamond=>diamond??=Svg("""<svg xmlns="http://www.w3.org/2000/svg" width="14" height="14"><path fill="#d9b77f" d="M7 1L13 7 7 13 1 7Z"/></svg>""");
    static Texture2D Highlight=>highlight??=Svg("""<svg xmlns="http://www.w3.org/2000/svg" width="460" height="56"><defs><linearGradient id="wash"><stop stop-color="#b98f54" stop-opacity=".38"/><stop offset="1" stop-color="#b98f54" stop-opacity=".03"/></linearGradient></defs><rect width="460" height="56" fill="url(#wash)"/><path d="M0 .5H460M0 55.5H460" stroke="#d4af76" stroke-opacity=".92"/></svg>""");

    internal static Label Label(string caption,Rect2 box,int size,Color color,Font? font=null)
    {
        var label=new Label{Text=caption,Position=box.Position,Size=box.Size,MouseFilter=Control.MouseFilterEnum.Ignore};
        label.AddThemeFontOverride("font",font??Veilles.Title);
        label.AddThemeFontSizeOverride("font_size",size);
        label.AddThemeColorOverride("font_color",color);
        return label;
    }

    static StyleBoxFlat Plain(bool disabled=false)
    {
        return new StyleBoxFlat{BgColor=Colors.Transparent,BorderColor=new Color(Gold,disabled?.14f:.29f),BorderWidthBottom=1,
            ContentMarginLeft=13,ContentMarginRight=12,ContentMarginTop=4,ContentMarginBottom=4};
    }
    static StyleBoxTexture Active()
    {
        var box=new StyleBoxTexture{Texture=Highlight,
            ContentMarginLeft=13,ContentMarginRight=12,ContentMarginTop=4,ContentMarginBottom=4};
        return box;
    }
    internal static Button Command(string caption,Action action,bool enabled=true,int fontSize=32)
    {
        var b=new Button{Text=caption,Alignment=HorizontalAlignment.Left,Icon=Diamond,
            CustomMinimumSize=new(460,56),Disabled=!enabled};
        b.AddThemeFontOverride("font",Veilles.Title);b.AddThemeFontSizeOverride("font_size",fontSize);
        b.AddThemeConstantOverride("h_separation",15);
        b.AddThemeColorOverride("font_color",Ivory);b.AddThemeColorOverride("font_hover_color",new Color("fff0ce"));
        b.AddThemeColorOverride("font_pressed_color",new Color("fff0ce"));b.AddThemeColorOverride("font_focus_color",new Color("fff0ce"));
        b.AddThemeColorOverride("font_disabled_color",Muted);b.AddThemeColorOverride("icon_disabled_color",new Color("a99c91"));
        b.AddThemeStyleboxOverride("normal",Plain());b.AddThemeStyleboxOverride("disabled",Plain(true));
        b.AddThemeStyleboxOverride("hover",Active());b.AddThemeStyleboxOverride("pressed",Active());b.AddThemeStyleboxOverride("focus",Active());
        b.Pressed+=action;
        return b;
    }
    internal static void Ornament(CanvasItem c)
    {
        var center=new Vector2(140,167);var color=Gold;
        Vector2[] tips=[new(0,-34),new(6,-10),new(30,0),new(6,10),new(0,34),new(-6,10),new(-30,0),new(-6,-10),new(0,-34)];
        c.DrawPolyline(tips.Select(v=>v+center).ToArray(),color,1.3f,true);
        c.DrawArc(center,20,0,Mathf.Tau,48,color,1.2f,true);
        c.DrawLine(center+new Vector2(0,-21),center+new Vector2(0,21),color,1,true);
        c.DrawLine(center+new Vector2(-42,0),center+new Vector2(42,0),color,1,true);
        c.DrawLine(center+new Vector2(-14,-14),center+new Vector2(14,14),color,1,true);
        c.DrawLine(center+new Vector2(-14,14),center+new Vector2(14,-14),color,1,true);
        c.DrawLine(new Vector2(102,481),new Vector2(299,481),new Color(Gold,.6f),1,true);
        c.DrawLine(new Vector2(337,481),new Vector2(533,481),new Color(Gold,.6f),1,true);
        var p=new Vector2(318,481);
        c.DrawColoredPolygon([p+new Vector2(0,-5),p+new Vector2(5,0),p+new Vector2(0,5),p+new Vector2(-5,0)],Gold);
    }

    internal static string? Thumbnail(string scene)=>scene switch
    {
        "camp"=>"res://assets/title/camp-location.webp",
        "clearing"=>"res://assets/title/clairiere-location.webp",
        "temple"=>"res://assets/temple/atrium/atrium.webp",
        "gallery"=>"res://assets/temple/gallery/architecture.webp",
        "lentilles"=>"res://assets/temple/lentilles/architecture.webp",
        "folie"=>"res://assets/temple/folie/architecture.webp",
        "grotte"=>"res://assets/temple/grotte/architecture.webp",
        "faille"=>"res://assets/temple/faille/architecture.webp",
        "corridor"=>"res://assets/temple/corridor/architecture.webp",
        _=>null
    };
}
