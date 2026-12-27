using Godot;

/// <summary>One keyboard movement contract for every prologue map. Sweep at
/// short fixed intervals instead of rejecting an entire frame near a wall.
/// Keep the intended motion wherever possible; deflect only against an
/// obstacle and never cross an invalid intermediate point.</summary>
internal static class ExplorationMovement
{
    static readonly float[] Deflections=[.30f,.58f,.85f,1.10f,1.35f];
    internal static Vector2 Direction()
    {
        bool Down(Key code,Key physical,Key alternate)=>Input.IsKeyPressed(code)||Input.IsPhysicalKeyPressed(physical)||Input.IsKeyPressed(alternate);
        return new((Down(Key.Right,Key.D,Key.D)?1:0)-(Down(Key.Left,Key.A,Key.Q)||Input.IsKeyPressed(Key.A)?1:0),
            (Down(Key.Down,Key.S,Key.S)?1:0)-(Down(Key.Up,Key.W,Key.Z)||Input.IsKeyPressed(Key.W)?1:0));
    }
    internal static Vector2 Move(Vector2 foot,Vector2 direction,float distance,Func<Vector2,bool> can)
    {
        if(direction.LengthSquared()<.0001f||distance<=0)return foot;
        var forward=direction.Normalized();
        int n=Math.Max(1,Mathf.CeilToInt(distance/2f));float step=distance/n;
        for(int i=0;i<n;i++)
        {
            var next=foot+forward*step;
            if(can(next)&&can(foot.Lerp(next,.5f))){foot=next;continue;}
            // The straight path is obstructed. Try the smallest angular
            // deflection first, preserving forward motion and speed budget.
            bool advanced=false;
            foreach(float angle in Deflections)
            {
                var a=foot+forward.Rotated(angle)*step;
                var b=foot+forward.Rotated(-angle)*step;
                if(can(a)&&can(foot.Lerp(a,.5f))){foot=a;advanced=true;break;}
                if(can(b)&&can(foot.Lerp(b,.5f))){foot=b;advanced=true;break;}
            }
            if(!advanced)
            {
                // Reach the obstacle edge in subpixels instead of freezing
                // a full frame before it. No arbitrary perpendicular crawl.
                var half=foot+forward*step*.5f;
                if(can(half))foot=half;else break;
            }
        }
        return foot;
    }
    internal static bool Clear(Vector2 a,Vector2 b,Func<Vector2,bool> can,float subdivision=2f)
    {
        int n=Math.Max(1,Mathf.CeilToInt(a.DistanceTo(b)/subdivision));
        for(int i=1;i<=n;i++)if(!can(a.Lerp(b,i/(float)n)))return false;
        return true;
    }
    internal static Vector2 Follow(Vector2 foot,Queue<Vector2> path,float budget,Func<Vector2,bool> can,out float travelled)
    {
        travelled=0;
        while(budget>0&&path.TryPeek(out var node))
        {
            float d=foot.DistanceTo(node);var next=foot.MoveToward(node,budget);
            if(!Clear(foot,next,can)){path.Clear();break;}
            foot=next;float amount=Math.Min(d,budget);budget-=amount;travelled+=amount;
            if(d<=amount+.001f)path.Dequeue();
        }
        return foot;
    }
    // A precise swept route cannot tunnel through a wall even under a
    // deliberately large frame, and the same controls can skirt an angled edge.
    internal static void Verify()
    {
        var start=new Vector2(30,50);
        bool ClearFloor(Vector2 p)=>p.X>=0&&p.X<=110&&p.Y>=0&&p.Y<=100;
        bool Wall(Vector2 p)=>ClearFloor(p)&&!(p.X>=48&&p.X<=52);
        var moved=Move(start,Vector2.Right,45,Wall);
        if(moved.X>=48||!Wall(moved)||moved.X<45)throw new InvalidOperationException("Traversée ou arrêt prématuré devant une paroi.");
        var diagonal=Move(new(30,30),new(1,1),20,ClearFloor);
        if(Math.Abs(diagonal.DistanceTo(new(30,30))-20)>.01f)throw new InvalidOperationException("Vitesse diagonale différente.");
        bool Slope(Vector2 p)=>ClearFloor(p)&&p.Y<=p.X*.6f+24;
        var sloped=Move(new(38,43),Vector2.Down,30,Slope);
        if(sloped.Y<50||!Slope(sloped))throw new InvalidOperationException("Glissement bloqué sur une limite oblique.");
        foreach(var (key,expected) in new[]{(Key.Z,Vector2.Up),(Key.Q,Vector2.Left),(Key.S,Vector2.Down),(Key.D,Vector2.Right),(Key.Up,Vector2.Up),(Key.Left,Vector2.Left),(Key.Down,Vector2.Down),(Key.Right,Vector2.Right)})
        {
            Input.ParseInputEvent(new InputEventKey{Keycode=key,PhysicalKeycode=key,Pressed=true});Input.FlushBufferedEvents();
            var direction=Direction();
            Input.ParseInputEvent(new InputEventKey{Keycode=key,PhysicalKeycode=key,Pressed=false});Input.FlushBufferedEvents();
            if(direction!=expected)throw new InvalidOperationException("Touche de déplacement non reconnue : "+key);
        }
        GD.Print("EXPLORATION_MOVEMENT_OK : vitesse, collisions balayées, glissement et absence de traversée.");
    }
}
