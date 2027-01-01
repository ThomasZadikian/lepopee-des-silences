using Godot;

// A single opaque window shell for combat inspection and reports. All children
// live in one CanvasLayer above world/hud, with a pointer barrier and a scroll
// container; the game session and its authoritative commands are unaffected.
internal partial class HorizonDialog:Control
{
    internal VBoxContainer Body{get;private set;}=null!;
    internal Button CloseButton{get;private set;}=null!;
    internal readonly Dictionary<string,Button> Tabs=new(StringComparer.Ordinal);
    internal Rect2 PanelBounds{get;private set;}
    private Font? serif;
    private ScrollContainer? scroll;
    private static Color Surface=new("14192b"),Border=new("b49b6a"),Gold=HorizonLayout.Gold,Text=HorizonLayout.Ink;
    internal static StyleBoxFlat Style(Color bg,Color edge,float pad=0)
    {
        var s=new StyleBoxFlat{BgColor=bg,BorderColor=edge,ContentMarginLeft=pad,ContentMarginRight=pad,ContentMarginTop=pad,ContentMarginBottom=pad};s.SetBorderWidthAll(edge.A>.01f?1:0);s.SetCornerRadiusAll(4);return s;
    }
    internal static Label Label(string text,int font=16,Color? color=null,Font? face=null,bool wrap=false)
    {
        var l=new Label{Text=text,MouseFilter=MouseFilterEnum.Ignore,SizeFlagsHorizontal=SizeFlags.ExpandFill,
            AutowrapMode=wrap?TextServer.AutowrapMode.WordSmart:TextServer.AutowrapMode.Off};l.AddThemeFontSizeOverride("font_size",HorizonLayout.Font(font));l.AddThemeColorOverride("font_color",color??Text);if(face!=null)l.AddThemeFontOverride("font",face);return l;
    }
    internal static Button Button(string text,Action action,bool selected=false)
    {
        var b=new Button{Text=text,SizeFlagsHorizontal=SizeFlags.ExpandFill,MouseDefaultCursorShape=CursorShape.PointingHand,CustomMinimumSize=new(0,32)};
        b.AddThemeFontSizeOverride("font_size",HorizonLayout.Font(17));b.AddThemeColorOverride("font_color",selected?Gold:Text);
        foreach(var name in new[]{"normal","hover","pressed","focus","disabled"})b.AddThemeStyleboxOverride(name,Style(new Color(selected?"4f3b2be8":name=="normal"?"222739":"403442"),new Color("ac956055"),5));
        b.Pressed+=action;return b;
    }
    internal void Build(string caption,string title,string sub,Texture2D? face,Font font,string[] tabs,string selected,Action<string> select,Action close)
    {
        serif=font;Name="HorizonModal";Size=HorizonLayout.Logical;MouseFilter=MouseFilterEnum.Stop;PanelBounds=HorizonLayout.Modal;
        var backdrop=new ColorRect{Color=new Color("070917a3"),Size=Size,MouseFilter=MouseFilterEnum.Stop};AddChild(backdrop);
        backdrop.GuiInput+=e=>{if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left}){backdrop.AcceptEvent();close();}};
        var panel=new Panel{Position=PanelBounds.Position,Size=PanelBounds.Size,MouseFilter=MouseFilterEnum.Stop};panel.AddThemeStyleboxOverride("panel",Style(Surface,Border));AddChild(panel);
        float pw=PanelBounds.Size.X;var header=new VBoxContainer{Position=new(18,13),Size=new(pw-36,0),MouseFilter=MouseFilterEnum.Ignore};header.AddThemeConstantOverride("separation",7);panel.AddChild(header);
        var line=new HBoxContainer();header.AddChild(line);CloseButton=Button("Fermer · Échap",close);CloseButton.SizeFlagsHorizontal=SizeFlags.ShrinkBegin;line.AddChild(CloseButton);line.AddChild(Label(caption,14,HorizonLayout.Muted));
        var identity=new HBoxContainer();identity.AddThemeConstantOverride("separation",12);header.AddChild(identity);
        if(face!=null)identity.AddChild(new TextureRect{Texture=face,CustomMinimumSize=HorizonLayout.P(82,82),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,MouseFilter=MouseFilterEnum.Ignore});
        var titles=new VBoxContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};identity.AddChild(titles);titles.AddChild(Label(title,38,Gold,font,true));if(sub.Length>0)titles.AddChild(Label(sub,16,Text,wrap:true));
        if(tabs.Length>0){var row=new HBoxContainer();header.AddChild(row);foreach(var tab in tabs){var b=Button(tab,()=>select(tab),selected==tab);row.AddChild(b);Tabs[tab]=b;}}
        float bodyY=tabs.Length>0?171:132;
        var sc=scroll=new ScrollContainer{Position=new(18,bodyY),Size=new(pw-36,PanelBounds.Size.Y-bodyY-16),HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled,MouseFilter=MouseFilterEnum.Stop};panel.AddChild(sc);
        Body=new VBoxContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};Body.AddThemeConstantOverride("separation",6);sc.AddChild(Body);
    }
    internal void Section(string title)=>Body.AddChild(Label(title,24,Gold,serif,true));
    internal void Line(string text,Color? color=null,int size=16)=>Body.AddChild(Label(text,size,color,wrap:true));
    internal void StatGrid(IEnumerable<(string Name,string Value)> values)
    {
        var grid=new GridContainer{Columns=2,SizeFlagsHorizontal=SizeFlags.ExpandFill};grid.AddThemeConstantOverride("h_separation",6);grid.AddThemeConstantOverride("v_separation",6);Body.AddChild(grid);
        foreach(var (name,value) in values){var card=new PanelContainer{CustomMinimumSize=new(0,64),SizeFlagsHorizontal=SizeFlags.ExpandFill};card.AddThemeStyleboxOverride("panel",Style(new Color("242a3a"),new Color("a68d5a50"),9));grid.AddChild(card);var v=new VBoxContainer();card.AddChild(v);v.AddChild(Label(name,15,HorizonLayout.Muted,wrap:true));v.AddChild(Label(value,29,Gold,serif,true));}
    }
    internal PanelContainer Talent(string title,string tag,string meta,string detail,Texture2D? icon,bool innate=false)
    {
        var card=new PanelContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};card.AddThemeStyleboxOverride("panel",Style(new Color(innate?"4b3b2de8":"20263a"),new Color(innate?"cfa86c":"a68d5a50"),7));Body.AddChild(card);
        var h=new HBoxContainer();h.AddThemeConstantOverride("separation",8);card.AddChild(h);
        if(icon!=null)h.AddChild(new TextureRect{Texture=icon,CustomMinimumSize=HorizonLayout.P(49,49),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,MouseFilter=MouseFilterEnum.Ignore});
        var v=new VBoxContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};v.AddThemeConstantOverride("separation",2);h.AddChild(v);
        var row=new HBoxContainer();v.AddChild(row);row.AddChild(Label(title,24,Gold,serif,true));var badge=Label(tag,12,Gold);badge.SizeFlagsHorizontal=SizeFlags.ShrinkEnd;row.AddChild(badge);
        if(!string.IsNullOrEmpty(meta))v.AddChild(Label(meta,14,HorizonLayout.Muted,wrap:true));if(!string.IsNullOrEmpty(detail))v.AddChild(Label(detail,15,Text,wrap:true));return card;
    }
    internal Button Guide(string heading,string text,string label,Action next)
    {
        CloseButton.Disabled=true;
        foreach(var tab in Tabs.Values)tab.Disabled=true;
        var panel=(Panel)scroll!.GetParent();
        const float h=172;
        scroll.Size=new(scroll.Size.X,scroll.Size.Y-h-8);
        var foot=new PanelContainer{Position=new(18,PanelBounds.Size.Y-h-16),Size=new(PanelBounds.Size.X-36,h),MouseFilter=MouseFilterEnum.Stop};
        foot.AddThemeStyleboxOverride("panel",Style(new Color("222638"),new Color("ac956077"),9));panel.AddChild(foot);
        var v=new VBoxContainer();v.AddThemeConstantOverride("separation",6);foot.AddChild(v);
        v.AddChild(Label(heading,14,Gold,wrap:true));v.AddChild(Label(text,16,Text,wrap:true));
        var button=Button(label,next,true);v.AddChild(button);
        return button;
    }
    internal void Reveal(Control c)=>Callable.From(()=>{if(IsInstanceValid(c)&&IsInstanceValid(scroll)&&IsInsideTree()&&!IsQueuedForDeletion())scroll!.EnsureControlVisible(c);}).CallDeferred();

}
