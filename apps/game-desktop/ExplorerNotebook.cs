using Godot;
using Leds.Catalog.Domain.Npcs;
using Leds.GameEngine.Application.Runs;
using Leds.GameEngine.Application.Runs.ChangeRunTalents;
using Leds.Player.Domain.Players;

internal sealed partial class ExplorerNotebook : Control
{
    internal sealed record Entry(string Key, string Name, PlayerCharacterStatBlock Stats, int Vitality, int Mana);
    static readonly string[] Chapters = ["Équipe", "Statistiques", "Équipement", "Inventaire", "Talents", "Arts"];
    const int TalentsPage=4, ArtsPage=5;
    readonly Button launcher, close;
    readonly TextureRect figure;
    readonly VBoxContainer roster, details;
    readonly HBoxContainer chapters;
    readonly Control spread;
    readonly TextureRect sheet;
    readonly Label caption;
    readonly Func<Entry[]> entries;
    readonly Action inventoryChanged;
    Button? useHerbButton;
    readonly Dictionary<string, Texture2D> portraits = new();
    readonly Texture2D folio = GD.Load<Texture2D>("res://assets/notebook/folio.webp");
    readonly Font headings = GD.Load<Font>("res://assets/notebook/Cormorant-Bold.ttf");
    readonly Texture2D cover = GD.Load<Texture2D>("res://assets/notebook/reliure.webp");
    Tween? motion;
    int page = 1, selected;
    bool closing;
    Entry[] current = [];
    static readonly Color Ink = new("#4d2e31");
    static readonly Color Gold = new("#ffda96");
    static readonly Color Light = new("#fff1dc");
    internal bool IsOpen => Visible;

    internal static Entry[] Party(string givenName, int phase)
    {
        var result = new List<Entry> {
            new("porteur", PalaceHeroNames.Display("character.player.self", givenName), PlayerCharacterStatBlock.CreateDefaultPorteur(),
                NativeProfile.Inventory.Vitality,NativeProfile.Inventory.Mana),
        };
        // A prologue recruitment only reveals the reference sheet; it does not
        // grant Hall equipment, skills, rewards, or permanent companions.
        if (phase >= 2)
        {
            var definitions = HallStarterRoster.Create().ToDictionary(entry => entry.Slug, StringComparer.Ordinal);
            foreach (string key in phase >= 3 ? new[] { "mane", "thomas", "mina" } : ["mane"])
            {
                var definition = definitions[key];
                var s = definition.Stats;
                result.Add(new(key, PalaceHeroNames.Display($"character.{key}", definition.Name),
                    PlayerCharacterStatBlock.Create(s.MaxVitality, s.AttackPower, s.Defense, s.StartingGuard,
                        s.Speed, s.Initiative, s.Focus, s.Mana, s.Charge, s.MagicAttack, s.MagicDefense),s.MaxVitality,s.Mana));
            }
        }
        return result.ToArray();
    }

    internal ExplorerNotebook(Button launcher, Func<Entry[]> entries, Action inventoryChanged)
    {
        this.launcher = launcher;
        this.entries = entries;
        this.inventoryChanged=inventoryChanged;
        Name = "CarnetExplorateurs";
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ZIndex = 100;
        var shade = new ColorRect { Color = new("#080718b5") };
        AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        spread = new Control { Position = new(65, 36), Size = new(1542, 868) };
        AddChild(spread);
        TextureAt(spread, folio, Vector2.Zero, spread.Size);
        caption = Write(spread, "Carnet des explorateurs", new(355, 22), new(832, 54), 51, Gold, center: true);
        caption.AddThemeFontOverride("font", headings);

        close = Styled("Fermer  ×", new(1355, 27), new(136, 42), 21);
        close.Pressed += Close;
        spread.AddChild(close);
        chapters = new HBoxContainer { Position = new(252, 92), Size = new(1040, 58), Alignment = BoxContainer.AlignmentMode.Center };
        chapters.AddThemeConstantOverride("separation", 18);
        spread.AddChild(chapters);
        for (int i = 0; i < Chapters.Length; i++)
        {
            int target = i;
            var tab = Styled(Chapters[i], Vector2.Zero, new(154, 54), 23);
            tab.AddThemeFontOverride("font", headings);
            if(target==ArtsPage&&!NativeProfile.ArtsIntroduced)
            {tab.Disabled=true;tab.TooltipText=NativeProfile.ArtsLockedReason;}
            tab.Pressed += () => Turn(target);
            chapters.AddChild(tab);
        }
        roster = new VBoxContainer { Position = new(102, 222), Size = new(284, 490) };
        roster.AddThemeConstantOverride("separation", 18);
        spread.AddChild(roster);
        figure = TextureAt(spread, null, new(349, 172), new(390, 630), true);
        details = new VBoxContainer { Position = new(845, 207), Size = new(595, 576) };
        details.AddThemeConstantOverride("separation", 13);
        spread.AddChild(details);

        sheet = TextureAt(spread, cover, new(spread.Size.X / 2f, 0), new(spread.Size.X / 2f, spread.Size.Y));
        sheet.Hide();
        Hide();
        launcher.Pressed += Open;
    }

    static Button Styled(string text, Vector2 at, Vector2 size, int font)
    {
        var b = new Button { Text = text, Position = at, CustomMinimumSize = size };
        NativeUi.StyleButton(b);
        b.AddThemeFontSizeOverride("font_size", font);
        return b;
    }

    static TextureRect TextureAt(Control host, Texture2D? texture, Vector2 at, Vector2 size, bool contain = false)
    {
        var view = new TextureRect
        {
            Texture = texture,
            Size = size,
            Position = at,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = contain ? TextureRect.StretchModeEnum.KeepAspectCentered : TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        host.AddChild(view);
        return view;
    }

    static Label Write(Control host, string words, Vector2 at, Vector2 size, int font, Color ink, bool center = false)
    {
        var text = new Label
        {
            Text = words,
            Position = at,
            CustomMinimumSize = size,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            HorizontalAlignment = center ? HorizontalAlignment.Center : HorizontalAlignment.Left,
        };
        text.AddThemeFontSizeOverride("font_size", font);
        text.AddThemeColorOverride("font_color", ink);
        if (ink != Ink)
        {
            text.AddThemeColorOverride("font_shadow_color", new("#140e18"));
            text.AddThemeConstantOverride("shadow_offset_x", 1);
            text.AddThemeConstantOverride("shadow_offset_y", 2);
        }
        host.AddChild(text);
        return text;
    }

    internal void Open() => OpenTo(1);
    internal void OpenArts() => OpenTo(ArtsPage);

    private void OpenTo(int initialPage)
    {
        if (IsOpen || !launcher.Visible || launcher.Disabled ||
            initialPage==ArtsPage&&!NativeProfile.ArtsIntroduced) return;
        current = entries();
        if (current.Length == 0) return;
        selected = 0;
        page = initialPage;
        closing = false;
        Show();
        Render();
        ((Button)chapters.GetChild(page)).GrabFocus();
        sheet.Texture = cover;
        sheet.Scale = Vector2.One;
        sheet.Show();
        motion?.Kill();
        motion = CreateTween().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        motion.TweenProperty(sheet, "scale:x", .01f, .34);
        motion.TweenCallback(Callable.From(sheet.Hide));
    }

    internal void Close()
    {
        if (!IsOpen || closing) return;
        closing = true;
        motion?.Kill();
        sheet.Texture = cover;
        sheet.Scale = new(.01f, 1);
        sheet.Show();
        motion = CreateTween().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        motion.TweenProperty(sheet, "scale:x", 1f, .26);
        motion.TweenCallback(Callable.From(FinishClose));
    }

    void FinishClose()
    {
        sheet.Hide();
        Hide();
        closing = false;
        launcher.GrabFocus();
    }

    public override void _Input(InputEvent e)
    {
        if (!IsOpen || e is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.Keycode == Key.Tab)
        {
            var buttons = new[] { close }.Concat(chapters.GetChildren().OfType<Button>())
                .Concat(roster.GetChildren().OfType<Button>()).Where(b=>!b.Disabled).ToArray();
            int focus = Array.IndexOf(buttons, GetViewport().GuiGetFocusOwner());
            buttons[(focus + (key.ShiftPressed ? buttons.Length - 1 : 1)) % buttons.Length].GrabFocus();
            GetViewport().SetInputAsHandled();
            return;
        }
        HandleHotkey(e);
    }

    internal bool HandleHotkey(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } key) return false;
        if (key.Keycode == Key.C || (IsOpen && key.Keycode == Key.Escape))
        {
            if (IsOpen) Close();
            else if (launcher.IsVisibleInTree() && !launcher.Disabled) Open();
            else return false;
            GetViewport().SetInputAsHandled();
            return true;
        }
        return false;
    }

    void Turn(int next)
    {
        if (page == next || closing || next==ArtsPage&&!NativeProfile.ArtsIntroduced) return;
        page = next;
        Render();
        motion?.Kill();
        sheet.Texture = new AtlasTexture { Atlas = folio, Region = new Rect2(folio.GetWidth() / 2f, 0, folio.GetWidth() / 2f, folio.GetHeight()) };
        sheet.Scale = Vector2.One;
        sheet.Show();
        motion = CreateTween().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        motion.TweenProperty(sheet, "scale:x", .01f, .24);
        motion.TweenCallback(Callable.From(sheet.Hide));
    }

    static void Clear(Control parent)
    {
        foreach (Node child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }

    Texture2D Portrait(Entry entry, string kind)
    {
        string id = $"{entry.Key}-{kind}";
        if (!portraits.TryGetValue(id, out var texture))
            portraits[id] = texture = GD.Load<Texture2D>($"res://assets/notebook/{id}.webp");
        return texture;
    }

    void Render()
    {
        Clear(roster);
        Clear(details);useHerbButton=null;
        caption.Text = "Carnet des explorateurs";
        var hero = current[selected];
        figure.Texture = Portrait(hero, "figure");
        for (int i = 0; i < current.Length; i++)
        {
            var entry = current[i];
            int target = i;
            var button = Styled($"{(i == selected ? "◆" : "◇")}  {entry.Name}", Vector2.Zero, new(284, 68), 22);
            button.Icon = Portrait(entry, "face");
            button.ExpandIcon = true;
            button.AddThemeConstantOverride("icon_max_width", 48);
            button.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            button.TooltipText = entry.Name;
            button.Pressed += () =>
            {
                if (closing || selected == target) return;
                selected = target;
                Render();
                ((Button)roster.GetChild(selected)).GrabFocus();
            };
            roster.AddChild(button);
        }

        for (int i = 0; i < Chapters.Length; i++)
        {
            var tab = (Button)chapters.GetChild(i);
            tab.Text = i == page ? $"✦  {Chapters[i]}" : Chapters[i];
            tab.AddThemeColorOverride("font_color", i == page ? Gold : Light);
            tab.Disabled=i==ArtsPage&&!NativeProfile.ArtsIntroduced;
            if(tab.Disabled)tab.TooltipText=NativeProfile.ArtsLockedReason;
        }
        Write(details, $"PROLOGUE   ·   {selected + 1} / {current.Length}   ·   HORS COMBAT", Vector2.Zero, Vector2.Zero, 20, Gold);
        if(page==3){RenderInventory();return;}
        if (page == 0)
        {
            Write(details, "Équipe", Vector2.Zero, Vector2.Zero, 51, Light).AddThemeFontOverride("font", headings);
            foreach (var member in current)
                Write(details, $"{member.Name}   ·   {member.Vitality}/{member.Stats.MaxVitality} PV   ·   {member.Mana}/{member.Stats.Mana} PM",
                    Vector2.Zero, new(560, 44), 25, Light);
            return;
        }
        Write(details, hero.Name, Vector2.Zero, new(590, 45), 46, Light).AddThemeFontOverride("font", headings);
        if(page==ArtsPage)
        {
            Write(details,"Arts",Vector2.Zero,Vector2.Zero,36,Gold).AddThemeFontOverride("font",headings);
            var arts=CharacterArts.For(hero.Key);
            Write(details,CharacterArts.IsEligible(hero.Key)?"Registre personnel":"Les Arts ne sont pas accessibles à ce personnage.",
                Vector2.Zero,new(560,45),23,Gold);
            if(arts.Count==0)
                Write(details,"Aucun Art appris.",Vector2.Zero,new(560,70),27,Light);
            else foreach(var art in arts)
            {
                Write(details,art.Name,Vector2.Zero,new(560,44),30,Light);
                Write(details,art.ExplorationDescription,Vector2.Zero,new(560,80),23,Light);
                if(art.CombatSkillKey==null)
                    Write(details,"Usage en combat indisponible.",Vector2.Zero,new(560,34),20,Gold);
            }
            Write(details,"Les Arts sont propres à chaque personnage. Leurs usages en exploration et au combat sont distincts des talents.",
                Vector2.Zero,new(560,90),22,Light);
            return;
        }
        if(page==TalentsPage)
        {
            Write(details,"Talents",Vector2.Zero,Vector2.Zero,36,Gold).AddThemeFontOverride("font",headings);
            var tree=HeroTalentTrees.For(CharacterArts.CanonicalOwner(hero.Key));
            if(tree==null)Write(details,"Aucun talent renseigné.",Vector2.Zero,new(560,64),25,Light);
            else
            {
                Write(details,"Talent inné · fiche de référence",Vector2.Zero,new(560,32),22,Gold);
                Write(details,tree.Innate.Name,Vector2.Zero,new(560,40),30,Light);
                Write(details,tree.Innate.Description,Vector2.Zero,new(560,100),22,Light);
            }
            return;
        }
        if (page == 2)
        {
            Write(details, "Aucun équipement de traversée dans le prologue.", Vector2.Zero, new(560, 64), 25, Light);
            Write(details, "Cette page présente uniquement l’équipement du prologue.", Vector2.Zero, new(560, 64), 22, Gold);
            return;
        }
        var stats = hero.Stats;
        Write(details, "Caractéristiques de base", Vector2.Zero, Vector2.Zero, 22, Gold);
        Write(details, $"Vitalité  {hero.Vitality}/{stats.MaxVitality}       Mana  {hero.Mana}/{stats.Mana}", Vector2.Zero, Vector2.Zero, 32, Light);
        var values = new GridContainer { Columns = 2 };
        values.AddThemeConstantOverride("h_separation", 14);
        values.AddThemeConstantOverride("v_separation", 12);
        details.AddChild(values);
        Stat("Attaque", stats.AttackPower, "Puissance des attaques physiques.");
        Stat("Attaque magique", stats.MagicAttack, "Puissance des techniques magiques.");
        Stat("Défense", stats.Defense, "Réduit les dégâts physiques subis.");
        Stat("Défense magique", stats.MagicDefense, "Réduit les dégâts magiques subis.");
        Stat("Garde initiale", stats.StartingGuard, "Absorbe les dégâts avant la vitalité.");
        Stat("Vitesse", stats.Speed, "Intervient dans l’ordre d’initiative.");
        Stat("Focus", stats.Focus, "Augmente les chances de coup critique.");
        Write(values, $"Charge  {stats.Charge} / 5", Vector2.Zero, new(262, 31), 25, Light).TooltipText = "La charge revient à zéro après chaque combat.";
        void Stat(string label, int value, string tip) =>
            Write(values, $"{label}  {value}", Vector2.Zero, new(262, 31), 25, Light).TooltipText = tip;
    }

    void RenderInventory()
    {
        var bag=NativeProfile.Inventory;
        Write(details,"Inventaire",Vector2.Zero,Vector2.Zero,46,Light).AddThemeFontOverride("font",headings);
        Write(details,$"Porteur : {bag.Vitality}/{bag.MaxVitality} PV",Vector2.Zero,Vector2.Zero,25,Gold);
        var groups=bag.Items.GroupBy(i=>i.DefinitionKey).OrderBy(g=>g.First().DisplayName).ToArray();
        if(groups.Length==0){Write(details,"Votre sac est vide.",Vector2.Zero,Vector2.Zero,24,Light);return;}
        foreach(var group in groups)
        {
            var item=group.First();
            var row=new HBoxContainer {CustomMinimumSize=new(580,74)};
            row.AddThemeConstantOverride("separation",14);details.AddChild(row);
            var icon=new TextureRect {CustomMinimumSize=new(58,58),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,MouseFilter=MouseFilterEnum.Ignore};
            if(item.DefinitionKey==ClearingEncounter.HerbKey)icon.Texture=GD.Load<Texture2D>("res://assets/clairiere/medicinale-violette.webp");
            else icon.Texture=CampItemArt.Crystal();
            row.AddChild(icon);var words=new VBoxContainer();words.SizeFlagsHorizontal=SizeFlags.ExpandFill;row.AddChild(words);
            Write(words,$"{item.DisplayName} ×{group.Sum(i=>i.Quantity)}",Vector2.Zero,Vector2.Zero,26,Light);
            Write(words,$"Commune · {(item.EffectType==Leds.GameEngine.Domain.Runs.RunItemEffectType.Heal?$"Restaure {item.EffectAmount} PV":"Aucun effet")}",Vector2.Zero,Vector2.Zero,21,Light);
        }
        if(bag.Count(ClearingEncounter.HerbKey)>0)
        {
            useHerbButton=Styled("Utiliser une herbe sur le Porteur",Vector2.Zero,new(560,48),23);
            useHerbButton.Disabled=!bag.CanUseHerb;
            useHerbButton.TooltipText=bag.CanUseHerb?"Restaure 20 PV, sans dépasser la vitalité maximale.":"Le Porteur possède déjà tous ses PV.";
            useHerbButton.Pressed+=()=>
            {
                if(!bag.CanUseHerb)return;
                int restored=bag.UseHerb();if(restored>0)inventoryChanged();
                current=entries();Render();
                if(useHerbButton!=null&&!useHerbButton.Disabled)useHerbButton.GrabFocus();
                else ((Button)chapters.GetChild(3)).GrabFocus();
            };
            details.AddChild(useHerbButton);
        }
    }

    internal void VerifyInventory(int herbs,int trinkets)
    {
        Open();Turn(3);
        var currentBag=NativeProfile.Inventory;
        string[] labels=details.FindChildren("*","Label",true,false).OfType<Label>().Select(l=>l.Text).ToArray();
        if(!IsOpen||page!=3||!labels.Any(t=>t==$"Herbe médicinale ×{herbs}")||!labels.Any(t=>t==$"Babiole du camp ×{trinkets}")||
            !labels.Contains("Commune · Restaure 20 PV")||!labels.Contains("Commune · Aucun effet")||labels.Any(t=>t.Contains("Prix",StringComparison.OrdinalIgnoreCase))||
            useHerbButton==null||useHerbButton.Disabled==currentBag.CanUseHerb)
            throw new InvalidOperationException("Inventaire : les objets, leur rareté, leur effet ou l’absence de prix sont incorrects.");
        if(currentBag.CanUseHerb)
        {
            int expected=Math.Min(20,currentBag.MaxVitality-currentBag.Vitality),before=currentBag.Vitality;
            useHerbButton.EmitSignal(Button.SignalName.Pressed);
            if(currentBag.Vitality-before!=expected||currentBag.Count(ClearingEncounter.HerbKey)!=herbs-1||
                currentBag.Count(NativePrologueInventory.TrinketKey)!=trinkets)
                throw new InvalidOperationException("L’utilisation depuis le carnet doit soigner et consommer une seule herbe.");
        }
        motion?.Kill();FinishClose();
        GD.Print("PROLOGUE_INVENTORY_UI_OK : chapitre Inventaire, quantités, rareté, effets, utilisation et aucun prix.");
    }

    internal void Verify(int expectedRoster, Action? checkModal = null, Button? artsLauncher = null)
    {
        launcher.EmitSignal(Button.SignalName.Pressed);
        if (!IsOpen || current.Length != expectedRoster || roster.GetChildCount() != expectedRoster ||
            page != 1 || figure.Texture is null || current[0].Stats.MaxVitality != 100 ||
            current[0].Stats.Mana != 85 || current[0].Stats.AttackPower != 12)
            throw new InvalidOperationException("Carnet : portrait, fiche ou équipe de départ incorrects.");
        checkModal?.Invoke();
        if (expectedRoster > 1)
        {
            ((Button)roster.GetChild(1)).EmitSignal(Button.SignalName.Pressed);
            if (selected != 1 || current[1].Name != "Hizumi Mastore" ||
                !details.GetChildren().OfType<Label>().Any(label => label.Text.Contains("80") && label.Text.Contains("100")))
                throw new InvalidOperationException("Carnet : sélection de la fiche de Hizumi.");
        }
        ((Button)chapters.GetChild(0)).EmitSignal(Button.SignalName.Pressed);
        if (page != 0 || details.GetChildCount() != expectedRoster + 2)
            throw new InvalidOperationException("Carnet : page Équipe.");
        ((Button)chapters.GetChild(2)).EmitSignal(Button.SignalName.Pressed);
        if (page != 2 || !details.GetChildren().OfType<Label>().Any(label => label.Text.Contains("Aucun équipement")))
            throw new InvalidOperationException("Carnet : page Équipement.");
        ((Button)chapters.GetChild(TalentsPage)).EmitSignal(Button.SignalName.Pressed);
        if(page!=TalentsPage||!details.GetChildren().OfType<Label>().Any(l=>l.Text=="Talents"))
            throw new InvalidOperationException("Carnet : page Talents absente.");
        var artsTab=(Button)chapters.GetChild(ArtsPage);
        if(!artsTab.Disabled||NativeProfile.ArtsIntroduced||
           current.Any(e=>!CharacterArts.IsEligible(e.Key)||CharacterArts.For(e.Key).Count!=1))
            throw new InvalidOperationException("Carnet : Arts personnels attribués et verrouillés avant leur introduction.");
        artsTab.EmitSignal(Button.SignalName.Pressed);
        if(page!=TalentsPage)throw new InvalidOperationException("L’onglet Arts a contourné le verrou.");
        motion?.Kill();
        FinishClose();
        if (IsOpen) throw new InvalidOperationException("Carnet : fermeture.");
        if(artsLauncher!=null)
        {
            if(!artsLauncher.Disabled)throw new InvalidOperationException("Le bouton Arts doit être grisé.");
            artsLauncher.EmitSignal(Button.SignalName.Pressed);
        }
        OpenArts();
        if(IsOpen)throw new InvalidOperationException("Le raccourci direct a contourné le verrou des Arts.");
        GD.Print("EXPLORATION_ARTS_CATEGORY_OK : Arts personnels attribués, Talents distincts, onglet et accès direct verrouillés.");

        GD.Print($"EXPLORER_NOTEBOOK_OK roster={expectedRoster}");
    }
}
