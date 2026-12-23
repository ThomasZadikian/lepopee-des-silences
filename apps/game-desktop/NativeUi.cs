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
        canvas.DrawString(ThemeDB.FallbackFont,topLeft+new Vector2(11,28),text,
            HorizontalAlignment.Left,width-22,17,Text);
    }

    internal const float DialogueWidth = 720;
    internal static IEnumerable<string> Paginate(string text)
    {
        var font=ThemeDB.FallbackFont;
        var line="";
        var lines=new List<string>();
        foreach(var word in System.Text.RegularExpressions.Regex.Split(text.Trim(),@"\s+").Where(w=>w.Length>0))
        {
            string candidate=line.Length==0?word:line+" "+word;
            if (line.Length>0 && font.GetStringSize(candidate,HorizontalAlignment.Left,-1,20).X>DialogueWidth)
            {
                lines.Add(line);
                line=word;
            }
            else line=candidate;
        }
        if(line.Length!=0)lines.Add(line);
        return lines.Chunk(3).Select(page=>string.Join("\n",page));
    }

    internal static void DrawConversation(CanvasItem canvas, Rect2 box, string speaker,
        string visibleText, string action, Texture2D? portrait = null)
    {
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
        foreach(var line in visibleText.Split('\n').Take(3))
            canvas.DrawString(font,left+new Vector2(0,66+row++*24),line,HorizontalAlignment.Left,-1,20,Text);
        var actionWidth=font.GetStringSize(action,HorizontalAlignment.Left,-1,16).X;
        canvas.DrawString(font,box.Position+new Vector2(box.Size.X-22-actionWidth,box.Size.Y-19),action,
            HorizontalAlignment.Left,-1,16,Gold);
    }
}
