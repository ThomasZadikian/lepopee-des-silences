using Godot;

internal static class NativeUi
{
    internal static readonly Color Ink = new(.06f, .045f, .084f);
    internal static Color Gold=>PlayerPreferences.Current.Contrast?new("ffe1a0"):new(.83f,.66f,.43f);
    internal static Color Text=>PlayerPreferences.Current.Contrast?Colors.White:new(.97f,.92f,.84f);

    internal static StyleBoxFlat Surface(float opacity = .89f)
    {
        var box = new StyleBoxFlat {
            BgColor = new(Ink, opacity), BorderColor = new(Gold,.55f),
            ContentMarginLeft = 18, ContentMarginRight = 18,
            ContentMarginTop = 10, ContentMarginBottom = 10,
        };
        box.BorderWidthBottom=2; box.BorderWidthTop=1;
        box.Skew=new Vector2(.075f,0);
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
        button.AddThemeFontSizeOverride("font_size", 25);
    }

    internal static void DrawPanel(CanvasItem canvas, Rect2 box, float opacity = .89f)
    {
        Veilles.Panel(canvas,box,new Color(new Color("171527"),PlayerPreferences.Current.Contrast?1:Mathf.Min(1,opacity+.06f)),new Color(Gold,.84f));
    }

    internal static void DrawBubble(CanvasItem canvas, Vector2 topLeft, float width, string text)
    {
        DrawPanel(canvas,new Rect2(topLeft,new Vector2(width,42)));
        canvas.DrawString(ThemeDB.FallbackFont,topLeft+new Vector2(0,27),text,
            HorizontalAlignment.Center,width,17,Text);
    }

    // Every playable exploration map uses the same logical HUD coordinates,
    // pigment renderer, typography and native interactive controls as the Camp.
    internal static readonly Rect2 ExplorationTitle=new(22,22,540,76);
    internal static readonly Rect2 ExplorationNotification=new(1060,25,586,53);
    internal static readonly Rect2 NotebookSlot=new(595,22,126,49),
        ArtsSlot=new(735,22,102,49), MenuSlot=new(851,22,102,49);

    internal static void DrawExplorationTitle(CanvasItem canvas,string location)
    {
        DrawPanel(canvas,ExplorationTitle);
        canvas.DrawString(Veilles.Title,new Vector2(42,54),"Le Tome des Silences",
            HorizontalAlignment.Left,-1,32,Gold);
        canvas.DrawString(ThemeDB.FallbackFont,new Vector2(42,80),location,
            HorizontalAlignment.Left,-1,21,Text);
    }
    internal static void DrawVeilTimer(CanvasItem canvas,ExplorationVeil veil)
    {
        if(!veil.HasTimer)return;
        var rect=new Rect2(22,171,310,49);
        DrawPanel(canvas,rect);
        var remaining=veil.Active?veil.ActiveRemaining:veil.CooldownRemaining;
        var maximum=veil.Active?Leds.GameEngine.Application.Runs.ExplorationVeilCycle.DurationSeconds:Leds.GameEngine.Application.Runs.ExplorationVeilCycle.RechargeSeconds;
        var caption=veil.Active?"Voile actif":"Recharge du Voile";
        var tint=veil.Active?Gold:new Color("b8a6cc");
        canvas.DrawString(ThemeDB.FallbackFont,new Vector2(42,199),
            $"{caption}  ·  {Math.Ceiling(remaining):0} s",HorizontalAlignment.Left,275,19,tint);
        canvas.DrawRect(new Rect2(42,207,270,4),new Color(.14f,.12f,.14f,.8f));
        canvas.DrawRect(new Rect2(42,207,270*(float)(remaining/maximum),4),tint);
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

    internal static Button ExplorationButton(string text,Rect2 rect,Action? action=null,int font=22)
    {
        if(rect==NotebookSlot&&text=="Carnet")
        {
            text+=" · "+GameControls.Label(GameControls.Book);
            font=18;
        }
        var b=new NativeDialogueButton{Text=text,Position=rect.Position,CustomMinimumSize=rect.Size,
            Size=rect.Size,CaptionFontSize=font};
        if(action!=null)b.Pressed+=action;
        return b;
    }
    internal static void VerifyExplorationNavigation(Button notebook,Button arts,Button menu)
    {
        if(notebook.Text!="Carnet · "+GameControls.Label(GameControls.Book))throw new InvalidOperationException("Raccourci du carnet absent.");
        var buttons=new[]{notebook,arts,menu};
        var expected=new[]{NotebookSlot,ArtsSlot,MenuSlot};
        for(int i=0;i<buttons.Length;i++)
            if(buttons[i] is not NativeDialogueButton||buttons[i].Position!=expected[i].Position||
                buttons[i].CustomMinimumSize!=expected[i].Size)
                throw new InvalidOperationException("La navigation peinte commune a régressé.");
        if(ExplorationTitle.End.X>NotebookSlot.Position.X||NotebookSlot.End.X>ArtsSlot.Position.X||
            ArtsSlot.End.X>MenuSlot.Position.X||MenuSlot.End.X>ExplorationNotification.Position.X)
            throw new InvalidOperationException("Les cadres d’exploration se chevauchent.");
        GD.Print("EXPLORATION_HUD_OK : titre, objectif, Carnet, Arts et Menu communs.");
    }

    // The Camp's validated painted conversation is the sole dialogue style.
    internal static readonly Rect2 ConversationFrame=new(355,677,962,153);
    internal const float DialogueWidth=720, DialogueInset=46, DialoguePortraitInset=105;
    internal const int DialogueLines=3, DialogueFontSize=20, CharacterRate=47, CinematicCharacterRate=29;
    internal const float DialogueTitleBaseline=41,DialogueBodyBaseline=72,DialogueLineHeight=22;
    internal const int DialogueTitleSize=31;
    internal static Rect2 ConversationChoices(Rect2 frame)=>new(frame.Position+new Vector2(DialogueInset,122),new Vector2(frame.Size.X-2*DialogueInset,25));
    internal static Vector2 ConversationTextOrigin(Rect2 frame,bool portrait)
        =>frame.Position+new Vector2(DialogueInset+(portrait?DialoguePortraitInset:0),0);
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
        var text=string.Join(" ",Enumerable.Repeat("Un texte ancien, un indice et un témoignage à conserver.",30));
        var pages=Paginate(text).ToArray();
        if(pages.Length<2||string.Join(" ",pages).Replace('\n',' ')!=text||
            pages.Any(p=>p.Split('\n').Length>DialogueLines)||pages.SelectMany(p=>p.Split('\n')).Any(l=>
                ThemeDB.FallbackFont.GetStringSize(l,HorizontalAlignment.Left,-1,DialogueFontSize).X>DialogueWidth)||
            VisibleCharacters("Essai",0)!=(PlayerPreferences.Current.InstantText?5:0)||VisibleCharacters("Essai",100)!=5||
            ConversationFrame!=new Rect2(355,677,962,153)||ConversationChoices(ConversationFrame).End.Y>ConversationFrame.End.Y)
            throw new InvalidOperationException("La convention de dialogue commune a régressé.");
        var frame=ConversationFrame;
        var choices=ConversationChoices(frame);
        var title=Veilles.Title;
        var body=ThemeDB.FallbackFont;
        var left=ConversationTextOrigin(frame,true);
        // Keep all three lines, even with a portrait and visible choices.
        if(ConversationTextOrigin(frame,false).X-frame.Position.X<40||left.X+DialogueWidth>frame.End.X-DialogueInset||
            DialogueTitleBaseline-title.GetAscent(DialogueTitleSize)<12||
            DialogueBodyBaseline-body.GetAscent(DialogueFontSize)<DialogueTitleBaseline+title.GetDescent(DialogueTitleSize)||
            DialogueBodyBaseline+(DialogueLines-1)*DialogueLineHeight+body.GetDescent(DialogueFontSize)>choices.Position.Y-frame.Position.Y||
            frame.End.Y-choices.End.Y<6||choices.Position.X-frame.Position.X<40)
            throw new InvalidOperationException($"Marges du cadre invalides : titre {title.GetAscent(DialogueTitleSize)}/{title.GetDescent(DialogueTitleSize)}, texte {body.GetAscent(DialogueFontSize)}/{body.GetDescent(DialogueFontSize)}.");
        GD.Print("NATIVE_DIALOGUE_LAYOUT_OK : cadre Camp, marges intérieures, trois lignes, pagination, choix et écriture progressive.");
    }

    internal static void DrawConversation(CanvasItem canvas,string speaker,
        string visibleText,string action,Texture2D? portrait=null,int sideDock=0)
    {
        var box=ConversationFrame;
        if(portrait!=null)
        {
            float scale=Mathf.Min(285f/portrait.GetWidth(),430f/portrait.GetHeight());
            var size=portrait.GetSize()*scale;
            if(sideDock==0)canvas.DrawTextureRect(portrait,new Rect2(box.Position+new Vector2(-55,13-size.Y),size),false);
            else{
                scale=Mathf.Min(245f/portrait.GetWidth(),310f/portrait.GetHeight());size=portrait.GetSize()*scale;
                var origin=new Vector2(sideDock<0?300-size.X:1372,box.End.Y-size.Y);
                canvas.DrawTextureRect(portrait,new Rect2(origin,size),false);
            }
        }
        DrawPanel(canvas,box);
        var font=ThemeDB.FallbackFont;
        var left=ConversationTextOrigin(box,portrait!=null&&sideDock==0);
        canvas.DrawString(Veilles.Title,left+new Vector2(0,DialogueTitleBaseline),speaker,HorizontalAlignment.Left,-1,DialogueTitleSize,Gold);
        int row=0;
        foreach(var line in visibleText.Split('\n').Take(DialogueLines))
            canvas.DrawString(font,left+new Vector2(0,DialogueBodyBaseline+row++*DialogueLineHeight),line,HorizontalAlignment.Left,-1,DialogueFontSize,Text);
        var actionWidth=font.GetStringSize(action,HorizontalAlignment.Left,-1,16).X;
        canvas.DrawString(font,box.Position+new Vector2(box.Size.X-DialogueInset-actionWidth,box.Size.Y-13),action,
            HorizontalAlignment.Left,-1,16,Gold);
    }
}
