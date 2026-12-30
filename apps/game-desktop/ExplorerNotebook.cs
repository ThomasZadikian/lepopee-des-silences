using Godot;
using Leds.Catalog.Domain.Npcs;
using Leds.Catalog.Domain.Items;
using Leds.GameEngine.Application.Runs;
using Leds.GameEngine.Domain.Runs;
using Leds.Player.Domain.Players;

internal sealed partial class ExplorerNotebook : Control
{
    internal sealed record Entry(string Key, string Name, PlayerCharacterStatBlock Stats, int Vitality, int Mana);
    static readonly string[] Chapters = ["Équipe", "Statistiques", "Équipement", "Inventaire", "Talents", "Arts", "Découvertes", "Compagnons", "Commandes", "Pistes", "Quêtes"];
    const int TalentsPage=4, ArtsPage=5, DiscoveriesPage=6, CompanionsPage=7, ControlsPage=8, TrailsPage=9, QuestsPage=10;
    readonly Button launcher, close;
    readonly TextureRect figure;
    readonly VBoxContainer roster, details;
    readonly HBoxContainer chapters;
    readonly Control spread, journal;
    string? selectedDiscovery;
    readonly TextureRect sheet;
    readonly Label caption;
    readonly Func<Entry[]> entries;
    readonly Action inventoryChanged;
    readonly Func<bool> artsUnlocked;
    readonly Func<NativePrologueInventory> inventory;
    readonly Action? toggleVeil;
    readonly Func<bool>? veilActive;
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

    internal static Entry[] Party(string givenName, int phase, NativePrologueInventory? sourceInventory=null)
    {
        var sessionInventory=sourceInventory??NativeProfile.Inventory;
        var result = new List<Entry> {
            new("porteur", PalaceHeroNames.Display("character.player.self", givenName), sessionInventory.EffectiveStatsFor("porteur"),
                sessionInventory.Vitality,sessionInventory.Mana),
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
                    sessionInventory.EffectiveStatsFor(key),sessionInventory.VitalityFor(key),sessionInventory.ManaFor(key)));
            }
        }
        return result.ToArray();

    }

    internal ExplorerNotebook(Button launcher, Func<Entry[]> entries, Action inventoryChanged, Func<bool>? artsUnlocked=null, Action? toggleVeil=null, Func<bool>? veilActive=null, Func<NativePrologueInventory>? inventory=null)
    {
        this.inventory=inventory??(()=>NativeProfile.Inventory);
        this.launcher = launcher;
        this.entries = entries;
        this.inventoryChanged=inventoryChanged;
        this.artsUnlocked=artsUnlocked??(()=>NativeProfile.ArtsIntroduced);
        this.toggleVeil=toggleVeil;this.veilActive=veilActive;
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
        chapters = new HBoxContainer { Position = new(155, 92), Size = new(1232, 58), Alignment = BoxContainer.AlignmentMode.Center };
        chapters.AddThemeConstantOverride("separation", 6);
        spread.AddChild(chapters);
        for (int i = 0; i < Chapters.Length; i++)
        {
            int target = i;
            var tab = Styled(Chapters[i], Vector2.Zero, new(Chapters[i].Length>=10?119:80, 54), 18);
            foreach(var style in new[]{"normal","hover","pressed","focus","disabled"})
            {var box=tab.GetThemeStylebox(style);box.ContentMarginLeft=box.ContentMarginRight=9;}
            tab.AddThemeFontOverride("font", headings);
            if(target==ArtsPage&&!this.artsUnlocked())
            {tab.Disabled=true;tab.TooltipText=NativeProfile.ArtsLockedReason;}
            if(target==TrailsPage||target==QuestsPage)tab.Hide();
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

        journal = new Control {Size=spread.Size,MouseFilter=MouseFilterEnum.Ignore};
        spread.AddChild(journal);journal.Hide();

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
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            Texture = texture,
            Size = size,
            Position = at,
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

    internal void Open() => OpenTo(discovery.Visible&&pointOwner!=null?TalentsPage:1);
    internal void OpenArts() => OpenTo(ArtsPage);
    internal void OpenDiscoveries() => OpenTo(DiscoveriesPage);
    internal bool DiscoveriesOpen => IsOpen&&page==DiscoveriesPage;
    internal void OpenCompanions()=>OpenTo(CompanionsPage);
    internal bool CompanionsOpen=>IsOpen&&page==CompanionsPage;

    private void OpenTo(int initialPage)
    {
        if (IsOpen || !launcher.Visible || launcher.Disabled ||
            initialPage==ArtsPage&&!this.artsUnlocked()) return;
        current = entries();
        if (current.Length == 0) return;
        selected = initialPage==TalentsPage?Math.Max(0,Array.FindIndex(current,e=>CharacterArts.CanonicalOwner(e.Key)==pointOwner)):0;
        equipmentSlot=null;draft=null;
        if(discovery.Visible){discovery.Hide();remaining=0;}
        selectedDiscovery=null;
        selectedTrail=NativeProfile.NoOoluth?.Pin?.Id;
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
                .Concat(roster.GetChildren().OfType<Button>()).Concat(details.FindChildren("*","Button",true,false).OfType<Button>()).Concat(journal.FindChildren("*","Button",true,false).OfType<Button>())
                .Where(b=>b.IsVisibleInTree()&&!b.Disabled).ToArray();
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
        if(key.Keycode==GameControls.QuestKey&&readQuests!=null&&!key.IsActionPressed(GameControls.Book)&&!key.IsActionPressed(GameControls.Map)&&!key.IsActionPressed(GameControls.Arts))
        {
            if(IsOpen&&page==QuestsPage)Close();else if(IsOpen||launcher.IsVisibleInTree()&&!launcher.Disabled)OpenQuests();else return false;
            GetViewport().SetInputAsHandled();return true;
        }
        if (key.IsActionPressed(GameControls.Book) || (IsOpen && key.IsActionPressed(GameControls.Cancel)))
        {
            if(IsOpen&&draft!=null&&key.IsActionPressed(GameControls.Cancel))EditTalents(null);
            else if (IsOpen) Close();
            else if (launcher.IsVisibleInTree() && !launcher.Disabled) Open();
            else return false;
            GetViewport().SetInputAsHandled();
            return true;
        }
        return false;
    }

    void Turn(int next)
    {
        if (page == next || closing || next==ArtsPage&&!this.artsUnlocked()) return;
        page = next;equipmentSlot=null;draft=null;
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
        for (int i = 0; i < Chapters.Length; i++)
        {
            var tab = (Button)chapters.GetChild(i);
            tab.Text = Chapters[i];
            if(i==TrailsPage)tab.Visible=readTrails?.Invoke()!=null;
            if(i==QuestsPage)tab.Visible=readQuests!=null;
            tab.AddThemeColorOverride("font_color", i == page ? Gold : Light);
            tab.Disabled=i==ArtsPage&&!this.artsUnlocked();
            if(tab.Disabled)tab.TooltipText=NativeProfile.ArtsLockedReason;
        }
        Clear(journal);
        journal.Visible = page is DiscoveriesPage or ControlsPage or TrailsPage or QuestsPage;
        roster.Visible = details.Visible = figure.Visible = !journal.Visible;
        if(page==QuestsPage){RenderQuests();return;}
        if(page==TrailsPage){RenderTrails();return;}
        if(page==ControlsPage){RenderControls();return;}
        if(journal.Visible){RenderDiscoveries();return;}
        var hero = current[selected];
        figure.Texture = Portrait(hero, "figure");
        for (int i = 0; i < current.Length; i++)
        {
            var entry = current[i];
            int target = i;
            var button = Styled($"{(i == selected ? "◆" : "◇")}  {entry.Name}", Vector2.Zero, new(284, 68), page==CompanionsPage?20:22);
            if(page==TalentsPage&&inventory().Experience.Read(entry.Key).Available>0)
            {
                button.Text="✦  "+entry.Name;
                button.AddThemeColorOverride("font_color",Gold);
            }
            button.Icon = Portrait(entry, "face");
            button.ExpandIcon = true;
            button.AddThemeConstantOverride("icon_max_width", 48);
            button.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            button.TooltipText = entry.Name;
            button.Pressed += () =>
            {
                if (closing || selected == target) return;
                selected = target;equipmentSlot=null;draft=null;
                Render();
                ((Button)roster.GetChild(selected)).GrabFocus();
            };
            roster.AddChild(button);
        }

        if(page==TalentsPage){RenderTalents(hero);return;}
        Write(details, page==CompanionsPage?$"CARNET DE VOYAGE   ·   {selected+1} / {current.Length}":$"PROLOGUE   ·   {selected + 1} / {current.Length}   ·   HORS COMBAT", Vector2.Zero, Vector2.Zero, 20, Gold);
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
        if(page==CompanionsPage){RenderCompanionNotes(hero);return;}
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
                Write(details,$"{art.ExplorationManaCost} PM{(art.ManaPerSecond?" / seconde":" / utilisation")} · {hero.Mana}/{hero.Stats.Mana} PM",Vector2.Zero,new(560,34),20,Gold);
                if(art.CombatSkillKey==null)
                    Write(details,"Usage en combat indisponible.",Vector2.Zero,new(560,34),20,Gold);
                else
                {
                    Write(details,$"Combat · {art.CombatName??art.Name} · {art.CombatManaCost} PM",Vector2.Zero,new(560,34),20,Gold);
                    Write(details,art.CombatDescription,Vector2.Zero,new(560,76),22,Light);
                    Write(details,"Une invocation d’Art par personnage et par combat.",Vector2.Zero,new(560,32),19,Gold);
                }
            }
            if(toggleVeil!=null&&artsUnlocked()&&arts.Any(a=>a.ExplorationActionKey=="reveal-hidden"))
            {
                var activate=Styled(veilActive?.Invoke()==true?"Désactiver le voile":"Activer « À travers le voile »",Vector2.Zero,new(560,48),23);
                activate.Name="ToggleVeil";
                activate.Disabled=veilActive?.Invoke()!=true&&hero.Mana<=0;
                activate.Pressed+=()=>{if(!artsUnlocked()||closing)return;toggleVeil();Close();};
                details.AddChild(activate);
            }
            if(hero.Key=="mane"&&artsUnlocked())
            {
                var healTargets=new GridContainer{Columns=2};
                healTargets.AddThemeConstantOverride("h_separation",8);
                healTargets.AddThemeConstantOverride("v_separation",8);
                foreach(var ally in current)
                {
                    var target=ally.Key;
                    var heal=Styled($"{ally.Name.Split(' ')[0]} · {ally.Vitality}/{ally.Stats.MaxVitality} PV",Vector2.Zero,new(275,42),18);
                    heal.Name="Soothe-"+target;heal.TooltipText="Apaiser cet allié : restaure 10 PV pour 7 PM.";
                    heal.Disabled=!inventory().CanSoothe(target);
                    heal.Pressed+=()=>{
                        if(closing)return;
                        int amount=inventory().Soothe(target);
                        if(amount>0){inventoryChanged();current=entries();Render();}
                    };
                    healTargets.AddChild(heal);
                }
                details.AddChild(healTargets);
            }
            else Write(details,"Les Arts sont propres à chaque personnage. Leurs usages en exploration et au combat sont distincts des talents.",
                Vector2.Zero,new(560,90),22,Light);
            return;
        }
        if (page == 2)
        {
            RenderEquipment(hero);
            return;
        }
        var progression=inventory().Experience;
        var state=progression.PlanTalents(hero.Key);
        Write(details,$"Niveau {state.Level}    ·    {ExperienceInk.Balance(state.Hero.Remainder,progression.NextCost(hero.Key))} XP",Vector2.Zero,new(565,28),20,Gold);
        var stats = hero.Stats;
        Write(details, inventory().HasForestEquipment(hero.Key)?"Caractéristiques avec équipement":"Caractéristiques de base", Vector2.Zero, Vector2.Zero, 22, Gold);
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
        if(inventory().ExplorerEquipmentIntroduced)Stat("Esquive", inventory().GearBonuses(hero.Key).Evasion, "Chance d’esquiver une attaque.");
        Write(values, $"Charge  {stats.Charge} / 5", Vector2.Zero, new(262, 31), 25, Light).TooltipText = "La charge revient à zéro après chaque combat.";
        void Stat(string label, int value, string tip) =>
            Write(values, $"{label}  {value}", Vector2.Zero, new(262, 31), 25, Light).TooltipText = tip;
    }

    void RenderCompanionNotes(Entry hero)
    {
        Write(details,"Notes personnelles",Vector2.Zero,Vector2.Zero,32,Gold).AddThemeFontOverride("font",headings);
        var notes=NativeCompanionNotes.Read(hero.Key,inventory());
        if(notes.Length==0)
        {
            Write(details,"Aucune note personnelle consignée pour le moment.",Vector2.Zero,new(560,70),25,Light);
            Write(details,"Les informations s’ajoutent au fil des conversations.",Vector2.Zero,new(560,62),21,Gold);
            return;
        }
        var scroller=new ScrollContainer{CustomMinimumSize=new(580,448),HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical=SizeFlags.ShrinkBegin};
        details.AddChild(scroller);
        var track=new StyleBoxFlat{BgColor=new Color("#3d2c2b85"),ContentMarginLeft=3,ContentMarginRight=3};
        var grab=new StyleBoxFlat{BgColor=new Color("#ad8758cf"),ContentMarginLeft=3,ContentMarginRight=3};grab.SetCornerRadiusAll(2);
        var scrollbar=scroller.GetVScrollBar();
        scrollbar.AddThemeStyleboxOverride("scroll",track);
        foreach(var state in new[]{"grabber","grabber_highlight","grabber_pressed"})scrollbar.AddThemeStyleboxOverride(state,grab);
        var list=new VBoxContainer{CustomMinimumSize=new(550,0),SizeFlagsHorizontal=SizeFlags.ExpandFill};
        list.AddThemeConstantOverride("separation",6);scroller.AddChild(list);
        foreach(var group in notes.GroupBy(n=>n.Source))
        {
            foreach(var note in group)
            {
                Write(list,note.Heading,Vector2.Zero,new(550,28),24,Gold).AddThemeFontOverride("font",headings);
                Write(list,note.Text,Vector2.Zero,new(550,0),22,Light);
                var sep=new HSeparator();list.AddChild(sep);
            }
            Write(list,"Source : "+NativeCompanionNotes.SourceLabel(group.Key),Vector2.Zero,new(550,26),18,Gold);
        }
    }

    internal async Task VerifyTownNotes(Func<string,Task>? capture)
    {
        OpenCompanions();motion?.Kill();sheet.Hide();
        if(!CompanionsOpen)throw new InvalidOperationException("Carnet des connaissances non accessible dans la cité.");
        foreach(var (key,source) in new[]{("porteur",NativeCompanionNotes.SerpentsSource),("thomas",NativeCompanionNotes.EtherSource),("mina",NativeCompanionNotes.DreamLibrarySource)})
        {
            int i=Array.FindIndex(current,e=>e.Key==key);
            if(i<0)throw new InvalidOperationException("Compagnon absent "+key);
            if(selected!=i)((Button)roster.GetChild(i)).EmitSignal(Button.SignalName.Pressed);
            var note=NativeCompanionNotes.Read(key,inventory()).Single(n=>n.Source==source);
            var labels=details.FindChildren("*","Label",true,false).OfType<Label>().Select(l=>l.Text).ToArray();
            if(!labels.Contains(note.Text)||!labels.Contains("Source : "+NativeCompanionNotes.SourceLabel(source)))throw new InvalidOperationException("Note ou source manquante "+key);
            if(capture!=null&&key=="thomas")await capture("carnet-satyr");
        }
        motion?.Kill();FinishClose();
    }

    internal void VerifyCompanionNotes(bool learned)
    {
        if(!IsOpen)OpenCompanions();else Turn(CompanionsPage);
        if(!CompanionsOpen||chapters.GetCombinedMinimumSize().X>1232)
            throw new InvalidOperationException("Compagnons : chapitre manquant ou onglets hors du carnet.");
        for(int i=0;i<current.Length;i++)
        {
            if(selected!=i)((Button)roster.GetChild(i)).EmitSignal(Button.SignalName.Pressed);
            var notes=NativeCompanionNotes.Read(current[i].Key,inventory());
            var labels=details.FindChildren("*","Label",true,false).OfType<Label>().Select(l=>l.Text).ToArray();
            int expected=learned ? current[i].Key switch {"porteur"=>3,"mane"=>2,_=>0}:0;
            if(notes.Length!=expected||notes.Any(n=>!labels.Contains(n.Text))||
                labels.Any(t=>t.Contains("Aucune note personnelle",StringComparison.Ordinal))!=(expected==0))
                throw new InvalidOperationException("Notes prématurées, incomplètes ou dupliquées : "+current[i].Key);
        }
        motion?.Kill();FinishClose();
    }

    void RenderControls()
    {
        void Section(int x,int y,string title,params (string Keys,string Action)[] rows)
        {
            bool left=x<750;
            var accent=left?new Color("#704126"):Gold;
            var body=left?Ink:new Color("#f1dfbf");
            var header=Write(journal,title,new(x,y),new(555,46),34,accent);
            header.AddThemeFontOverride("font",headings);
            if(left)header.AddThemeColorOverride("font_shadow_color",Colors.Transparent);
            journal.AddChild(new ColorRect{Position=new(x,y+47),Size=new(540,1),Color=new Color(accent,.48f),MouseFilter=MouseFilterEnum.Ignore});
            y+=60;
            foreach(var (keys,action) in rows)
            {
                var key=Write(journal,keys,new(x,y),new(208,34),20,accent);
                if(left)key.AddThemeColorOverride("font_shadow_color",Colors.Transparent);
                Write(journal,action,new(x+212,y),new(350,34),20,body);
                y+=37;
            }
        }
        Section(113,200,"Exploration",("ZQSD · WASD","Marcher"),("Flèches · clic","Se déplacer"),
            (GameControls.Label(GameControls.Use),"Interagir ou parler"),("Tab","Interlocuteur ou repère de carte"),
            (GameControls.Label(GameControls.Book),"Ouvrir ou fermer le carnet"),
            (GameControls.Label(GameControls.Arts),"Arts disponibles"),(GameControls.Label(GameControls.Map),"Carte de No’Ooluth"),
            (GameControls.Label(GameControls.Save),"Sauvegarder si autorisé"),("Échap","Menu ou retour"));
        Section(113,622,"Dialogues",("E · Entrée · Espace","Lire la suite"),("Clic gauche","Avancer ou choisir"));
        Section(840,200,"Combat",("A · T","Attaque · Talents"),("R · O","Arts · Objets"),("D · P","Se déplacer · Attendre"),
            ("← → puis Entrée","Choisir une cible ou un rang"),("I","Fiches ennemies · ↑ ↓ talents"),("Clic · 1 à 9","Désigner une cible"),
            ("Maintenir Maj","Comparer les jauges"),("Échap","Revenir au choix précédent"));
        Section(840,555,"Menus et carnet",("Flèches","Parcourir les choix"),("Entrée","Valider"),
            ("Tab · Maj + Tab","Focus suivant ou précédent"),("Échap","Revenir ou fermer"));
    }

    void RenderDiscoveries()
    {
        var discoveries=NativeDiscoveries.Read(inventory());
        var selectedEntry=discoveries.FirstOrDefault(e=>e.Key==selectedDiscovery)??discoveries.FirstOrDefault();
        var softerInk=new Color("#745343");
        var pageGold=new Color("#d7ad73");
        var parchment=new Color("#f1dfbf");
        void Text(string words,Vector2 at,Vector2 bounds,int size,Color color,bool title=false)
        {
            var label=Write(journal,words,at,bounds,size,color);
            if(title)label.AddThemeFontOverride("font",headings);
            if(at.X<750)label.AddThemeColorOverride("font_shadow_color",Colors.Transparent);
        }
        void Rule(Vector2 at,float width,Color color)
        {
            journal.AddChild(new ColorRect{Color=color,Position=at,Size=new(width,1),MouseFilter=MouseFilterEnum.Ignore});
        }
        void Card(Vector2 at,Vector2 size,Color fill,Color edge)
        {
            var card=new Panel{Position=at,Size=size,MouseFilter=MouseFilterEnum.Ignore};
            var box=new StyleBoxFlat{BgColor=fill,BorderColor=edge};
            box.SetBorderWidthAll(1);
            box.SetCornerRadiusAll(5);
            card.AddThemeStyleboxOverride("panel",box);
            journal.AddChild(card);
        }
        Text("JOURNAL DE TERRAIN",new(116,204),new(555,23),19,softerInk);
        Text("Découvertes",new(109,230),new(568,66),58,Ink,true);
        Rule(new(114,309),528,new("#9d704b89"));

        if(selectedEntry is null)
        {
            Text("Aucune découverte consignée.",new(116,359),new(540,44),27,Ink);
            Text("Les inscriptions et découvertes apparaîtront ici après avoir été examinées.",new(116,418),new(500,98),23,softerInk);
            return;
        }
        selectedDiscovery=selectedEntry.Key;
        var list=new ScrollContainer {Position=new(111,337),Size=new(562,310),
            HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode=ScrollContainer.ScrollMode.Auto,FollowFocus=true};
        journal.AddChild(list);
        var rows=new VBoxContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};
        rows.AddThemeConstantOverride("separation",10);list.AddChild(rows);
        foreach(var discovery in discoveries)
        {
            var picked=discovery.Key==selectedDiscovery;
            var row=new PanelContainer{CustomMinimumSize=new(530,113),MouseFilter=MouseFilterEnum.Pass};
            var box=new StyleBoxFlat{BgColor=new Color(picked?"#4d2e312b":"#4d2e3118"),BorderColor=new Color("#9d704b89")};
            box.SetBorderWidthAll(1);box.SetCornerRadiusAll(5);row.AddThemeStyleboxOverride("panel",box);rows.AddChild(row);
            var col=new VBoxContainer();row.AddChild(col);
            var entry=Styled($"{(picked?"◆":"◇")}  {discovery.Title}",Vector2.Zero,new(522,63),30);
            entry.AddThemeFontOverride("font",headings);entry.Alignment=HorizontalAlignment.Left;
            foreach(var style in new[]{"normal","hover","pressed"})
                entry.AddThemeStyleboxOverride(style,new StyleBoxEmpty{ContentMarginLeft=18});
            foreach(var color in new[]{"font_color","font_hover_color","font_pressed_color","font_focus_color"})
                entry.AddThemeColorOverride(color,Ink);
            col.AddChild(entry);
            var summary=Write(col,$"    {discovery.Location}  ·  {(discovery.Resolved?"✦  RÉSOLUE":"OBSERVÉE")}",Vector2.Zero,new(498,34),21,softerInk);
            summary.AddThemeColorOverride("font_shadow_color",Colors.Transparent);
            entry.Pressed+=()=>
            {
                if(selectedDiscovery==discovery.Key)return;
                selectedDiscovery=discovery.Key;Render();
                journal.FindChildren("*","Button",true,false).OfType<Button>().FirstOrDefault(b=>b.Text.Contains(discovery.Title,StringComparison.Ordinal))?.GrabFocus();
            };
        }
        if(selectedEntry.Illustration is not null)
        {
            var sketch=TextureAt(journal,GD.Load<Texture2D>(selectedEntry.Illustration),new(452,650),new(160,105),true);
            sketch.Modulate=new Color(1f,1f,1f,.75f);
            Text("RELEVÉ DE TERRAIN",new(423,758),new(228,24),17,softerInk);
        }
        if(selectedEntry.Key.StartsWith("temple.library.",StringComparison.Ordinal)||selectedEntry.Key==NativePrologueInventory.SilentPrayerId)
        {
            Text(selectedEntry.Location.ToUpperInvariant(),new(841,208),new(570,26),20,pageGold);
            Text(selectedEntry.Title,new(837,245),new(603,70),34,Light,true);
            Rule(new(842,324),582,new("#dcab7181"));
            Card(new(838,352),new(588,382),new("#100d1555"),new("#c19a5e77"));
            var bookScroll=new ScrollContainer{Position=new(853,370),Size=new(558,selectedEntry.Illustration!=null?290:342),
                HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled,VerticalScrollMode=ScrollContainer.ScrollMode.Auto};
            journal.AddChild(bookScroll);
            var col=new VBoxContainer{CustomMinimumSize=new(530,0),SizeFlagsHorizontal=SizeFlags.ExpandFill};bookScroll.AddChild(col);
            var words=Write(col,selectedEntry.Clue,Vector2.Zero,new(525,0),23,parchment);
            words.AutowrapMode=TextServer.AutowrapMode.WordSmart;
            if(selectedEntry.Illustration!=null)
            {
                var sketch=Styled("Examiner l’esquisse",new(860,676),new(538,46),21);
                sketch.Pressed+=()=>EstrimViewer.Open(this);journal.AddChild(sketch);
            }
            return;
        }
        Text(selectedEntry.Location.ToUpperInvariant(),new(841,212),new(570,26),20,pageGold);
        Text(selectedEntry.Title,new(837,248),new(603,62),53,Light,true);
        Rule(new(842,324),582,new("#dcab7181"));
        Card(new(838,352),new(588,240),new("#100d1555"),new("#c19a5e77"));
        Text(selectedEntry.ClueHeading,new(861,374),new(528,24),18,pageGold);
        Text($"« {selectedEntry.Clue} »",new(861,418),new(534,131),26,parchment);
        if(selectedEntry.Resolved)
        {
            journal.AddChild(new NativeDiscoverySeal {Position=new(843,599),Size=new(34,34),MouseFilter=MouseFilterEnum.Ignore});
            Text($"RÉSOLUE · {selectedEntry.ResultHeading}",new(887,603),new(532,29),21,pageGold);
            Rule(new(842,648),582,new("#dcab715b"));
            Text(selectedEntry.Result!,new(847,666),new(555,90),25,Light);
        }
        else
            Text($"◇  OBSERVÉE · {selectedEntry.ObservedHeading}",new(843,610),new(570,28),21,pageGold);
    }

    internal void VerifySilentPrayerJournal()
    {
        OpenDiscoveries();selectedDiscovery=NativePrologueInventory.SilentPrayerId;Render();
        if(!journal.FindChildren("*","Label",true,false).OfType<Label>().Any(l=>l.Text.Contains("Ne viens pas à moi",StringComparison.Ordinal)))
            throw new InvalidOperationException("Inscription absente du carnet des découvertes.");
        motion?.Kill();FinishClose();
    }

    internal void VerifyLibraryJournal()
    {
        OpenDiscoveries();selectedDiscovery="temple.library.2";Render();
        var button=journal.FindChildren("*","Button",true,false).OfType<Button>()
            .Single(b=>b.Text=="Examiner l’esquisse");
        button.EmitSignal(Button.SignalName.Pressed);
        var viewer=GetNodeOrNull<EstrimViewer>("EstrimViewer")??throw new InvalidOperationException("Carte du journal absente.");
        viewer._Input(new InputEventKey{Pressed=true,Keycode=Key.Escape});
        motion?.Kill();FinishClose();
    }

    internal void VerifyOldRingEquipment()
    {
        var bag=inventory();OpenTo(2);
        var baseStats=current.ToDictionary(e=>e.Key,e=>e.Stats.MaxVitality);
        var currentHealth=current.ToDictionary(e=>e.Key,e=>e.Vitality);
        foreach(var key in new[]{"porteur","mane","thomas","mina"})
        {
            int target=Array.FindIndex(current,e=>e.Key==key);
            if(selected!=target)((Button)roster.GetChild(target)).EmitSignal(Button.SignalName.Pressed);
            var equip=details.FindChild("EquipOldRing",true,false) as Button??throw new InvalidOperationException("Bouton bague absent.");
            equip.EmitSignal(Button.SignalName.Pressed);
            if(bag.FernRingOwner!=key||current.Any(e=>e.Stats.MaxVitality!=baseStats[e.Key]+(e.Key==key?FernFinds.OldRingVitalityBonus:0)||
                e.Vitality!=currentHealth[e.Key]))throw new InvalidOperationException("La bague doit augmenter les PV maximum d’un seul héros sans soin. cible="+key+" porteur="+bag.FernRingOwner+" "+string.Join(";",current.Select(e=>e.Key+":"+e.Stats.MaxVitality+"/"+e.Vitality+" base="+baseStats[e.Key]+"/"+currentHealth[e.Key])));
            var combat=PrologueFollyEncounter.Start("Test",DateTimeOffset.UtcNow,bag).RequireActiveTacticalCombat();
            foreach(var ally in combat.Allies)
            {
                var actor=ally.SourceDefinitionKey=="character.player.self"?"porteur":ally.SourceDefinitionKey["character.".Length..];
                if(ally.MaxVitality!=baseStats[actor]+(actor==key?FernFinds.OldRingVitalityBonus:0))
                    throw new InvalidOperationException("La bague n'est pas appliquée au combat.");
            }
        }
        var snapshot=bag.Export();
        var filled=snapshot with{Companions=snapshot.Companions!.Select(c=>c.Key=="mina"?c with{Vitality=baseStats["mina"]+FernFinds.OldRingVitalityBonus}:c).ToArray()};
        var proof=NativePrologueInventory.Restore(filled);
        if(proof.VitalityFor("mina")!=baseStats["mina"]+FernFinds.OldRingVitalityBonus||!proof.UnequipFernRing("mina")||proof.VitalityFor("mina")!=baseStats["mina"])
            throw new InvalidOperationException("Le retrait doit plafonner la vitalité sans perte au-delà du maximum.");
        var remove=details.FindChild("EquipOldRing",true,false) as Button??throw new InvalidOperationException("Bouton de retrait absent.");
        remove.EmitSignal(Button.SignalName.Pressed);
        if(bag.FernRingOwner!=null||bag.MaxVitalityFor("mina")!=baseStats["mina"])throw new InvalidOperationException("Retrait de la bague impossible.");
        (details.FindChild("EquipOldRing",true,false) as Button)!.EmitSignal(Button.SignalName.Pressed);
        if(bag.FernRingOwner!="mina")throw new InvalidOperationException("Rééquipement impossible.");
        motion?.Kill();FinishClose();
    }

    void RenderEquipment(Entry hero)
    {
        var bag=inventory();
        if(bag.ExplorerEquipmentIntroduced){RenderForestEquipment(hero);return;}
        Write(details,"Équipement du prologue",Vector2.Zero,new(560,42),32,Gold).AddThemeFontOverride("font",headings);
        Write(details,"Tenue de départ · sans équipement du Palais",Vector2.Zero,new(560,50),23,Light);
        Write(details,"Anneau",Vector2.Zero,new(560,34),22,Gold);
        if(!bag.HasOldRing)
        {
            Write(details,"Emplacement libre.",Vector2.Zero,new(560,55),25,Light);return;
        }
        var owned=bag.FernRingOwner==hero.Key;
        var line=new HBoxContainer();details.AddChild(line);
        line.AddChild(EquipmentIcon(null,84,true));
        var captions=new VBoxContainer();line.AddChild(captions);
        Write(captions,"Vieille bague",Vector2.Zero,new(450,38),29,Light);
        Write(captions,"Commune · "+FernFinds.OldRingEffect,Vector2.Zero,new(450,32),23,Gold);
        var owner=bag.FernRingOwner is { } key?current.FirstOrDefault(e=>e.Key==key)?.Name:null;
        Write(details,owned?"Équipée par ce personnage.":owner==null?"Disponible dans le sac.":"Actuellement équipée par "+owner+".",
            Vector2.Zero,new(560,60),22,Light);
        var button=Styled(owned?"Retirer la bague":owner==null?"Équiper la bague":"Transférer la bague",Vector2.Zero,new(560,48),23);
        button.Name="EquipOldRing";
        button.Pressed+=()=>{
            if(closing)return;
            bool changed=owned?bag.UnequipFernRing(hero.Key):bag.EquipFernRing(hero.Key);
            if(changed){inventoryChanged();current=entries();Render();}
        };
        details.AddChild(button);
    }

    void RenderInventory()
    {
        var bag=inventory();
        Write(details,"Inventaire",Vector2.Zero,Vector2.Zero,46,Light).AddThemeFontOverride("font",headings);
        if(bag.HotelCrystalCollected||bag.PalaceShards>0)Write(details,$"Éclats du Palais : {bag.PalaceShards}",Vector2.Zero,Vector2.Zero,23,Gold);
        Write(details,$"Porteur : {bag.Vitality}/{bag.MaxVitality} PV",Vector2.Zero,Vector2.Zero,25,Gold);
        var groups=bag.Items.GroupBy(i=>i.DefinitionKey).OrderBy(g=>g.First().DisplayName).ToArray();
        if(groups.Length==0&&bag.ForestGearItems.Count==0){Write(details,"Votre sac est vide.",Vector2.Zero,Vector2.Zero,24,Light);return;}
        var scroller=new ScrollContainer{CustomMinimumSize=new(580,Math.Max(150,352-(bag.Count(HotelFinds.AppleKey)>0?108:0)-(bag.Count(EngravedStones.GreenKey)>0?52:0)-(bag.Count(ExpeditionFinds.ManaHerbKey)>0?82:0))),HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode=ScrollContainer.ScrollMode.Auto,FollowFocus=true};
        details.AddChild(scroller);
        var list=new VBoxContainer{CustomMinimumSize=new(540,0)};
        list.AddThemeConstantOverride("separation",10);scroller.AddChild(list);
        foreach(var group in groups)
        {
            var item=group.First();
            var row=new HBoxContainer {CustomMinimumSize=new(540,74)};
            row.AddThemeConstantOverride("separation",14);list.AddChild(row);
            var icon=new TextureRect {CustomMinimumSize=new(58,58),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,MouseFilter=MouseFilterEnum.Ignore};
            icon.Texture=item.DefinitionKey switch
            {
                NativePrologueInventory.PinKey=>NoOoluth.BasketIcon(),
                NoOoluthEquipment.HuskKey=>NoOoluth.HuskIcon(),
                HotelFinds.AppleKey=>GD.Load<Texture2D>("res://assets/noooluth-hotel/apple.png"),
                TempleLibraryFinds.HemlockKey=>GD.Load<Texture2D>("res://assets/noooluth/fieldwork/leaf.webp"),
                ClearingEncounter.HerbKey or ExpeditionFinds.ManaHerbKey=>GD.Load<Texture2D>("res://assets/clairiere/medicinale-violette.webp"),
                NativePrologueInventory.PencilKey=>GD.Load<Texture2D>("res://assets/temple/atrium/crayon-alex.webp"),
                EngravedStones.RedKey=>GD.Load<Texture2D>("res://assets/temple/atrium/pierre-rouge.webp"),
                EngravedStones.BlueKey=>GD.Load<Texture2D>("res://assets/temple/atrium/pierre-bleue.webp"),
                EngravedStones.GreenKey=>GD.Load<Texture2D>("res://assets/temple/lentilles/pierre-verte.webp"),
                FolieFinds.FragmentKey or FolieFinds.OldKey=>FolieFindArt.Texture(item.DefinitionKey),
                FernFinds.OldRingKey=>GD.Load<Texture2D>("res://assets/temple/faille/vieille-bague.webp"),
                _=>CampItemArt.Crystal()
            };
            var iconFrame=new PanelContainer{CustomMinimumSize=new(58,58),MouseFilter=Control.MouseFilterEnum.Ignore};
            var quality=new StyleBoxFlat{BgColor=new Color("17141e"),BorderColor=EquipmentRarity(item.Rarity.ToString())};
            quality.SetBorderWidthAll(2);quality.SetCornerRadiusAll(3);iconFrame.AddThemeStyleboxOverride("panel",quality);
            if(item.DefinitionKey==ExpeditionFinds.ManaHerbKey)icon.Modulate=new Color(.65f,.92f,1f);
            icon.CustomMinimumSize=new(50,50);iconFrame.AddChild(icon);
            row.AddChild(iconFrame);var words=new VBoxContainer();words.SizeFlagsHorizontal=SizeFlags.ExpandFill;row.AddChild(words);
            Write(words,$"{item.DisplayName} ×{group.Sum(i=>i.Quantity)}",Vector2.Zero,new(453,0),26,Light);
            var effect=item.DefinitionKey==NativePrologueInventory.PinKey?"Composant d’entretien":item.DefinitionKey==NoOoluthEquipment.HuskKey?"Matériau rare · À montrer à Arthur":item.DefinitionKey==HotelFinds.AppleKey?HotelFinds.AppleEffect:item.DefinitionKey==TempleLibraryFinds.HemlockKey?TempleLibraryFinds.HemlockEffect:item.DefinitionKey==ExpeditionFinds.ManaHerbKey?ExpeditionFinds.ManaHerbEffect:item.DefinitionKey==FernFinds.OldRingKey?FernFinds.OldRingEffect+(bag.FernRingOwner is { } owner?(" · Équipée par "+current.FirstOrDefault(e=>e.Key==owner)?.Name):" · Équipement libre"):FolieFinds.EffectLabel(item)??EngravedStones.EffectLabel(item)??(item.EffectType==RunItemEffectType.Heal?$"Restaure {item.EffectAmount} PV":item.DefinitionKey==NativePrologueInventory.PencilKey?"Objet de découverte":"Aucun effet");
            Write(words,$"Commune · {effect}",Vector2.Zero,new(453,0),21,Light);
            if(item.DefinitionKey is EngravedStones.RedKey or EngravedStones.BlueKey or EngravedStones.GreenKey or NativePrologueInventory.PencilKey or FolieFinds.FragmentKey or FolieFinds.OldKey or FernFinds.OldRingKey)
                Write(words,item.Description,Vector2.Zero,new(453,0),19,Gold);
        }
        foreach(var gearGroup in bag.ForestGearItems.GroupBy(g=>g.DefinitionKey).OrderBy(g=>NoOoluthEquipment.Find(g.Key)!.Name))
        {
            var def=NoOoluthEquipment.Find(gearGroup.Key)!;
            var row=new HBoxContainer {CustomMinimumSize=new(540,74)};row.AddThemeConstantOverride("separation",14);list.AddChild(row);
            row.AddChild(EquipmentIcon(def,58));var words=new VBoxContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};row.AddChild(words);
            Write(words,$"{def.Name} ×{gearGroup.Count()}",Vector2.Zero,new(453,0),24,Light);
            Write(words,$"{(def.Rarity=="Uncommon"?"Non commun":"Commune")} · {def.EffectLabel} · {gearGroup.Count(g=>g.EquippedBy!=null)} équipée(s)",Vector2.Zero,new(453,0),19,Light);
            if(def.Description is {} description)Write(words,description,Vector2.Zero,new(453,0),18,Gold);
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
        if(bag.Count(ExpeditionFinds.ManaHerbKey)>0)
        {
            Write(details,"Herbe de mana · choisir un allié",Vector2.Zero,Vector2.Zero,22,Gold);
            var targets=new HBoxContainer();targets.AddThemeConstantOverride("separation",6);details.AddChild(targets);
            foreach(var ally in current)
            {
                var key=ally.Key;var button=Styled(ally.Name.Split(' ')[0],Vector2.Zero,new(138,42),18);
                button.Name="UseManaHerb-"+key;button.Disabled=!bag.CanUseManaHerb(key);button.TooltipText=ExpeditionFinds.ManaHerbEffect;
                button.Pressed+=()=>{if(!closing&&bag.UseManaHerb(key)>0){inventoryChanged();current=entries();Render();}};
                targets.AddChild(button);
            }
        }
        if(bag.Count(HotelFinds.AppleKey)>0)
        {
            Write(details,"Pomme · choisir un allié",Vector2.Zero,Vector2.Zero,22,Gold);
            var appleTargets=new HBoxContainer();appleTargets.AddThemeConstantOverride("separation",6);details.AddChild(appleTargets);
            foreach(var ally in current)
            {
                var key=ally.Key;var button=Styled(ally.Name.Split(' ')[0],Vector2.Zero,new(138,42),18);
                button.Name="UseApple-"+key;button.Disabled=!bag.CanUseApple(key);button.TooltipText=HotelFinds.AppleEffect;
                button.Pressed+=()=>{if(closing)return;var restored=bag.UseApple(key);if(restored.Vitality+restored.Mana>0){inventoryChanged();current=entries();Render();}};
                appleTargets.AddChild(button);
            }
        }
        if(bag.Count(EngravedStones.GreenKey)>0)
        {
            var green=Styled("Utiliser une pierre verte sur le groupe",Vector2.Zero,new(560,48),23);
            green.Name="UseGreenStone";green.Disabled=!bag.CanUseGreenStone;
            green.TooltipText="Restaure jusqu’à 15 PV par allié vivant.";
            green.Pressed+=()=>{
                if(closing)return;
                if(bag.UseGreenStone()>0){inventoryChanged();current=entries();Render();}
            };
            details.AddChild(green);
        }
    }

    internal void VerifyDiscoveries(bool observed,bool resolved)
    {
        if(!IsOpen)Open();
        if(!IsOpen)throw new InvalidOperationException("Le Carnet n’est pas accessible pour vérifier les découvertes.");
        var tab=chapters.GetChildren().OfType<Button>().SingleOrDefault(b=>b.Text.Contains("Découvertes",StringComparison.Ordinal));
        if(tab is null)throw new InvalidOperationException("Le Carnet doit disposer du chapitre Découvertes.");
        tab.EmitSignal(Button.SignalName.Pressed);
        var labels=spread.FindChildren("*","Label",true,false).OfType<Label>().Where(l=>l.IsVisibleInTree()).Select(l=>l.Text).ToArray();
        if(labels.Any(t=>t.Contains(TempleScene.PriestessInscription,StringComparison.Ordinal))!=observed||
            labels.Any(t=>t.Contains(TempleScene.PriestessReward,StringComparison.Ordinal))!=resolved||
            labels.Any(t=>t.Contains("RÉSOLUE",StringComparison.Ordinal))!=resolved||
            journal.GetChildren().OfType<NativeDiscoverySeal>().Any(s=>s.IsVisibleInTree())!=resolved||
            labels.Any(t=>t.Contains("Aucune découverte consignée",StringComparison.Ordinal))==observed)
            throw new InvalidOperationException("Découvertes : indice, résultat et sceau doivent respecter l’état réel.");
        motion?.Kill();FinishClose();
    }

    internal void VerifyVeilCommand()
    {
        OpenArts();
        if(!IsOpen||page!=ArtsPage)throw new InvalidOperationException("Art déverrouillé : onglet indisponible.");
        var button=details.GetNodeOrNull<Button>("ToggleVeil")??throw new InvalidOperationException("Commande du Porteur absente.");
        button.EmitSignal(Button.SignalName.Pressed);
        motion?.Kill();FinishClose();
    }

    internal void VerifyGreenStoneCommand()
    {
        Open();Turn(3);
        var button=details.FindChild("UseGreenStone",true,false) as Button;
        if(!IsOpen||button==null||button.Disabled)throw new InvalidOperationException("Pierre verte indisponible dans le Carnet.");
        var bag=inventory();int count=bag.Count(EngravedStones.GreenKey);
        var before=entries().ToDictionary(e=>e.Key,e=>e.Vitality);
        button.EmitSignal(Button.SignalName.Pressed);
        if(bag.Count(EngravedStones.GreenKey)!=count-1||entries().Any(e=>e.Vitality!=Math.Min(e.Stats.MaxVitality,before[e.Key]+15)))
            throw new InvalidOperationException("La pierre verte doit soigner 15 PV à chaque membre sans dépasser son maximum.");
        motion?.Kill();FinishClose();
    }

    internal void VerifySootheCommand()
    {
        OpenArts();if(!IsOpen||page!=ArtsPage)throw new InvalidOperationException("Art inaccessible après la leçon.");
        int caster=Array.FindIndex(current,e=>e.Key=="mane");
        ((Button)roster.GetChild(caster)).EmitSignal(Button.SignalName.Pressed);
        var target=details.FindChild("Soothe-porteur",true,false) as Button;
        var full=details.FindChild("Soothe-mina",true,false) as Button;
        int before=inventory().Vitality, mana=inventory().ManaFor("mane");
        if(target==null||target.Disabled||full==null||!full.Disabled)throw new InvalidOperationException("Cibles d’Apaisement incorrectes.");
        target.EmitSignal(Button.SignalName.Pressed);
        if(inventory().Vitality!=before+10||inventory().ManaFor("mane")!=mana-7)
            throw new InvalidOperationException("La vraie commande du carnet doit soigner 10 PV pour 7 PM.");
        motion?.Kill();FinishClose();
    }

    internal void OpenHotelLootProof(){Open();if(!IsOpen)throw new InvalidOperationException("Carnet hôtel fermé.");Turn(3);motion?.Kill();sheet.Hide();}
    internal void VerifyHotelLootMenu()
    {
        var bag=inventory();var labels=details.FindChildren("*","Label",true,false).OfType<Label>().Select(l=>l.Text).ToArray();
        var button=details.FindChild("UseApple-porteur",true,false) as Button;
        if(!IsOpen||page!=3||!labels.Contains("Éclats du Palais : 15")||!labels.Contains("Pomme ×1")||!labels.Contains("Commune · "+HotelFinds.AppleEffect)||button==null||button.Disabled)throw new InvalidOperationException("Pomme ou monnaie absente du carnet.");
        int before=bag.Mana;int expected=Math.Min(5,bag.MaxMana-before);button.EmitSignal(Button.SignalName.Pressed);
        if(bag.Mana-before!=expected||bag.Count(HotelFinds.AppleKey)!=0||bag.PalaceShards!=15)throw new InvalidOperationException("La vraie commande pomme ne restaure pas les PM.");
        motion?.Kill();FinishClose();Godot.GD.Print("NOOOLUTH_HOTEL_LOOT_MENU_OK : monnaie, description, ciblage et consommation réels.");
    }
    internal void VerifyInventory(int herbs,int trinkets)
    {
        Open();Turn(3);
        var currentBag=inventory();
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
        if(!chapters.GetChildren().OfType<Button>().Any(b=>b.Text.Contains("Compagnons",StringComparison.Ordinal)))throw new InvalidOperationException("Le chapitre Compagnons est absent.");
        ((Button)chapters.GetChild(ControlsPage)).EmitSignal(Button.SignalName.Pressed);
        if(page!=ControlsPage||!journal.Visible||chapters.GetCombinedMinimumSize().X>1232||
            !journal.GetChildren().OfType<Label>().Any(l=>l.Text=="Combat"))
            throw new InvalidOperationException($"Commandes du carnet : page {page}, largeur {chapters.GetCombinedMinimumSize().X}, journal {journal.Visible}.");
        Turn(1);
        GD.Print("NOTEBOOK_COMMANDS_OK");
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
        if (page != 2 || !details.GetChildren().OfType<Label>().Any(label => label.Text.Contains("Tenue de départ"))||
            !details.GetChildren().OfType<Label>().Any(label=>label.Text=="Emplacement libre.")||details.FindChild("EquipOldRing",true,false)!=null)
            throw new InvalidOperationException("Carnet : page Équipement.");
        ((Button)chapters.GetChild(TalentsPage)).EmitSignal(Button.SignalName.Pressed);
        if(page!=TalentsPage||!details.GetChildren().OfType<Label>().Any(l=>l.Text=="Talents"))
            throw new InvalidOperationException("Carnet : page Talents absente.");
        var artsTab=(Button)chapters.GetChild(ArtsPage);
        if(!artsTab.Disabled||artsUnlocked()||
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
