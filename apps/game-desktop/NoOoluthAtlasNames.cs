using Godot;

// Names and calligraphic anchor positions are presentation metadata only.
// Stable IDs, world projection, progress and the fog mask remain unchanged.
internal static class NoOoluthAtlasNames
{
    internal static readonly Font Calligraphy=GD.Load<Font>("res://assets/notebook/Cormorant-Garamond-BoldItalic.ttf");
    internal readonly record struct Anchor(string Id,Vector2 Uv,float Angle);
    internal static readonly Anchor[] Regions=[
        new("crags",new(.32f,.11f),-.045f),
        new("marsh",new(.17f,.36f),-.075f),
        new("massif",new(.54f,.40f),-.025f),
        new("red",new(.83f,.30f),.055f),
        new("city",new(.54f,.70f),0),
        new("canopy",new(.23f,.84f),-.055f),
        new("roots",new(.79f,.84f),.035f)
    ];

    // Authored place names already used in dialogues, shelters and quests.
    // Technical tile prefixes (G4, T4, I3, ...) are not diegetic place names.
    internal static string Local(string id,string raw)=>id switch
    {
        "canopy-4"=>"Premier toit",
        "marsh"=>"Les Berges",
        "crags-3"=>"Dos blanc",
        "t1"=>"La Fourche",
        "t2"=>"Les Lanternes",
        "t4"=>"Les Vannes",
        "t5"=>"Le Vent rouge",
        "red-2"=>"Les Membranes",
        "t8"=>"Les Pilotis",
        "roots-3"=>"Les Terrasses",
        "roots-2"=>"Arches des racines",
        "massif-3"=>"Flanc est",
        "city"=>"La Capitale",
        _=>raw.Contains(" · ",StringComparison.Ordinal)?raw.Split(" · ",2,StringSplitOptions.None)[1]:raw
    };
}
