using Godot;

internal sealed partial class ExplorerNotebook
{
    Func<IReadOnlyList<QuestEntry>>? readQuests;
    Func<bool>? questHudVisible;
    Action? questMap;
    Action? questChanged;
    QuestRegisterHud? questHud;
    string? questSelected;
    string questFilter="followed";

    internal bool NotificationsAllowed=>!IsOpen&&launcher.IsVisibleInTree()&&!launcher.Disabled&&questHudVisible?.Invoke()!=false;

    internal void BindQuests(Func<IReadOnlyList<QuestEntry>> read,Func<bool> visible,Action? map=null,Action? changed=null,
        Func<float?>? tutorialPulse=null,Func<string?>? tutorialNotice=null)
    {
        readQuests=read;questHudVisible=visible;questMap=map;questChanged=changed;
        var parent=launcher.GetParent();
        questHud=new QuestRegisterHud(read,()=>inventory().Quests,()=>NotificationsAllowed,
            OpenQuests, map, QuestChanged,tutorialPulse,tutorialNotice);
        parent.AddChild(questHud);
    }
    internal bool QuestHudContains(Vector2 point)=>questHud?.IsVisibleInTree()==true&&questHud.GetGlobalRect().HasPoint(point);
    internal bool QuestHudFocused()=>questHud?.IsVisibleInTree()==true&&GetViewport().GuiGetFocusOwner() is {} focus&&questHud.IsAncestorOf(focus);
    void QuestChanged(){questChanged?.Invoke();inventoryChanged();}
    internal void OpenQuests()
    {
        if(readQuests==null)return;
        if(IsOpen){Turn(QuestsPage);return;}
        questSelected=null;OpenTo(QuestsPage);
    }
    internal void VerifyQuestPage(string id)
    {
        OpenQuests();if(!IsOpen||page!=QuestsPage)throw new InvalidOperationException("Le journal de quêtes ne s’ouvre pas.");
        questSelected=id;questFilter="all";Render();
        if(chapters.GetCombinedMinimumSize().X>1232)throw new InvalidOperationException("Les onglets du carnet se chevauchent.");
        if(!journal.FindChildren("*","Label",true,false).OfType<Label>().Any(l=>l.Text.Contains(readQuests!().Single(q=>q.Id==id).Title)))
            throw new InvalidOperationException("La fiche de quête n’est pas affichée.");
        motion?.Kill();FinishClose();
    }
    void RenderQuests()
    {
        if(readQuests==null)return;
        var state=inventory().Quests;
        int revision=state.Revision;
        var all=readQuests();
        if(state.Revision!=revision)QuestChanged();
        var displayed=all.Where(q=>questFilter switch
        { "followed"=>q.Open&&state.IsFollowed(q.Id),"waiting"=>q.State==QuestState.Waiting,"done"=>!q.Open,"all"=>true,_=>q.Open }).ToArray();
        var currentQuest=displayed.FirstOrDefault(q=>q.Id==questSelected)??displayed.FirstOrDefault(q=>q.Id==state.EffectiveActive(all))??displayed.FirstOrDefault();
        questSelected=currentQuest?.Id;
        var ochre=new Color("774828");
        var ivory=new Color("f1dfbf");
        Write(journal,"Journal des quêtes",new(110,184),new(555,55),43,Ink).AddThemeFontOverride("font",headings);
        string[] labels=["Suivies","En cours","En attente","Terminées","Toutes"];
        string[] filters=["followed","open","waiting","done","all"];
        for(int i=0;i<filters.Length;i++)
        {
            string filter=filters[i];
            var b=Styled(labels[i],new(112+110*i,250),new(105,46),16);
            b.AddThemeColorOverride("font_color",questFilter==filter?Gold:Light);
            b.Pressed+=()=>{questFilter=filter;Render();};
            journal.AddChild(b);
        }
        var sc=new ScrollContainer{Name="ListeJournalQuetes",Position=new(112,314),Size=new(560,466),HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled,FollowFocus=true};
        journal.AddChild(sc);QuestUi.StyleScroll(sc);
        var list=new VBoxContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};
        list.AddThemeConstantOverride("separation",10);sc.AddChild(list);
        foreach(var group in displayed.OrderBy(q=>q.Kind).GroupBy(q=>q.Category))
        {
            var category=Write(list,group.Key.ToUpperInvariant(),Vector2.Zero,new(525,27),17,ochre);
            category.AddThemeConstantOverride("line_spacing",2);
            foreach(var q in group)
            {
                string symbol=q.Id==state.EffectiveActive(all)?"◆":q.State==QuestState.Complete?"✓":q.State==QuestState.Ready?"?":q.State==QuestState.Waiting?"…":"◇";
                var b=Styled(symbol+"  "+q.Title,Vector2.Zero,new(520,55),21);
                b.SizeFlagsHorizontal=SizeFlags.ExpandFill;b.TextOverrunBehavior=TextServer.OverrunBehavior.TrimEllipsis;
                b.TooltipText=q.Title+" · "+q.Status;
                if(q.Id==currentQuest?.Id)b.AddThemeColorOverride("font_color",Gold);
                b.Pressed+=()=>{questSelected=q.Id;Render();};
                list.AddChild(b);
                Write(list,q.Status+(state.IsFollowed(q.Id)&&q.Open?" · Suivie":""),Vector2.Zero,new(520,24),17,ochre);
            }
        }
        if(currentQuest==null)
        {
            Write(journal,"Aucune quête dans cette catégorie.",new(840,260),new(525,110),25,ivory);return;
        }
        var entry=currentQuest;
        var right=new ScrollContainer{Position=new(836,183),Size=new(570,534),HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled};
        journal.AddChild(right);
        var detail=new VBoxContainer{CustomMinimumSize=new(545,0),SizeFlagsHorizontal=SizeFlags.ExpandFill};
        detail.AddThemeConstantOverride("separation",12);right.AddChild(detail);
        void Text(string words,int font,Color color,bool title=false)
        {
            var l=Write(detail,words,Vector2.Zero,new(525,0),font,color);
            if(title)l.AddThemeFontOverride("font",headings);
        }
        Text(entry.Category.ToUpperInvariant()+" · "+entry.Status,17,Gold);
        Text(entry.Title,39,ivory,true);
        Text(entry.Context,22,ivory);
        Text("PROGRESSION",17,Gold);
        foreach(var completed in entry.Completed)Text("✓  "+completed,19,new Color("c6d9a8"));
        Text((entry.Open?"◆  ":"")+entry.Objective,24,ivory);
        if(entry.Open&&entry.Condition!=null)Text(entry.Condition,19,new Color("d7bdeb"));
        if(entry.Place!=null)Text(entry.Place,18,Gold);
        Text(entry.Reward==null?(entry.Open?"Récompense : non révélée":"Aucune récompense consignée."):"Récompense : "+entry.Reward,18,ivory);
        if(entry.Open)
        {
            bool followed=state.IsFollowed(entry.Id);
            var follow=Styled(followed?"Ne plus suivre":"Suivre",new(837,735),new(162,48),18);
            follow.Disabled=entry.Kind==QuestKind.Main;
            follow.Pressed+=()=>{if(followed)state.Unfollow(entry.Id);else state.Select(entry.Id,all);QuestChanged();Render();};
            journal.AddChild(follow);
            var select=Styled(state.EffectiveActive(all)==entry.Id?"◆ Sélectionnée":"Sélectionner",new(1008,735),new(192,48),18);
            select.Pressed+=()=>{state.Select(entry.Id,all);QuestChanged();Render();};journal.AddChild(select);
            var map=Styled("Voir sur la carte",new(1209,735),new(195,48),18);
            map.Disabled=questMap==null;
            map.Pressed+=()=>{state.Select(entry.Id,all);QuestChanged();motion?.Kill();FinishClose();questMap?.Invoke();};
            journal.AddChild(map);
        }
    }
}

internal sealed partial class QuestRegisterHud : Control
{
    readonly Func<IReadOnlyList<QuestEntry>> read;
    readonly Func<QuestTracking> tracking;
    readonly Func<bool> show;
    readonly Action open,changed;
    readonly Action? map;
    readonly Func<float?>? tutorialPulse;
    readonly Func<string?>? tutorialNotice;
    bool preview;
    float highlight;
    string? previewNotice;
    string signature="";
    double nextRefresh;
    bool needsCheckpoint;
    QuestNoticeQueue? drawnQueue;
    ScrollContainer? listScroll;
    int scrollOffset;
    const int MaxVisibleRows=3, RowHeight=106;

    internal QuestRegisterHud(Func<IReadOnlyList<QuestEntry>> read,Func<QuestTracking> tracking,Func<bool> show,Action open,Action? map,Action changed,Func<float?>? tutorialPulse=null,Func<string?>? tutorialNotice=null)
    {
        this.read=read;this.tracking=tracking;this.show=show;this.open=open;this.map=map;this.changed=changed;this.tutorialPulse=tutorialPulse;this.tutorialNotice=tutorialNotice;
        Name="RegistreRPG";MouseFilter=MouseFilterEnum.Stop;ZIndex=20;Hide();
    }
    public override void _Process(double delta)
    {
        bool interactive=show();
        float? pulse=tutorialPulse?.Invoke();
        bool wasPreview=preview;
        preview=pulse!=null;
        previewNotice=preview?tutorialNotice?.Invoke():null;
        bool visible=interactive||preview;
        if(visible)Show();else Hide();
        if(preview){highlight=pulse.GetValueOrDefault();QueueRedraw();}
        else if(wasPreview)QueueRedraw();
        MouseFilter=preview?MouseFilterEnum.Ignore:MouseFilterEnum.Stop;
        var notices=NativeProfile.QuestNotices;
        if(drawnQueue!=notices){drawnQueue=notices;QueueRedraw();}
        if(notices.Tick(delta,interactive&&!preview))QueueRedraw();
        nextRefresh-=delta;
        if(nextRefresh>0&&preview==wasPreview)return;nextRefresh=.10;
        var state=tracking();int revision=state.Revision;
        var entries=read();
        notices.Observe(entries);
        // Keep a pending checkpoint if a conversation/cinematic currently
        // prevents interaction, but still capture its quest receipts.
        needsCheckpoint|=state.Revision!=revision;
        if(!visible)return;
        if(needsCheckpoint&&interactive&&!preview){needsCheckpoint=false;changed();}
        var shown=state.Visible(entries);
        var active=state.EffectiveActive(entries);
        string now=preview+"|"+state.Collapsed+"|"+active+"|"+GameControls.QuestKey+"|"+PlayerPreferences.Current.Contrast+"|"+string.Join("|",shown.Select(q=>q.Id+q.Title+q.Objective+q.Status+q.Condition));
        if(now==signature)return;
        signature=now;
        string? focused=GetViewport().GuiGetFocusOwner() is Button focusedButton&&IsAncestorOf(focusedButton)?focusedButton.Name.ToString():null;
        if(listScroll!=null)scrollOffset=listScroll.ScrollVertical;
        listScroll=null;
        foreach(Node child in GetChildren()){RemoveChild(child);child.QueueFree();}
        int rows=Math.Min(MaxVisibleRows,shown.Length);
        bool collapsed=state.Collapsed&&!preview;
        Size=new(535,collapsed?52:96+rows*RowHeight);
        Position=new(1111,(preview?NativeUi.ConversationFrame.Position.Y-12:919)-Size.Y);
        QueueRedraw();
        Button Btn(string label,Vector2 at,Vector2 size,Action action,int fs=17,Control? parent=null)
        {
            var b=new Button{Text=label,Position=at,Size=size,CustomMinimumSize=size,
                TextOverrunBehavior=TextServer.OverrunBehavior.TrimEllipsis};
            QuestUi.Style(b,fs);if(preview){b.Disabled=true;b.MouseFilter=MouseFilterEnum.Ignore;b.FocusMode=FocusModeEnum.None;}b.Pressed+=action;(parent??this).AddChild(b);return b;
        }
        Label Line(string words,Vector2 at,Vector2 size,int fs,Color color,bool heading=false,Control? parent=null)
        {
            var label=new Label{Text=words,Position=at,Size=size,MouseFilter=MouseFilterEnum.Ignore,
                AutowrapMode=TextServer.AutowrapMode.WordSmart,ClipText=true};
            label.AddThemeFontSizeOverride("font_size",fs);label.AddThemeColorOverride("font_color",color);
            if(heading)label.AddThemeFontOverride("font",Veilles.Title);
            (parent??this).AddChild(label);return label;
        }
        if(collapsed)
        {
            Line("Quêtes suivies · "+shown.Length,new(20,12),new(252,36),24,NativeUi.Gold,true);
            Btn("Déplier",new(280,5),new(128,42),()=>{state.ToggleCollapsed();changed();});
            Btn(GameControls.QuestKey+" · Journal",new(413,5),new(114,42),open,16);return;
        }
        Line(shown.Length.ToString(),new(412,14),new(58,30),19,NativeUi.Text);
        Btn("▼",new(475,5),new(50,38),()=>{state.ToggleCollapsed();changed();});
        // All followed quests exist as actual scrollable rows. The world HUD
        // cannot grow into the upper half of the screen with a long journal.
        listScroll=new ScrollContainer{Name="QuetesSuivies",Position=new(13,48),Size=new(509,rows*RowHeight),
            HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode=ScrollContainer.ScrollMode.Auto,FollowFocus=true,MouseFilter=preview?MouseFilterEnum.Ignore:MouseFilterEnum.Stop};
        AddChild(listScroll);QuestUi.StyleScroll(listScroll);
        var list=new Control{Name="ListeSuivie",SizeFlagsHorizontal=SizeFlags.ExpandFill,
            CustomMinimumSize=new(480,shown.Length*RowHeight)};
        listScroll.AddChild(list);
        for(int i=0;i<shown.Length;i++)
        {
            var q=shown[i];int y=i*RowHeight;
            string marker=q.Id==active?"◆":q.State==QuestState.Ready?"?":q.State==QuestState.Waiting?"…":"◇";
            var row=Btn(marker+"  "+q.Title,new(0,y),new(480,34),()=>{state.Select(q.Id,entries);changed();},19,list);
            row.Name="Quete-"+q.Id;row.TooltipText=q.Title+" · "+q.Category+" · "+q.Status;row.Alignment=HorizontalAlignment.Left;
            row.AddThemeFontOverride("font",Veilles.Title);row.AddThemeFontSizeOverride("font_size",25);
            if(q.Id==active){row.AddThemeColorOverride("font_color",NativeUi.Gold);QuestUi.Style(row,25,true);}
            Line(q.Objective,new(17,y+39),new(453,44),18,NativeUi.Text,false,list);
            Line(q.State==QuestState.Waiting?q.Condition??"En attente":q.Id==active?"◆ Sélectionnée · "+q.Category:q.Category,
                new(17,y+82),new(453,22),14,q.State==QuestState.Waiting?new Color("d7bdeb"):NativeUi.Gold,false,list);
            if(focused==row.Name.ToString())row.GrabFocus();
        }
        listScroll.SetDeferred("scroll_vertical",Math.Max(0,scrollOffset));
        float bottom=Size.Y-39;
        Btn(GameControls.QuestKey+" · Journal",new(15,bottom),new(map==null?505:248,35),open,16);
        if(map!=null)Btn(GameControls.Label(GameControls.Map)+" · Carte",new(270,bottom),new(250,35),map,16);
    }
    // Newest is immediately above the journal: keep its full original
    // dimensions and step older entries back without overlapping anything.
    internal static Rect2 NoticeBounds(float width,int age)
    {
        float height=72-8*age;
        float bottom=-11-82*age+4*age*(age-1);
        return new Rect2(28*age,bottom-height,width-28*age,height);
    }
    public override void _Draw()
    {
        QuestUi.Frame(this,new Rect2(Vector2.Zero,Size));
        if(!tracking().Collapsed||preview)DrawString(Veilles.Title,new Vector2(20,33),"Quêtes suivies",HorizontalAlignment.Left,-1,30,NativeUi.Gold);
        if(preview)
        {
            if(previewNotice==null)NativeUi.DrawExplorationPulse(this,new Rect2(Vector2.Zero,Size),highlight);
            else
            {
                // The lesson points at the future notification position, not
                // a simulated or actual toast during the scripted dialogue.
                NativeUi.DrawExplorationPulse(this,NoticeBounds(Size.X,0),highlight);
            }
            return;
        }
        if(!show()||drawnQueue==null)return;
        var cards=drawnQueue.VisibleNotices;
        for(int i=0;i<cards.Count;i++)
            DrawNotice(cards[i].Notice,cards.Count-1-i);
    }
    Rect2 DrawNotice(QuestNoticeQueue.Notice notice,int age)
    {
        Rect2 box=NoticeBounds(Size.X,age);
        DrawNoticeCard(this,box,notice,age);
        return box;
    }
    internal static void DrawNoticeCard(CanvasItem canvas,Rect2 box,QuestNoticeQueue.Notice notice,int age)
    {
        QuestUi.Frame(canvas,box);
        var accent=notice.Acquisition?new Color("d7c6f2"):notice.Completed?new Color("d0dfac"):NativeUi.Gold;
        string header=notice.Acquisition?"✦  Objet obtenu":notice.Information?"◇  Information":
            notice.Completed?"✓  Quête terminée":"◇  Nouvelle quête";
        canvas.DrawString(Veilles.Title,box.Position+new Vector2(18,27-age*2),header,
            HorizontalAlignment.Left,box.Size.X-36,22-age,accent);
        int fs=20-age;
        while(fs>14&&ThemeDB.FallbackFont.GetStringSize(notice.Title,fontSize:fs).X>box.Size.X-40)fs--;
        canvas.DrawString(ThemeDB.FallbackFont,box.Position+new Vector2(20,55-age*5),notice.Title,
            HorizontalAlignment.Left,box.Size.X-40,fs,NativeUi.Text);
    }

}

// The original dialogue brush border is designed for short horizontal panels.
// Stretching it to a tall journal sidebar obscures the headings; use a fine
// brass frame over the same ink palette, matching the approved mock-up.
internal static class QuestUi
{
    internal static void StyleScroll(ScrollContainer scroll)
    {
        var track=new StyleBoxFlat{BgColor=new Color("3d2c2b85"),ContentMarginLeft=5,ContentMarginRight=5};
        var grab=new StyleBoxFlat{BgColor=new Color("ad8758cf"),ContentMarginLeft=5,ContentMarginRight=5};
        grab.SetCornerRadiusAll(2);
        var bar=scroll.GetVScrollBar();bar.AddThemeStyleboxOverride("scroll",track);
        foreach(var state in new[]{"grabber","grabber_highlight","grabber_pressed"})bar.AddThemeStyleboxOverride(state,grab);
    }
    internal static readonly Vector2 MarkerSize=new(36,36);
    internal static Label CreateMarker(string text,string name="QuestMarker")
    {
        var marker=new Label{Name=name,Text=text,Size=MarkerSize,CustomMinimumSize=MarkerSize,
            MouseFilter=Control.MouseFilterEnum.Ignore,HorizontalAlignment=HorizontalAlignment.Center,
            VerticalAlignment=VerticalAlignment.Center,Visible=false};
        StyleMarker(marker);return marker;
    }
    internal static Button CreateMarkerButton(string text,string caption,Action action)
    {
        var marker=new Button{Text=text,TooltipText=caption,AccessibilityName=caption,Size=MarkerSize,
            CustomMinimumSize=MarkerSize,Visible=false,MouseDefaultCursorShape=Control.CursorShape.PointingHand};
        StyleMarker(marker);marker.Pressed+=action;return marker;
    }
    static void StyleMarker(Control marker)
    {
        marker.AddThemeFontSizeOverride("font_size",22);
        marker.AddThemeColorOverride("font_color",new Color("ffe6a3"));
        marker.AddThemeColorOverride("font_outline_color",new Color("1b1322"));
        marker.AddThemeConstantOverride("outline_size",3);
        var backing=new StyleBoxFlat{BgColor=new Color("171527ed"),BorderColor=NativeUi.Gold};
        backing.SetBorderWidthAll(1);backing.SetCornerRadiusAll(7);
        marker.AddThemeStyleboxOverride("normal",backing);
        if(marker is Button button)
        {
            foreach(var state in new[]{"font_hover_color","font_pressed_color","font_focus_color"})
                button.AddThemeColorOverride(state,new Color("ffe6a3"));
            var focus=(StyleBoxFlat)backing.Duplicate();focus.BorderColor=new Color("ffe6a3");focus.SetBorderWidthAll(2);
            foreach(var state in new[]{"hover","pressed","focus"})button.AddThemeStyleboxOverride(state,focus);
            button.AddThemeStyleboxOverride("disabled",backing);
        }
    }
    // Same geometry as an observation loupe: screen-space size, no false
    // marker for an off-screen anchor. Scene owns the contextual availability.
    internal static void PlaceMarker(Control marker,Transform2D transform,Vector2 anchor,Vector2 viewport,
        bool available,float offset=12)
    {
        bool onscreen=NativeUi.TryWorldMarkerBounds(transform,anchor,viewport,MarkerSize,offset,out var bounds);
        marker.Visible=available&&onscreen;
        if(marker.Visible)marker.Position=bounds.Position;
    }
    internal static void Frame(CanvasItem canvas,Rect2 box)
    {
        canvas.DrawRect(box,new Color(new Color("171527"),PlayerPreferences.Current.Contrast?1:.96f));
        canvas.DrawRect(box,new Color(NativeUi.Gold,.88f),false,1.5f,true);
        canvas.DrawRect(box.Grow(-4),new Color(NativeUi.Gold,.23f),false,1,true);
    }
    internal static void Style(Button b,int size,bool active=false)
    {
        foreach(string name in new[]{"normal","hover","pressed","disabled","focus"})
        {
            var box=new StyleBoxFlat{BgColor=name=="focus"?Colors.Transparent:new Color(active?"392b2c":"201b29"),
                BorderColor=new Color(NativeUi.Gold,(name=="hover"||name=="focus"||active) ? .85f : .38f),
                ContentMarginLeft=9,ContentMarginRight=9,ContentMarginTop=3,ContentMarginBottom=3};
            box.SetBorderWidthAll(name=="focus"?2:1);b.AddThemeStyleboxOverride(name,box);
        }
        b.AddThemeFontSizeOverride("font_size",size);
        b.AddThemeColorOverride("font_color",active?NativeUi.Gold:NativeUi.Text);
        b.AddThemeColorOverride("font_hover_color",NativeUi.Gold);
    }
}
