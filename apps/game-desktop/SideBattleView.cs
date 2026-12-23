using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Unit = Leds.GameEngine.Application.Combats.Dtos.TacticalCombatantRuntimeDto;

public partial class SideBattle
{
    private Font serif = null!;
    private static readonly Color ink = new("fff1d7"), gold = new("ffe098"), edge = new("a48155"), surface = new("141122f3"), muted = new("d7c6ba"), red = new("f6a190");
    private void Box(float x, float y, float w, float h, Color? c = null)
    {
        var rect = new Rect2(x, y, w, h);
        DrawRect(rect, c ?? surface); DrawRect(rect, new Color(edge, .8f), false, 1, true);
        DrawRect(rect.Grow(-4), new Color(edge, .23f), false, 1, true);
    }
    private void LabelAt(string text, float x, float y, int size, Color? color = null, float width = -1, bool center = false, bool title = false)
    {
        var f = title ? serif : ThemeDB.FallbackFont;
        if (width > 0 && text.Length > 10)
        {
            var measured = f.GetStringSize(text, fontSize: size).X;
            if (measured > width)
            {
                size = Math.Max(13, (int)(size * width / measured));
                if (f.GetStringSize(text, fontSize: size).X > width)
                {
                    int low = 0, high = text.Length;
                    while (low + 1 < high)
                    {
                        int middle = (low + high) / 2;
                        if (f.GetStringSize(text[..middle] + "…", fontSize: size).X <= width) low = middle;
                        else high = middle;
                    }
                    text = text[..low] + "…";
                }
            }
        }
        var align = center ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        DrawStringOutline(f, new(x, y), text, align, width, size, 3, new(0, 0, 0, .7f));
        DrawString(f, new(x, y), text, align, width, size, color ?? ink);
    }
    private void Center(string s, float y, int size, Color? c = null, bool title = true) => LabelAt(s, 0, y, size, c, 1672, true, title);
    private void FadeBand(float y, float height)
    {
        for (int i = 0; i < 120; i++)
        {
            float a = Math.Min(1, Math.Min(i, 119 - i) / 30f);
            DrawRect(new(356 + i * 8, y, 8, height), new(.06f, .04f, .1f, .93f * a));
            DrawRect(new(356 + i * 8, y, 8, 1), new Color(gold, a));
            DrawRect(new(356 + i * 8, y + height, 8, 1), new Color(gold, a));
        }
    }
    private void Portrait(Guid id, Rect2 r)
    {
        var s = seats.FirstOrDefault(x => x.Id == id);
        if (s == null) return;
        string fig = s.Figure switch { "mane-canon" => "mane", "elise-canon" => "elise", _ => s.Figure };
        var t = fig == "wolf" ? Tex("clairiere/loup-portrait.webp") : s.Ally && fig != "john" ? Tex("hero-portraits/" + fig + "-face.webp") : Tex(Art(s.Figure));
        var size = t.GetSize(); var side = Math.Min(size.X, size.Y);
        DrawRect(r, new("29202f"));
        DrawTextureRectRegion(t, r, new Rect2((size.X - side) / 2, 0, side, side));
        DrawRect(r, edge, false, 1, true);
    }
    private Vector2 Offset(Guid id)
    {
        if (reduced || phase != "action" || cue == null || !frames.TryGetValue(cue.ActorId, out var actor)) return Vector2.Zero;
        var t = elapsed / duration;
        if (cue.Kind == "Move" && id == cue.ActorId && cue.Rank != null)
        {
            var moved = seats.Select(s => s.Id == id ? s with { Rank = cue.Rank == "front" ? 0 : cue.Rank == "middle" ? 1 : 2 } : s).ToArray();
            return (BattleProjection.Project(moved, Canvas)[id].Foot - actor.Foot) * Mathf.SmoothStep(0, 1, t);
        }
        var dir = actor.Foot.X < 836 ? 1 : -1;
        if (id == cue.ActorId && cue.TargetId is Guid target && frames.TryGetValue(target, out var goal))
        {
            var k = Mathf.SmoothStep(.12f, .44f, t) * (1 - Mathf.SmoothStep(.53f, .91f, t));
            if (target == id) return new(0, 6 * k);
            var delta = goal.Foot - actor.Foot;
            if (cue.Visual is "bow" or "magic" or "staff" or "crossbow" or "grimoire") return delta.LimitLength(18) * k;
            return (delta - delta.LimitLength((actor.Bounds.Size.X + goal.Bounds.Size.X) * .39f)) * k - new Vector2(0, MathF.Sin(k * MathF.PI) * 16);
        }
        if (t is > .44f and < .7f && cue.Impacts.Any(h => h.CombatantId == id && h.VitalityDelta > 0))
            return new(dir * 14 * MathF.Sin((t - .44f) * MathF.PI / .26f), 0);
        return Vector2.Zero;
    }
    private void Figures()
    {
        foreach (var s in seats.OrderBy(x => frames[x.Id].Foot.Y).OrderBy(x => cue?.ActorId == x.Id))
        {
            var rect = frames[s.Id].Bounds; rect.Position += Offset(s.Id);
            var art = Tex(Art(s.Figure == "majordome" && cue?.ActorId == s.Id && cue.Visual == "butler-bow" ?
                "majordome-reverence" : s.Figure));
            if (life[s.Id] <= 0 && !s.Ally) continue;
            if (s.Figure == "tome-ouvert")
            {
                DrawTextureRect(Tex("palier/tome/pupitre.png"), rect, false);
                if (cue?.ActorId == s.Id && phase == "action" && !reduced)
                    art = Tex(elapsed < duration * .44f ? "palier/tome/feuillet.png" : "palier/tome/tourne.png");
            }
            if (air == null)
            {
                DrawSetTransform(frames[s.Id].Foot + Offset(s.Id), 0, new(1, .24f));
                DrawCircle(Vector2.Zero, rect.Size.X * .38f, new(0, 0, 0, .4f));
                DrawSetTransform(Vector2.Zero);
            }
            var target = selection?.Targets.Contains(s.Id) == true;
            var color = s.Ally ? new Color("81ffbb") : new Color("ff7557");
            var pulse = reduced ? 1 : .76f + .24f * MathF.Sin(elapsed * 6);
            if (target || view.ActiveCombatantId == s.Id && phase == "ready")
            {
                var at = frames[s.Id].Foot;
                DrawSetTransform(at, 0, new(1, .32f));
                DrawArc(Vector2.Zero, 49, 0, Mathf.Tau, 60, target ? color : gold, 2, true);
                DrawSetTransform(Vector2.Zero);
                if (target) for (int j = 0; j < 12; j++)
                {
                    var r = rect; r.Position += Vector2.Right.Rotated(j * Mathf.Tau / 12) * 4;
                    DrawTextureRect(art, r, false, new Color(color * 2, .24f * pulse));
                }
            }
            var tint = life[s.Id] <= 0 ? new Color(.44f, .42f, .5f, .5f) : Colors.White;
            if (hit && elapsed < .7f && cue?.Impacts.Any(h => h.CombatantId == s.Id && h.VitalityDelta > 0) == true) tint = new(1.7f, .73f, .6f);
            DrawTextureRect(art, rect, false, tint);
        }
    }
    private void Bars(Unit unit, float x, float y, float width, bool ally)
    {
        var c = unit.Combatant;
        void Bar(string label, float top, int value, int max, Color color)
        {
            LabelAt(label, x, top + 5, 14, muted);
            var w = width - 145;
            DrawRect(new(x + 36, top - 5, w, 8), new("393141"));
            DrawRect(new(x + 36, top - 5, w * Math.Clamp((float)value / Math.Max(max, 1), 0, 1), 8), color);
            LabelAt($"{value} / {max}", x + width - 100, top + 5, 15, ink, 96, true);
        }
        Bar("PV", y, life[c.Id], c.MaxVitality, new(ally ? "97cfad" : "df817b"));
        if (ally) Bar("PM", y + 23, c.Mana, c.MaxMana, new("88aade"));
        var text = string.Join("    ", c.StatusEffects.Select(s => s.DisplayName + (s.TicksRemaining != null ? $" · {s.TicksRemaining}" : "")));
        if (c.Guard > 0) text = $"Garde {c.Guard}   " + text;
        if (text != "") LabelAt(text, x, y + (ally ? 49 : 25), 15, gold, width);
    }
    private readonly Dictionary<Guid, Rect2> labels = [];
    // fighterFramePlacement.ts: minimize overlap before distance. Never reposition a unit.
    private void LayoutLabels()
    {
        labels.Clear();
        var blocked = frames.Values.Select(f => f.Bounds).ToList();
        blocked.Add(new(495, 0, 682, 125));
        blocked.Add(new(1308, 595, 355, 210));
        blocked.Add(new(414, 674, 844, 125));
        foreach (var enemy in view.Enemies.OrderBy(u => frames[u.Combatant.Id].Bounds.Position.Y))
        {
            var c = enemy.Combatant;
            if (c.CurrentVitality == 0) continue;
            var frame = frames[c.Id];
            float height = c.Guard > 0 || c.StatusEffects.Count > 0 ? 100 : 75;
            var goal = new Vector2(frame.Foot.X - 137, frame.Bounds.Position.Y - height - 14);
            var xs = new HashSet<float> { goal.X, 8, 1390 };
            var ys = new HashSet<float> { goal.Y, 102, 795 - height };
            foreach (var r in blocked)
                foreach (int pad in new[] { 0, 6 })
                {
                    xs.Add(r.Position.X - 274 - pad); xs.Add(r.End.X + pad);
                    ys.Add(r.Position.Y - height - pad); ys.Add(r.End.Y + pad);
                }
            var best = new Rect2(goal, new(274, height));
            float overlap = float.MaxValue, score = float.MaxValue;
            foreach (var x in xs) foreach (var y in ys)
            {
                var rect = new Rect2(Math.Clamp(x, 8, 1390), Math.Clamp(y, 102, 795 - height), 274, height);
                float area = 0, near = 0;
                foreach (var r in blocked)
                {
                    area += rect.Intersection(r).Area;
                    near += rect.Intersection(r.Grow(6)).Area;
                }
                var cost = goal.DistanceTo(rect.Position) + 2 * near / height;
                if (area < overlap || area == overlap && cost < score)
                { best = rect; overlap = area; score = cost; }
                if (area == 0 && cost == 0) break;
            }
            blocked.Add(best); labels[c.Id] = best;
        }
    }
    private void Hud()
    {
        LabelAt("LE TOME DES SILENCES", 37, 42, 13, gold);
        LabelAt(IsClearing ? "La Clairière" : roomName, 36, 84, 38, ink, -1, false, true);
        var order = view.InitiativeOrder.Where(id => life.GetValueOrDefault(id) > 0).ToArray();
        var start = 836 - order.Length * 34;
        for (int i = 0; i < order.Length; i++)
        {
            var id = order[i]; var r = new Rect2(start + i * 68, 26, 58, 58);
            Portrait(id, r);
            if (id == (cue?.ActorId ?? view.ActiveCombatantId)) DrawRect(r.Grow(3), gold, false, 2);
        }
        Center($"TOUR  {view.RoundNumber}", 112, 15, gold, false);
        foreach (var seal in view.SentinelSeals ?? [])
        {
            foreach (var u in view.Allies.Where(a => seal.Ranks.Contains(a.Rank)))
            {
                var point = frames[u.Combatant.Id].Foot;
                DrawArc(point, 68, 0, Mathf.Tau, 48, red, 3, true);
                LabelAt("Sceau", point.X - 52, point.Y + 42, 17, red, 104, true);
            }
        }
        if (phase == "action" && cue != null)
        {
            FadeBand(136, 82);
            Center(cue.ActorName.ToUpperInvariant(), 164, 15, gold, false);
            Center(ActionName(cue), 204, 36);
            if (frames.TryGetValue(cue.ActorId, out var source))
            {
                var dest = frames.GetValueOrDefault(cue.TargetId ?? cue.ActorId) ?? source;
                if (cue.Impacts.Count <= 1)
                    paint.Draw(this, elapsed, source.Bounds.GetCenter() + Offset(cue.ActorId), dest.Bounds.GetCenter(), dest.Bounds.Size.Y, reduced);
                else foreach (var id in cue.Impacts.Select(h => h.CombatantId).Distinct())
                    if (frames.TryGetValue(id, out var victim))
                        paint.Draw(this, elapsed, source.Bounds.GetCenter() + Offset(cue.ActorId), victim.Bounds.GetCenter(), victim.Bounds.Size.Y, reduced);
                if (cue.Options?.Count > 0 && !hit)
                    Center(string.Join("   ·   ", cue.Options), 247, 16, muted, false);
                foreach (var id in cue.ThreatenedTargetIds ?? [])
                    if (frames.TryGetValue(id, out var threatened)) DrawArc(threatened.Foot, 61, 0, Mathf.Tau, 48, red, 2, true);
                foreach (var hero in cue.HeroicCues ?? [])
                    if (frames.TryGetValue(hero.TargetId, out var mark))
                        LabelAt("✦  Talent héroïque", mark.Foot.X - 120, mark.Foot.Y + 39, 19, gold, 240, true);

            }
            if (hit) foreach (var impact in cue.Impacts)
            {
                if (!frames.TryGetValue(impact.CombatantId, out var f)) continue;
                LabelAt(Readout(impact), f.Foot.X - 210, f.Bounds.Position.Y - 15 - (reduced ? 0 : elapsed * 32), 29,
                    impact.VitalityDelta > 0 ? red : gold, 420, true);
            }
            return;
        }
        DrawRect(new(0, 815, 1672, 126), new("120f1efb")); DrawLine(new(0, 815), new(1672, 815), edge);
        float x = 0, w = 1672f / view.Allies.Count;
        foreach (var ally in view.Allies)
        {
            var c = ally.Combatant;
            if (c.Id == view.ActiveCombatantId) DrawLine(new(x, 816), new(x + w, 816), gold, 3);
            Portrait(c.Id, new(x + 18, 830, 94, 94));
            LabelAt(c.DisplayName, x + 130, 850, 26, gold, w - 234, false, true);
            LabelAt(Rank(ally.Rank), x + w - 100, 849, 16, muted);
            Bars(ally, x + 130, 876, w - 155, true);
            LabelAt($"Charge  {c.Charge:0}", x + w - 145, 925, 15, gold);
            x += w;
        }
        foreach (var enemy in view.Enemies)
        {
            var c = enemy.Combatant;
            if (!labels.TryGetValue(c.Id, out var box)) continue;
            var f = frames[c.Id];
            if (Math.Abs(f.Foot.X - box.GetCenter().X) > 12)
                DrawLine(new(box.GetCenter().X, box.End.Y), new(f.Foot.X, f.Bounds.Position.Y), edge, 1, true);
            Box(box.Position.X, box.Position.Y, 274, box.Size.Y);
            LabelAt(c.DisplayName, box.Position.X + 14, box.Position.Y + 29, 23, ink, 246, true, true);
            Bars(enemy, box.Position.X + 14, box.Position.Y + 51, 246, false);
        }
        Box(414, 674, 844, 125);
        LabelAt(panel == "" ? "À TOI DE JOUER" : "COMBAT", 434, 698, 13, gold);
        LabelAt(heading, 434, 728, 26, ink, 803, false, true);
        if (panel == "" && hint != "") Center(hint, 657, 19, gold, false);
        if (journal.Count > 0)
        {
            Box(1320, 606, 330, 94);
            int i = 0;
            foreach (var line in journal.TakeLast(3)) LabelAt(line, 1332, 632 + 25 * i++, 14, ink, 306);
        }
    }
    private string[] Report()
    {
        if (panel == "journal") return journal.AsEnumerable().Reverse().ToArray();
        if (panel == "meter") return view.DamageMeter?.Entries.Select(e =>
            $"{e.SourceName}   ·   {e.SkillName}      {e.Normal + e.Critical + e.Periodic} dégâts     {e.Guard} absorbés     {e.CriticalHits} crit.").ToArray() ?? [];
        if (panel != "inspect") return [];
        var u = roster.Single(u => u.Combatant.Id == inspecting);
        var c = u.Combatant;
        var lines = new List<string> { c.DisplayName + "   ·   " + Rank(u.Rank) + "   " + c.Rarity, $"PV {c.CurrentVitality}/{c.MaxVitality}     Garde {c.Guard}     Charge {c.Charge}" };
        lines.AddRange(c.StatusEffects.Select(e => $"{e.DisplayName}   ×{e.Stacks}   {e.TicksRemaining}"));
        if (u.CanInspect || view.Allies.Contains(u) || (spatial == null && !IsClearing && c.EnemyTalents != null))
        {
            lines.Add($"Attaque {c.AttackPower}    Défense {c.Defense}    Vitesse {c.Speed}    Magie {c.MagicAttack}    Talents {u.TalentPoints}");
            lines.AddRange(c.Skills.Select(s => $"{s.DisplayName}    {s.ManaCost} PM     {s.ChargeCost} charge    {s.EmotionalRegister}"));
            if (c.EnemyTalents is { } tree)
            {
                lines.Add($"{tree.BranchName}    {tree.BranchRank}/{tree.BranchSize}");
                foreach (var t in tree.Talents)
                {
                    lines.Add(t.Name);
                    var line = "";
                    foreach (var word in t.Detail.Split(' '))
                    {
                        if ((line + word).Length > 72) { lines.Add(line); line = ""; }
                        line += word + " ";
                    }
                    if (line != "") lines.Add(line);
                }
            }
            lines.AddRange(c.IncomingAffinities.Select(a => $"{a.IncomingRegister}   ×{a.EffectiveMultiplier:0.##}"));
        }
        else lines.Add("Une analyse est nécessaire pour en apprendre davantage.");
        return lines.ToArray();
    }
    public override void _Draw()
    {
        if (view == null || smoke) return;
        if (!IsClearing) DrawTextureRect(Tex(backdrop), new(Vector2.Zero, Canvas), false);
        Figures();
        if (phase is "opening" or "turn" or "verdict")
        {
            DrawRect(new(Vector2.Zero, Canvas), new(0.03f, .02f, .08f, .55f));
            if (phase == "opening")
            {
                DrawTextureRect(Tex("transitions/silences.webp"), new(Vector2.Zero, Canvas), false, new(1, 1, 1, .65f));
                FadeBand(375, 175); Center(IsClearing ? "LA CLAIRIÈRE" : roomName.ToUpperInvariant(), 430, 18, gold, false);
                var featured = seats.FirstOrDefault(u => u.Boss) ?? seats.First(u => !u.Ally);
                var enemy = view.Enemies.First(u => u.Combatant.Id == featured.Id).Combatant;
                Center(enemy.DisplayName, 505, enemy.DisplayName.Length > 25 ? 46 : 60);
                var rarity = enemy.Rarity?.ToLowerInvariant() switch
                { "uncommon" => "Inhabituel", "rare" => "Rare", "epic" => "Épique", "legendary" => "Légendaire", "chromatic" => "Chromatique", _ => "" };
                if (rarity != "") Center(rarity, 543, 18, gold, false);
            }
            else if (phase == "turn")
            {
                float slide = reduced ? 0 : 80 * (1 - Mathf.SmoothStep(0, .27f, elapsed));
                FadeBand(380, 180); Portrait(cue!.ActorId, new(560 - slide, 396, 145, 145));
                LabelAt(cue.ActorName, 744 + slide, 451, 24, gold);
                LabelAt(view.Allies.Any(u => u.Combatant.Id == cue.ActorId) ? "À toi de jouer" : "Tour de " + cue.ActorName, 744 + slide, 512, 48, ink, -1, false, true);
            }
            else
            {
                FadeBand(302, 350); Center("◇", 370, 42, gold, false); Center("FIN DU COMBAT", 418, 18, gold, false);
                Center(view.Status switch { "Completed" => "Victoire", "Escaped" => "Fuite réussie", _ => "Défaite" }, 512, 89);
            }
        }
        else Hud();
        if (panel is "journal" or "meter" or "inspect" or "menu")
        {
            DrawRect(new(Vector2.Zero, Canvas), new(.04f, .02f, .08f, .77f));
            Box(405, 182, 862, 570);
            Center(panel switch { "journal" => "Journal de combat", "meter" => "Bilan des dégâts", "inspect" => "Dossier", _ => "Combat" }, 252, 44, gold);
            var lines = Report();
            int j = 0;
            foreach (var line in lines.Skip(page * 10).Take(10)) LabelAt(line, 448, 307 + j++ * 35, 18, ink, 775);
            if (lines.Length == 0 && panel != "menu") Center("Aucune donnée pour ce tour", 415, 26);
        }
    }
}
