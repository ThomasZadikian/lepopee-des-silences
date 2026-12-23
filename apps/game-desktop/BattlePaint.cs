using Godot;
using System.Text.Json;
using Leds.GameEngine.Application.Combats.Dtos;

internal sealed class BattlePaint
{
    private record Layer(string File, string Anchor, string Phase, int[] Cell, int Columns, int Frames,
        float Fps, float[] Pivot, float WidthInHeights, int? ContactFrame);
    private record Variant(string VariantName, string[] Layers);
    private readonly Dictionary<string, Layer> modules = [];
    private readonly Dictionary<string, Variant[]> skills = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<(Layer Data, Texture2D Image)> active = [];
    internal void Load()
    {
        using var doc = JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://assets/combat-fx/manifest.json"));
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        foreach (var m in doc.RootElement.GetProperty("modules").EnumerateObject())
            modules[m.Name] = m.Value.Deserialize<Layer>(options)!;
        foreach (var a in doc.RootElement.GetProperty("actions").EnumerateArray())
            if (a.GetProperty("skillKey").GetString() is string key)
                skills[key] = a.GetProperty("variants").EnumerateArray().Select(v => new Variant(
                    v.GetProperty("variant").GetString()!, v.GetProperty("layers").Deserialize<string[]>()!)).ToArray();
    }
    internal void Prepare(TacticalCombatEventDto e, Func<string, Texture2D> texture)
    {
        active.Clear();
        if (e.Impacts.Count > 0 && e.Impacts.All(i => i.Missed || i.Dodged || i.Effectiveness == "Immune" || i.VitalityCapacityOnly)) return;
        var key = e.SkillKey == "skill.wolf.bite" ? "action.basic.attack" : e.SkillKey;
        if (key == null || !skills.TryGetValue(key, out var styles)) return;
        var style = e.SkillKey == "skill.wolf.bite" ? "claw" : e.Visual == "grimoire" ? "book" : e.Visual;
        var v = styles.FirstOrDefault(x => x.VariantName == style) ?? styles.FirstOrDefault();
        if (v == null) return;
        var layers = v.Layers.AsEnumerable();
        if (e.Impacts.Any(i => i.GuardAbsorbed > 0)) layers = layers.Append("catch");
        foreach (var id in layers)
            if (modules.TryGetValue(id, out var m)) active.Add((m, texture("combat-fx/" + m.File)));
    }
    internal void Draw(CanvasItem canvas, float time, Vector2 from, Vector2 to, float height, bool still)
    {
        foreach (var (m, image) in active)
        {
            var start = m.Phase switch { "cast" => 0f, "travel" => .15f, _ => .537f - (m.ContactFrame ?? 0) / m.Fps };
            int i = still ? m.ContactFrame ?? m.Frames / 2 : (int)MathF.Floor((time - start) * m.Fps);
            if (i < 0 || i >= m.Frames) continue;
            var at = m.Anchor switch
            {
                "source" or "shoulder" => from,
                "stage" => new Vector2(836, 460),
                "path" or "segment" => from.Lerp(to, Math.Clamp((time - .15f) / .387f, 0, 1)),
                "feet" => to + new Vector2(0, height * .5f),
                _ => to
            };
            var cell = new Vector2(m.Cell[0], m.Cell[1]);
            var size = cell * (m.WidthInHeights * height / cell.X);
            var dst = new Rect2(at - size * new Vector2(m.Pivot[0], m.Pivot[1]), size);
            canvas.DrawTextureRectRegion(image, dst, new Rect2(cell * new Vector2(i % m.Columns, i / m.Columns), cell));
        }
    }
}
