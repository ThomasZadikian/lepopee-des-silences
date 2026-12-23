using Godot;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;

public partial class CombatTraining : Control
{
    private static readonly string[] ScenarioNames = ["Mêlée", "À distance", "Magie", "Zone"];
    private readonly Dictionary<string, Texture2D> art = new();
    private readonly Dictionary<Guid, Rect2> hitBoxes = new();
    private readonly Dictionary<Guid, Sprite2D> sprites = new();
    private readonly Dictionary<Guid, Vector2> homes = new();
    private CombatTrainingModel model = null!;
    private Texture2D backdrop = null!;
    private Node2D stage = null!;
    private Button attack = null!, guard = null!, pass = null!;
    private readonly Dictionary<SideBattleRank, Button> ranks = new();
    private bool targetMode;
    private double inputDelay;
    private Tween? replay;
    private bool smoke;
    [Export] public bool IsClearing { get; set; }
    private MapAtmosphere? air;
    private MapAtmosphere.Body[] contacts = [];
    private bool automatic, reduced;
    private int step;
    private double wait = 1.4;


    public override void _Ready()
    {
        smoke = OS.GetCmdlineUserArgs().Contains("--training-smoke");
        var args = OS.GetCmdlineUserArgs();
        automatic = IsClearing && args.Contains("--clearing-intro-autoplay");
        reduced = args.Contains("--reduced-motion");
        if (IsClearing)
        {
            var grove = GD.Load<PackedScene>("res://ClairiereDecor.tscn").Instantiate<Node2D>();
            grove.GetNode<Node2D>("medicinales").Hide();
            grove.ZIndex = -1900;
            AddChild(grove);
            air = new MapAtmosphere(this,
                [new(new(970,544),new(460,74),-.31f,new Color(1,.7f,.36f,.09f))],
                [new(new(1510,98),new(420,60),-.54f,new Color(1,.69f,.32f,.11f))],
                12,-120,-50,20,reduced);
            var veil = new ColorRect { Color=Colors.Black, Size=new(1672,941), ZIndex=200,
                MouseFilter=MouseFilterEnum.Ignore };
            AddChild(veil);
            CreateTween().TweenProperty(veil,"modulate:a",0f,.42);
        }
        else backdrop = GD.Load<Texture2D>("res://assets/training/island-stage.svg");
        stage = new Node2D();
        AddChild(stage);
        var overlay = new TrainingOverlay(this) { MouseFilter = MouseFilterEnum.Ignore };
        overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(overlay);

        var header = new HBoxContainer { Position = new Vector2(30, 95) };
        AddChild(header);
        for (var i = 0; !IsClearing && i < ScenarioNames.Length; i++)
        {
            var scenario = CombatTrainingModel.Scenarios[i];
            header.AddChild(BuildButton(ScenarioNames[i], () => Reset(scenario)));
        }
        header.AddChild(BuildButton("Recommencer", () => Reset(model.Scenario)));
        header.AddChild(BuildButton("Retour au menu", Back));

        var commands = new HBoxContainer { Position = new Vector2(42, 849) };
        AddChild(commands);
        attack = BuildButton("Attaque [A]", () => { targetMode = !targetMode; Refresh(); });
        guard = BuildButton("Se protéger [G]", () => Commit(model.Guard));
        commands.AddChild(attack);
        commands.AddChild(guard);
        foreach (var rank in Enum.GetValues<SideBattleRank>())
        {
            var chosen = rank;
            var button = BuildButton($"Vers {RankName(rank)}", () => Commit(() => model.Move(chosen)));
            ranks.Add(rank, button);
            commands.AddChild(button);
        }
        pass = BuildButton("Passer [P]", () => Commit(model.Pass));
        commands.AddChild(pass);
        if (smoke)
        {
            try
            {
                CombatTrainingModel.Smoke();
                foreach (var scenario in CombatTrainingModel.Scenarios)
                {
                    Reset(scenario);
                    if (backdrop is null || sprites.Values.Any(s => s.Texture is null)
                        || hitBoxes.Count != model.Fighters.Count())
                        throw new Exception("Le décor ou une illustration n'a pas été chargé.");
                }
                GD.Print("INFINITE_WAY_TRAINING_SMOKE_OK");
                GetTree().Quit();
            }
            catch (Exception ex)
            {
                GD.PushError(ex.ToString());
                GetTree().Quit(1);
            }
            return;
        }
        Reset(IsClearing ? ClearingEncounter.Key : "melee");
        if (IsClearing && args.Contains("--clearing-intro-smoke"))
        {
            try { VerifyEncounter(); Back(); }
            catch (Exception ex) { GD.PushError(ex.ToString()); GetTree().Quit(1); }
        }
    }

    private static Button BuildButton(string text, Action action)
    {
        var btn = new Button { Text = text, CustomMinimumSize = new Vector2(138, 50) };
        NativeUi.StyleButton(btn);
        btn.AddThemeFontSizeOverride("font_size", 19);
        btn.Pressed += action;
        return btn;
    }

    private void Reset(string scenario)
    {
        replay?.Kill();
        replay = null;
        model = new CombatTrainingModel(scenario);
        targetMode = false;
        step = 0;
        wait = 1.4;
        inputDelay = 0;
        foreach (var old in sprites.Values) old.QueueFree();
        sprites.Clear();
        foreach (var fighter in model.Fighters)
        {
            var texture = SpriteArt(fighter);
            var sprite = new Sprite2D
            {
                Texture = texture,
                Centered = false,
                Scale = Vector2.One * Math.Min(190f / texture.GetWidth(), 224f / texture.GetHeight()),
            };
            stage.AddChild(sprite);
            sprites.Add(fighter.Id.Value, sprite);
        }
        Refresh();
    }

    private Texture2D SpriteArt(Combatant unit)
    {
        if (unit.SourceDefinitionKey == ClearingEncounter.Wolf)
            return GD.Load<Texture2D>("res://assets/clairiere/loup-figure.webp");
        var key = unit.SourceDefinitionKey.Split('.').Last();
        key = unit.Side == CombatantSide.Player
            ? key switch { "mina" => "mina", "elise" => "elise-canon", _ => "porteur" }
            : $"training-{key}";
        if (art.TryGetValue(key, out var texture)) return texture;
        texture = GD.Load<Texture2D>($"res://assets/training/{key}.webp");
        art.Add(key, texture);
        return texture;
    }

    private void Back()
    {
        if (ResourceLoader.Exists("res://MainMenu.tscn"))
            GetTree().ChangeSceneToFile("res://MainMenu.tscn");
        else
            GetTree().ChangeSceneToFile("res://Camp.tscn");
    }

    private void Commit(Func<bool> command)
    {
        if (inputDelay > 0 || replay != null) return;
        if (!command()) return;
        targetMode = false;
        inputDelay = .35;
        if (air == null || reduced || OS.GetCmdlineUserArgs().Contains("--clearing-intro-smoke"))
        {
            Refresh();
            return;
        }
        // Keep the previous frame until the canonical skill events have played.
        attack.Disabled = guard.Disabled = pass.Disabled = true;
        foreach (var button in ranks.Values) button.Disabled = true;
        foreach (var sprite in sprites.Values) sprite.Modulate = Colors.White;
        replay = CreateTween();
        foreach (var cue in model.LastEvents)
        {
            if (cue.SkillKey == null || !sprites.TryGetValue(cue.ActorId, out var actor)) continue;
            var at = actor.Position;
            var shift = new Vector2(0, 6);
            if (cue.TargetId is Guid target && target != cue.ActorId && homes.ContainsKey(target))
                shift = (homes[target] - homes[cue.ActorId]).LimitLength(130);
            replay.TweenProperty(actor, "position", at + shift, .24).SetTrans(Tween.TransitionType.Sine);
            foreach (var hit in cue.Impacts.Where(h => h.VitalityDelta > 0))
            {
                if (!sprites.TryGetValue(hit.CombatantId, out var victim)) continue;
                replay.TweenProperty(victim, "modulate", new Color(1.5f,.64f,.52f), .06);
                replay.TweenProperty(victim, "modulate", Colors.White, .12);
            }
            replay.TweenProperty(actor, "position", at, .26).SetTrans(Tween.TransitionType.Sine);
            replay.TweenInterval(.18);
        }
        replay.TweenCallback(Callable.From(() => { replay = null; Refresh(); }));
    }

    private void Refresh()
    {
        hitBoxes.Clear();
        homes.Clear();
        var living = model.Fighters.Where(x => !x.IsDefeated).ToArray();
        foreach (var dead in model.Fighters.Where(x => x.IsDefeated))
            sprites[dead.Id.Value].Visible = false;

        var active = model.PlayerTurn;
        var legal = model.AttackTargets.Select(x => x.Id.Value).ToHashSet();
        foreach (var group in living.GroupBy(x => (x.Side, model.Fight.RankOf(x))))
        {
            var row = group.ToArray();
            for (var i = 0; i < row.Length; i++)
            {
                var unit = row[i];
                var ally = unit.Side == CombatantSide.Player;
                var column = group.Key.Item2 switch { SideBattleRank.Front => 0, SideBattleRank.Middle => 1, _ => 2 };
                float lane = i - (row.Length - 1) / 2f;
                var at = new Vector2((ally ? 694 - 195 * column : 978 + 195 * column) + lane * 34,
                    665 + lane * 126);
                var sprite = sprites[unit.Id.Value];
                var size = sprite.Texture.GetSize() * sprite.Scale;
                var rect = new Rect2(at - new Vector2(size.X * .5f, size.Y), size);
                sprite.Position = rect.Position;
                homes.Add(unit.Id.Value, at);
                hitBoxes[unit.Id.Value] = rect;
                sprite.Modulate = targetMode && !legal.Contains(unit.Id.Value) && !ally
                    ? new Color(.6f, .6f, .7f) : Colors.White;
            }
        }
        if (air != null)
            contacts = new MapAtmosphere.Body[living.Length];
        attack.Text = targetMode ? "Annuler le choix" : "Attaque [A]";
        attack.Disabled = active is null || legal.Count == 0;
        guard.Disabled = pass.Disabled = active is null;
        var legalRanks = model.MoveTargets;
        foreach (var (rank, btn) in ranks) btn.Disabled = !legalRanks.Contains(rank);
        QueueRedraw();
        foreach (var child in GetChildren().OfType<TrainingOverlay>()) child.QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (smoke) return;
        if (air != null)
        {
            var i = 0;
            foreach (var (id, box) in hitBoxes)
                contacts[i++] = new(homes[id] + sprites[id].Position - box.Position, box.Size.X * .55f, 0);
            air.Update((float)delta, contacts);
        }
        inputDelay = Math.Max(0, inputDelay - delta);
        if (replay != null || !automatic || inputDelay > 0 || model.PlayerTurn == null || (wait -= delta) > 0) return;
        if (step++ == 0) guard.EmitSignal(Button.SignalName.Pressed);
        else if (!targetMode && !attack.Disabled) attack.EmitSignal(Button.SignalName.Pressed);
        else if (targetMode) _UnhandledInput(new InputEventKey { Pressed = true, Keycode = Key.Key1 });
        else pass.EmitSignal(Button.SignalName.Pressed);
        wait = targetMode ? .85 : 1.55;
    }

    private void VerifyEncounter()
    {
        if (model.Fight.Enemies.Single().SourceDefinitionKey != ClearingEncounter.Wolf ||
            sprites.Values.Any(s => s.Texture is null) || hitBoxes.Count != 2)
            throw new Exception("Distribution incorrecte dans la clairière.");
        var resumed = NativeRunCheckpoint.Decode(NativeRunCheckpoint.Encode(model.Session));
        if (resumed.RequireActiveTacticalCombat().Id != model.Fight.Id)
            throw new Exception("La rencontre du loup ne se recharge pas.");
        void Press(Button button)
        {
            if (button.Disabled) throw new Exception("Commande indisponible : " + button.Text);
            button.EmitSignal(Button.SignalName.Pressed);
            inputDelay = 0;
        }
        Press(ranks[SideBattleRank.Middle]);
        if (model.Fight.RankOf(model.Fight.Allies.Single()) != SideBattleRank.Middle)
            throw new Exception("Le changement de rang n’a pas été appliqué.");
        Press(pass);
        Reset(ClearingEncounter.Key);
        Press(guard);
        if (!model.LastEvents.Any(e => e.SkillKey == TacticalBasicGuard.Key))
            throw new Exception("Garde absente.");
        for (int i = 0; i < 20 && model.PlayerTurn != null; i++)
        {
            Press(attack);
            if (!targetMode) throw new Exception("Le ciblage ne s’ouvre pas.");
            _UnhandledInput(new InputEventKey { Pressed = true, Keycode = Key.Key1 });
            if (targetMode || !model.LastEvents.Any(e => e.SkillKey == TacticalBasicAttack.Key))
                throw new Exception("La cible n’a pas reçu l’attaque.");
            inputDelay = 0;
        }
        if (model.Fight.Status == CombatStatus.Active || !attack.Disabled || !pass.Disabled)
            throw new Exception("La rencontre ne se termine pas.");
        GD.Print($"CLEARING_DUEL_OK scene={GetType().Name} status={model.Fight.Status} round={model.Fight.RoundNumber}");
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (smoke) return;
        if (e is InputEventKey { Pressed: true, Echo: false } key)
        {
            if (key.Keycode == Key.Escape)
            {
                if (targetMode) { targetMode = false; Refresh(); }
                else Back();
                return;
            }
            if (key.PhysicalKeycode == Key.A && !attack.Disabled)
            {
                targetMode = !targetMode;
                Refresh();
            }
            if (key.PhysicalKeycode == Key.G) Commit(model.Guard);
            if (key.PhysicalKeycode == Key.P) Commit(model.Pass);
            var targets = model.AttackTargets.ToArray();
            if (targetMode && key.Keycode is >= Key.Key1 and <= Key.Key3)
            {
                var n = (int)key.Keycode - (int)Key.Key1;
                if (n < targets.Length) Commit(() => model.Attack(targets[n].Id.Value));
            }
        }

        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } && targetMode)
        {
            var point = GetLocalMousePosition();
            var target = model.AttackTargets.LastOrDefault(x => hitBoxes.TryGetValue(x.Id.Value, out var hit) && hit.HasPoint(point));
            if (target is not null) Commit(() => model.Attack(target.Id.Value));
        }
    }

    public override void _Draw()
    {
        if (smoke || backdrop is null) return;
        DrawTextureRect(backdrop, new Rect2(Vector2.Zero, new Vector2(1672, 941)), false);
        DrawRect(new Rect2(Vector2.Zero, new Vector2(1672, 941)), new Color(.07f, .055f, .10f, .23f));
    }

    private static string RankName(SideBattleRank rank) => rank switch
    {
        SideBattleRank.Front => "l’avant",
        SideBattleRank.Middle => "le milieu",
        _ => "l’arrière",
    };

    private sealed partial class TrainingOverlay(CombatTraining scene) : Control
    {
        private Font Font => ThemeDB.FallbackFont;
        private void Text(string s, Vector2 at, int size = 20, Color? color = null) =>
            DrawString(Font, at, s, HorizontalAlignment.Left, -1, size, color ?? NativeUi.Text);

        public override void _Draw()
        {
            if (scene.model is not { } m) return;
            NativeUi.DrawPanel(this, new Rect2(30, 30, 460, 55));
            Text(scene.IsClearing ? "LA CLAIRIÈRE" : "ATELIER DE COMBAT · JEU NATIF", new Vector2(52, 66), 24, NativeUi.Gold);

            var actor = m.PlayerTurn;
            var status = m.Fight.Status switch
            {
                CombatStatus.Completed => scene.IsClearing ? "Victoire" : "Entraînement réussi",
                CombatStatus.Failed => "Groupe vaincu",
                _ when scene.targetMode => "Choisissez une cible · clic ou 1 à 3",
                _ => $"{actor?.DisplayName ?? "Adversaire"}  ·  Tour {m.Fight.RoundNumber}",
            };
            NativeUi.DrawPanel(this, new Rect2(610, 30, 452, 60));
            Text(status, new Vector2(632, 68), 24, NativeUi.Gold);

            var legal = m.AttackTargets.Select(x => x.Id.Value).ToHashSet();
            foreach (var unit in m.Fighters.Where(x => !x.IsDefeated))
            {
                var home = scene.homes[unit.Id.Value];
                var box = scene.hitBoxes[unit.Id.Value];
                var chosen = scene.targetMode && legal.Contains(unit.Id.Value);
                var active = ReferenceEquals(actor, unit);
                if (active || chosen)
                    DrawArc(home + new Vector2(0, 2), 34, 0, MathF.Tau, 38,
                        chosen ? new Color(1f, .39f, .33f, .9f) : NativeUi.Gold, 3f, true);
                var at = new Vector2(home.X - 89, box.Position.Y - 38);
                NativeUi.DrawPanel(this, new Rect2(at, new Vector2(178, 36)), .81f);
                var title = unit.DisplayName;
                DrawString(Font, at + new Vector2(6, 16), title, HorizontalAlignment.Center, 166, 15, active ? NativeUi.Gold : NativeUi.Text);
                var bar = new Rect2(at + new Vector2(8, 24), new Vector2(162, 5));
                DrawRect(bar, new Color(.21f, .09f, .12f));
                DrawRect(new Rect2(bar.Position, bar.Size * new Vector2(Mathf.Clamp(unit.CurrentVitality / (float)unit.MaxVitality, 0, 1), 1)),
                    new Color(.80f, .28f, .29f));
                if (unit.Guard > 0)
                    DrawRect(new Rect2(bar.Position - new Vector2(0, 2), new Vector2(bar.Size.X * Mathf.Clamp(unit.Guard / (float)unit.MaxVitality, 0, 1), 2)), NativeUi.Gold);
            }
            NativeUi.DrawPanel(this, new Rect2(40, 750, 660, 83), .78f);
            var lines = m.Messages.TakeLast(3).ToArray();
            for (var i = 0; i < lines.Length; i++)
                DrawString(Font, new Vector2(53, 774 + i * 22), lines[i], HorizontalAlignment.Left, 630, 17, NativeUi.Text);
        }
    }
}
