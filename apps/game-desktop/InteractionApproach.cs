using Godot;

/// <summary>Common radial approach geometry. The actual scene's navigation
/// layer and live obstacles still decide whether a candidate is legal, and
/// its pathfinder is the only authority for movement.</summary>
internal static class InteractionApproach
{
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
