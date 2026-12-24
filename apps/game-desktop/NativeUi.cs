using Godot;

internal static class NativeUi
{
    internal static readonly Color Ink = new(.06f, .045f, .084f);
    internal static readonly Color Gold = new(.83f, .66f, .43f);
    internal static readonly Color Text = new(.97f, .92f, .84f);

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
        Veilles.Panel(canvas,box,new Color(new Color("171527"),Mathf.Min(1,opacity+.06f)),new Color(Gold,.84f));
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
    internal static readonly Rect2 ExplorationObjective=new(1130,843,516,76);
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
    internal static void DrawExplorationObjective(CanvasItem canvas,string objective,float? pulse=null)
    {
        DrawPanel(canvas,ExplorationObjective);
        if(pulse.HasValue)DrawExplorationPulse(canvas,ExplorationObjective,pulse.Value);
        canvas.DrawString(ThemeDB.FallbackFont,new Vector2(1151,873),"OBJECTIF PRINCIPAL",
            HorizontalAlignment.Left,-1,17,Gold);
        canvas.DrawString(ThemeDB.FallbackFont,new Vector2(1151,900),objective,
            HorizontalAlignment.Left,472,23,Text);
    }
    internal static void DrawExplorationPulse(CanvasItem canvas,Rect2 rect,float pulse)
        =>Veilles.Panel(canvas,rect.Grow(3),new Color(Gold,.04f+.12f*pulse),new Color(Gold,.5f+.5f*pulse));

    internal static Button ExplorationButton(string text,Rect2 rect,Action? action=null,int font=22)
    {
        var b=new NativeDialogueButton{Text=text,Position=rect.Position,CustomMinimumSize=rect.Size,
            Size=rect.Size,CaptionFontSize=font};
        if(action!=null)b.Pressed+=action;
        return b;
    }
    internal static void VerifyExplorationNavigation(Button notebook,Button arts,Button menu)
    {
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
    internal const float DialogueWidth=720;
    internal const int DialogueLines=3, DialogueFontSize=20, CharacterRate=47, CinematicCharacterRate=29;
    internal static Rect2 ConversationChoices(Rect2 frame)=>new(frame.Position+new Vector2(24,118),new Vector2(frame.Size.X-48,32));
    internal static int VisibleCharacters(string text,float seconds,int rate=CharacterRate)
        =>Math.Clamp((int)(seconds*rate),0,text.Length);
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
            VisibleCharacters("Essai",0)!=0||VisibleCharacters("Essai",100)!=5||
            ConversationFrame!=new Rect2(355,677,962,153)||ConversationChoices(ConversationFrame).End.Y>ConversationFrame.End.Y)
            throw new InvalidOperationException("La convention de dialogue commune a régressé.");
        GD.Print("NATIVE_DIALOGUE_LAYOUT_OK : cadre Camp, trois lignes, pagination, choix et écriture progressive.");
    }

    internal static void DrawConversation(CanvasItem canvas,string speaker,
        string visibleText,string action,Texture2D? portrait=null)
    {
        var box=ConversationFrame;
        float offset=portrait==null?0:105;
        if(portrait!=null)
        {
            float scale=Mathf.Min(285f/portrait.GetWidth(),430f/portrait.GetHeight());
            var size=portrait.GetSize()*scale;
            canvas.DrawTextureRect(portrait,new Rect2(box.Position+new Vector2(-55,13-size.Y),size),false);
        }
        DrawPanel(canvas,box);
        var font=ThemeDB.FallbackFont;
        var left=box.Position+new Vector2(22+offset,0);
        canvas.DrawString(Veilles.Title,left+new Vector2(0,37),speaker,HorizontalAlignment.Left,-1,31,Gold);
        int row=0;
        foreach(var line in visibleText.Split('\n').Take(DialogueLines))
            canvas.DrawString(font,left+new Vector2(0,66+row++*24),line,HorizontalAlignment.Left,-1,DialogueFontSize,Text);
        var actionWidth=font.GetStringSize(action,HorizontalAlignment.Left,-1,16).X;
        canvas.DrawString(font,box.Position+new Vector2(box.Size.X-22-actionWidth,box.Size.Y-19),action,
            HorizontalAlignment.Left,-1,16,Gold);
    }
}
