using Godot;

/// <summary>Reusable, non-modal spoken exchanges. Only one turn is visible
/// at a time; the scene supplies actors, hearing rules and ambient lines.</summary>
internal sealed class AmbientConversation<T>(T first,T second,string[] lines) where T:class
{
    internal const float SpeechSeconds=3f, PauseSeconds=.35f;
    internal T First=>first;
    internal T Second=>second;
    internal T Speaker=>Turn%2==0?first:second;
    internal int Turn {get;private set;}
    internal float Elapsed {get;private set;}
    internal bool Finished=>Turn>=lines.Length;
    internal string? VisibleText=>!Finished&&Elapsed<SpeechSeconds?lines[Turn]:null;
    internal bool Includes(T actor)=>ReferenceEquals(first,actor)||ReferenceEquals(second,actor);
    internal void Advance(float dt)
    {
        if(Finished)return;
        Elapsed+=Math.Max(0,dt);
        while(Elapsed>=SpeechSeconds+PauseSeconds&&!Finished)
        {Elapsed-=SpeechSeconds+PauseSeconds;Turn++;}
    }
}

internal static class AmbientSpeechBubble
{
    // Drawn on the existing HUD canvas so type stays readable at any world
    // zoom. The pointer remains attached to the speaker's head.
    internal static void Draw(CanvasItem canvas,Vector2 head,Vector2 viewport,string text)
    {
        const int fontSize=NativeTypography.Body;
        const float maxText=345, pad=15, lineHeight=24;
        var font=ThemeDB.FallbackFont;
        var lines=new List<string>();string line="";
        foreach(var word in text.Split(' ',StringSplitOptions.RemoveEmptyEntries))
        {
            var next=line.Length==0?word:line+" "+word;
            if(line.Length!=0&&font.GetStringSize(next,HorizontalAlignment.Left,-1,fontSize).X>maxText)
            {lines.Add(line);line=word;}else line=next;
        }
        if(line.Length!=0)lines.Add(line);
        if(lines.Count==0)return;
        float width=Mathf.Clamp(lines.Max(l=>font.GetStringSize(l,HorizontalAlignment.Left,-1,fontSize).X)+pad*2,110,maxText+pad*2);
        float height=lines.Count*lineHeight+pad*1.35f;
        float x=Mathf.Clamp(head.X-width*.5f,12,Mathf.Max(12,viewport.X-width-12));
        var box=new Rect2(x,head.Y-height-12,width,height);
        // Keep speech away from top navigation; in that small edge case the
        // bubble is placed below the head and the tail points upward.
        bool below=box.Position.Y<103;
        if(below)box.Position=new(x,head.Y+12);
        float y=below?box.Position.Y:box.End.Y;
        var tailX=Mathf.Clamp(head.X,box.Position.X+14,box.End.X-14);
        var fill=new Color("171527");var border=new Color(NativeUi.Gold,.84f);
        canvas.DrawColoredPolygon([new(tailX-8,y),new(tailX+8,y),head],fill);
        canvas.DrawLine(new(tailX-8,y),head,border,1.3f,true);
        canvas.DrawLine(head,new(tailX+8,y),border,1.3f,true);
        NativeUi.DrawPanel(canvas,box,.96f);
        for(int i=0;i<lines.Count;i++)
            canvas.DrawString(font,box.Position+new Vector2(pad,24+i*lineHeight),lines[i],HorizontalAlignment.Left,-1,fontSize,NativeUi.Text);
    }
}
