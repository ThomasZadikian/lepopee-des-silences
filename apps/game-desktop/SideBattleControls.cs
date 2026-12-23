using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats.Tactical;
using Order = SideBattleSession.Order;

public partial class SideBattle
{
    private sealed record Choice(Order Order, Guid[] Targets, IReadOnlyCollection<TacticalTargetPreviewDto>? Previews);
    private Choice? selection;
    private readonly List<Button> buttons = [];
    private int page;
    private string heading = "";
    private void Pick(Order order, IEnumerable<Guid> targets, IReadOnlyCollection<TacticalTargetPreviewDto>? preview, string title)
    {
        if (!targets.Any()) return;
        selection = new(order, targets.ToArray(), preview); hint = title; panel = "target"; Controls();
    }
    private void Attack()
    {
        if (Active?.BasicAttack is not { } attack || attack.UnavailableReason != null) return;
        Pick(new(TacticalBasicAttack.Key, Active.Combatant.Id), attack.LegalTargetIds, attack.TargetPreviews, "Attaque");
    }
    private void Choose(Guid id)
    {
        if (selection is not { } s || !s.Targets.Contains(id)) return;
        var order = s.Order with { Target = id };
        if (s.Previews?.FirstOrDefault(p => p.TargetId == id)?.VitalitySacrifice is > 0 and var cost)
        {
            selection = s with { Order = order with { Confirm = true } };
            hint = $"Sacrifier {cost} PV ?"; panel = "confirm"; Controls(); return;
        }
        Submit(order);
    }
    private void Browse(string key)
    {
        selection = null; hint = ""; panel = key; page = 0; Controls();
    }
    private Button Btn(string label, Action action, float x, float y, float width, string? reason = null)
    {
        var b = new Button
        {
            Text = label,
            Position = new(x, y),
            Size = new(width, 46),
            Disabled = reason != null,
            TooltipText = reason ?? (label.Length * 10 > width ? label : ""),
            ClipText = true,
            MouseDefaultCursorShape = CursorShape.PointingHand,
            ZIndex = 50
        };
        b.AddThemeFontSizeOverride("font_size", 17);
        b.AddThemeColorOverride("font_color", ink);
        foreach (var state in new[] { "normal", "hover", "focus", "pressed", "disabled" })
        {
            var on = state is "hover" or "focus" or "pressed";
            var style = new StyleBoxFlat { BgColor = on ? new("42314b") : new("1c1729"), BorderColor = on ? gold : new("806344") };
            style.SetBorderWidthAll(1); style.SetCornerRadiusAll(4); b.AddThemeStyleboxOverride(state, style);
        }
        b.Pressed += () => { if (!busy && !b.IsQueuedForDeletion()) action(); };
        buttons.Add(b); AddChild(b); return b;
    }
    private void Controls()
    {
        foreach (var b in buttons) { b.Hide(); b.QueueFree(); }
        buttons.Clear();
        if (phase is "opening" or "turn") { Btn("Passer  ·  Échap", Next, 1450, 856, 185); return; }
        if (phase == "action") return;
        if (panel is "journal" or "meter" or "inspect" or "menu")
        {
            Btn("Retour", () => Browse(""), 1080, 675, 150);
            if (panel == "menu" && spatial == null)
            {
                Btn("Recommencer", () => Reset(preset), 675, 416, 322);
                Btn("Retour au titre", Finish, 675, 480, 322);
                if (!IsClearing)
                {
                    int i = 0;
                    foreach (var (key, name) in new[]{("melee","Mêlée"),("ranged","À distance"),("magic","Magie"),
                        ("area","Zone"),("grand-mannequin","Grand mannequin"),("talent-rafale","Rafale"),
                        ("talent-bond","Bond"),("talent-interposition","Interposition")})
                    {
                        Btn(name, () => Reset(key), 456 + 190 * (i % 4), 562 + 54 * (i / 4), 181);
                        i++;
                    }
                }
            }
            else
            {
                if (page > 0) Btn("Précédent", () => { page--; Controls(); }, 440, 675, 158);
                if (Report().Length > (page + 1) * 10) Btn("Suivant", () => { page++; Controls(); }, 610, 675, 136);
            }
            return;
        }
        if (Ended)
        {
            Btn("Bilan des dégâts", () => Browse("meter"), 618, 566, 205);
            Btn("Continuer   →", Finish, 840, 566, 205); return;
        }
        Btn(spatial == null ? "Menu" : "Journal", () => Browse(spatial == null ? "menu" : "journal"), 1518, 37, 120);
        Btn("Dégâts", () => Browse("meter"), 1340, 708, 130);
        Btn("Journal", () => Browse("journal"), 1482, 708, 150);
        if (Active is not { } a) return;
        var id = a.Combatant.Id;
        var options = new List<(string Label, Action Act, string? Reason)>();
        void Add(string text, Action act, string? reason = null) => options.Add((text, act, reason));
        void Cast(CombatantSkillRuntimeDto skill, string? register = null)
        {
            var order = new Order(skill.Key, id, Register: register);
            if (skill.TargetingType == "Self") Submit(order with { Target = id });
            else Pick(order, skill.LegalTargetIds ?? [], skill.TargetPreviews, skill.DisplayName);
        }
        heading = a.Combatant.DisplayName;
        switch (panel)
        {
            case "target":
                heading = hint + "   ·   Choisis une cible";
                foreach (var t in selection!.Targets)
                {
                    var p = selection.Previews?.FirstOrDefault(v => v.TargetId == t);
                    var name = roster.First(u => u.Combatant.Id == t).Combatant.DisplayName;
                    var preview = p == null ? "" : $"  ·  {p.Amount} PV";
                    var warning = p?.RedirectedToName is { } redirect ? "Vers " + redirect : preview;
                    Add(name + warning, () => Choose(t));
                }
                break;
            case "confirm": heading = hint; Add("Confirmer", () => Submit(selection!.Order)); break;
            case "register":
                heading = "Choisis un registre";
                var spell = a.Combatant.Skills.Single(s => s.Key == hint);
                foreach (var r in spell.RegisterChoices!) Add(r, () => Cast(spell, r));
                break;
            case "move":
            case "mobile":
                heading = panel == "move" ? "Déplacement   ·   une action" : "Garde mobile";
                foreach (var r in panel == "move" ? a.LegalMoveRanks ?? [] : view.CounterGuard!.MobileRanks!)
                    Add(Rank(r), () => Submit(new(panel == "move" ? "move" : "counter", id, Rank: r)));
                break;
            case "items":
                if (spatial != null) { heading = "Objets indisponibles ici"; break; }
                heading = view.UsableBattleItems.Count == 0 ? "Aucun objet utilisable" : "Objets";
                foreach (var item in view.UsableBattleItems)
                    Add($"{item.DisplayName} ×{item.Quantity}", () =>
                    {
                        var order = new Order("item", id, Item: item.ItemId);
                        if (item.TargetingType is "Self" or "AllAllies") Submit(order with { Target = item.LegalTargetIds!.First() });
                        else Pick(order, item.LegalTargetIds ?? [], item.TargetPreviews, item.DisplayName);
                    }, item.UnavailableReason ??
                        (item.LegalTargetIds?.Count > 0 ? null : "Aucune cible"));
                break;
            case "skills":
                foreach (var s in a.Combatant.Skills.Where(s => !TacticalBasicAttack.IsAnyBasicKey(s.Key)
                    && s.Key is not ("skill.basic.guard" or "action.basic.guard")))
                {
                    var cd = a.SkillCooldowns.GetValueOrDefault(s.Key);
                    Add(s.DisplayName + (cd > 0 ? $" · {cd} t." : $" · {s.EffectiveManaCost ?? s.ManaCost} PM"), () =>
                    {
                        if (s.RegisterChoices?.Count > 0) { panel = "register"; page = 0; hint = s.Key; Controls(); }
                        else Cast(s);
                    }, s.UnavailableReason ?? (cd > 0 ? "Recharge" : s.LegalTargetIds?.Count > 0 ? null : "Aucune cible"));
                }
                if (spatial == null && view.CounterGuard is { } c && c.PorteurId == id)
                    Add("Contre-garde", () =>
                    {
                        if (c.MobileRanks?.Count > 0) Browse("mobile");
                        else if (c.DesignationTargets?.Count > 0) Pick(new("counter", id), c.DesignationTargets, null, "Protection");
                        else Submit(new("counter", id));
                    }, c.Available ? null : c.UnavailableReason ?? "Indisponible");
                heading = options.Count == 0 ? "Aucune technique apprise" : "Techniques";
                break;
            default:
                Add("Attaque", Attack, a.BasicAttack?.LegalTargetIds.Count > 0 ? null : "Hors de portée");
                Add("Garde", () => Submit(new(TacticalBasicGuard.Key, id, id)), a.BasicGuard?.UnavailableReason);
                Add("Techniques  ›", () => Browse("skills"));
                Add("Objets  ›", () => Browse("items"));
                Add("Se déplacer", () => Browse("move"), a.LegalMoveRanks?.Count > 0 ? null : "Aucun rang");
                if (view.CanFlee) Add("Fuir", () => Submit(new("flee", id)));
                Add("Attendre", () => Submit(new("pass", id)));
                break;
        }
        if (panel != "")
        {
            if (options.Count > 3)
            {
                var total = options.Count;
                options = options.Skip(page * 3).Take(3).ToList();
                Add("Suite", () => { page = (page + 1) % ((total + 2) / 3); Controls(); });
            }
            Add("Retour", () => Browse(""));
        }
        var width = Math.Min(245, 810f / options.Count);
        for (int i = 0; i < options.Count; i++)
        {
            var o = options[i];
            var b = Btn(o.Label, o.Act, 836 - width * options.Count / 2 + i * width + 2, 739, width - 4, o.Reason);
            if (panel == "skills" && o.Reason == null)
                foreach (var s in a.Combatant.Skills.Where(s => o.Label.StartsWith(s.DisplayName)))
                    b.TooltipText = view.SkillDescriptions?.GetValueOrDefault(s.Key) ?? s.DisplayName;
        }
    }
    public override void _UnhandledInput(InputEvent e)
    {
        if (busy || phase == "action") return;
        if (e is InputEventKey { Pressed: true, Echo: false } k)
        {
            if (k.Keycode == Key.Escape)
            {
                if (duration > 0) Next();
                else Browse(panel == "" && !Ended ? (spatial == null ? "menu" : "journal") : "");
                return;
            }
            if (duration > 0 || Ended) return;
            if (panel == "target" && k.Keycode is >= Key.Key1 and <= Key.Key9)
            {
                var i = (int)k.Keycode - (int)Key.Key1;
                if (i < selection!.Targets.Length) Choose(selection.Targets[i]);
            }
            if (panel != "") return;
            var index = k.Keycode switch { Key.A => 0, Key.G => 1, Key.T => 2, Key.O => 3, Key.D => 4, Key.P => buttons.Count - 4, _ => -1 };
            if (index >= 0 && index + 3 < buttons.Count && !buttons[index + 3].Disabled) buttons[index + 3].EmitSignal(Button.SignalName.Pressed);
        }
        if (e is InputEventMouseButton { Pressed: true } m && phase == "ready")
        {
            if (m.ButtonIndex == MouseButton.Right) { Browse(""); return; }
            if (m.ButtonIndex != MouseButton.Left || panel is not ("" or "target")) return;
            var id = frames.LastOrDefault(x => x.Value.Bounds.HasPoint(GetLocalMousePosition())).Key;
            if (id == Guid.Empty) return;
            if (selection != null) Choose(id);
            else { inspecting = id; Browse("inspect"); }
        }
    }
}
