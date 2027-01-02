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
    readonly TextureRect sheet,folioBackground;
    readonly Panel horizonQuestSurface;
    readonly Func<Entry[]> entries;
    readonly Action inventoryChanged;
    readonly Func<bool> artsUnlocked;
    readonly Func<NativePrologueInventory> inventory;
    readonly Action? toggleVeil;
    readonly Func<bool>? veilActive;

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
            new("porteur", CampaignHeroNames.Display("character.player.self", givenName), sessionInventory.EffectiveStatsFor("porteur"),
                sessionInventory.Vitality,sessionInventory.Mana),
        };
        // A prologue recruitment only reveals the reference sheet; it does not
        // grant Hall equipment, skills, rewards, or permanent companions.
        if (phase >= 2)
        {
            var definitions = CampaignStarterRoster.Create().ToDictionary(entry => entry.Slug, StringComparer.Ordinal);
            foreach (string key in NativePrologueInventory.ExplorationParty(phase).Skip(1))
            {
                var definition = definitions[key];
                var s = definition.Stats;
                result.Add(new(key, CampaignHeroNames.Display($"character.{key}", definition.Name),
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
        folioBackground=TextureAt(spread,folio,Vector2.Zero,spread.Size);
        horizonQuestSurface=new Panel{Size=spread.Size,MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false};
        horizonQuestSurface.AddThemeStyleboxOverride("panel",HorizonDialog.Style(new Color("111525e8"),new Color("bc9d6964")));
        spread.AddChild(horizonQuestSurface);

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

        InstallWorkspace();
        sheet = TextureAt(spread, cover, new(spread.Size.X / 2f, 0), new(spread.Size.X / 2f, spread.Size.Y));
        sheet.Hide();
        Hide();
        launcher.Pressed += Open;
    }

    static Button Styled(string text, Vector2 at, Vector2 size, int font)
    {
        var b = new Button { Text = text, Position = at, CustomMinimumSize = size };
        NativeUi.StyleButton(b);
        b.AddThemeFontSizeOverride("font_size", NativeTypography.FromLegacy(font));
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
        text.AddThemeFontSizeOverride("font_size", NativeTypography.FromLegacy(font));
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

    internal void Open() => OpenTo(discovery.Visible&&pointOwner!=null?TalentsPage:0);
    internal void OpenArts() => OpenTo(ArtsPage);
    internal void OpenDiscoveries() => OpenTo(DiscoveriesPage);
    internal bool DiscoveriesOpen => IsOpen&&page==DiscoveriesPage;
    internal void OpenCompanions()=>OpenTo(CompanionsPage);
    internal bool CompanionsOpen=>IsOpen&&page==CompanionsPage;

    private void OpenTo(int initialPage,bool fromPause=false)
    {
        if (IsOpen || (!fromPause&&(!launcher.Visible||launcher.Disabled)) ||
            initialPage==ArtsPage&&!this.artsUnlocked()) return;
        current = entries();
        if (current.Length == 0) return;
        selected = initialPage==TalentsPage?Math.Max(0,Array.FindIndex(current,e=>CharacterArts.CanonicalOwner(e.Key)==pointOwner)):0;
        draft=null;
        if(discovery.Visible){discovery.Hide();remaining=0;}
        selectedDiscovery=null;
        selectedTrail=NativeProfile.NoOoluth?.Pin?.Id;
        fromBag=false;
        page = initialPage;
        closing = false;
        Show();
        Render();
        ((Button)chapters.GetChild(page)).GrabFocus();
        if(workspace.Visible||PlayerPreferences.Current.Reduced){sheet.Hide();return;}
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
        if(TalentLockOpen){CloseTalentLock();return;}
        closing = true;
        motion?.Kill();
        if(workspace.Visible||PlayerPreferences.Current.Reduced){FinishClose();return;}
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
        if(launcher.FocusMode!=FocusModeEnum.None&&launcher.IsVisibleInTree())launcher.GrabFocus();
        else GetViewport().GuiGetFocusOwner()?.ReleaseFocus();
    }

    public override void _Input(InputEvent e)
    {
        if (!IsOpen || e is not InputEventKey { Pressed: true, Echo: false } key) return;
        if(closing){GetViewport().SetInputAsHandled();return;}
        if(HandleTalentLock(key))return;
        if(page==3&&bagSearch.HasFocus())
        {
            if(key.IsActionPressed(GameControls.Cancel)||key.Keycode==Key.Enter)
            {FocusItem();GetViewport().SetInputAsHandled();}
            return;
        }
        if(page is 2 or ArtsPage or TalentsPage&&key.Keycode is Key.Q or Key.E)
        {
            ChangePerson((selected+(key.Keycode==Key.Q?current.Length-1:1))%current.Length);
            GetViewport().SetInputAsHandled();return;
        }
        if(page==3&&!key.CtrlPressed&&key.Keycode==GameControls.FavoriteKey&&bagSelected!=null)
        {
            ToggleFavorite(bagSelected);GetViewport().SetInputAsHandled();return;
        }
        if(page==3&&key.CtrlPressed&&key.Keycode==Key.F)
        {
            bagSearch.GrabFocus();bagSearch.SelectAll();GetViewport().SetInputAsHandled();return;
        }
        if (key.Keycode == Key.Tab)
        {
            var buttons = spread.FindChildren("*","Button",true,false).OfType<Button>()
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
        if(IsOpen&&HandleTalentLock(key))return true;
        if(IsOpen&&page==3&&bagSearch.HasFocus())return false;
        if(IsOpen&&page==2&&key.IsActionPressed(GameControls.Cancel)&&(confirming||fromBag))
        {
            if(confirming)PreviewGear();else Turn(3);
            GetViewport().SetInputAsHandled();return true;
        }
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
        if(page==3)offset=shelfScroll?.ScrollVertical??0;
        if(next!=2)fromBag=false;
        page = next;draft=null;
        Render();
        motion?.Kill();
        sheet.Hide();
        ((Button)chapters.GetChild(page)).GrabFocus();
    }

    static void Clear(Control parent)=>ExpeditionUi.Clear(parent);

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
        Clear(details);
        Navigation();
        Clear(journal);
        bool questPage=page==QuestsPage;
        folioBackground.Visible=!questPage;horizonQuestSurface.Visible=questPage;
        spread.Scale=questPage?new Vector2(.88f,.88f):Vector2.One;
        spread.Position=questPage?(new Vector2(1672,941)-spread.Size*spread.Scale)/2:new Vector2(65,36);
        journal.Visible = page is DiscoveriesPage or ControlsPage or TrailsPage or QuestsPage;
        roster.Visible = details.Visible = figure.Visible = !journal.Visible&&!workspace.Visible;
        if(workspace.Visible)return;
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


        Write(details, page==CompanionsPage?$"CARNET DE VOYAGE   ·   {selected+1} / {current.Length}":$"ÉQUIPE   ·   {selected + 1} / {current.Length}   ·   HORS COMBAT", Vector2.Zero, Vector2.Zero, 20, Gold);
        Write(details, hero.Name, Vector2.Zero, new(590, 45), 46, Light).AddThemeFontOverride("font", headings);
        if(page==CompanionsPage){RenderCompanionNotes(hero);return;}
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
        if(hero.Key=="porteur")Write(values,$"Endurance  {(int)Math.Ceiling(inventory().Endurance)} / {inventory().MaxEnduranceFor(hero.Key)}",Vector2.Zero,new(262,31),25,Light).TooltipText="Maintenir Maj pour courir ; récupère hors course.";
        else Stat("Endurance",inventory().MaxEnduranceFor(hero.Key),"Capacité d’exploration, utilisée par le meneur.");
        if(inventory().EquipmentAvailable)Stat("Esquive", inventory().GearBonuses(hero.Key).Evasion, "Chance d’esquiver une attaque.");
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
            ("Maintenir Maj","Courir · endurance"),(GameControls.Label(GameControls.Use),"Interagir ou parler"),("Tab","Interlocuteur ou repère de carte"),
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
            if(selected!=target)((Button)wearer.FindChild("Wearer-"+key,true,false)!).EmitSignal(Button.SignalName.Pressed);
            pieces.Single(p=>p.Key.Id==null).Value.EmitSignal(Button.SignalName.Pressed);
            PressGear();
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
        PressGear();
        if(bag.FernRingOwner!=null||bag.MaxVitalityFor("mina")!=baseStats["mina"])throw new InvalidOperationException("Retrait de la bague impossible.");
        PressGear();
        if(bag.FernRingOwner!="mina")throw new InvalidOperationException("Rééquipement impossible.");
        motion?.Kill();FinishClose();
    }

    internal void VerifyDiscoveries(bool observed,bool resolved)
    {
        if(!IsOpen)Open();
        if(!IsOpen)throw new InvalidOperationException("Le Carnet n’est pas accessible pour vérifier les découvertes.");
        var tab=chapters.GetChild(DiscoveriesPage) as Button;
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
        var button=content.FindChild("ToggleVeil",true,false) as Button??throw new InvalidOperationException("Commande du Porteur absente.");
        button.EmitSignal(Button.SignalName.Pressed);
        motion?.Kill();FinishClose();
    }

    internal void VerifyGreenStoneCommand()
    {
        Open();Turn(3);
        tiles[EngravedStones.GreenKey].EmitSignal(Button.SignalName.Pressed);
        var button=inspector.FindChild("UseGreenStone",true,false) as Button;
        if(!IsOpen||button==null||button.Disabled)throw new InvalidOperationException("Pierre verte indisponible dans le Carnet.");
        var bag=inventory();int count=bag.Count(EngravedStones.GreenKey);
        var before=entries().ToDictionary(e=>e.Key,e=>e.Vitality);
        button.EmitSignal(Button.SignalName.Pressed);
        if(bag.Count(EngravedStones.GreenKey)!=count-1||entries().Any(e=>e.Vitality!=Math.Min(e.Stats.MaxVitality,before[e.Key]+EngravedStones.GreenAmount)))
            throw new InvalidOperationException("La pierre verte doit soigner 120 PV à chaque membre sans dépasser son maximum.");
        motion?.Kill();FinishClose();
    }

    internal void VerifySootheCommand()
    {
        OpenArts();if(!IsOpen||page!=ArtsPage)throw new InvalidOperationException("Art inaccessible après la leçon.");
        int caster=Array.FindIndex(current,e=>e.Key=="mane");
        ((Button)wearer.FindChild("Wearer-"+current[caster].Key,true,false)!).EmitSignal(Button.SignalName.Pressed);
        var target=content.FindChild("Soothe-porteur",true,false) as Button;
        var full=content.FindChild("Soothe-mina",true,false) as Button;
        int before=inventory().Vitality, mana=inventory().ManaFor("mane");
        if(target==null||target.Disabled||full==null||!full.Disabled)throw new InvalidOperationException("Cibles d’Apaisement incorrectes.");
        target.EmitSignal(Button.SignalName.Pressed);
        if(inventory().Vitality!=Math.Min(inventory().MaxVitality,before+100)||inventory().ManaFor("mane")!=mana-35)
            throw new InvalidOperationException("La vraie commande du carnet doit soigner 100 PV pour 35 PM.");
        motion?.Kill();FinishClose();
    }

    internal void OpenHotelLootProof(){Open();if(!IsOpen)throw new InvalidOperationException("Carnet hôtel fermé.");Turn(3);motion?.Kill();sheet.Hide();}
    internal void VerifyHotelLootMenu()
    {
        tiles[HotelFinds.AppleKey].EmitSignal(Button.SignalName.Pressed);
        var bag=inventory();var labels=content.FindChildren("*","Label",true,false).OfType<Label>().Select(l=>l.Text).ToArray();
        var button=inspector.FindChild("Remedy-porteur",true,false) as Button;
        if(!IsOpen||page!=3||!labels.Contains("Éclats du Palais : 15")||!labels.Contains("Pomme ×1")||!labels.Contains("Commune · "+HotelFinds.AppleEffect)||button==null||button.Disabled)throw new InvalidOperationException("Pomme ou monnaie absente du carnet.");
        int before=bag.Mana;int expected=Math.Min(HotelFinds.AppleMana,bag.MaxMana-before);button.EmitSignal(Button.SignalName.Pressed);
        if(bag.Mana-before!=expected||bag.Count(HotelFinds.AppleKey)!=0||bag.PalaceShards!=15)throw new InvalidOperationException("La vraie commande pomme ne restaure pas les PM.");
        motion?.Kill();FinishClose();Godot.GD.Print("NOOOLUTH_HOTEL_LOOT_MENU_OK : monnaie, description, ciblage et consommation réels.");
    }
    internal void VerifyInventory(int herbs,int trinkets)
    {
        Open();Turn(3);
        var currentBag=inventory();
        string[] InspectItem(string key)
        {
            tiles[key].EmitSignal(Button.SignalName.Pressed);
            return inspector.FindChildren("*","Label",true,false).OfType<Label>().Select(l=>l.Text).ToArray();
        }
        var labels=InspectItem(NativePrologueInventory.TrinketKey).Concat(InspectItem(ClearingEncounter.HerbKey)).ToArray();
        var useHerbButton=inspector.FindChild("Remedy-porteur",true,false) as Button;
        if(!IsOpen||page!=3||!labels.Any(t=>t==$"Herbe médicinale ×{herbs}")||!labels.Any(t=>t==$"Babiole du camp ×{trinkets}")||
            !labels.Contains("Commune · Restaure 180 PV")||!labels.Contains("Commune · Aucun effet")||labels.Any(t=>t.Contains("Prix",StringComparison.OrdinalIgnoreCase))||
            useHerbButton==null||useHerbButton.Disabled==currentBag.CanUseHerb)
            throw new InvalidOperationException("Inventaire : les objets, leur rareté, leur effet ou l’absence de prix sont incorrects.");
        if(currentBag.CanUseHerb)
        {
            int expected=Math.Min(180,currentBag.MaxVitality-currentBag.Vitality),before=currentBag.Vitality;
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
        if(page!=0||content.FindChildren("Gallery-*","Button",true,false).Count!=expectedRoster)
            throw new InvalidOperationException("Galerie de l’équipe incomplète.");
        ((Button)content.FindChild("Gallery-porteur",true,false)!).EmitSignal(Button.SignalName.Pressed);
        var expectedStats=inventory().EffectiveStatsFor("porteur");
        if (!IsOpen || current.Length != expectedRoster || roster.GetChildCount() != expectedRoster ||
            page != 1 || figure.Texture is null || current[0].Stats.MaxVitality != expectedStats.MaxVitality ||
            current[0].Stats.Mana != expectedStats.Mana || current[0].Stats.AttackPower != expectedStats.AttackPower)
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
                !details.GetChildren().OfType<Label>().Any(label => label.Text.Contains(inventory().MaxVitalityFor("mane").ToString()) && label.Text.Contains(inventory().MaxManaFor("mane").ToString())))
                throw new InvalidOperationException("Carnet : sélection de la fiche de Hizumi.");
        }
        ((Button)chapters.GetChild(0)).EmitSignal(Button.SignalName.Pressed);
        if (page != 0 || content.FindChildren("Gallery-*","Button",true,false).Count!=expectedRoster)
            throw new InvalidOperationException("Carnet : page Équipe.");
        ((Button)chapters.GetChild(2)).EmitSignal(Button.SignalName.Pressed);
        if(page!=2||(inventory().PrologueEquipmentGranted?
            slotButtons.Count!=12||inventory().Worn("porteur",ForestSlot.Torso)==null:
            !content.GetChildren().OfType<Label>().Any(l=>l.Text=="Tenue de départ")||slotButtons[ForestSlot.Ring].TooltipText!="Emplacement libre."||pieces.Count!=0))
            throw new InvalidOperationException("Carnet : page Équipement.");
        if(inventory().PrologueEquipmentGranted)
        {
            foreach(var d in NoOoluthEquipment.PrologueKit())
                if(!slotButtons.TryGetValue(d.Slot,out var slot)||!slot.GetChildren().OfType<TextureRect>().Any(t=>t.Texture!=null)||
                    !slot.TooltipText.Contains(d.Name,StringComparison.Ordinal))
                    throw new InvalidOperationException("Carnet : pièce de départ non affichée "+d.Key);
            GD.Print("PROLOGUE_STARTER_GEAR_UI_OK");
        }
        ((Button)chapters.GetChild(TalentsPage)).EmitSignal(Button.SignalName.Pressed);
        if(page!=TalentsPage||!skillList.GetChildren().OfType<Label>().Any(l=>l.Text=="Talents"))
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
