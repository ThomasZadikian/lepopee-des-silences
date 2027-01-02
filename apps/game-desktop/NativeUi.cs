using Godot;

internal static class NativeUi
{
    internal static readonly Color Ink = new("111525");
    internal static Color Gold=>PlayerPreferences.Current.Contrast?new("ffe1a0"):new(.83f,.66f,.43f);
    internal static Color Text=>PlayerPreferences.Current.Contrast?Colors.White:new(.97f,.92f,.84f);
    internal const int ShortcutFontSize=NativeTypography.Shortcut;
    internal static Color ShortcutInk=>PlayerPreferences.Current.Contrast?Text:new Color("c2b9a9");
    // A key suggestion is secondary typography, never a smaller input hitbox.
    internal static void StyleShortcut(Button button)
    {
        if(button is NativeDialogueButton native)native.CaptionFontSize=ShortcutFontSize;
        button.AddThemeFontOverride("font",ThemeDB.FallbackFont);
        button.AddThemeFontSizeOverride("font_size",ShortcutFontSize);
        button.AddThemeColorOverride("font_color",ShortcutInk);
        button.AddThemeColorOverride("font_hover_color",Text);
        button.AddThemeColorOverride("font_focus_color",Text);
    }

    internal static StyleBoxFlat Surface(float opacity = .89f)
    {
        var box = new StyleBoxFlat {
            BgColor = new(Ink, opacity), BorderColor = new(Gold,.55f),
            ContentMarginLeft = 18, ContentMarginRight = 18,
            ContentMarginTop = 10, ContentMarginBottom = 10,
        };
        box.SetBorderWidthAll(1);box.SetCornerRadiusAll(3);
        return box;
    }

    internal static void StyleButton(Button button)
    {
        button.AddThemeStyleboxOverride("normal", Surface());
        button.AddThemeStyleboxOverride("disabled", Surface(.7f));
        var highlight = Surface();
        highlight.BgColor = new(.15f,.105f,.17f);
        highlight.BorderColor = Gold;
        button.AddThemeStyleboxOverride("hover", highlight);
        button.AddThemeStyleboxOverride("pressed", highlight);
        var focus = Surface(0);
        focus.BorderColor = Gold;
        focus.SetBorderWidthAll(2);
        button.AddThemeStyleboxOverride("focus", focus);
        button.AddThemeColorOverride("font_color", Text);
        button.AddThemeColorOverride("font_hover_color", Text);
        button.AddThemeColorOverride("font_pressed_color", Text);
        button.AddThemeColorOverride("font_disabled_color", new(Text,.55f));
        button.AddThemeFontSizeOverride("font_size", NativeTypography.Body);
    }

    internal static void DrawPanel(CanvasItem canvas, Rect2 box, float opacity = .89f)
    {
        canvas.DrawRect(box,new Color(Ink,PlayerPreferences.Current.Contrast?1:Mathf.Clamp(opacity-.10f,.72f,.91f)));
        canvas.DrawRect(box,new Color(Gold,.50f),false,1,true);
    }

    internal static void DrawBubble(CanvasItem canvas, Vector2 topLeft, float width, string text)
    {
        DrawPanel(canvas,new Rect2(topLeft,new Vector2(width,42)));
        canvas.DrawString(ThemeDB.FallbackFont,topLeft+new Vector2(0,27),text,
            HorizontalAlignment.Center,width,NativeTypography.Body,Text);
    }

    // Every playable exploration map uses the same logical HUD coordinates,
    // pigment renderer, typography and native interactive controls as the Camp.
    internal static readonly Rect2 ExplorationTitle=new(1416,3,236,25);
    internal static readonly Rect2 ExplorationNotification=new(22,100,480,53);
    // Launchers retain their logical visibility and signals (tutorial gates,
    // input shortcuts and journal receipt queue); the visible navigation
    // surface is Menu. They live entirely outside the viewport.
    internal static readonly Rect2 NotebookSlot=new(-410,-120,126,49),
        ArtsSlot=new(-270,-120,102,49), MenuSlot=new(1520,862,125,43),
        MapSlot=new(-150,-120,104,49);

    internal static void DrawExplorationTitle(CanvasItem canvas,string location)
    {
        var title=HorizonExplorationLayout.Dock(canvas,ExplorationTitle);
        DrawPanel(canvas,title,.94f);
        var font=Veilles.Title;int fs=NativeTypography.Body;
        while(fs>NativeTypography.Shortcut&&font.GetStringSize(location,fontSize:fs).X>title.Size.X-12)fs--;
        canvas.DrawString(font,title.Position+new Vector2(6,19),location,
            HorizontalAlignment.Center,title.Size.X-12,fs,Gold);
    }
    internal static void DrawVeilTimer(CanvasItem canvas,ExplorationVeil veil)
    {
        if(!veil.HasTimer)return;
        var rect=new Rect2(HorizonExplorationLayout.IsLeft(canvas)?1340:22,171,310,49);
        DrawPanel(canvas,rect);
        var remaining=veil.Active?veil.ActiveRemaining:veil.CooldownRemaining;
        var maximum=veil.Active?Leds.GameEngine.Application.Runs.ExplorationVeilCycle.DurationSeconds:Leds.GameEngine.Application.Runs.ExplorationVeilCycle.RechargeSeconds;
        var caption=veil.Active?"Voile actif":"Recharge du Voile";
        var tint=veil.Active?Gold:new Color("b8a6cc");
        canvas.DrawString(ThemeDB.FallbackFont,rect.Position+new Vector2(20,28),
            $"{caption}  ·  {Math.Ceiling(remaining):0} s",HorizontalAlignment.Left,275,NativeTypography.Body,tint);
        canvas.DrawRect(new Rect2(rect.Position+new Vector2(20,36),new Vector2(270,4)),new Color(.14f,.12f,.14f,.8f));
        canvas.DrawRect(new Rect2(rect.Position+new Vector2(20,36),new Vector2(270*(float)(remaining/maximum),4)),tint);
    }


    internal static void DrawExplorationPulse(CanvasItem canvas,Rect2 rect,float pulse)
        =>Veilles.Panel(canvas,rect.Grow(3),new Color(Gold,.04f+.12f*pulse),new Color(Gold,.5f+.5f*pulse));

    // Every world marker (quest, observation and Art) shares screen-space
    // projection, viewport visibility, safety margins and fixed input size.
    internal static bool TryWorldMarkerBounds(Transform2D transform,Vector2 anchor,Vector2 viewport,
        Vector2 size,float offset,out Rect2 bounds)
    {
        var at=transform*anchor;
        bounds=new Rect2(new Vector2(Mathf.Clamp(at.X-size.X*.5f,12,Mathf.Max(12,viewport.X-size.X-12)),
            Mathf.Clamp(at.Y-size.Y-offset,105,Mathf.Max(105,viewport.Y-size.Y-12))),size);
        return new Rect2(Vector2.Zero,viewport).HasPoint(at);
    }

    // A compact common prompt for symbol-only events. It appears at the
    // action rail, not over a character or marker, and never catches clicks.
    // The scene passes its actual keyboard-contact predicate, including live
    // collisions, availability and contextual Arts. No second radius exists.
    internal static void DrawInteractionHint(CanvasItem canvas,Vector2 viewport)
        =>DrawBubble(canvas,new Vector2((viewport.X-236)/2,viewport.Y-79),236,GameControls.Label(GameControls.Use)+" · Interagir");
    internal static void InteractionHint(Control marker,Vector2 viewport,bool near)
    {
        const string name="HorizonInteractionHint";
        var hint=marker.GetNodeOrNull<Control>(name);
        if(!near||!marker.Visible){hint?.Hide();return;}
        if(hint==null)
        {
            hint=new Control{Name=name,MouseFilter=Control.MouseFilterEnum.Ignore,Size=new(236,42),ZIndex=30};
            var panel=hint;
            panel.Draw+=()=>DrawBubble(panel,Vector2.Zero,panel.Size.X,GameControls.Label(GameControls.Use)+" · Interagir");
            marker.AddChild(hint);
        }
        // Coordinates in the same HUD surface as the marker.
        hint.Position=new Vector2((viewport.X-hint.Size.X)/2,viewport.Y-79)-marker.Position;
        hint.Show();
    }

    internal static Button ExplorationButton(string text,Rect2 rect,Action? action=null,int font=NativeTypography.Body)
    {
        if(rect==NotebookSlot&&text=="Carnet")
        {
            text+=" · "+GameControls.Label(GameControls.Book);
            font=NativeTypography.Body;
        }
        var b=new NativeDialogueButton{Text=text,Position=rect.Position,CustomMinimumSize=rect.Size,
            Size=rect.Size,CaptionFontSize=NativeTypography.FromLegacy(font)};
        if(rect==NotebookSlot||rect==ArtsSlot||rect==MapSlot)
        {
            b.Name=rect==NotebookSlot?"HorizonCarnetAction":rect==ArtsSlot?"HorizonArtsAction":"HorizonMapAction";
            b.MouseFilter=Control.MouseFilterEnum.Ignore;b.FocusMode=Control.FocusModeEnum.None;
        }
        if(rect==MenuSlot)b.CaptionFontSize=NativeTypography.Body;
        if(text.Contains("Échap",StringComparison.Ordinal))StyleShortcut(b);
        if(action!=null)b.Pressed+=action;
        return b;
    }
    internal static void VerifyExplorationNavigation(Button notebook,Button arts,Button menu)
    {
        HorizonExplorationLayout.Verify();
        if(notebook.Text!="Carnet · "+GameControls.Label(GameControls.Book))throw new InvalidOperationException("Raccourci du carnet absent.");
        var buttons=new[]{notebook,arts,menu};
        var expected=new[]{NotebookSlot,ArtsSlot,MenuSlot};
        for(int i=0;i<buttons.Length;i++)
            if(buttons[i] is not NativeDialogueButton||buttons[i].Position!=expected[i].Position||
                buttons[i].CustomMinimumSize!=expected[i].Size)
                throw new InvalidOperationException("La navigation peinte commune a régressé.");
        if(NotebookSlot.End.X>=0||ArtsSlot.End.X>=0||MenuSlot.Position.Y<800||
            ExplorationTitle.Intersects(ExplorationNotification)||MenuSlot.Intersects(HorizonExplorationLayout.MiniMap))
            throw new InvalidOperationException("Les cadres d’exploration se chevauchent.");
        GD.Print("EXPLORATION_HUD_OK : titre, horloge, journal et menu communs ; raccourcis Carnet et Arts préservés.");
    }

    // The Camp's validated painted conversation is the sole dialogue style.
    internal static readonly Rect2 ConversationFrame=new(381,769,910,151);
    internal const float DialogueWidth=775, DialogueInset=34;
    internal const int DialogueLines=3, DialogueFontSize=NativeTypography.Body, CharacterRate=47, CinematicCharacterRate=29;
    internal const float DialogueTitleBaseline=30,DialogueDivider=41,DialogueBodyBaseline=63,DialogueLineHeight=22;
    internal const int DialogueTitleSize=NativeTypography.Title;
    internal static readonly Rect2 ObservationFrame=new(226,224,1220,475);
    internal const float ObservationInset=42,ObservationWidth=1100;
    internal const int ObservationFontSize=NativeTypography.Body;
    // Short observations/confirmations should not inherit the full reading
    // surface of a book. Size to authored lines and real choice widths, without
    // reflowing or truncating the existing pagination.
    internal static Rect2 ObservationBounds(string title,string text,float choiceWidth=0,string action="")
    {
        var font=ThemeDB.FallbackFont;
        var lines=text.Split((char)10);
        float body=lines.Max(line=>font.GetStringSize(line,fontSize:ObservationFontSize).X);
        float titleWidth=Veilles.Title.GetStringSize(title,fontSize:NativeTypography.Title).X;
        float footer=font.GetStringSize(action,fontSize:ShortcutFontSize).X;
        float width=Mathf.Clamp(Mathf.Max(Mathf.Max(body,titleWidth),Mathf.Max(choiceWidth,footer))+ObservationInset*2,600,ObservationFrame.Size.X);
        // Keep the established full sheet available for exceptionally long
        // pages; ordinarily one or two lines need only the compact card.
        float height=lines.Length>DialogueLines?ObservationFrame.Size.Y:154+Mathf.Max(1,lines.Length)*27;
        return new Rect2((new Vector2(1672,941)-new Vector2(width,height))*.5f,new Vector2(width,height));
    }
    internal static Rect2 ConversationChoices(Rect2 frame)
    {
        bool observation=frame!=ConversationFrame;
        float inset=observation?ObservationInset:DialogueInset;
        return new(frame.Position+new Vector2(inset,frame.Size.Y-(observation?42:35)),
            new Vector2(frame.Size.X-2*inset,observation?34:27));
    }
    internal static int ConversationChoiceFont(Rect2 frame)=>frame!=ConversationFrame?NativeTypography.Body:NativeTypography.Compact;
    internal static void DrawObservation(CanvasItem canvas,string title,string text,string action,Rect2 frame)
    {
        canvas.DrawRect(new Rect2(0,0,1672,941),new Color("080b1680"));
        DrawPanel(canvas,frame,.98f);
        var at=frame.Position+new Vector2(ObservationInset,26);
        float width=frame.Size.X-2*ObservationInset;
        canvas.DrawString(ThemeDB.FallbackFont,at,"OBSERVATION · LECTURE",HorizontalAlignment.Left,width,NativeTypography.Compact,Gold);
        canvas.DrawString(Veilles.Title,at+new Vector2(0,30),title,HorizontalAlignment.Left,width,NativeTypography.Title,Gold);
        canvas.DrawLine(at+new Vector2(0,40),at+new Vector2(width,40),new Color(Gold,.44f),1,true);
        int row=0;
        foreach(var line in text.Split((char)10).Take(DialogueLines))
            canvas.DrawString(ThemeDB.FallbackFont,at+new Vector2(0,69+row++*27),line,HorizontalAlignment.Left,width,ObservationFontSize,Text);
        if(action.Length>0)canvas.DrawString(ThemeDB.FallbackFont,frame.Position+new Vector2(ObservationInset,frame.Size.Y-16),action,HorizontalAlignment.Right,width,ShortcutFontSize,ShortcutInk);
    }
    internal static Vector2 ConversationTextOrigin(Rect2 frame,bool portrait)
        =>frame.Position+new Vector2(DialogueInset,0);
    internal static int VisibleCharacters(string text,float seconds,int rate=CharacterRate)
        =>PlayerPreferences.Current.InstantText?text.Length:Math.Clamp((int)(seconds*rate),0,text.Length);
    internal static IEnumerable<string> Paginate(string text)
    {
        var font=ThemeDB.FallbackFont;
        var line="";
        var lines=new List<string>();
        foreach(var word in System.Text.RegularExpressions.Regex.Split(text.Trim(),@"\s+").Where(w=>w.Length>0))
        {
            string candidate=line.Length==0?word:line+" "+word;
            if (line.Length>0 && font.GetStringSize(candidate,HorizontalAlignment.Left,-1,DialogueFontSize).X>DialogueWidth)
            {
                lines.Add(line);
                line=word;
            }
            else line=candidate;
        }
        if(line.Length!=0)lines.Add(line);
        return lines.Chunk(DialogueLines).Select(page=>string.Join("\n",page));
    }

    internal static void VerifyConversationContract()
    {
        NativeTypography.Verify();
        var text=string.Join(" ",Enumerable.Repeat("Un texte ancien, un indice et un témoignage à conserver.",30));
        var pages=Paginate(text).ToArray();
        if(pages.Length<2||string.Join(" ",pages).Replace('\n',' ')!=text||
            pages.Any(p=>p.Split('\n').Length>DialogueLines)||pages.SelectMany(p=>p.Split('\n')).Any(l=>
                ThemeDB.FallbackFont.GetStringSize(l,HorizontalAlignment.Left,-1,DialogueFontSize).X>DialogueWidth)||
            VisibleCharacters("Essai",0)!=(PlayerPreferences.Current.InstantText?5:0)||VisibleCharacters("Essai",100)!=5||
            ConversationFrame!=new Rect2(381,769,910,151)||ConversationChoices(ConversationFrame).End.Y>ConversationFrame.End.Y)
            throw new InvalidOperationException("La convention de dialogue commune a régressé.");
        var frame=ConversationFrame;
        var choices=ConversationChoices(frame);
        var title=Veilles.Title;
        var body=ThemeDB.FallbackFont;
        var left=ConversationTextOrigin(frame,true);
        // Keep all three lines, even with a portrait and visible choices.
        if(ConversationTextOrigin(frame,false).X-frame.Position.X<30||left.X+DialogueWidth>frame.End.X-DialogueInset||
            DialogueTitleBaseline-title.GetAscent(DialogueTitleSize)<5||
            DialogueBodyBaseline-body.GetAscent(DialogueFontSize)<Mathf.Max(DialogueDivider+2,DialogueTitleBaseline+title.GetDescent(DialogueTitleSize))||
            DialogueBodyBaseline+(DialogueLines-1)*DialogueLineHeight+body.GetDescent(DialogueFontSize)>choices.Position.Y-frame.Position.Y||
            frame.End.Y-choices.End.Y<6||choices.Position.X-frame.Position.X<30)
            throw new InvalidOperationException($"Marges du cadre invalides : titre {title.GetAscent(DialogueTitleSize)}/{title.GetDescent(DialogueTitleSize)}, texte {body.GetAscent(DialogueFontSize)}/{body.GetDescent(DialogueFontSize)}.");
        // Observation and dialogue use the same body font; the larger reading
        // surface retains its available space and pagination.
        if(ObservationFrame!=new Rect2(226,224,1220,475)||ObservationFontSize!=NativeTypography.Body||
            ObservationWidth!=1100||pages.SelectMany(p=>p.Split('\n')).Any(l=>
                body.GetStringSize(l,HorizontalAlignment.Left,-1,ObservationFontSize).X>ObservationWidth+1))
            throw new InvalidOperationException("La lecture des observations a régressé.");
        var shortObservation=ObservationBounds("Livre I","Une écriture ancienne recouvre les pages.",300);
        var longObservation=ObservationBounds("Livre II",pages[0],320);
        if(shortObservation.Size.X>=ObservationFrame.Size.X||shortObservation.Size.Y>=ObservationFrame.Size.Y/2||
            longObservation.Size.Y<=shortObservation.Size.Y||!longObservation.Encloses(ConversationChoices(longObservation))||
            ConversationChoices(shortObservation).Size.X<300)
            throw new InvalidOperationException("Le cadre d'observation doit s'ajuster au contenu et aux boutons.");
        GD.Print("NATIVE_DIALOGUE_LAYOUT_OK : dialogue compact, marges, trois lignes, pagination, choix, lecture adaptative préservée.");
    }

    internal static void DrawConversation(CanvasItem canvas,string speaker,
        string visibleText,string action,Texture2D? portrait=null,int sideDock=0)
    {
        var box=ConversationFrame;
        if(portrait!=null)
        {
            float scale=Mathf.Min(216f/portrait.GetWidth(),320f/portrait.GetHeight());
            var size=portrait.GetSize()*scale;
            if(sideDock==0)canvas.DrawTextureRect(portrait,new Rect2(new Vector2(box.Position.X-size.X+18,box.End.Y-size.Y),size),false);
            else{
                scale=Mathf.Min(184f/portrait.GetWidth(),235f/portrait.GetHeight());size=portrait.GetSize()*scale;
                var origin=new Vector2(sideDock<0?box.Position.X-size.X-12:Mathf.Min(box.End.X+12,1672-size.X-20),box.End.Y-size.Y);
                canvas.DrawTextureRect(portrait,new Rect2(origin,size),false);
            }
        }
        DrawPanel(canvas,box);
        var font=ThemeDB.FallbackFont;
        var left=ConversationTextOrigin(box,portrait!=null&&sideDock==0);
        canvas.DrawString(Veilles.Title,left+new Vector2(0,DialogueTitleBaseline),speaker,HorizontalAlignment.Left,box.Size.X-2*DialogueInset,DialogueTitleSize,Gold);
        canvas.DrawLine(box.Position+new Vector2(DialogueInset,DialogueDivider),box.Position+new Vector2(box.Size.X-DialogueInset,DialogueDivider),new Color(Gold,.38f),1,true);
        int row=0;
        foreach(var line in visibleText.Split('\n').Take(DialogueLines))
            canvas.DrawString(font,left+new Vector2(0,DialogueBodyBaseline+row++*DialogueLineHeight),line,HorizontalAlignment.Left,-1,DialogueFontSize,Text);
        var actionWidth=font.GetStringSize(action,HorizontalAlignment.Left,-1,ShortcutFontSize).X;
        canvas.DrawString(font,box.Position+new Vector2(box.Size.X-DialogueInset-actionWidth,box.Size.Y-13),action,
            HorizontalAlignment.Left,-1,ShortcutFontSize,ShortcutInk);
    }
}
