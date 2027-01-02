using Godot;

// A single translucent window shell for combat inspection and reports. All children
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
    private Panel? shell;
    private VBoxContainer? header;
    private float baseBodyY;
    private bool guided;
    private static Color Surface=>HorizonLayout.Glass;
    private static Color Border=>HorizonLayout.GlassBorder;
    private static Color Gold=HorizonLayout.Gold,Text=HorizonLayout.Ink;
    internal static StyleBoxFlat Style(Color bg,Color edge,float pad=0)
    {
        var s=new StyleBoxFlat{BgColor=bg,BorderColor=edge,ContentMarginLeft=pad,ContentMarginRight=pad,ContentMarginTop=pad,ContentMarginBottom=pad};s.SetBorderWidthAll(edge.A>.01f?1:0);s.SetCornerRadiusAll(4);return s;
    }
    internal static Label Label(string text,int font=19,Color? color=null,Font? face=null,bool wrap=false)
    {
        var l=new Label{Text=text,MouseFilter=MouseFilterEnum.Ignore,SizeFlagsHorizontal=SizeFlags.ExpandFill,
            AutowrapMode=wrap?TextServer.AutowrapMode.WordSmart:TextServer.AutowrapMode.Off};l.AddThemeFontSizeOverride("font_size",HorizonLayout.Font(font));l.AddThemeColorOverride("font_color",color??Text);if(face!=null)l.AddThemeFontOverride("font",face);return l;
    }
    internal static Button Button(string text,Action action,bool selected=false)
    {
        var b=new Button{Text=text,SizeFlagsHorizontal=SizeFlags.ExpandFill,MouseDefaultCursorShape=CursorShape.PointingHand,CustomMinimumSize=new(0,32)};
        b.AddThemeFontSizeOverride("font_size",NativeTypography.Body);b.AddThemeColorOverride("font_color",selected?Gold:Text);
        foreach(var name in new[]{"normal","hover","pressed","focus","disabled"})b.AddThemeStyleboxOverride(name,Style(selected?new Color("62462caa"):name=="normal"?HorizonLayout.Glass:new Color("403442cc"),new Color("ac956055"),5));
        b.Pressed+=action;return b;
    }
    internal void Build(string caption,string title,string sub,Texture2D? face,Font font,string[] tabs,string selected,Action<string> select,Action close,Rect2? initialBounds=null)
    {
        serif=font;Name="HorizonModal";Size=HorizonLayout.Logical;MouseFilter=MouseFilterEnum.Stop;PanelBounds=initialBounds??HorizonLayout.Modal;
        var backdrop=new ColorRect{Color=new Color("07091745"),Size=Size,MouseFilter=MouseFilterEnum.Stop};AddChild(backdrop);
        backdrop.GuiInput+=e=>{if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left}){backdrop.AcceptEvent();close();}};
        var panel=shell=new Panel{Name="CadreVitre",Position=PanelBounds.Position,Size=PanelBounds.Size,MouseFilter=MouseFilterEnum.Stop};panel.AddThemeStyleboxOverride("panel",Style(Surface,Border));AddChild(panel);
        float pw=PanelBounds.Size.X;var header=this.header=new VBoxContainer{Position=new(18,13),Size=new(pw-36,0),MouseFilter=MouseFilterEnum.Ignore};header.AddThemeConstantOverride("separation",7);panel.AddChild(header);
        var line=new HBoxContainer();header.AddChild(line);CloseButton=Button("Fermer · Échap",close);NativeUi.StyleShortcut(CloseButton);CloseButton.SizeFlagsHorizontal=SizeFlags.ShrinkBegin;line.AddChild(CloseButton);line.AddChild(Label(caption,14,HorizonLayout.Muted));
        var identity=new HBoxContainer();identity.AddThemeConstantOverride("separation",12);header.AddChild(identity);
        if(face!=null)identity.AddChild(new TextureRect{Texture=face,CustomMinimumSize=HorizonLayout.P(82,82),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,MouseFilter=MouseFilterEnum.Ignore});
        var titles=new VBoxContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};identity.AddChild(titles);titles.AddChild(Label(title,38,Gold,font,true));if(sub.Length>0)titles.AddChild(Label(sub,16,Text,wrap:true));
        if(tabs.Length>0){var row=new HBoxContainer();header.AddChild(row);foreach(var tab in tabs){var b=Button(tab,()=>select(tab),selected==tab);row.AddChild(b);Tabs[tab]=b;}}
        float bodyY=baseBodyY=tabs.Length>0?171:132;
        var sc=scroll=new ScrollContainer{Position=new(18,bodyY),Size=new(pw-36,Math.Max(24,PanelBounds.Size.Y-bodyY-16)),HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled,MouseFilter=MouseFilterEnum.Stop};panel.AddChild(sc);
        Body=new VBoxContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};Body.AddThemeConstantOverride("separation",6);sc.AddChild(Body);
    }
    // Keep the full-height dossier when its contents need it (e.g. six
    // talents). Brief status/report windows use only the space needed.
    internal async void FitToContent()
    {
        if(guided)return;
        // Word-wrapped labels only have their real minimum height after the
        // container has been laid out at its actual viewport width.
        var tree=GetTree();
        for(int i=0;i<2;i++)
        {
            await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            if(!GodotObject.IsInstanceValid(this)||!IsInsideTree()||IsQueuedForDeletion())return;
        }
        if(shell==null||header==null||scroll==null)return;
        float bodyY=Math.Max(baseBodyY,header.Position.Y+header.GetCombinedMinimumSize().Y+8);
        float h=Math.Min(HorizonLayout.Modal.Size.Y,Math.Max(205,bodyY+Body.GetCombinedMinimumSize().Y+18));
        PanelBounds=new Rect2(HorizonLayout.Modal.Position,new Vector2(HorizonLayout.Modal.Size.X,h));
        shell.Size=PanelBounds.Size;
        scroll.Position=new(18,bodyY);scroll.Size=new(PanelBounds.Size.X-36,Math.Max(24,h-bodyY-16));
    }
    internal void Section(string title)=>Body.AddChild(Label(title,24,Gold,serif,true));
    internal void Line(string text,Color? color=null,int size=16)=>Body.AddChild(Label(text,size,color,wrap:true));
    // Short fields use one horizontal row, not a heading taking a second
    // line. Long values can wrap naturally within the remaining width.
    internal void Field(string name,string value,Color? color=null,int size=16)
    {
        var row=new HBoxContainer{Name="Champ-"+name,SizeFlagsHorizontal=SizeFlags.ExpandFill};
        row.AddThemeConstantOverride("separation",7);Body.AddChild(row);
        var label=Label(name+" :",size,Gold);label.SizeFlagsHorizontal=SizeFlags.ShrinkBegin;
        row.AddChild(label);row.AddChild(Label(value,size,color,wrap:true));
    }
    internal static float[] ChargeSegments(decimal charge)=>Enumerable.Range(0,5).Select(i=>(float)Math.Clamp(charge-i,0m,1m)).ToArray();
    internal void ResourceGauges(int hp,int maxHp,int mana,int maxMana,int guard,decimal charge)
    {
        var group=new VBoxContainer{Name="JaugesRessources",SizeFlagsHorizontal=SizeFlags.ExpandFill};
        group.AddThemeConstantOverride("separation",4);Body.AddChild(group);
        void Row(string key,string value,Color color,Action<Control,Rect2> paint)
        {
            var row=new HBoxContainer{Name="Jauge-"+key,SizeFlagsHorizontal=SizeFlags.ExpandFill};
            row.AddThemeConstantOverride("separation",9);group.AddChild(row);
            var label=Label(key,16,color);label.CustomMinimumSize=new(62,0);label.SizeFlagsHorizontal=SizeFlags.ShrinkBegin;row.AddChild(label);
            var track=new Control{Name="Track",CustomMinimumSize=new(64,22),SizeFlagsHorizontal=SizeFlags.ExpandFill,MouseFilter=MouseFilterEnum.Ignore};row.AddChild(track);
            track.Draw+=()=>paint(track,new Rect2(0,Math.Max(0,(track.Size.Y-8)/2),track.Size.X,8));
            track.Resized+=track.QueueRedraw;
            var number=Label(value,16,Text);number.CustomMinimumSize=new(100,0);number.HorizontalAlignment=HorizontalAlignment.Right;number.SizeFlagsHorizontal=SizeFlags.ShrinkEnd;row.AddChild(number);
        }
        Row("PV",$"{hp}/{maxHp}",HealthGauge.Ink(hp,maxHp),(c,r)=>HealthGauge.Paint(c,r,hp,maxHp,guard));
        Row("PM",$"{mana}/{maxMana}",HorizonLayout.Mp,(c,r)=>{
            c.DrawRect(r,new Color("344053"));
            var width=r.Size.X*HealthGauge.Fraction(mana,maxMana);
            if(width>0)c.DrawRect(new Rect2(r.Position,new Vector2(width,r.Size.Y)),HorizonLayout.Mp);
        });
        Row("Charge",$"{charge:0.##}/5",Gold,(c,r)=>{
            var segments=ChargeSegments(charge);float width=(r.Size.X-4*3)/5;
            for(int i=0;i<5;i++){
                var cell=new Rect2(r.Position+new Vector2(i*(width+3),0),new Vector2(width,r.Size.Y));c.DrawRect(cell,new Color("344053"));
                if(segments[i]>0)c.DrawRect(new Rect2(cell.Position,new Vector2(width*segments[i],cell.Size.Y)),Gold);
            }
        });
        Field("Garde",guard.ToString(),HealthGauge.GuardInk);
    }
    internal void StatGrid(IEnumerable<(string Name,string Value)> values)
    {
        var grid=new GridContainer{Columns=2,SizeFlagsHorizontal=SizeFlags.ExpandFill};grid.AddThemeConstantOverride("h_separation",6);grid.AddThemeConstantOverride("v_separation",6);Body.AddChild(grid);
        foreach(var (name,value) in values)
        {
            var card=new PanelContainer{CustomMinimumSize=new(0,38),SizeFlagsHorizontal=SizeFlags.ExpandFill};
            card.AddThemeStyleboxOverride("panel",Style(new Color("18203199"),new Color("a68d5a50"),7));grid.AddChild(card);
            var row=new HBoxContainer();row.AddThemeConstantOverride("separation",8);card.AddChild(row);
            var label=Label(name,15,HorizonLayout.Muted,wrap:true);label.VerticalAlignment=VerticalAlignment.Center;row.AddChild(label);
            var number=Label(value,20,Gold,serif);number.SizeFlagsHorizontal=SizeFlags.ShrinkEnd;number.VerticalAlignment=VerticalAlignment.Center;row.AddChild(number);
        }
    }
    internal PanelContainer Talent(string title,string tag,string meta,string detail,Texture2D? icon)
    {
        var card=new PanelContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};card.AddThemeStyleboxOverride("panel",Style(new Color("182031aa"),new Color("a68d5a50"),7));Body.AddChild(card);
        var h=new HBoxContainer();h.AddThemeConstantOverride("separation",8);card.AddChild(h);
        if(icon!=null)h.AddChild(new TextureRect{Texture=icon,CustomMinimumSize=HorizonLayout.P(49,49),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,MouseFilter=MouseFilterEnum.Ignore});
        var v=new VBoxContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};v.AddThemeConstantOverride("separation",2);h.AddChild(v);
        var row=new HBoxContainer();v.AddChild(row);row.AddChild(Label(title,24,Gold,serif,true));var badge=Label(tag,12,Gold);badge.SizeFlagsHorizontal=SizeFlags.ShrinkEnd;row.AddChild(badge);
        if(!string.IsNullOrEmpty(meta))v.AddChild(Label(meta,14,HorizonLayout.Muted,wrap:true));if(!string.IsNullOrEmpty(detail))v.AddChild(Label(detail,15,Text,wrap:true));return card;
    }
    internal Button Guide(string heading,string text,string label,Action next)
    {
        guided=true;CloseButton.Disabled=true;
        foreach(var tab in Tabs.Values)tab.Disabled=true;
        var panel=(Panel)scroll!.GetParent();
        const float h=172;
        scroll.Size=new(scroll.Size.X,scroll.Size.Y-h-8);
        var foot=new PanelContainer{Position=new(18,PanelBounds.Size.Y-h-16),Size=new(PanelBounds.Size.X-36,h),MouseFilter=MouseFilterEnum.Stop};
        foot.AddThemeStyleboxOverride("panel",Style(HorizonLayout.Glass,new Color("ac956077"),9));panel.AddChild(foot);
        var v=new VBoxContainer();v.AddThemeConstantOverride("separation",6);foot.AddChild(v);
        v.AddChild(Label(heading,14,Gold,wrap:true));v.AddChild(Label(text,16,Text,wrap:true));
        var button=Button(label,next,true);v.AddChild(button);
        return button;
    }
    internal void Reveal(Control c)=>Callable.From(()=>{if(IsInstanceValid(c)&&IsInstanceValid(scroll)&&IsInsideTree()&&!IsQueuedForDeletion())scroll!.EnsureControlVisible(c);}).CallDeferred();

}
