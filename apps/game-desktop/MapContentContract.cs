using Godot;

/// <summary>Shared validation for authored painted-map resources. Scene-specific
/// masks, layers, elevation and pathfinding stay authoritative. Validation
/// never infers a new walkable zone from visual pixels.</summary>
internal static class MapContentContract
{
    internal static bool PositiveSize(Vector2 extent)=>extent.X>0&&extent.Y>0&&float.IsFinite(extent.X)&&float.IsFinite(extent.Y);
    internal static void RequireExtent(Vector2 extent,string context)
    {if(!PositiveSize(extent))throw new InvalidDataException("Dimensions cartographiques invalides : "+context);}
    internal static bool ValidLayer(int layer,int count)=>layer>=0&&layer<count;
    internal static void AddId(HashSet<string> ids,string id,string context)
    {if(string.IsNullOrWhiteSpace(id)||!ids.Add(id))throw new InvalidDataException("Identifiant cartographique invalide ou dupliqué : "+context+" / "+id);}
    internal static void RequireIds(IEnumerable<string> ids,string context)
    {
        HashSet<string> unique=new(StringComparer.Ordinal);
        foreach(var id in ids)AddId(unique,id,context);
        if(unique.Count==0)throw new InvalidDataException("Carte sans éléments : "+context);
    }
}
