using Godot;

// Runtime-only passage choreography for the Porteur alone. Neither the exploration clock, the
// encounter meter nor the Arts advance while the procession is on screen.
internal static class ExplorationPassageSequence
{
    internal const float Radius=58;
    internal static bool InReach(Vector2 at,Vector2 threshold,CampGrid grid,float radius=Radius)
        =>at.DistanceTo(threshold)<=radius&&ExplorationMovement.Clear(at,threshold,grid.Can,2);
    internal static bool Reached(Vector2 previous,Vector2 at,Vector2 threshold,CampGrid grid,float radius=Radius)
        =>at.DistanceSquaredTo(threshold)<previous.DistanceSquaredTo(threshold)-.001f&&InReach(at,threshold,grid,radius);

    internal sealed record Walk(Node2D World,Sprite2D Hero,CampGrid Grid,Vector2 From,Vector2 To,
        Func<Vector2,int>? Depth=null,Action<Sprite2D,Vector2>? Light=null);

    static bool Reduced=>OS.GetCmdlineUserArgs().Contains("--reduced-motion");
    static bool AnimationsEnabled=>!Reduced&&(!NativePrologueSave.SuppressWrites||OS.GetCmdlineUserArgs().Contains("--passage-visual-smoke"));
    static readonly int[] Rows=[0,1,2,4,3];

    // The safe approach is in the actual walkable area; never cross a solid
    // wall or paint a companion on an inaccessible side of an aperture.
    internal static Vector2[] Route(Walk walk)
    {
        if(walk.From==walk.To)return [walk.From];
        var route=walk.Grid.Path(walk.From,walk.To);
        if(route.Length==0)return [];
        return [walk.From,..route];
    }
    static float Distance(Vector2[] route)=>route.Zip(route.Skip(1),(a,b)=>a.DistanceTo(b)).Sum();
    static Vector2 Sample(Vector2[] route,float d)
    {
        for(int i=1;i<route.Length;i++)
        {
            float length=route[i-1].DistanceTo(route[i]);
            if(d<=length)return route[i-1].MoveToward(route[i],Math.Max(0,d));
            d-=length;
        }
        return route[^1];
    }
    internal static Vector2 Approach(CampGrid grid,Vector2 anchor,Vector2 door)
    {
        // Anchor is the authoritative safe endpoint in the destination save.
        // On arrival only the staging is offset, never the saved position.
        var candidates=Enumerable.Range(0,grid.Rows).SelectMany(y=>Enumerable.Range(0,grid.Columns)
            .Where(x=>grid.Can(x,y)).Select(x=>new Vector2(x*grid.Unit,y*grid.Unit)))
            .Where(p=>p.DistanceTo(anchor) is >=48 and <=105&&grid.Can(p)&&ExplorationMovement.Clear(p,anchor,grid.Can,2))
            .OrderBy(p=>p.DistanceSquaredTo(door)).ToArray();
        return candidates.FirstOrDefault(anchor);
    }

    internal static async Task Play(SceneTree tree,Walk walk,bool arrival)
    {
        if(!AnimationsEnabled)return;
        var route=Route(walk);
        if(route.Length<2||Distance(route)<4)return;
        float bodySize=walk.Hero.Scale.X*128;
        var length=Distance(route);
        Color visible=walk.Hero.SelfModulate;walk.Hero.SelfModulate=new Color(visible.R,visible.G,visible.B,0);
        var ui=walk.World.GetParent().GetChildren().OfType<CanvasLayer>().Where(l=>l.Layer is >=0 and <=10).Select(l=>(Layer:l,Shown:l.Visible)).ToArray();
        foreach(var layer in ui)layer.Layer.Hide();
        var sprite=new Sprite2D{Name="Passage_porteur",Centered=false,Texture=new AtlasTexture{
            Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath("porteur")),Region=new(0,0,128,128)},
            Modulate=walk.Hero.Modulate};
        ExplorationCharsets.Configure(sprite);walk.World.AddChild(sprite);
        float elapsed=0,duration=Mathf.Clamp(length/112f,.48f,1.35f);
        try
        {
            while(elapsed<duration)
            {
                float d=elapsed/duration*length;
                var p=Sample(route,d);
                var direction=Sample(route,Mathf.Min(length,d+2))-Sample(route,Mathf.Max(0,d-2));
                if(direction.LengthSquared()<.001f)direction=route[^1]-route[0];
                int row=Rows[Mathf.RoundToInt(Mathf.Atan2(Mathf.Abs(direction.X),direction.Y)*4/Mathf.Pi)];
                // The outgoing Porteur is already visible at this exact
                // position. On entry he emerges gently from the threshold.
                float fade=arrival?Mathf.SmoothStep(0,1,d/12f):1-Mathf.SmoothStep(length-12,length,d);
                sprite.SelfModulate=new Color(1,1,1,fade);
                ExplorationCharsets.Place(sprite,p,bodySize,row,ExplorationCharsets.Frame(d,true),direction.X<0);
                sprite.ZIndex=walk.Depth?.Invoke(p)??TempleAtriumScenery.Depth(p.Y)+1;
                walk.Light?.Invoke(sprite,p);
                await tree.ToSignal(tree,SceneTree.SignalName.ProcessFrame);
                if(!GodotObject.IsInstanceValid(walk.World)||!walk.World.IsInsideTree())return;
                elapsed+=Mathf.Clamp((float)tree.Root.GetProcessDeltaTime(),.008f,.075f);
            }
        }
        finally
        {
            if(GodotObject.IsInstanceValid(walk.Hero))walk.Hero.SelfModulate=visible;
            foreach(var layer in ui)if(GodotObject.IsInstanceValid(layer.Layer))layer.Layer.Visible=layer.Shown;
            if(GodotObject.IsInstanceValid(sprite))sprite.QueueFree();
        }
    }
}
