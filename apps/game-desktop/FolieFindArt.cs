using Godot;
using Leds.GameEngine.Domain.Runs;

/// <summary>One authored two-object atlas, with independent alpha-cropped
/// regions for the painted ground finds and their inventory illustrations.</summary>
internal static class FolieFindArt
{
    internal static Texture2D Texture(string key)
    {
        if(key==ClearingEncounter.HerbKey)
            return GD.Load<Texture2D>("res://assets/clairiere/medicinale-violette.webp");
        var atlas=GD.Load<Texture2D>("res://assets/temple/folie/trouvailles.png");
        return new AtlasTexture{Atlas=atlas,FilterClip=true,Region=key switch
        {
            FolieFinds.FragmentKey=>new Rect2(205,128,503,655),
            FolieFinds.OldKey=>new Rect2(1030,121,634,640),
            _=>throw new ArgumentException("Illustration Folie inconnue : "+key)
        }};
    }
}
