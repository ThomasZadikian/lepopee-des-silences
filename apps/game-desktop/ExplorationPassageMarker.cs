using Godot;

/// <summary>A floor-space cue bound to the existing walkable touch zone.
/// Its direction follows the last clear part of the actual approach rather
/// than the painted doorway. No collision, lighting, or input handling.</summary>
internal sealed class ExplorationPassageMarker
{
    internal Node2D Node {get;}
    internal Vector2 Threshold {get;}
    internal Vector2 Direction {get;}
    internal float Phase {get;private set;}
    readonly bool still;
    // Keep the entire cue close to its interaction zone, even on large maps.
    const float Distance=18f;
    internal ExplorationPassageMarker(Node2D world,string name,Vector2 from,Vector2 threshold,CampGrid grid,bool reduced,int z=-1996,float radius=ExplorationPassageSequence.Radius)
        :this(world,name,Anchor(from,threshold,grid,radius),threshold,reduced,z)
    {
        Verify(grid,radius);
    }
    // Discrete world doors whose native movement predicate is not a CampGrid.
    internal ExplorationPassageMarker(Node2D world,string name,Vector2 approach,Vector2 threshold,bool reduced,int z=-1996)
    {
        Threshold=threshold;still=reduced;
        Direction=(threshold-approach).Normalized();
        if(Direction.LengthSquared()<.99f)throw new InvalidDataException("Direction du passage indéfinie : "+name);
        Node=new Node2D{Name="ReperePassage"+name,Position=approach,ZIndex=z,
            Material=new CanvasItemMaterial{LightMode=CanvasItemMaterial.LightModeEnum.Unshaded},Visible=false};
        Node.Draw+=Draw;world.AddChild(Node);
    }
    static Vector2 Anchor(Vector2 from,Vector2 threshold,CampGrid grid,float radius)
    {
        if(!grid.Can(threshold))throw new InvalidDataException("Seuil du passage impraticable : "+threshold);
        // Prefer a short straight approach if the supplied direction is clear.
        bool Legal(Vector2 p)=>grid.Can(p)&&p.DistanceTo(threshold)>=5&&ExplorationPassageSequence.InReach(p,threshold,grid,radius);
        float targetDistance=Math.Min(Distance,radius*.80f);
        Vector2 direct=threshold.MoveToward(from,Math.Min(targetDistance,from.DistanceTo(threshold)));
        if(grid.Can(from)&&Legal(direct)&&ExplorationMovement.Clear(from,threshold,grid.Can))return direct;
        var route=grid.Path(from,threshold);
        // Path nodes can be irregular (different grid units and endpoint
        // snapping). Walk backward by distance, not an arbitrary node count.
        if(route.Length>0)
        {
            Vector2 previous=threshold;float distance=0;
            foreach(var next in route.Reverse().Append(from))
            {
                float length=previous.DistanceTo(next);
                if(length<=.01f)continue;
                if(distance+length>=targetDistance)
                {
                    Vector2 sample=previous.MoveToward(next,Math.Max(0,targetDistance-distance));
                    if(Legal(sample))return sample;
                }
                if(distance+length<=radius&&Legal(next)&&next.DistanceTo(threshold)>=targetDistance*.5f)return next;
                distance+=length;previous=next;
                if(distance>radius)break;
            }
        }
        // A tight staircase may bend immediately before the endpoint. Find a
        // local clear direction, still inside the exact touch radius.
        var candidates=Enumerable.Range(0,16).Select(i=>threshold+Vector2.FromAngle(i*Mathf.Tau/16)*Math.Min(Distance,radius*.65f))
            .Where(Legal).OrderBy(p=>p.DistanceSquaredTo(from)).ToArray();
        if(candidates.Length>0)return candidates[0];
        throw new InvalidDataException("Le passage nécessite une approche praticable : "+threshold);
    }
    internal void Verify(CampGrid grid,float radius=ExplorationPassageSequence.Radius)
    {
        if(!grid.Can(Node.Position)||!ExplorationPassageSequence.InReach(Node.Position,Threshold,grid,radius)||
            Direction.Dot((Threshold-Node.Position).Normalized())<.999f)
            throw new InvalidDataException("Repère désaligné avec le seuil réel : "+Node.Name);
    }

    internal void Update(float time,bool visible)
    {
        float pulse=still?.83f:.83f+.14f*Mathf.Sin(time*2.7f);
        if(Node.Visible!=visible||Mathf.Abs(Phase-pulse)>.009f)
        {
            Node.Visible=visible;Phase=pulse;
            if(visible)Node.QueueRedraw();
        }
    }

    void Draw()
    {
        // Work in the painted ground plane. A dark contour preserves
        // legibility on both a sunny staircase and a moonlit cave floor.
        Vector2 d=new(Direction.X,Direction.Y/.72f);
        d=d.Normalized();
        var n=new Vector2(-d.Y,d.X);
        Vector2 Ground(Vector2 p)=>p*new Vector2(1,.72f);
        for(int i=0;i<2;i++)
        {
            float ahead=(i-.5f)*25;
            Vector2[] arrow=[Ground(d*(ahead-12)+n*24),Ground(d*(ahead+9)),Ground(d*(ahead-12)-n*24)];
            float strength=Phase*(i==0?.84f:1f);
            Node.DrawPolyline(arrow,new Color(.16f,.10f,.13f,.87f*strength),11,true);
            Node.DrawPolyline(arrow,new Color(.92f,.65f,.29f,.30f*strength),9,true);
            Node.DrawPolyline(arrow,new Color(1,.82f,.47f,.96f*strength),5.2f,true);
            Node.DrawPolyline(arrow,new Color(1,.97f,.78f,.94f*strength),1.9f,true);
        }
    }
}
