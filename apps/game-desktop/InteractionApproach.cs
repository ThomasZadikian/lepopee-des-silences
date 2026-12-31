using Godot;

/// <summary>Common radial approach geometry. The actual scene's navigation
/// layer and live obstacles still decide whether a candidate is legal, and
/// its pathfinder is the only authority for movement.</summary>
internal static class InteractionApproach
{
    // Field geometry convention: 50 native ground units represent one metre.
    // A circular two-metre contact region is independent from camera zoom,
    // direction, sprite bounds, input device or perspective exaggeration.
    internal const float UnitsPerMetre=50f,Radius=2*UnitsPerMetre;
    internal const float ChestLockSeconds=2f;
    internal static bool Within(Vector2 player,Vector2 anchor)=>
        player.DistanceSquaredTo(anchor)<=Radius*Radius;
    // Use real walkability for the segment. Only the target's own footprint
    // may be excluded explicitly (e.g. a chest or receptionist's counter).
    internal static bool Reaches(Vector2 player,Vector2 anchor,Func<Vector2,bool> can)
        =>Within(player,anchor)&&can(player)&&ExplorationMovement.Clear(player,anchor,can);
    internal static bool Reaches(Vector2 player,Vector2 anchor,CampGrid grid)=>Reaches(player,anchor,grid.Can);

    internal static void Verify()
    {
        var anchor=new Vector2(220,220);
        bool Floor(Vector2 p)=>p.X>=0&&p.X<=440&&p.Y>=0&&p.Y<=440;
        foreach(var point in Ring(anchor,Radius-.1f,16))
            if(!Reaches(point,anchor,Floor))throw new InvalidOperationException("Portée radiale E dépendante de la direction.");
        foreach(var point in Ring(anchor,Radius+.1f,16))
            if(Reaches(point,anchor,Floor))throw new InvalidOperationException("Contact hors de deux mètres.");
        if(!Reaches(anchor+Vector2.Right*Radius,anchor,Floor)||Reaches(anchor+Vector2.Right*75,anchor,p=>Floor(p)&&!(p.X>=250&&p.X<=260)))
            throw new InvalidOperationException("Limite radiale ou interaction à travers un mur.");
        GD.Print("EXPLORATION_INTERACTION_RADIUS_OK : 16 directions, limite à deux mètres, mur infranchissable.");
    }
    internal static IEnumerable<Vector2> Ring(Vector2 center,float radius,int samples,Vector2? axis=null)
    {
        if(samples<=0)throw new ArgumentOutOfRangeException(nameof(samples));
        if(!float.IsFinite(radius)||radius<=0)throw new ArgumentOutOfRangeException(nameof(radius));
        var heading=axis??Vector2.Right;
        return Enumerable.Range(0,samples).Select(i=>center+heading.Rotated(i*Mathf.Tau/samples)*radius);
    }
    internal static IEnumerable<Vector2> NearestRing(Vector2 center,float radius,int samples,Vector2 player,Func<Vector2,bool> legal)
        =>Ring(center,radius,samples).Where(legal).OrderBy(p=>player.DistanceSquaredTo(p));
}
