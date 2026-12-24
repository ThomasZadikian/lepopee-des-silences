using Godot;

/// <summary>A floor-space navigation cue, not another lamp or interactable.
/// Two softly illuminated chevrons face the existing walkable threshold.
/// No collision, no light emission onto the painting and no input handling.</summary>
internal sealed class ExplorationPassageMarker
{
    internal Node2D Node {get;}
    internal Vector2 Threshold {get;}
    internal Vector2 Direction {get;}
    internal float Phase {get;private set;}
    readonly bool still;

    internal ExplorationPassageMarker(Node2D world,string name,Vector2 from,Vector2 threshold,CampGrid grid,bool reduced)
    {
        Threshold=threshold;still=reduced;
        var route=grid.Path(from,threshold);
        if(route.Length<4)throw new InvalidDataException("Le passage nécessite une approche praticable : "+name);
        var anchor=route[^4];
        Direction=(threshold-anchor).Normalized();
        Node=new Node2D{Name="ReperePassage"+name,Position=anchor,ZIndex=-1996,
            Material=new CanvasItemMaterial{LightMode=CanvasItemMaterial.LightModeEnum.Unshaded}};
        Node.Draw+=Draw;world.AddChild(Node);
    }

    internal void Update(float time,bool visible)
    {
        float pulse=still?.72f:.72f+.19f*Mathf.Sin(time*2.7f);
        if(Node.Visible!=visible||Mathf.Abs(Phase-pulse)>.009f)
        {
            Node.Visible=visible;Phase=pulse;
            if(visible)Node.QueueRedraw();
        }
    }

    void Draw()
    {
        // Work in the painted ground plane. Compress the vertical axis, not
        // the whole sprite, so both a lateral door and an oblique stair read.
        Vector2 d=new(Direction.X,Direction.Y/.62f);
        d=d.Normalized();
        var n=new Vector2(-d.Y,d.X);
        Vector2 Ground(Vector2 p)=>p*new Vector2(1,.62f);
        for(int i=0;i<2;i++)
        {
            float ahead=(i-.5f)*26;
            Vector2[] arrow=[Ground(d*(ahead-12)+n*22),Ground(d*(ahead+8)),Ground(d*(ahead-12)-n*22)];
            float strength=Phase*(i==0?.74f:1f);
            Node.DrawPolyline(arrow,new Color(.83f,.59f,.24f,.13f*strength),13,true);
            Node.DrawPolyline(arrow,new Color(.90f,.65f,.30f,.24f*strength),8,true);
            Node.DrawPolyline(arrow,new Color(.97f,.78f,.48f,.80f*strength),3.7f,true);
            Node.DrawPolyline(arrow,new Color(1,.94f,.74f,.85f*strength),1.25f,true);
        }
    }
}
