using Godot;

public partial class NoOoluth
{
    // Visual masks extend the painted surface without becoming support,
    // a flood obstacle or an aquatic habitat. The six actual terrain
    // resolutions, not a fixture, supply these polygons.
    static void VerifyVisualWeatherMasks(Dictionary<string,NoOoluthTerrain> all)
    {
        foreach(var (state,terrain) in all)
        {
            foreach(var sector in terrain.Sectors)
                foreach(var polygon in sector.VisualWater.Skip(sector.Water.Length))
                {
                    if(polygon.Length<3||polygon.Any(p=>p.X<0||p.Y<0||p.X>sector.Size.X||p.Y>sector.Size.Y))
                        throw new InvalidOperationException($"Masque d'eau visuel hors plaque {state}/{sector.Id}");
                }
            var t1=terrain.PlayableById["t1"];
            var city=terrain.PlayableById["city"];
            var d3=terrain.PlayableById["marsh-3"];
            var h2=terrain.PlayableById["city-annex"];
            CheckClimate(t1.VisualWater.Length==t1.Water.Length+2&&city.VisualWater.Length==city.Water.Length+2
                &&d3.VisualWater.Length==d3.Water.Length+1&&h2.VisualWater.Length==h2.Water.Length+1,
                $"Plans d'eau visuels perdus {state}");
        }
        var dry=all["dry"].PlayableById["basin"];
        var pool=dry.Origin+new Vector2(1580,516);
        CheckClimate(dry.Water.Length==0&&dry.VisualWater.Length==1&&!dry.ContainsWater(pool)
            &&Geometry2D.IsPointInPolygon(pool-dry.Origin,dry.VisualWater[0]),
            "Poche d'eau peinte de sécheresse absente ou devenue physique.");
        GD.Print("NOOOLUTH_VISUAL_WATER_OK six climats, poche résiduelle non physique.");
    }
}
