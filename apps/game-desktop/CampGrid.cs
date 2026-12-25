using Godot;
using System.Text.Json;

internal sealed class CampGrid
{
    internal readonly int Columns, Rows, Unit;
    readonly bool[] mask;
    internal CampGrid(JsonElement json) : this(json.GetProperty("col").GetInt32(),
        json.GetProperty("row").GetInt32(),json.GetProperty("unit").GetInt32(),
        json.GetProperty("mask").EnumerateArray().Select(e=>e.GetInt32()!=0).ToArray()) { }
    internal CampGrid(int columns,int rows,int unit,bool[] mask)
    {
        if(columns<=0||rows<=0||unit<=0||mask.Length!=columns*rows)
            throw new ArgumentException("Masque de déplacement invalide.");
        Columns=columns;Rows=rows;Unit=unit;this.mask=mask;
    }
    public bool Can(int x,int y)=>x>=0&&y>=0&&x<Columns&&y<Rows&&mask[y*Columns+x];
    int X(float x)=>(int)Math.Floor(x/Unit+.5);
    public bool Can(Vector2 p)=>p.X>=0&&p.Y>=0&&Can(X(p.X),X(p.Y));
    public Vector2[] Path(Vector2 from,Vector2 to,Func<Vector2,Vector2,bool>? canTraverse=null)
    {
        var start=(X(from.X),X(from.Y));var end=(X(to.X),X(to.Y));
        if(!Can(start.Item1,start.Item2)||!Can(end.Item1,end.Item2))return [];
        var distances=new Dictionary<(int,int),float>{{start,0}};
        var prev=new Dictionary<(int,int),(int,int)>();
        var open=new PriorityQueue<(int,int),float>();open.Enqueue(start,0);
        while(open.TryDequeue(out var here,out _)){
            if(here==end) {
                var list=new List<Vector2>();while(here!=start){list.Add(new(here.Item1*Unit,here.Item2*Unit));here=prev[here];}
                list.Reverse();return [..list];
            }
            for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++){
                if(dx==0&&dy==0)continue;
                var (x,y)=here;var next=(x+dx,y+dy);
                if(!Can(next.Item1,next.Item2)||(dx!=0&&dy!=0&&(!Can(x+dx,y)||!Can(x,y+dy))))continue;
                if(canTraverse!=null&&!canTraverse(here==start?from:new(x*Unit,y*Unit),new(next.Item1*Unit,next.Item2*Unit)))continue;
                var n=distances[here]+(dx!=0&&dy!=0?1.414214f:1);
                if(distances.TryGetValue(next,out var best)&&best<=n)continue;
                distances[next]=n;prev[next]=here;
                open.Enqueue(next,n+new Vector2(end.Item1-next.Item1,end.Item2-next.Item2).Length());
            }
        }
        return [];
    }
}
