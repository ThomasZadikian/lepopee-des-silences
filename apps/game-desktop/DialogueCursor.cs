/// <summary>Reusable pagination and sequencing. The scene provides authored
/// lines and their text resolver; this cursor never mutates story/save facts.
/// A completion can be emitted only once, including if Enter is held.</summary>
internal sealed class DialogueCursor<T>(Func<T,string> text,Func<string,IEnumerable<string>> paginate)
{
    internal enum Move { Inactive,Page,Line,Completed }
    internal T[] Lines{get;private set;}=[];
    internal string[] Pages{get;private set;}=[];
    internal int LineIndex{get;private set;}
    internal int PageIndex{get;private set;}
    internal bool Completed{get;private set;}
    internal T Current=>Lines[LineIndex];
    internal string Page=>Pages[PageIndex];
    internal bool IsLastPage=>LineIndex==Lines.Length-1&&PageIndex==Pages.Length-1;

    internal bool Start(T[] script)
    {
        Clear();
        Lines=script;
        if(Lines.Length==0)return false;
        PrepareLine();return true;
    }
    void PrepareLine()
    {
        Pages=paginate(text(Current)).ToArray();
        if(Pages.Length==0)Pages=[""];
        PageIndex=0;
    }
    internal Move Advance()
    {
        if(Lines.Length==0||Completed)return Move.Inactive;
        if(PageIndex+1<Pages.Length){PageIndex++;return Move.Page;}
        if(LineIndex+1<Lines.Length){LineIndex++;PrepareLine();return Move.Line;}
        Completed=true;return Move.Completed;
    }
    internal void Clear()
    {Lines=[];Pages=[];LineIndex=PageIndex=0;Completed=false;}
}
