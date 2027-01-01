using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Unit = Leds.GameEngine.Application.Combats.Dtos.TacticalCombatantRuntimeDto;

// rankBoard.ts, formation.ts, fighterVisualScale.ts at 85f0aa28.
// Preserve ground coordinates independently of the size of the HUD.
internal static class BattleProjection
{
    internal enum FloorProfile { Historical, PrologueUnderground }

    internal record Seat(Guid Id, bool Ally, string Figure, int Rank, int Slot, bool Dead, bool Boss);
    internal record Frame(Vector2 Foot, Rect2 Bounds);
    internal static Seat From(Unit u, bool ally)
    {
        var c = u.Combatant;
        var key = c.SourceDefinitionKey;
        string figure = Names.GetValueOrDefault(c.SourceKey) ?? Names.GetValueOrDefault(key)
            ?? (key == ClearingEncounter.Wolf ? "wolf" : ally ? "porteur" : throw new InvalidDataException(key));
        return new(c.Id, ally, figure, u.Rank switch { "back" => 2, "middle" => 1, _ => 0 }, u.Slot,
            c.CurrentVitality == 0, c.Archetype.Equals("Boss", StringComparison.OrdinalIgnoreCase) || figure is "grand-mannequin" or "himlit" or "tome-ouvert" or "imperatrice-vipere");
    }
    private static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["story.mina.dream.eye"] = "dream-eye",
        ["intro.fantome-guerres"]="fantome-guerres",["intro.allie-tombe"]="allie-tombe",["intro.porcelaire"]="porcelaire", ["intro.mue"]="mue", ["intro.lithophage"]="lithophage",
        ["intro.veilleur"] = "prologue-veilleur",
        ["intro.particule"] = "prologue-particule",
        ["noooluth.guette-vase"]="guette-vase",
        ["intro.salamandre"] = "prologue-salamandre",
        ["character.player.self"] = "porteur",
        ["player.self"] = "porteur",
        ["archetype.porteur"] = "porteur",
        ["character.thomas"] = "thomas",
        ["character.mane"] = "mane-canon",
        ["character.mina"] = "mina",
        ["summon.mina.earth-golem"]="mina-earth-golem",
        ["character.elise"] = "elise-canon",
        ["character.john"] = "john",
        ["canon.enemy.veilleur-tapis"] = "veilleur-tapis",
        ["canon.enemy.majordome"] = "majordome",
        ["canon.enemy.porteur-plateau"] = "porteur-plateau",
        ["canon.enemy.sentinelle-seuil"] = "sentinelle-seuil",
        ["canon.enemy.oeil-du-visionnaire"] = "oeil-du-visionnaire",
        ["canon.enemy.homoncule"] = "homoncule",
        ["canon.enemy.enfant-argile"] = "enfant-argile",
        ["canon.enemy.echo-colere"] = "echo-colere",
        ["canon.enemy.imperatrice-vipere"] = "imperatrice-vipere",
        ["canon.enemy.himlit"] = "himlit",
        ["canon.enemy.himlit.weakened"] = "himlit",
        ["boss.final.himlit"] = "himlit",
        ["canon.enemy.echo-politesse"] = "echo-politesse",
        ["canon.enemy.copiste-aveugle"] = "copiste-aveugle",
        ["canon.enemy.page-inachevee"] = "page-inachevee",
        ["boss.tome-ouvert"] = "tome-ouvert",
        ["developer.enemy.grand-mannequin"] = "grand-mannequin",
        ["developer.enemy.training-dummy"] = "training-dummy",
        ["developer.enemy.training-warden"] = "training-warden",
        ["developer.enemy.rare-training-dummy"] = "training-dummy",
        ["developer.training.instructor"] = "training-instructor",
        ["developer.training.archer"] = "training-archer",
        ["developer.training.mage"] = "training-mage",
        ["developer.training.rank-1"] = "training-rank-1",
        ["developer.training.rank-2"] = "training-rank-2",
        ["developer.training.rank-3"] = "training-rank-3",
        ["developer.training.sweep"] = "training-sweep",
        ["developer.training.sword"] = "training-sword",
        ["developer.training.claw"] = "training-claw",
        ["developer.training.fist"] = "training-fist",
    };
    // Art height/aspect and the fallback footprint, both used by the web camera fit.
    private static readonly Dictionary<string, (double H, double A, double Base, double Ratio)> Art = new()
    {
        ["fantome-guerres"]=(2.05,1.30,1.85,1.3),["allie-tombe"]=(1.58,.81,1.31,.81),
        ["porcelaire"]=(.90,1.68,.78,1.55), ["mue"]=(.98,1.62,.87,1.5), ["lithophage"]=(1.03,1.60,.91,1.55),
        ["dream-eye"] = (1.84,.83,1.52,1),
        ["prologue-veilleur"] = (1.58,.78,1.3,1),
        ["prologue-particule"] = (1.05,1.1,.95,1),
        ["guette-vase"] = (1.7,2.02,1.58,1.84),
        ["prologue-salamandre"] = (2.05,1.76,1.65,1.8),
        ["porteur"] = (1.6, 0.983367983368, 1.2, 1.18584070796),
        ["mina-earth-golem"]=(2.18,.92,1.90,.92),
        ["mina"] = (1.31, 0.859243697479, 1.01, 0.91875),
        ["thomas"] = (1.67, 0.93487394958, 1.23, 0.771535580524),
        ["mane-canon"] = (1.56, 0.809430255403, 1.17, 0.961904761905),
        ["majordome"] = (1.72, 0.642398286938, 1.27, 0.654109589041),
        ["sentinelle-seuil"] = (2.01, 0.942857142857, 1.46, 1.00757575758),
        ["porteur-plateau"] = (1.29, 0.847826086957, 1.12, 1.01581027668),
        ["himlit"] = (1.85, 0.946153846154, 1.4, 0.729824561404),
        ["veilleur-tapis"] = (1.53, 0.967213114754, 1.43, 1.28086419753),
        ["veilleur-lanterne"] = (1.53, 0.975308641975, 1.43, 1.28086419753),
        ["majordome-reverence"] = (1.48, 0.88, 1.104, 1.03804347826),
        ["copiste-aveugle"] = (1.34, 1.06300813008, 1.34, 1.01392111369),
        ["page-inachevee"] = (0.94, 0.596715328467, 0.94, 0.630136986301),
        ["echo-politesse"] = (1.86, 0.688442211055, 1.86, 0.959016393443),
        ["elise-canon"] = (1.65, 0.954022988506, 1.1373, 0.762331838565),
        ["john"] = (1.58, 1, 1.0098, 1.06060606061),
        ["oeil-du-visionnaire"] = (1.18, 0.829971181556, 1.19, 1.25714285714),
        ["homoncule"] = (1.43, 0.933139534884, 1.2, 0.885245901639),
        ["enfant-argile"] = (1.06, 0.808306709265, 0.95, 0.865497076023),
        ["echo-colere"] = (1.65, 0.899456521739, 1.27, 0.956349206349),
        ["imperatrice-vipere"] = (1.96, 0.799465240642, 1.67, 1.19243986254),
        ["grand-mannequin"] = (2.1, 1, 1.69, 0.791836734694),
        ["training-dummy"] = (1.45, 0.702290076336, 1.15, 0.666666666667),
        ["training-warden"] = (1.72, 0.7075, 1.31, 1),
        ["training-instructor"] = (1.49, 1.29190207156, 1.104, 1.03804347826),
        ["training-archer"] = (1.28, 0.824858757062, 1.104, 1.03804347826),
        ["training-mage"] = (1.36, 0.715630885122, 1.104, 1.03804347826),
        ["training-rank-1"] = (1.22, 0.877589453861, 1.104, 1.03804347826),
        ["training-rank-2"] = (1.22, 1.20903954802, 1.104, 1.03804347826),
        ["training-rank-3"] = (1.22, 0.964218455744, 1.104, 1.03804347826),
        ["training-sweep"] = (1.39, 1.6384180791, 1.104, 1.03804347826),
        ["training-sword"] = (1.31, 1.22787193974, 1.104, 1.03804347826),
        ["training-claw"] = (1.27, 1.08097928437, 1.104, 1.03804347826),
        ["training-fist"] = (1.34, 0.745762711864, 1.104, 1.03804347826),
        ["tome-ouvert"] = (3.264, 1 / 1.28, 3.264, 1 / 1.28),
        ["wolf"] = (1.34, 1.5, 1.104, 1.91 / 1.84)
    };
    private static readonly double[][] Rows = [[], [520], [427, 607], [410, 511, 612], [399, 472, 545, 618]];
    private static readonly int[] Solo = [544, 591, 510, 485], Enemy = [554, 473, 526], Shift = [0, -32, 12];
    static double Axis(int rank, double y, bool ally)
    {
        var column = 2 - rank;
        var x = 270 + column * 168.5 - (y - 372) * (.42 - .16 * column) - 55 - rank * 16;
        return ally ? x : 1600 - x;
    }
    static (double X, double Y) Place(Seat[] all, Seat u)
    {
        if (u.Dead) return (Axis(u.Rank, 570 - u.Slot * 22, u.Ally) + (u.Ally ? -35 : 35), 570 - u.Slot * 22);
        var stagger = !u.Ally && all.Count(s => !s.Ally) >= 3 && !u.Boss;
        var row = all.Where(s => s.Ally == u.Ally && s.Rank == u.Rank && !s.Dead)
            .OrderByDescending(s => s.Slot).ThenBy(s => s.Id).ToArray();
        int n = row.Length, boss = Array.FindIndex(row, s => s.Boss);
        if (!u.Ally && n == 3 && boss >= 0) (row[boss], row[1]) = (row[1], row[boss]);
        var i = Array.IndexOf(row, u);
        var solo = u.Ally && u.Slot < 4 ? Solo[u.Slot] : stagger ? Enemy[u.Rank] : 520;
        double y = (n == 1 ? solo : n > 4 ? 399 + 219.0 * i / (n - 1) : !u.Ally && n == 2 ? (i == 0 ? 411 : 602)
            : !u.Ally && n == 3 ? (i == 0 ? 392 : i == 1 ? 505 : 615) : Rows[n][i]) - 32;
        var shift = Math.Clamp(i - (n - 1) * .5, -1.5, 1.5) * (u.Ally ? -55 : 62) + (stagger && n == 1 ? Shift[u.Rank] : 0);
        return (Axis(u.Rank, y, u.Ally) + shift, y);
    }
    static (double X, double Z) Ground(double x, double y)
    {
        const double aspect = 16d / 9;
        var d = Math.Sqrt(14.8 * 14.8 + 625);
        double sin = 14.8 / d, cos = 25 / d, v = 12.45 / aspect / d, s = (y / 450 - 1) * v;
        var z = (s * (d + 1.15 * sin) - 1.15 * cos) / (sin + s * cos);
        var a = (x / 800 - 1) * (d + 1.15 * sin - z * cos) * v * aspect;
        var p = Math.Min(Math.Abs(a), 6) + Math.Max(0, Math.Abs(a) - 6) * .7;
        return (Math.CopySign(p > 8.5 ? 8.5 - .65 * (Math.Exp(-(p - 8.5) / .65) - 1) : p, a), z);
    }
    internal static Dictionary<Guid, Frame> Project(Seat[] all, Vector2 size, float stageScale=1,
        FloorProfile floor=FloorProfile.Historical)
    {
        bool wide = all.Count(s => !s.Ally) >= 3 && all.Any(s => s.Boss);
        double y = wide ? 18.3 : 14.8, z = wide ? 27 : 25, d = Math.Sqrt(y * y + z * z), sin = y / d, cos = z / d;
        double aspect = (double)size.X / size.Y, v = Math.Max(5.65, 12.45 / aspect);
        foreach (var u in all)
        {
            var a = Art[u.Figure];
            var edge = Math.Abs(Ground(Axis(2, 586, u.Ally) + (u.Ally ? -83 : 93), 586).X);
            var depth = d - (1.5 * Math.Max(a.H, a.Base) - 1.2) * sin - Ground(800, 635).Z * cos;
            v = Math.Max(v, d * (edge + .75 * Math.Max(a.H * a.A, a.Base * a.Ratio)) / (depth * aspect * .92));
        }
        var frames = new Dictionary<Guid, Frame>();
        foreach (var u in all)
        {
            var point = Place(all, u);
            var g = Ground(point.X, point.Y);
            Vector2 Screen(double x, double h)
            {
                var k = size.Y * d / (2 * v * (d - (h - 1.2) * sin - g.Z * cos));
                return size / 2 + new Vector2((float)(k * x), (float)(k * (g.Z * sin - (h - 1.2) * cos)));
            }
            var art = Art[u.Figure];
            var height = art.H * 1.5;
            var foot = Screen(g.X, .05);
            var mid = Screen(g.X, (height + .05) / 2);
            var w = 2 * (Screen(g.X + height * art.A / 2, (height + .05) / 2).X - mid.X);
            var top = Screen(g.X, height).Y;
            if (u.Figure == "wolf") { w = 190 * size.Y / 941; top = foot.Y - w / 1.5f; }
            frames[u.Id] = new(foot, new Rect2(mid.X - w / 2, top, w, foot.Y - top));
        }
        // Approved wider visual arena. This is projection only: all ranks,
        // reach rules, gameplay events, background and camera art stay intact.
        if(stageScale>1)
        {
            stageScale=Mathf.Clamp(stageScale,1,1.5f);
            float figure=1/Mathf.Sqrt(stageScale),spread=1+.64f*(stageScale-1);
            foreach(var pair in frames)
            {
                var f=pair.Value;float dx=f.Foot.X-size.X*.5f;
                if(Mathf.Abs(dx)>1)spread=Mathf.Min(spread,(size.X*.5f-72-f.Bounds.Size.X*figure*.5f)/Mathf.Abs(dx));
            }
            spread=Mathf.Max(1,spread);
            foreach(var id in frames.Keys.ToArray())
            {
                var f=frames[id];var foot=new Vector2(size.X*.5f+(f.Foot.X-size.X*.5f)*spread,size.Y*.553f+(f.Foot.Y-size.Y*.553f)*(1+.3f*(stageScale-1)));
                frames[id]=new(foot,new Rect2(foot+(f.Bounds.Position-f.Foot)*figure,f.Bounds.Size*figure));
            }
        }
        if (floor == FloorProfile.PrologueUnderground)
            foreach (var id in frames.Keys.ToArray())
                frames[id] = OnUndergroundSlab(frames[id], size);
        return frames;
    }

    private static Frame OnUndergroundSlab(Frame frame, Vector2 size)
    {
        // The painting is fitted 1:1 to the logical canvas. Its pilasters, rubble
        // and rear stair occupy the old high anchors. Remap the depth band into
        // the foreground slab and leave their visible bases and the HUD alone.
        // Translate both bounds and foot without resizing any figure.
        var foot = new Vector2(
            size.X * Mathf.Clamp(.5f + .90f * (frame.Foot.X / size.X - .5f), .125f, .875f),
            size.Y * Mathf.Clamp(.502f + .64f * (frame.Foot.Y / size.Y - .385f), .485f, .739f));
        return new(foot, new Rect2(frame.Bounds.Position + (foot - frame.Foot), frame.Bounds.Size));
    }
}
