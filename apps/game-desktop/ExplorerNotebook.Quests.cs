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
            OpenQuests,QuestChanged,tutorialPulse,tutorialNotice,
            ()=>xpFoot!=null&&xpToCanvas!=null?xpToCanvas(xpFoot()):null);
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
        var ochre=new Color("aaaabe");
        var ivory=new Color("f1dfbf");
        Write(journal,"Journal des quêtes",new(110,184),new(555,55),43,Gold).AddThemeFontOverride("font",headings);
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
    readonly Func<float?>? tutorialPulse;
    readonly Func<string?>? tutorialNotice;
    readonly Func<Vector2?>? projectedFoot;
    bool preview;
    float highlight;
    string? previewNotice;
    string signature="";
    double nextRefresh;
    bool needsCheckpoint;
    QuestNoticeQueue? drawnQueue;
    ScrollContainer? listScroll;
    int scrollOffset;
    const int MaxVisibleRows=4, CardHeight=55, CardGap=4, HeaderHeight=37;
    const float HudWidth=212,NoticeWidth=340;

    internal QuestRegisterHud(Func<IReadOnlyList<QuestEntry>> read,Func<QuestTracking> tracking,Func<bool> show,Action open,Action changed,Func<float?>? tutorialPulse=null,Func<string?>? tutorialNotice=null,Func<Vector2?>? projectedFoot=null)
    {
        this.read=read;this.tracking=tracking;this.show=show;this.open=open;this.changed=changed;this.tutorialPulse=tutorialPulse;this.tutorialNotice=tutorialNotice;this.projectedFoot=projectedFoot;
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
        if(interactive&&projectedFoot?.Invoke() is {} foot)HorizonExplorationLayout.Follow(this,foot,Size.Y);
        var anchored=HorizonExplorationLayout.Dock(this,HorizonExplorationLayout.Quest).Position;
        if(Position!=anchored){Position=anchored;QueueRedraw();}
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
        string now=preview+"|"+state.Collapsed+"|"+active+"|"+GameControls.QuestKey+"|"+PlayerPreferences.Current.Contrast+"|"+string.Join("|",shown.Select(q=>q.Id+q.Title+q.Kind+q.Objective+q.Status+q.Condition+q.Progress));
        if(now==signature)return;
        signature=now;
        string? focused=GetViewport().GuiGetFocusOwner() is Button focusedButton&&IsAncestorOf(focusedButton)?focusedButton.Name.ToString():null;
        if(listScroll!=null)scrollOffset=listScroll.ScrollVertical;
        listScroll=null;
        foreach(Node child in GetChildren()){RemoveChild(child);child.QueueFree();}
        int rows=Math.Min(MaxVisibleRows,shown.Length);
        bool collapsed=state.Collapsed&&!preview;
        int cardStack(int count)=>count==0?0:count*CardHeight+(count-1)*CardGap;
        Size=new(HudWidth,collapsed?HeaderHeight:HeaderHeight+(rows>0?5+cardStack(rows):0));
        Position=HorizonExplorationLayout.Dock(this,HorizonExplorationLayout.Quest).Position;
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
        static string Elide(string text,Font font,int size,float width)
        {
            if(font.GetStringSize(text,fontSize:size).X<=width)return text;
            const string tail=" […]";
            int n=text.Length;while(n>0&&font.GetStringSize(text[..n].TrimEnd()+tail,fontSize:size).X>width)n--;
            return text[..n].TrimEnd()+tail;
        }
        if(collapsed)
        {
            Line("Quêtes · "+shown.Length,new(8,5),new(106,27),17,NativeUi.Gold,true);
            var expand=Btn("▸",new(112,4),new(29,29),()=>{state.ToggleCollapsed();nextRefresh=0;changed();},18);
            expand.Name="ToggleQuestTracker";expand.TooltipText="Déplier les quêtes suivies";
            Btn("Journal",new(143,4),new(62,29),open,13);return;
        }
        var journal=Btn("Quêtes suivies · "+shown.Length,new(0,0),new(175,HeaderHeight),open,16);
        journal.Name="OuvrirJournalQuetes";journal.TooltipText="Ouvrir le journal ("+GameControls.QuestKey+")";
        journal.Alignment=HorizontalAlignment.Left;journal.AddThemeFontOverride("font",Veilles.Title);
        journal.Flat=true;journal.AddThemeColorOverride("font_color",NativeUi.Gold);
        var collapse=Btn("▾",new(177,4),new(29,29),()=>{state.ToggleCollapsed();nextRefresh=0;changed();},17);
        collapse.Name="ToggleQuestTracker";collapse.TooltipText="Réduire le journal de quête";
        if(rows==0)return;
        // Cards are independent buttons, not a single panel with unrelated
        // text rows. Keep four visible by default; any other follow is reachable.
        listScroll=new ScrollContainer{Name="QuetesSuivies",Position=new(0,HeaderHeight+5),Size=new(HudWidth,cardStack(rows)),
            HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode=ScrollContainer.ScrollMode.Auto,FollowFocus=true,MouseFilter=preview?MouseFilterEnum.Ignore:MouseFilterEnum.Stop};
        AddChild(listScroll);QuestUi.StyleScroll(listScroll);
        float cardWidth=HudWidth-(shown.Length>MaxVisibleRows?Math.Max(12,listScroll.GetVScrollBar().GetCombinedMinimumSize().X):0);
        var list=new Control{Name="ListeSuivie",SizeFlagsHorizontal=SizeFlags.ExpandFill,
            CustomMinimumSize=new(cardWidth,cardStack(shown.Length))};
        listScroll.AddChild(list);
        for(int i=0;i<shown.Length;i++)
        {
            var q=shown[i];int y=i*(CardHeight+CardGap);bool main=q.Kind==QuestKind.Main,selected=q.Id==active;
            string marker=main?"◆":q.State==QuestState.Ready?"?":q.State==QuestState.Waiting?"…":"◇";
            var card=Btn("",new(0,y),new(cardWidth,CardHeight),()=>{state.Select(q.Id,entries);changed();},15,list);
            card.Name="Quete-"+q.Id;card.AccessibilityName=q.Title+" · "+q.Category+" · "+q.Status;
            card.TooltipText=q.Title+" · "+q.Category+" · "+q.Status+"\n"+q.Objective+
                (q.Condition!=null?"\n"+q.Condition:"");
            card.MouseDefaultCursorShape=CursorShape.PointingHand;
            QuestUi.StyleQuestCard(card,main,selected);
            var symbol=Line(marker,new(9,8),new(18,19),15,main||selected?NativeUi.Gold:new Color("bdc9d7"),false,card);
            symbol.Name="Repere";symbol.AutowrapMode=TextServer.AutowrapMode.Off;
            var title=Line(Elide(q.Title,Veilles.Title,15,cardWidth-36),new(27,7),new(cardWidth-36,21),15,NativeUi.Text,true,card);
            title.Name="Titre";title.AutowrapMode=TextServer.AutowrapMode.Off;
            // Keep the construction of real counters in QuestCounterGoal.
            // No inferred totals or duplicated values in saves or presentation.
            string objective=q.State==QuestState.Waiting&&q.Condition!=null?q.Condition:q.Progress?.Description??q.Objective;
            string? count=q.Progress?.Text;
            if(count!=null&&string.IsNullOrEmpty(objective)){objective=count;count=null;}
            float countWidth=count==null?0:ThemeDB.FallbackFont.GetStringSize(count,fontSize:12).X+8;
            float objectiveWidth=cardWidth-36-countWidth;
            var detail=Line(Elide(objective,ThemeDB.FallbackFont,12,objectiveWidth),new(27,29),new(objectiveWidth,19),12,
                q.State==QuestState.Waiting?new Color("d7bdeb"):NativeUi.Text,false,card);
            detail.Name="Objectif";detail.AutowrapMode=TextServer.AutowrapMode.Off;
            if(count!=null)
            {
                var progress=Line(count,new(cardWidth-9-countWidth,29),new(countWidth,19),12,NativeUi.Gold,false,card);
                progress.Name="Progression";progress.HorizontalAlignment=HorizontalAlignment.Right;
                progress.AutowrapMode=TextServer.AutowrapMode.Off;
            }
            if(focused==card.Name.ToString())card.GrabFocus();
        }
        listScroll.SetDeferred("scroll_vertical",Math.Max(0,scrollOffset));
    }
    // Independent bottom-left notification rail, never anchored to the
    // collapsible journal or minimap; newest is largest and lowest.
    internal static Rect2 NoticeBounds(float width,int age)
    {
        float height=72-8*age;
        float bottom=-11-82*age+4*age*(age-1);
        return new Rect2(HorizonExplorationLayout.ToastBottom+new Vector2(0,bottom-height),new Vector2(width-20*age,height));
    }
    public override void _Draw()
    {
        QuestUi.Frame(this,new Rect2(Vector2.Zero,new Vector2(HudWidth,HeaderHeight)));
        if(preview)
        {
            if(previewNotice==null)NativeUi.DrawExplorationPulse(this,new Rect2(Vector2.Zero,Size),highlight);
            else
            {
                // The lesson points at the future notification position, not
                // a simulated or actual toast during the scripted dialogue.
                var box=NoticeBounds(NoticeWidth,0);box.Position-=Position;NativeUi.DrawExplorationPulse(this,box,highlight);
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
        Rect2 box=NoticeBounds(NoticeWidth,age);box.Position-=Position;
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
    // A quest's acceptance and subsequent interaction use a single semantic
    // vocabulary; ordinal progress belongs only in the journal.
    internal static string ObjectiveSymbol(bool started)=>started?"?":"!";
    internal static void DrawMarker(CanvasItem canvas,Vector2 center,string symbol)
    {
        var box=new Rect2(center-MarkerSize*.5f,MarkerSize);
        canvas.DrawRect(box,new Color("171527ed"));
        canvas.DrawRect(box,NativeUi.Gold,false,1,true);
        const int fontSize=22;
        var font=ThemeDB.FallbackFont;
        var at=new Vector2(box.Position.X,center.Y+(font.GetAscent(fontSize)-font.GetDescent(fontSize))*.5f);
        canvas.DrawStringOutline(font,at,symbol,HorizontalAlignment.Center,box.Size.X,fontSize,3,new Color("1b1322"));
        canvas.DrawString(font,at,symbol,HorizontalAlignment.Center,box.Size.X,fontSize,new Color("ffe6a3"));
    }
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
        bool available,float offset=12,bool near=false)
    {
        bool onscreen=NativeUi.TryWorldMarkerBounds(transform,anchor,viewport,MarkerSize,offset,out var bounds);
        marker.Visible=available&&onscreen;
        if(marker.Visible)marker.Position=bounds.Position;
        NativeUi.InteractionHint(marker,viewport,near);
    }
    internal static void Frame(CanvasItem canvas,Rect2 box)
    {
        NativeUi.DrawPanel(canvas,box,.94f);
    }
    internal static void StyleQuestCard(Button b,bool main,bool active)
    {
        foreach(string name in new[]{"normal","hover","pressed","disabled","focus"})
        {
            bool focus=name=="focus",hover=name is "hover" or "pressed";
            var bg=focus?Colors.Transparent:active?new Color("403528f0"):new Color("101824ed");
            if(PlayerPreferences.Current.Contrast&&!focus)bg.A=1;
            var box=new StyleBoxFlat{BgColor=bg,BorderColor=new Color(NativeUi.Gold,(focus||hover||active||main) ? .92f : .42f)};
            if(hover&&!focus)box.BgColor=new Color("26313af5");
            box.SetBorderWidthAll(focus?2:1);
            if(main)box.BorderWidthLeft=3;
            b.AddThemeStyleboxOverride(name,box);
        }
    }
    internal static void Style(Button b,int size,bool active=false)
    {
        foreach(string name in new[]{"normal","hover","pressed","disabled","focus"})
        {
            var box=new StyleBoxFlat{BgColor=name=="focus"?Colors.Transparent:new Color(active?"493923cc":"14192ad9"),
                BorderColor=new Color(NativeUi.Gold,(name=="hover"||name=="focus"||active) ? .85f : .38f),
                ContentMarginLeft=9,ContentMarginRight=9,ContentMarginTop=3,ContentMarginBottom=3};
            box.SetBorderWidthAll(name=="focus"?2:1);b.AddThemeStyleboxOverride(name,box);
        }
        b.AddThemeFontSizeOverride("font_size",size);
        b.AddThemeColorOverride("font_color",active?NativeUi.Gold:NativeUi.Text);
        b.AddThemeColorOverride("font_hover_color",NativeUi.Gold);
    }
}
