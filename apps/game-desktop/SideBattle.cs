using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Domain.Common;
using Unit = Leds.GameEngine.Application.Combats.Dtos.TacticalCombatantRuntimeDto;
using Order = SideBattleSession.Order;

public partial class SideBattle : Control
{
    [Export] public bool IsClearing { get; set; }
    [Signal] public delegate void FinishedEventHandler(string result);
    private IBattleSession session = null!;
    private SpatialBattleSession? spatial;
    private string backdrop = "training/island-stage.svg";
    private string roomName = "Île · Atelier de combat";

    internal void Bind(SpatialBattleSession battle, string title, bool landing)
    {
        if (IsInsideTree() || IsClearing) throw new InvalidOperationException("Configurer le combat avant son entrée en scène.");
        spatial = battle; roomName = title;
        backdrop = landing ? "palace/palier-painted.webp" : "palace/hall-painted.webp";
    }
    private TacticalCombatRuntimeDto view = null!;
    private Unit[] roster = [];
    private BattleProjection.Seat[] seats = [];
    private Dictionary<Guid, BattleProjection.Frame> frames = [];
    private readonly Dictionary<string, Texture2D> textures = [];
    private readonly Queue<TacticalCombatEventDto> queue = new();
    private readonly List<string> journal = [];
    private readonly Dictionary<Guid, int> life = [];
    private MapAtmosphere? air;
    private MapAtmosphere.Body[] bodies = [];
    private readonly BattlePaint paint = new();
    private TacticalCombatEventDto? cue;
    private float elapsed, duration, autoWait;
    private string preset = "", phase = "", panel = "", hint = "";
    private bool automatic, reduced, busy, smoke, hit;
    private Guid inspecting;
    private (Guid Battle, int Round, Guid Actor) announced;
    private Unit? Active => roster.FirstOrDefault(u => u.Combatant.Id == view.ActiveCombatantId);
    private bool Ended => view.Status != "Active";
    private Vector2 Canvas => new(1672, 941);
    private Texture2D Tex(string file)
    {
        if (!textures.TryGetValue(file, out var texture))
            textures[file] = texture = GD.Load<Texture2D>("res://assets/" + file)
                ?? throw new InvalidDataException(file);
        return texture;
    }
    private static string Art(string figure) => figure switch
    {
        "wolf" => "clairiere/loup-figure.webp",
        "tome-ouvert" => "palier/tome/face.png",
        _ when ResourceLoader.Exists("res://assets/training/" + figure + ".webp") => "training/" + figure + ".webp",
        _ => "combat-illustre/art/" + figure + ".webp"
    };
    public override void _Ready()
    {
        try
        {
            var args = OS.GetCmdlineUserArgs();
            reduced = args.Contains("--reduced-motion");
            smoke = args.Contains("--clearing-intro-smoke") || args.Contains("--training-smoke");
            automatic = args.Contains("--clearing-intro-autoplay") || args.Contains("--battle-autoplay");
            serif = GD.Load<Font>("res://assets/notebook/Cormorant-Bold.ttf");
            if (IsClearing)
            {
                var grove = GD.Load<PackedScene>("res://ClairiereDecor.tscn").Instantiate<Node2D>();
                grove.GetNode<Node2D>("medicinales").Hide();
                grove.ZIndex = -1900;
                AddChild(grove);
                air = new MapAtmosphere(this, [new(new(970, 544), new(460, 74), -.31f, new Color(1, .7f, .36f, .09f))],
                    [new(new(1510, 98), new(420, 60), -.54f, new Color(1, .69f, .32f, .11f))], 12, -120, -50, 20, reduced);
            }
            else Tex(backdrop);
            paint.Load();
            Reset(IsClearing ? ClearingEncounter.Key : args.FirstOrDefault(v => v.StartsWith("--battle-preset="))?.Split('=')[1] ?? "melee");
            if (smoke) Verify();
        }
        catch (Exception e) { GD.PushError(e.ToString()); GetTree().Quit(1); }
    }

    private void Reset(string key)
    {
        preset = key;
        session = (IBattleSession?)spatial ?? SideBattleSession.Start(key);
        queue.Clear(); journal.Clear(); life.Clear();
        cue = null; panel = hint = ""; selection = null; page = 0;
        Sync();
        // Opening AI activations have already been committed. Rewind only their displayed damage.
        foreach (var e in session.Opening.Reverse())
            foreach (var h in e.Impacts) if (life.ContainsKey(h.CombatantId)) life[h.CombatantId] += h.VitalityDelta;
        Enqueue(session.Opening);
        var extra = seats.Any(s => s.Figure == "tome-ouvert") ? 1.2f : seats.Any(s => s.Boss) ? 2.7f :
            view.Enemies.Max(e => e.Combatant.Rarity?.ToLowerInvariant() switch
            { "chromatic" => 1.9f, "legendary" => 1.7f, "epic" => 1f, "rare" => .4f, "uncommon" => .16f, _ => 0 });
        Phase("opening", reduced ? .58f : 1.2f + extra);
    }
    private void Sync()
    {
        view = session.View;
        roster = [.. view.Allies, .. view.Enemies];
        seats = [.. view.Allies.Select(u => BattleProjection.From(u, true)), .. view.Enemies.Select(u => BattleProjection.From(u, false))];
        frames = BattleProjection.Project(seats, Canvas);
        LayoutLabels();
        bodies = new MapAtmosphere.Body[seats.Length];
        foreach (var s in seats) Tex(Art(s.Figure));
        foreach (var u in roster) life[u.Combatant.Id] = u.Combatant.CurrentVitality;
    }
    private void Phase(string name, float length)
    {
        phase = name; elapsed = 0; duration = length; hit = false; autoWait = 1.42f;
        Controls(); QueueRedraw();
    }
    private void Enqueue(IEnumerable<TacticalCombatEventDto> events)
    {
        foreach (var e in events) queue.Enqueue(e);
    }
    private void Next()
    {
        if (queue.TryDequeue(out cue))
        {
            if (cue.Kind == "Turn") { Phase("turn", reduced ? .2f : 2f); return; }
            paint.Prepare(cue, Tex);
            Phase("action", reduced ? .38f : cue.Kind == "Move" ? .42f : 1.22f);
            return;
        }
        Sync();
        if (!Ended && Active is { } actor && announced != (view.Id, view.RoundNumber, actor.Combatant.Id))
        {
            announced = (view.Id, view.RoundNumber, actor.Combatant.Id);
            cue = TacticalCombatEventDto.Turn(actor.Combatant.Id, actor.Combatant.DisplayName);
            Phase("turn", reduced ? .2f : 2f);
            return;
        }
        Phase(Ended ? "verdict" : "ready", 0);
    }
    private void Contact()
    {
        if (hit || cue == null) return;
        hit = true;
        var action = ActionName(cue);
        if (cue.Impacts.Count == 0) journal.Add($"{cue.ActorName} · {action}");
        foreach (var h in cue.Impacts)
        {
            if (life.ContainsKey(h.CombatantId)) life[h.CombatantId] = Math.Max(0, life[h.CombatantId] - h.VitalityDelta);
            journal.Add($"{cue.ActorName} · {action}   {Readout(h)}");
        }
    }
    private static string ActionName(TacticalCombatEventDto e) => e.SkillName ?? (e.Kind switch
    { "Move" => "Déplacement · " + Rank(e.Rank), "Tick" => "Effet périodique", "Item" => "Objet", _ => "Fin du tour" });
    private static string Rank(string? key) => key switch { "front" => "Avant", "middle" => "Milieu", "back" => "Arrière", _ => "" };
    private static string Readout(TacticalImpactDto h) => h.Dodged ? "Esquive" : h.Missed ? "Raté" : h.Effectiveness == "Immune" ? "Immunisé" :
        h.GuardGranted > 0 ? $"+{h.GuardGranted} garde" : (h.VitalityDelta == 0 ? "" : $"{-h.VitalityDelta:+0;-0} PV")
        + (h.GuardAbsorbed > 0 ? $"  ·  {h.GuardAbsorbed} absorbés" : "")
        + string.Join(" ", h.AppliedEffects?.Select(x => " " + x.Name) ?? []);
    private async void Submit(Order order)
    {
        if (busy || phase != "ready" || Ended) return;
        busy = true;
        try
        {
            var result = await session.Send(order);
            if (!IsInsideTree()) return;
            Enqueue(result.Events);
            if (result.Events.Count == 0) journal.Add($"{Active?.Combatant.DisplayName} · Fin du tour");
            panel = hint = ""; selection = null; page = 0; Next();
        }
        catch (Exception e) when (e is ConflictException or DomainException)
        {
            if (!IsInsideTree()) return;
            Sync();
            hint = e.Message; panel = ""; selection = null; Phase(Ended ? "verdict" : "ready", 0);
        }
        catch (OperationCanceledException) { if (IsInsideTree()) QueueFree(); }
        catch (Exception e) { GD.PushError(e.ToString()); automatic = false; if (IsInsideTree()) { hint = "Commande interrompue"; Controls(); } }
        finally { busy = false; }
    }
    public override void _Process(double delta)
    {
        if (smoke || view == null) return;
        var dt = (float)delta;
        elapsed += dt;
        if (phase == "action" && elapsed >= duration * .44f) Contact();
        if (duration > 0 && elapsed >= duration) Next();
        if (phase == "ready" && automatic && !busy && (autoWait -= dt) <= 0 && Active is { } actor)
        {
            if (selection != null) { Choose(selection.Targets.First()); }
            else if (view.RoundNumber == 1 && journal.Count < 2) Submit(new(TacticalBasicGuard.Key, actor.Combatant.Id, actor.Combatant.Id));
            else if (actor.BasicAttack?.LegalTargetIds.Count > 0) { Attack(); autoWait = .9f; }
            else Submit(new("pass", actor.Combatant.Id));
        }
        if (air != null)
        {
            for (int i = 0; i < seats.Length; i++)
            {
                var id = seats[i].Id;
                bodies[i] = new(frames[id].Foot + Offset(id), life[id] > 0 ? frames[id].Bounds.Size.X * .54f : 0, 0);
            }
            air.Update(dt, bodies);
        }
        QueueRedraw();
    }
    private void Finish()
    {
        if (phase == "verdict") EmitSignal(SignalName.Finished, view.Status);
        if (spatial == null && IsInsideTree() && GetTree().CurrentScene == this) GetTree().ChangeSceneToFile(NativeProfile.MenuScene);
    }
}
