using Godot;

// Palette and focus shared by the title, archive and confirmation screens.
internal static class TitleMenuStyle
{
    internal static readonly Color Ivory=new("fff0da"), Gold=new("ffdc99"), Muted=new("aaaec1");
    internal static Label Label(string caption,Rect2 box,int size,Color color,Font? font=null)
    {
        var label=new Label{Text=caption,Position=box.Position,Size=box.Size,MouseFilter=Control.MouseFilterEnum.Ignore,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        label.AddThemeFontOverride("font",font??Veilles.Title);
        label.AddThemeFontSizeOverride("font_size",NativeTypography.FromLegacy(size));
        label.AddThemeColorOverride("font_color",color);
        label.AddThemeColorOverride("font_outline_color",new Color("080b2090"));
        label.AddThemeConstantOverride("outline_size",3);
        return label;
    }

    static StyleBoxTexture? active;
    static StyleBoxTexture Highlight()
    {
        if(active!=null)return active;
        using var img=new Image();
        const string svg="""
        <svg xmlns="http://www.w3.org/2000/svg" width="510" height="56">
        <defs><linearGradient id="wash"><stop stop-color="#f6b861" stop-opacity="0"/><stop offset=".5" stop-color="#f6b861" stop-opacity=".26"/><stop offset="1" stop-color="#f6b861" stop-opacity="0"/></linearGradient>
        <linearGradient id="line"><stop stop-color="#ffdc99" stop-opacity="0"/><stop offset=".5" stop-color="#ffdc99"/><stop offset="1" stop-color="#ffdc99" stop-opacity="0"/></linearGradient></defs>
        <rect width="510" height="56" fill="url(#wash)"/><path d="M0 .6H510 M0 55.4H510" stroke="url(#line)"/>
        <path fill="#ffe2a6" d="M66 15Q67 27 75 28Q67 29 66 41Q65 29 57 28Q65 27 66 15 M444 15Q445 27 453 28Q445 29 444 41Q443 29 435 28Q443 27 444 15"/>
        </svg>
        """;
        if(img.LoadSvgFromString(svg)!=Error.Ok)throw new InvalidOperationException("Ornement du menu illisible.");
        active=new StyleBoxTexture{Texture=ImageTexture.CreateFromImage(img)};
        return active;
    }
    internal static Button Command(string caption,Action action,bool enabled=true,int fontSize=34,bool archive=false)
    {
        var button=new Button{Text=caption,Alignment=HorizontalAlignment.Center,Disabled=!enabled,
            CustomMinimumSize=new(0,56),MouseDefaultCursorShape=enabled?Control.CursorShape.PointingHand:Control.CursorShape.Arrow};
        button.AddThemeFontOverride("font",Veilles.Title);
        button.AddThemeFontSizeOverride("font_size",NativeTypography.FromLegacy(fontSize));
        button.AddThemeColorOverride("font_color",Ivory);
        button.AddThemeColorOverride("font_disabled_color",Muted);
        button.AddThemeColorOverride("font_focus_color",Gold);
        button.AddThemeColorOverride("font_hover_color",Gold);
        button.AddThemeColorOverride("font_pressed_color",Gold);
        button.AddThemeColorOverride("font_outline_color",new Color("050919aa"));
        button.AddThemeConstantOverride("outline_size",3);
        var empty=new StyleBoxEmpty();
        StyleBox wash=archive?new StyleBoxFlat{BgColor=new Color("a776453a"),BorderWidthLeft=2,BorderColor=Gold}:Highlight();
        button.AddThemeStyleboxOverride("normal",empty);
        button.AddThemeStyleboxOverride("disabled",empty);
        button.AddThemeStyleboxOverride("hover",empty);
        button.AddThemeStyleboxOverride("focus",wash);
        button.AddThemeStyleboxOverride("pressed",wash);
        button.MouseEntered+=()=>{if(!button.Disabled)button.GrabFocus();};
        button.Pressed+=action;
        return button;
    }

    internal static string? Thumbnail(string scene)=>scene switch
    {
        "noooluth"=>"res://assets/noooluth/atlas.webp",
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
