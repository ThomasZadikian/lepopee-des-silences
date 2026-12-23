using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats;

// Preview encounter. Only the presentation is local: the tactical engine resolves each turn.
public partial class ClearingDuel : Control
{
    readonly Vector2[] feet = [new(694,665), new(978,665)];
    readonly int[] hp = new int[2];
    readonly Texture2D[] figures = new Texture2D[2];
    readonly Queue<TacticalCombatEventDto> pending = new();
    readonly List<Button> actions = new();
    CombatTrainingModel model = null!;
    Combatant[] units = [];
    MapAtmosphere air = null!;
    readonly MapAtmosphere.Body[] contacts = [new(new(694,665),88,0),new(new(978,665),108,0)];
    TacticalCombatEventDto? current;
    bool autoplay, reduced;
    float elapsed, delay = 1.55f;
    int turns, shownRound;
    string caption = "Le loup se tient sur ses gardes.";
    bool Finished => model.Fight.Status != CombatStatus.Active;
    bool Busy => current != null || pending.Count != 0;

    public override void _Ready()
    {
        try
        {
            var args = OS.GetCmdlineUserArgs();
            autoplay = args.Contains("--clearing-intro-autoplay");
            reduced = args.Contains("--reduced-motion");
            model = CombatTrainingModel.ClearingDuel(NativeProfile.DisplayName);
            units = [model.Fight.Allies.Single(), model.Fight.Enemies.Single()];
            SyncHp();
            figures[0] = GD.Load<Texture2D>("res://assets/training/porteur.webp");
            figures[1] = GD.Load<Texture2D>("res://assets/clairiere/loup-figure.webp");
            var grove = GD.Load<PackedScene>("res://ClairiereDecor.tscn").Instantiate<Node2D>();
            grove.GetNode<Node2D>("medicinales").Hide();
            grove.ZIndex = -1900;
            AddChild(grove);
            air = new MapAtmosphere(this,
                [new(new(970,544),new(460,74),-.31f,new Color(1,.7f,.36f,.09f))],
                [new(new(1510,98),new(420,60),-.54f,new Color(1,.69f,.32f,.11f))],
                12,-120,-50,20,reduced);
            air.Update(0,contacts);
            AddAction("Attaquer   [A]", 524, () => Act(false));
            AddAction("Garde   [G]", 740, () => Act(true));
            AddAction("Rejouer   [R]", 956, Restart);
            AddAction("Retour au titre", 1450, Back, 32);
            UpdateControls();
            if (args.Contains("--clearing-intro-smoke"))
            {
                Verify();
                Back();
            }
            else
            {
                var veil = new ColorRect { Color=Colors.Black, Size=new(1672,941), ZIndex=200,
                    MouseFilter=MouseFilterEnum.Ignore };
                AddChild(veil);
                CreateTween().TweenProperty(veil,"modulate:a",0f,.42);
            }
        }
        catch (Exception ex) { GD.PushError(ex.ToString()); GetTree().Quit(1); }
    }

    void AddAction(string text, int x, Action handler, int y = 846)
    {
        var b = new Button { Text=text, Position=new(x,y), Size=new(192,54), ZIndex=100 };
        NativeUi.StyleButton(b);
        b.Pressed += handler;
        actions.Add(b);
        AddChild(b);
    }

    void Restart() => GetTree().ReloadCurrentScene();
    void Back() => GetTree().ChangeSceneToFile(NativeProfile.MenuScene);
    void SyncHp()
    {
        shownRound = model.Fight.RoundNumber;
        for (int i=0;i<2;i++) hp[i]=units[i].CurrentVitality;
    }

    void UpdateControls()
    {
        actions[0].Disabled = Busy || Finished || !model.AttackTargets.Any();
        actions[1].Disabled = Busy || Finished;
        QueueRedraw();
    }

    void Act(bool guard)
    {
        if (Busy || Finished) return;
        if (!(guard ? model.Guard() : model.Attack(units[1].Id.Value))) return;
        turns++;
        foreach (var e in model.LastEvents)
            if (e.SkillName != null || e.Impacts.Count > 0) pending.Enqueue(e);
        NextCue();
    }

    void NextCue()
    {
        elapsed = 0;
        if (pending.TryDequeue(out current))
            caption = $"{current.ActorName}   ·   {current.SkillName}";
        else
        {
            SyncHp();
            delay = .95f;
            caption = Finished ? "Fin de la rencontre" : "À vous de jouer";
        }
        UpdateControls();
    }

    void Advance(float dt)
    {
        if (current == null) return;
        const float contact = .32f;
        bool hit = elapsed < contact && elapsed + dt >= contact;
        elapsed += dt;
        if (hit)
        {
            foreach (var impact in current.Impacts)
            {
                int i = Array.FindIndex(units,u=>u.Id.Value==impact.CombatantId);
                if (i<0) continue;
                hp[i] = Math.Clamp(hp[i]-impact.VitalityDelta,0,units[i].MaxVitality);
                if (impact.Missed) caption += "   ·   Esquive";
                else if (impact.VitalityDelta>0) caption += $"   ·   −{impact.VitalityDelta} PV";
                if (impact.GuardAbsorbed>0) caption += $"   ·   {impact.GuardAbsorbed} absorbés";
            }
        }
        if (elapsed>=1.05f) NextCue();
        QueueRedraw();
    }

    Vector2 Displacement(int i)
    {
        if (reduced || current == null || current.ActorId != units[i].Id.Value) return Vector2.Zero;
        float phase = Mathf.Pow(Mathf.Sin(Mathf.Pi*Mathf.Min(1,elapsed/.64f)),2);
        if (current.TargetId == current.ActorId) return new(-8*phase,5*phase);
        return new((i==0 ? 1 : -1)*132*phase,-10*phase);
    }

    public override void _Process(double delta)
    {
        float dt = Math.Min((float)delta,.05f);
        if (Busy) Advance(dt);
        else if (autoplay && !Finished && (delay-=dt)<=0) Act(turns==0);
        for (int i=0;i<2;i++)
        {
            var shift=Displacement(i);
            contacts[i]=new(feet[i]+new Vector2(shift.X,0),i==0?88:108,-shift.Y);
        }
        air.Update(dt,contacts);
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed:true, Echo:false } k) return;
        switch (k.Keycode)
        {
            case Key.A: Act(false); break;
            case Key.G: Act(true); break;
            case Key.R: Restart(); break;
            case Key.Escape: Back(); break;
        }
    }

    void Center(string label, float x, float y, float width, int size, Color color) =>
        DrawString(ThemeDB.FallbackFont,new(x-width/2,y),label,HorizontalAlignment.Center,width,size,color);

    public override void _Draw()
    {
        DrawRect(new Rect2(0,0,1672,941),new Color(.035f,.03f,.085f,.2f));
        NativeUi.DrawPanel(this,new Rect2(575,36,522,84),.86f);
        Center("L A   C L A I R I È R E",836,67,500,18,NativeUi.Gold);
        var title = !Busy && Finished ? model.Fight.Status==CombatStatus.Completed ? "Victoire" : "Défaite"
            : $"Tour {shownRound}";
        Center(title,836,103,490,25,NativeUi.Text);
        for (int i=0;i<2;i++)
        {
            var unit=units[i];
            var at=feet[i];
            var size=figures[i].GetSize();
            size*=Mathf.Min(190/size.X,224/size.Y);
            bool struck=current?.Impacts.Any(v=>v.CombatantId==unit.Id.Value && v.VitalityDelta>0)==true;
            // The wolf illustration has 82 transparent source pixels below the paws.
            var shift=Displacement(i)+new Vector2(0,i==1?size.Y*82/1024:0);
            var tint=struck && elapsed is >=.32f and <.49f ? new Color(1.5f,.64f,.52f) : Colors.White;
            if (hp[i]==0) tint.A=.25f;
            DrawTextureRect(figures[i],new Rect2(at+shift-new Vector2(size.X/2,size.Y),size),false,tint);
            NativeUi.DrawPanel(this,new Rect2(at.X-120,338,240,74),.85f);
            Center(unit.DisplayName,at.X,364,223,19,NativeUi.Gold);
            DrawRect(new Rect2(at.X-98,373,196,5),new Color(.23f,.14f,.15f));
            DrawRect(new Rect2(at.X-98,373,196f*hp[i]/unit.MaxVitality,5),new Color(.88f,.37f,.26f));
            Center($"{hp[i]} / {unit.MaxVitality} PV",at.X,399,216,16,NativeUi.Text);
        }
        NativeUi.DrawPanel(this,new Rect2(489,752,694,64),.85f);
        Center(caption,836,792,670,20,NativeUi.Text);
    }

    void Verify()
    {
        if (figures.Any(f=>f==null) || model.PlayerTurn!=units[0]) throw new Exception("Duel non initialisé.");
        for (int i=0;i<24 && !Finished;i++)
        {
            Act(i==0);
            if (!Busy) throw new Exception("Commande sans événement.");
            for (int j=0;j<200 && Busy;j++) Advance(.05f);
            if (Busy || hp[0]!=units[0].CurrentVitality || hp[1]!=units[1].CurrentVitality)
                throw new Exception("Relecture des impacts incomplète.");
        }
        if (!Finished || turns<2) throw new Exception("Le duel ne se termine pas.");
        GD.Print($"CLEARING_DUEL_OK {model.Fight.Status} actions={turns} hp={hp[0]}/{hp[1]}");
    }
}
