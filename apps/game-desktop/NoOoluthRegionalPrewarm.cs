using Godot;

// Only nearby textures are warmed when the developer requests a phase.
// A future forecast controller can use the same local warm step before an
// actual transition. No 31×6 full-world resident texture set is required.
public partial class NoOoluth
{
    readonly Dictionary<string,Texture2D> regionalWarmTextures=new(StringComparer.Ordinal);
    readonly HashSet<string> regionalRequests=new(StringComparer.Ordinal);
    NoOoluthWeather.Climate? regionalPreparing;
    NoOoluthTerrain? regionalPreparedTerrain;
    public override void _ExitTree()
    {
        scenery?.FinishRequests();
        regionalRequests.Clear();
        regionalWarmTextures.Clear();
    }
    void QueueRegionalClimate(NoOoluthWeather.Climate next)
    {
        if(regionalPreparing!=null||pendingClimate!=null)
        {
            climateHint="Changement imminent : rejoignez un sol stable";
            hud.QueueRedraw();return;
        }
        regionalWarmTextures.Clear();regionalRequests.Clear();
        regionalPreparing=next;regionalPreparedTerrain=LoadClimateTerrain(next);scenery.Ecology.Announce(next);
        Vector2 span=GetViewportRect().Size/Mathf.Max(.55f,zoom);
        Rect2 nearby=new Rect2(Foot-span*.5f,span).Grow(650);
        var needed=regionalPreparedTerrain.Sectors.Where(s=>s.Bounds.Intersects(nearby))
            .SelectMany(NoOoluthScenery.Paths).Distinct().ToArray();
        foreach(string key in needed)
        {
            scenery.Preload(key);
            regionalRequests.Add(key);
        }
        climateHint="Préparation des surfaces voisines…";hud.QueueRedraw();
        GD.Print($"NOOOLUTH_REGIONAL_PREWARM_REQUEST {ClimateKey(next)} {needed.Length} ressources locales");
    }
    void PollRegionalPrewarm()
    {
        if(regionalPreparing is not {} next||regionalPreparedTerrain is not {} target)return;
        foreach(string key in regionalRequests.ToArray())
        {
            if(!scenery.TryForecastTexture(key,out var texture))continue;
            regionalWarmTextures[key]=texture;
            regionalRequests.Remove(key);
        }
        if(regionalRequests.Count!=0||(!CanExplore&&!((HotelActive||LabActive)&&BaseFree)&&!(CityActive&&cityPhase==CityPhase.Storm))||path.Count!=0)return;
        GD.Print($"NOOOLUTH_REGIONAL_PREWARM_READY {ClimateKey(next)} {regionalWarmTextures.Count} textures");
        regionalPreparing=null;regionalPreparedTerrain=null;
        pendingClimateTerrain=target;pendingClimate=next;
        if(ApplyClimate(next)){climateHint="État modifié · F8 pour la prochaine phase";hud.QueueRedraw();}
    }
}
