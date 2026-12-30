using Godot;
using System.Text.Json;

internal sealed class CampGrid
{
    internal readonly int Columns, Rows, Unit;
    readonly bool[] mask;
    readonly Func<Vector2,bool>? precise;
    internal CampGrid(JsonElement json) : this(json.GetProperty("col").GetInt32(),
        json.GetProperty("row").GetInt32(),json.GetProperty("unit").GetInt32(),
        json.GetProperty("mask").EnumerateArray().Select(e=>e.GetInt32()!=0).ToArray()) { }
    internal CampGrid(int columns,int rows,int unit,bool[] mask,Func<Vector2,bool>? precise=null)
    {
        if(columns<=0||rows<=0||unit<=0||mask.Length!=columns*rows)
            throw new ArgumentException("Masque de déplacement invalide.");
        Columns=columns;Rows=rows;Unit=unit;this.mask=mask;this.precise=precise;
    }
    public bool Can(int x,int y)=>x>=0&&y>=0&&x<Columns&&y<Rows&&mask[y*Columns+x];
    int X(float x)=>(int)Math.Floor(x/Unit+.5);
    public bool Can(Vector2 p)=>p.X>=0&&p.Y>=0&&p.X<Columns*Unit&&p.Y<Rows*Unit&&
        (precise?.Invoke(p)??Can(X(p.X),X(p.Y)));
    // A previous rounded-cell save can be a few pixels outside the new
    // continuous mask. Reposition to the closest actual ground, never reset
    // the inventory or replay story. The caller chooses its safe fallback.
    internal Vector2 Recover(Vector2 point,Vector2 fallback,float maxDistance=0)
    {
        if(Can(point))return point;
        int x=X(point.X),y=X(point.Y);
        float limit=maxDistance>0?maxDistance:Unit*2.25f;
        int radius=maxDistance>0?Mathf.CeilToInt(limit/Unit):2;
        var candidates=from dy in Enumerable.Range(-radius,2*radius+1) from dx in Enumerable.Range(-radius,2*radius+1)
            let at=new Vector2((x+dx)*Unit,(y+dy)*Unit)
            where Can(x+dx,y+dy)&&Can(at)&&at.DistanceTo(point)<=limit
            orderby at.DistanceSquaredTo(point) select (Vector2?)at;
        return candidates.FirstOrDefault()??fallback;
    }
    bool Edge(Vector2 a,Vector2 b)=>ExplorationMovement.Clear(a,b,Can,precise==null?Math.Min(Unit/4f,2):2);
    (int,int)? NodeNear(Vector2 p)
    {
        int x=X(p.X),y=X(p.Y);
        if(Can(x,y)&&Edge(p,new(x*Unit,y*Unit)))return(x,y);
        return (from dy in Enumerable.Range(-2,5) from dx in Enumerable.Range(-2,5)
            let n=(x+dx,y+dy) let at=new Vector2(n.Item1*Unit,n.Item2*Unit)
            where Can(n.Item1,n.Item2)&&Edge(p,at)
            orderby at.DistanceSquaredTo(p) select ((int,int)?)n).FirstOrDefault();
    }
    public Vector2[] Path(Vector2 from,Vector2 to,Func<Vector2,Vector2,bool>? canTraverse=null)
    {
        if(!Can(from)||!Can(to))return [];
        var startNode=NodeNear(from);var endNode=NodeNear(to);
        if(startNode is null||endNode is null)return [];
        var start=startNode.Value;var end=endNode.Value;
        bool linked=from.DistanceTo(new Vector2(start.Item1*Unit,start.Item2*Unit))>.01f;
        Vector2 At((int,int) node)=>new(node.Item1*Unit,node.Item2*Unit);
        var distances=new Dictionary<(int,int),float>{{start,0}};
        var prev=new Dictionary<(int,int),(int,int)>();
        var open=new PriorityQueue<(int,int),float>();open.Enqueue(start,0);
        while(open.TryDequeue(out var here,out _)){
            if(here==end) {
                var list=new List<Vector2>();while(here!=start){list.Add(At(here));here=prev[here];}
                if(linked)list.Add(At(start));
                list.Reverse();
                if((list.Count==0?from:list[^1]).DistanceTo(to)>.01f)list.Add(to);
                return [..list];
            }
            for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++){
                if(dx==0&&dy==0)continue;
                var (x,y)=here;var next=(x+dx,y+dy);
                if(!Can(next.Item1,next.Item2)||(dx!=0&&dy!=0&&(!Can(x+dx,y)||!Can(x,y+dy))))continue;
                if((precise!=null||canTraverse!=null)&&!(canTraverse?.Invoke(At(here),At(next))??Edge(At(here),At(next))))continue;
                var n=distances[here]+(dx!=0&&dy!=0?1.414214f:1);
                if(distances.TryGetValue(next,out var best)&&best<=n)continue;
                distances[next]=n;prev[next]=here;
                open.Enqueue(next,n+new Vector2(end.Item1-next.Item1,end.Item2-next.Item2).Length());
            }
        }
        return [];
    }
}
