using Godot;
using System.Text.Json;

public partial class TempleScene : Node2D
{
    enum Target { None, Inscription, Door, Pause, End }
    readonly record struct Mark(string Id, string Glyph, string Caption);
    static readonly int[] Rows = [0, 1, 2, 4, 3];
    static readonly string[] HeroKeys = ["porteur", "mina", "thomas", "mane"];
    const float FollowScale = 1.48f, DoorSeconds = 1.15f, TravelSpeed = 230, TextRate = 47;

    readonly Queue<Vector2> _path = new();
    readonly List<Vector2> _trail = [];
    readonly List<Sprite2D> _heroes = [];
    readonly List<Mark> _marks = [];
    readonly List<Button> _choices = [];
    Node2D _world = null!;
    CampGrid _closed = null!, _opened = null!;
    CampGrid Grid => _state.Open ? _opened : _closed;
    TemplePuzzle _state = null!;
    Vector2 _extent, _viewportSize, _player, _start, _inscription, _threshold, _exit;
    Rect2 _slateHit, _doorHit;
    Polygon2D _westLeaf = null!, _eastLeaf = null!;
    ShaderMaterial _light = null!, _leftStone = null!, _rightStone = null!;
    PicturalCharacterLight _characterLight=null!;
    Control _gui = null!;
    Panel _dialog = null!;
    Label _speaker = null!, _line = null!, _detail = null!, _objective = null!;
    Button _slateBubble = null!, _doorBubble = null!, _contextAction = null!, _notebookButton = null!, _artsButton = null!;
    ExplorerNotebook _notebook = null!;
    HBoxContainer _answers = null!;
    Target _pending, _panel;
    string _sentence = "";
    float _elapsed, _zoom = 1f, _fromZoom = 1f, _changedAt = -1f, _doorAge = DoorSeconds, _letterTime, _steps;
    bool _follow, _flip, _arrived;
    int _row = 3;

    public override void _Ready()
    {
        try
        {
            using var doc = JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://assets/temple/temple.json"));
            var data = doc.RootElement;
            _extent = new(F(data, "width"), F(data, "height"));
            _start = Point(data.GetProperty("entrance"));
            _inscription = Point(data.GetProperty("inscription"));
            _threshold = Point(data.GetProperty("threshold"));
            _exit = Point(data.GetProperty("exit"));
            _closed = new(data.GetProperty("grids").GetProperty("closed"));
            _opened = new(data.GetProperty("grids").GetProperty("opened"));
            _state = new(S(data, "carvedSymbol"));
            foreach (var mark in data.GetProperty("symbols").EnumerateArray())
                _marks.Add(new(S(mark, "id"), S(mark, "glyph"), S(mark, "name")));
            _slateHit = Hit(_inscription, .30f, .95f);
            _doorHit = Hit(_threshold, .37f, .96f);
            _player = _start;
            var formation = new[] { _start, new Vector2(865, 802), new Vector2(752, 825), new Vector2(836, 845) };
            for (int i = 0; i < 23; i++)
            {
                var j = Math.Min(2, i / 6);
                _trail.Add(formation[j].Lerp(formation[j + 1], Math.Min(1, (i - j * 6) / 6f)));
            }

            var plate = GD.Load<Texture2D>(S(data, "texture"));
            _characterLight=new(plate);
            _world = new(); AddChild(_world);
            var ground = new Sprite2D { Centered = false, Texture = plate, ZIndex = 0, Scale = _extent / plate.GetSize() };
            _world.AddChild(ground);
            (_westLeaf, _leftStone) = MakeDoor(plate, 0);
            (_eastLeaf, _rightStone) = MakeDoor(plate, 1);
            foreach (var support in data.GetProperty("supports").EnumerateArray())
            {
                var polygon = support.GetProperty("shape").EnumerateArray().Select(p => new Vector2(p[0].GetSingle(), p[1].GetSingle())).ToArray();
                var jamb = new Polygon2D
                {
                    Name = S(support, "id"), Polygon = polygon, Texture = plate,
                    UV = polygon.Select(p => p * plate.GetSize() / _extent).ToArray(),
                    ZIndex = (int)F(support, "foot"),
                };
                _world.AddChild(jamb);
            }
            foreach (var id in HeroKeys)
            {
                var sprite = new Sprite2D
                {
                    Centered = false,
                    Texture = new AtlasTexture { Atlas = GD.Load<Texture2D>($"res://assets/{id}-walk.png"), Region = new(0, 0, 128, 128) },
                };
                ExplorationCharsets.Configure(sprite);
                _world.AddChild(sprite); _heroes.Add(sprite);
            }
            _light = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/temple/light.gdshader") };
            var atmosphere = new ColorRect
            {
                Size = _extent, Color = Colors.White, Material = _light, MouseFilter = Control.MouseFilterEnum.Ignore, ZIndex = 940,
            };
            _world.AddChild(atmosphere);
            BuildUi();
            var resume = NativeProfile.Resume;
            NativeProfile.Resume = null;
            if (resume is {Scene:"temple"}) Restore(resume);
            else SaveCheckpoint();
            ApplyLayout(0);
            var args = OS.GetCmdlineUserArgs();
            if (args.Contains("--temple-smoke") || args.Contains("--prologue-smoke") || args.Contains("--desktop-flow-smoke"))
            {
                Smoke();
                if (args.Contains("--desktop-flow-smoke")) VerifySavedPassage();
                GetTree().Quit(); return;
            }
            var capture = Array.IndexOf(args, "--temple-capture");
            if (capture >= 0) CallDeferred(MethodName.ExportCapture, args.ElementAtOrDefault(capture + 1) ?? "user://temple.png");
        }
        catch (Exception e) { GD.PushError($"Temple: {e}"); GetTree().Quit(1); }
    }

    void Restore(NativePrologueSave.Snapshot save)
    {
        var grid = save.Open ? _opened : _closed;
        var position = new Vector2(save.X, save.Y);
        if (!grid.Can(position)) return;
        NativeProfile.Inventory=NativePrologueInventory.Restore(save.Bag);
        if (save.Observed) _state.Observe();
        if (save.Open) _state.TryOpen(_marks.Single(mark => mark.Caption == "Croissant").Id);
        _player = position; _follow = save.Follow; _zoom = _follow ? FollowScale : 1f;
        for (int i = 0; i < _trail.Count; i++) _trail[i] = _player;
        _arrived = save.Completed;
        if (_arrived) ShowPanel(Target.End);
    }

    void SaveCheckpoint()
    {
        if (NativePrologueSave.SuppressWrites) return;
        var saved = NativePrologueSave.Write(new(NativePrologueSave.Version,"temple",NativeProfile.Name,
            _player.X,_player.Y,_follow,4,_state.Observed,_state.Open,_arrived,Bag:NativeProfile.Inventory.Export()));
        if (!saved) GD.PushWarning("Impossible d’enregistrer la progression dans le Temple.");
    }

    static string S(JsonElement e, string key) => e.GetProperty(key).GetString()!;
    static float F(JsonElement e, string key) => e.GetProperty(key).GetSingle();
    static Vector2 Point(JsonElement e) => new(F(e, "x"), F(e, "y"));
    Rect2 Hit(Vector2 p, float h, float y) => new(p - _extent * new Vector2(.05f, h * y), _extent * new Vector2(.10f, h));

    (Polygon2D, ShaderMaterial) MakeDoor(Texture2D plate, int side)
    {
        var sz = _extent * new Vector2(.069f, .425f);
        var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/temple/door.gdshader") };
        mat.SetShaderParameter("stone", plate);
        mat.SetShaderParameter("side", (float)side);
        mat.SetShaderParameter("leaf_size", sz);
        var leaf = new Polygon2D
        {
            Name = side == 0 ? "Vantail gauche" : "Vantail droit",
            Polygon = [Vector2.Zero, new(sz.X, 0), sz, new(0, sz.Y)],
            UV = [Vector2.Zero, Vector2.Right, Vector2.One, Vector2.Down],
            Material = mat, Position = _extent * new Vector2(side == 0 ? .431f : .50f, .13f), ZIndex = 5,
        };
        _world.AddChild(leaf);
        return (leaf, mat);
    }

    void BuildUi()
    {
        _viewportSize = GetViewportRect().Size;
        var canvas = new CanvasLayer(); AddChild(canvas);
        _gui = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Size = _viewportSize }; canvas.AddChild(_gui);
        var heading = PanelAt(new(22, 22), new(560, 76), .89f);
        TextAt(heading, "PROLOGUE · VESTIBULE", new(20, 7), 21, NativeUi.Gold);
        TextAt(heading, "Le vestibule du temple", new(20, 35), 26, NativeUi.Text);
        var legend = PanelAt(new(22, _viewportSize.Y - 76), new(675, 54), .86f);
        TextAt(legend, "Flèches / ZQSD ou clic  ·  E : examiner  ·  V : caméra", new(18, 12), 21, NativeUi.Text);
        var statePanel = PanelAt(new(_viewportSize.X - 530, _viewportSize.Y - 103), new(508, 81), .89f);
        TextAt(statePanel, "OBJECTIF PRINCIPAL", new(18, 8), 18, NativeUi.Gold);
        _objective = TextAt(statePanel, "", new(18, 33), 23, NativeUi.Text);
        var menu = ButtonAt(_gui, "Menu", new(_viewportSize.X - 166, 22), new(142, 49), () => ShowPanel(Target.Pause));
        menu.TooltipText = "Ouvrir le menu du prologue";
        _contextAction = ButtonAt(_gui, "", new(_viewportSize.X / 2f - 115, _viewportSize.Y - 78), new(230, 52),
            () => Approach(_state.Observed ? Target.Door : Target.Inscription));
        _slateBubble = ButtonAt(_gui, "E · Stèle gravée", Vector2.Zero, new(176, 40), () => Approach(Target.Inscription));
        _doorBubble = ButtonAt(_gui, "E · Porte de pierre", Vector2.Zero, new(194, 40), () => Approach(Target.Door));
        _dialog = PanelAt(new(_viewportSize.X / 2f - 481, _viewportSize.Y - 320), new(962, 198), .89f);
        _dialog.MouseFilter = Control.MouseFilterEnum.Stop;
        _speaker = TextAt(_dialog, "", new(24, 13), 27, NativeUi.Gold);
        _line = TextAt(_dialog, "", new(24, 58), 23, NativeUi.Text);
        _line.Size = new(910, 60); _line.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _detail = TextAt(_dialog, "", new(24, 102), 20, NativeUi.Gold);
        _answers = new HBoxContainer { Position = new(24, 142), Size = new(914, 44), Alignment = BoxContainer.AlignmentMode.End };
        _answers.AddThemeConstantOverride("separation", 10); _dialog.AddChild(_answers);
        _dialog.Visible = false;
        _notebookButton = ButtonAt(_gui, "Carnet", new(_viewportSize.X - 324, 22), new(142, 49), () => { });
        _notebookButton.TooltipText = "Ouvrir le Carnet des explorateurs (C)";
        _notebook = new ExplorerNotebook(_notebookButton, () => ExplorerNotebook.Party(NativeProfile.DisplayName, 4),SaveCheckpoint);
        _gui.AddChild(_notebook);
        _artsButton = ButtonAt(_gui,"Arts",new(_viewportSize.X-482,22),new(142,49),_notebook.OpenArts);
        _artsButton.TooltipText=NativeProfile.ArtsLockedReason;
        _artsButton.Disabled=!NativeProfile.ArtsIntroduced;
    }

    Panel PanelAt(Vector2 at, Vector2 size, float opacity)
    {
        var panel = new Panel { Position = at, Size = size, MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", NativeUi.Surface(opacity)); _gui.AddChild(panel);
        return panel;
    }

    static Label TextAt(Control parent, string text, Vector2 at, int font, Color tint)
    {
        var label = new Label { Text = text, Position = at, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", font); label.AddThemeColorOverride("font_color", tint);
        parent.AddChild(label); return label;
    }

    static Button ButtonAt(Control parent, string name, Vector2 at, Vector2 sz, Action action)
    {
        var button = new Button { Text = name, Position = at, CustomMinimumSize = sz, FocusMode = Control.FocusModeEnum.All };
        NativeUi.StyleButton(button); button.Pressed += action; parent.AddChild(button);
        return button;
    }

    void ShowPanel(Target at)
    {
        if (_panel == Target.End || _arrived && at != Target.End) return;
        Stop();
        _panel = at; _dialog.Show(); _letterTime = 0;
        _speaker.Text = at switch { Target.Inscription => "Stèle gravée", Target.Door => "Porte de pierre", Target.End => "Porte franchie", _ => "Menu du prologue" };
        if (at == Target.Inscription) _state.Observe();
        _sentence = at switch
        {
            Target.Inscription => "Sous l’étoile, un croissant est profondément gravé. ☾",
            Target.Door => _state.Observed ? "Trois marques sont gravées sur le seuil. Laquelle correspond à la stèle ?" : "Trois marques sont gravées sur le seuil. Il manque un repère.",
            Target.End => "Porte franchie. La suite du prologue n’est pas encore accessible.",
            _ => "Quitter le prologue ramène au menu. La progression du Temple est enregistrée.",
        };
        _detail.Text = "";
        _line.Text = _sentence;
        _line.VisibleCharacters = 0;
        foreach (var b in _choices) { _answers.RemoveChild(b); b.QueueFree(); }
        _choices.Clear();
        if (at == Target.Door && _state.Observed)
            foreach (var mark in _marks) AddAnswer($"{mark.Glyph}  {mark.Caption}", () => Choose(mark.Id));
        if (at == Target.Pause || at == Target.End) AddAnswer("Retour au menu", BackToMenu);
        if (at != Target.End) AddAnswer(at == Target.Pause ? "Reprendre" : "Fermer", ClosePanel);
        _choices.LastOrDefault()?.GrabFocus();
    }

    void AddAnswer(string text, Action action)
    {
        var b = ButtonAt(_answers, text, Vector2.Zero, new(132, 44), action); _choices.Add(b);
    }

    void ClosePanel()
    {
        if (_panel == Target.End) return;
        var previous = _panel;
        _panel = Target.None; _dialog.Hide();
        if (previous == Target.Inscription) SaveCheckpoint();
    }

    void Choose(string mark)
    {
        if (_panel != Target.Door) return;
        if (!_state.TryOpen(mark))
        {
            _detail.Text = _state.Observed ? "La porte ne réagit pas." : "Le motif de la stèle manque encore.";
            return;
        }
        _doorAge = 0; ClosePanel(); SaveCheckpoint();
    }

    void BackToMenu()
    {
        SaveCheckpoint();
        var returnScene = ResourceLoader.Exists("res://MainMenu.tscn") ? "res://MainMenu.tscn" : "res://Camp.tscn";
        var error = GetTree().ChangeSceneToFile(returnScene);
        if (error != Error.Ok) GD.PushError($"Retour au menu : {error}");
    }

    void Stop() { _path.Clear(); _pending = Target.None; }

    void Approach(Target target) => WalkTo(target == Target.Inscription ? _inscription : _state.Open ? _exit : _threshold, target);

    void WalkTo(Vector2 goal, Target onArrival = Target.None)
    {
        if (_panel != Target.None || _arrived || _doorAge < DoorSeconds || !Grid.Can(goal)) return;
        var path = Grid.Path(_player, goal);
        if (path.Length == 0 && _player.DistanceTo(goal) > 10) return;
        Stop();
        foreach (var p in path) _path.Enqueue(p);
        _pending = onArrival;
        if (_path.Count == 0) Arrive();
    }

    void Arrive()
    {
        var target = _pending; _pending = Target.None;
        if (target == Target.Inscription) ShowPanel(Target.Inscription);
        if (target == Target.Door && !_state.Open) ShowPanel(Target.Door);
        else if (target == Target.Door && _state.Open) { _arrived = true; SaveCheckpoint(); ShowPanel(Target.End); }
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (_panel == Target.None && _notebook.HandleHotkey(e)) return;
        if (_notebook.IsOpen) return;
        if (e is InputEventKey k && k.Pressed && !k.Echo)
        {
            if (_panel != Target.None)
            {
                if (k.Keycode == Key.Escape) ClosePanel();
                if (k.Keycode is Key.Enter or Key.Space && _letterTime * TextRate < _sentence.Length)
                    _letterTime = _sentence.Length / TextRate + 1f;
                return;
            }
            switch (k.Keycode)
            {
                case Key.V: _follow = !_follow; _fromZoom = _zoom; _changedAt = _elapsed; break;
                case Key.E:
                    if (_player.DistanceTo(_inscription) < 64) Approach(Target.Inscription);
                    else if (_player.DistanceTo(_threshold) < 72) Approach(Target.Door);
                    break;
                case Key.F5: SaveCheckpoint(); break;
                case Key.Escape: ShowPanel(Target.Pause); break;
            }
        }
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } && _panel == Target.None)
        {
            if(_artsButton.GetGlobalRect().HasPoint(((InputEventMouseButton)e).Position))return;
            var p = _world.GetLocalMousePosition();
            if (_slateHit.HasPoint(p)) Approach(Target.Inscription);
            else if (_doorHit.HasPoint(p)) Approach(Target.Door);
            else WalkTo(p);
        }
    }

    public override void _Process(double delta)
    {
        if (_world == null) return;
        Tick((float)Math.Min(delta, .08), controls: true);
    }

    void Tick(float dt, bool controls)
    {
        _elapsed += dt;
        _letterTime += dt;
        _doorAge = Math.Min(DoorSeconds, _doorAge + dt);
        var old = _player;
        if (_panel == Target.None && !_arrived && _doorAge >= DoorSeconds && !_notebook.IsOpen)
        {
            var keys = controls ? new Vector2(
                (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right) ? 1 : 0) - (Input.IsKeyPressed(Key.Q) || Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left) ? 1 : 0),
                (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down) ? 1 : 0) - (Input.IsKeyPressed(Key.Z) || Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up) ? 1 : 0)) : Vector2.Zero;
            if (keys != Vector2.Zero)
            {
                Stop(); var move = keys.Normalized() * (dt * TravelSpeed);
                if (Grid.Can(_player + Vector2.Right * move.X)) _player.X += move.X;
                if (Grid.Can(_player + Vector2.Down * move.Y)) _player.Y += move.Y;
            }
            else
            {
                float budget = TravelSpeed * dt;
                while (budget > 0 && _path.TryPeek(out var p))
                {
                    float d = _player.DistanceTo(p);
                    if (d <= budget) { _path.Dequeue(); _player = p; budget -= d; }
                    else { _player = _player.MoveToward(p, budget); budget = 0; }
                }
                if (_path.Count == 0 && _pending != Target.None) Arrive();
            }
        }
        var displacement = _player - old;
        var distance = displacement.Length();
        if (distance > .01f)
        {
            if (_trail[0].DistanceTo(_player) >= 8) { _trail.Insert(0, _player); _trail.RemoveAt(_trail.Count - 1); }
            _steps += distance;
            _row = Rows[Mathf.RoundToInt(Mathf.Atan2(Mathf.Abs(displacement.X), displacement.Y) * 4 / Mathf.Pi)];
            _flip = displacement.X < 0;
        }
        ApplyLayout(distance);
    }

    void ApplyLayout(float moving)
    {
        if (_changedAt >= 0)
        {
            var t = Mathf.Clamp((_elapsed - _changedAt) / .32f, 0, 1);
            _zoom = Mathf.Lerp(_fromZoom, _follow ? FollowScale : 1, t * t * (3 - 2 * t));
            if (t >= 1) _changedAt = -1;
        }
        var fit = Math.Min(_viewportSize.X / _extent.X, _viewportSize.Y / _extent.Y);
        var margin = (_viewportSize - _extent * fit) * .5f;
        _world.Scale = Vector2.One * (_zoom * fit);
        _world.Position = margin + new Vector2(
            Mathf.Clamp(_extent.X * .5f - _player.X * _zoom, _extent.X * (1 - _zoom), 0),
            Mathf.Clamp(_extent.Y * .5f - _player.Y * _zoom, _extent.Y * (1 - _zoom), 0)) * fit;
        var blend = Mathf.Clamp((_zoom - 1) / (FollowScale - 1), 0, 1);
        _light.SetShaderParameter("lantern", (_player - new Vector2(0, 33)) / _extent);
        _light.SetShaderParameter("haze_drift", ((_player / _extent) - Vector2.One * .5f) * new Vector2(.19f, .12f) * blend);
        var tDoor = _doorAge / DoorSeconds;
        var pDoor = _state.Open ? tDoor * tDoor * (3 - 2 * tDoor) : 0;
        var width = Mathf.Cos(pDoor * Mathf.DegToRad(86));
        _westLeaf.Scale = _eastLeaf.Scale = new(width, 1);
        _eastLeaf.Position = _extent * new Vector2(.569f - .069f * width, .13f);
        _leftStone.SetShaderParameter("opening", pDoor);
        _rightStone.SetShaderParameter("opening", pDoor);
        foreach (var (fighter, i) in _heroes.Select((sprite, index) => (sprite, index)))
        {
            fighter.Visible = i == 0 || _panel == Target.Door;
            if (!fighter.Visible) continue;
            var p = i == 0 ? _player : _trail[i * 6];
            var depth = Mathf.Clamp((p.Y - 475) / (850 - 475), 0, 1);
            var perspective = 1 + (-.20f + .30f * depth) * (1 - blend);
            var size=_extent.X*.078f*Mathf.Lerp(1,perspective,.45f);
            var cel=ExplorationCharsets.Frame(_steps,moving>.01f);
            ExplorationCharsets.Place(fighter,p,size,_row,cel,_flip);
            _characterLight.Apply(fighter,p/_extent,i==0?.45f:.35f*Mathf.Max(0,1-p.DistanceTo(_player)/130));
            fighter.ZIndex=Mathf.RoundToInt(p.Y);
        }
        _notebookButton.Disabled = _panel != Target.None || _doorAge < DoorSeconds;
        _artsButton.Disabled = _notebookButton.Disabled || !NativeProfile.ArtsIntroduced;
        var worldFree = _panel == Target.None && !_arrived && _doorAge >= DoorSeconds && !_notebook.IsOpen;
        var dSlate = _player.DistanceTo(_inscription);
        var dDoor = _player.DistanceTo(_threshold);
        _slateBubble.Visible = worldFree && dSlate < 64;
        _doorBubble.Visible = worldFree && dDoor < 72;
        PutBubble(_slateBubble, _inscription);
        PutBubble(_doorBubble, _threshold);
        _doorBubble.Text = _state.Open ? "E · Franchir la porte" : "E · Porte de pierre";
        _objective.Text = NativeProfile.TempleDepthObjective;
        _contextAction.Text = _state.Open ? "Franchir la porte" : _state.Observed ? "Rejoindre la porte" : "Examiner la stèle";
        _contextAction.Disabled = !worldFree;
        var count = Math.Min((int)(_letterTime * TextRate), _sentence.Length);
        if (_line.VisibleCharacters != count) _line.VisibleCharacters = count;
    }

    void PutBubble(Button button, Vector2 p)
    {
        var at = _world.Transform * (p - new Vector2(0, 114));
        button.Position = new(Mathf.Clamp(at.X - button.CustomMinimumSize.X / 2, 24, _viewportSize.X - button.CustomMinimumSize.X - 24),
            Mathf.Clamp(at.Y, 116, _viewportSize.Y - 140));
    }

    async void ExportCapture(string path)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var status = GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"temple capture: {status}");
        GetTree().Quit(status == Error.Ok ? 0 : 1);
    }

    void Smoke()
    {
        _notebook.Verify(4, () =>
        {
            var before = _follow;
            _UnhandledInput(new InputEventKey { Keycode = Key.V, Pressed = true });
            Require(_follow == before, "le Carnet bloque la caméra d’exploration");
        },_artsButton);
        Require(_objective.Text==NativeProfile.TempleDepthObjective,"objectif du rapport de Basile transmis au Temple");
        Require(_closed.Can(_start), "point d’entrée");
        Require(_closed.Path(_threshold, _exit).Length == 0, "pas de traversée porte fermée");
        Require(!_state.TryOpen(_marks.Single(m => m.Caption == "Croissant").Id), "stèle obligatoire");
        Approach(Target.Inscription);
        for (int i = 0; i < 220 && _panel == Target.None; i++) Tick(.05f, false);
        Require(_panel == Target.Inscription && _state.Observed, "approche physique de la stèle");
        ClosePanel();
        Approach(Target.Door);
        for (int i = 0; i < 220 && _panel == Target.None; i++) Tick(.05f, false);
        Require(_panel == Target.Door, "approche physique de la porte");
        Require(_heroes.Skip(1).All(h => h.Visible), "groupe visible durant l’événement");
        Choose(_marks.Single(m => m.Caption == "Soleil").Id);
        Require(!_state.Open && _panel == Target.Door && _detail.Text != "", "mauvaise réponse");
        Choose(_marks.Single(m => m.Caption == "Étoile").Id);
        Require(!_state.Open, "étoile ne déverrouille pas");
        Choose(_marks.Single(m => m.Caption == "Croissant").Id);
        Require(_state.Open && _panel == Target.None, "déverrouillage");
        Approach(Target.Door);
        Require(_path.Count == 0, "attente pendant l’ouverture");
        for (int i = 0; i < 25; i++) Tick(.05f, false);
        Require(_westLeaf.Scale.X < .10f, "rotation des vantaux jusqu’à 86°");
        Approach(Target.Door);
        for (int i = 0; i < 220 && !_arrived; i++) Tick(.05f, false);
        Require(_arrived && _player.DistanceTo(_exit) < .1f && _panel == Target.End, "porte franchie sans sortie Hall");
        Require(_objective.Text==NativeProfile.TempleDepthObjective,"la stèle et la porte sont des étapes locales, pas la chambre de Basile");
        GD.Print("TEMPLE_SMOKE_OK : stèle, masques fermé/ouvert, deux symboles rejetés, groupe, ouverture puis seuil franchi.");
    }

    void VerifySavedPassage()
    {
        Require(GetTree().Root.HasMeta("camp_inventory_verified")&&
            GetTree().Root.GetMeta("camp_inventory_verified").AsString()==JsonSerializer.Serialize(NativeProfile.Inventory.Export()),
            "conservation exacte des ressources et des objets du Camp au Temple");
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"iw-temple-check-{Guid.NewGuid():N}.json");
        try
        {
            var save = new NativePrologueSave.Snapshot(NativePrologueSave.Version, "temple",
                NativeProfile.Name, _player.X, _player.Y, _follow, 4, _state.Observed, _state.Open, _arrived,Bag:NativeProfile.Inventory.Export());
            Require(NativePrologueSave.Write(save, path), "écriture du passage franchi");
            var loaded = NativePrologueSave.Read(path);
            Require(loaded!=null&&(loaded with{Bag=null})==(save with{Bag=null})&&NativePrologueInventory.Equivalent(loaded.Bag,save.Bag), "relecture du passage franchi et de l’inventaire");
            _state = new(_marks.Single(mark => mark.Caption == "Croissant").Id);
            _player = _start; _arrived = false; _panel = Target.None;
            Restore(loaded!);
            Require(_arrived && _state.Open && _state.Observed && _player.DistanceTo(_exit) < .1f
                && _panel == Target.End && NativeProfile.DisplayName == "Alix"&&
                NativePrologueInventory.Equivalent(NativeProfile.Inventory.Export(),save.Bag),
                "reprise native du Temple sans retour au Camp ni lancement du Hall");
            GD.Print("PROLOGUE_INVENTORY_CARRY_OK : les identifiants, les usages et les ressources survivent au passage et à la reprise du Temple.");
            GD.Print("DESKTOP_FLOW_OK");
        }
        finally { File.Delete(path); }
    }

    static void Require(bool good, string fact) { if (!good) throw new InvalidOperationException(fact); }

    sealed class TemplePuzzle(string key)
    {
        public bool Observed { get; private set; }
        public bool Open { get; private set; }
        public void Observe() => Observed = true;
        public bool TryOpen(string mark)
        {
            if (!Observed || !string.Equals(mark, key, StringComparison.Ordinal)) return false;
            return Open = true;
        }
    }
}
