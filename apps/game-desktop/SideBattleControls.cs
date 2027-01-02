using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Application.Runs;
using Leds.GameEngine.Domain.Runs;
using Order = SideBattleSession.Order;

public partial class SideBattle
{
    private sealed record Choice(Order Order, Guid[] Targets, IReadOnlyCollection<TacticalTargetPreviewDto>? Previews,
        Guid[]? WireCenters=null,IReadOnlyDictionary<Guid,IReadOnlyList<Guid>>? Affected=null)
    {
        internal Guid WireTarget(Guid displayed)=>WireCenters is {Length:1} ? WireCenters[0] : displayed;
        internal IReadOnlyList<Guid> Recipients(Guid displayed)=>Affected?.GetValueOrDefault(WireTarget(displayed))??[displayed];
    }
    private IReadOnlyList<Guid> HorizonRecipients=>selection?.Recipients(keyboardTarget)??[];
    private Choice? selection;
    private Guid keyboardTarget;
    private bool developerMode;
    private readonly List<Button> buttons = [];
    private int page;
    private string heading = "";
    private Rect2 dock;
    private readonly Dictionary<Key,Button> shortcuts=[];
    private void Pick(Order order, IEnumerable<Guid> targets, IReadOnlyCollection<TacticalTargetPreviewDto>? preview, string title)
    {
        var centers=targets.Distinct().ToArray();if(centers.Length==0)return;
        var skill=Active?.Combatant.Skills.FirstOrDefault(x=>x.Key==order.Key);
        var art=Active?.Arts?.FirstOrDefault(x=>x.Key==order.Key);
        var item=order.Item is Guid itemId?view.UsableBattleItems.FirstOrDefault(x=>x.ItemId==itemId):null;
        var type=skill?.TargetingType??art?.TargetingType??item?.TargetingType;
        var affected=skill?.AffectedTargetsByCenter;
        bool global=type is "AllEnemies" or "AllAllies";
        // A map skill's protocol center is the caster. Expose actual recipients
        // to the player without ever submitting an illegal center to the engine.
        Guid[] displayed=centers;
        if(global && centers.Length==1 && affected?.GetValueOrDefault(centers[0]) is {Count:>0} actual)displayed=actual.Distinct().ToArray();
        if(global && affected==null)affected=centers.ToDictionary(c=>c,c=>(IReadOnlyList<Guid>)displayed);
        keyboardTarget=displayed.First();
        selection = new(order, displayed, preview, centers, affected); hint = title; panel = "target"; Controls();
    }
    private void CancelTarget()=>Browse("");
    private void Attack()
    {
        if (Active?.BasicAttack is not { } attack || attack.UnavailableReason != null) return;
        Pick(new(TacticalBasicAttack.Key, Active.Combatant.Id), attack.LegalTargetIds, attack.TargetPreviews, "Attaque");
    }
    private void Choose(Guid id)
    {
        if (selection is not { } s || !s.Targets.Contains(id)) return;
        var order = s.Order with { Target = s.WireTarget(id) };
        if(order.Key==CombatArts.TelekinesisSkill)
        {
            selection=s with {Order=order};panel="art-direction";Controls();return;
        }
        Submit(order);
    }
    private void Browse(string key,string? tab=null)
    {
        if(key=="meter"&&!developerMode)return;
        CaptureHorizonReturn(key);
        if(IsHorizonModalPanel(key))
        {
            if(tab!=null)horizonTab=tab;
            else if(!IsHorizonModalPanel(panel))horizonTab="Essentiel";
        }
        if(key=="arts"&&!(Active is { } actor&&CharacterArts.CanAccess(actor.Combatant.SourceDefinitionKey,view.ArtsIntroduced)))return;
        if (key == "move") OpenRanks();
        selection = null; hint = ""; panel = key; page = 0; Controls();
    }
    private Button Btn(string label, Action action, float x, float y, float width, string? reason = null,bool command=false)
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
        if(command)b.AddThemeFontOverride("font",serif);
        int size=command?23:17;
        var font=b.GetThemeFont("font");
        while(size>13&&font.GetStringSize(label,fontSize:size).X>width-12)size--;
        b.AddThemeFontSizeOverride("font_size",size);
        if(reason==null&&font.GetStringSize(label,fontSize:size).X>width-12)b.TooltipText=label;
        b.AddThemeColorOverride("font_disabled_color",new("b2a9a5"));
        b.AddThemeColorOverride("font_hover_color",gold);
        b.AddThemeColorOverride("font_focus_color",gold);
        b.AddThemeColorOverride("font_color", ink);
        foreach (var state in new[] { "normal", "hover", "focus", "pressed", "disabled" })
        {
            var on = state is "hover" or "focus" or "pressed";
            var style=new StyleBoxFlat{BgColor=on?new("62462cdd"):state=="disabled"?new("141522c7"):HorizonLayout.Glass,
                BorderColor=on?gold:new("ac915e85"),BorderWidthTop=command?0:1,BorderWidthBottom=on?2:command?0:1};
            if(state=="focus"){style.BorderWidthLeft=2;style.BorderWidthRight=2;}
            style.SetCornerRadiusAll(3);
            b.AddThemeStyleboxOverride(state,style);
        }
        if(label.Contains("Échap",StringComparison.Ordinal))NativeUi.StyleShortcut(b);
        b.Pressed += () => { if (!busy && !b.IsQueuedForDeletion()) action(); };
        buttons.Add(b); AddChild(b); return b;
    }
    private void Controls()
    {
        foreach (var b in buttons) { b.Hide(); b.QueueFree(); }
        buttons.Clear();actionCards.Clear();reading=null;shortcuts.Clear();dock=default;ResetItemPanel();
        if(HorizonModalControls())return;
        if(DreamControls()||ScriptedControls()||RewardControls()||TutorialControls())return;
        if(!Ended&&!IsClearing&&stage!=BattleStage.MinaDream&&phase=="ready")
        {
            var flee=HorizonLayout.FleeButton;
            bool enabled=phase=="ready"&&!busy&&view.CanFlee&&Active?.Combatant.Side=="Player"&&panel is "" or "inspect";
            var b=Btn("Fuir",()=>{if(view.CanFlee&&Active is {} hero)Submit(new("flee",hero.Combatant.Id));},flee.Position.X,flee.Position.Y,flee.Size.X,
                enabled?null:"Disponible au tour d’un allié au rang arrière.",command:true);
            b.Size=flee.Size;b.Icon=HorizonAtlasIcon("wings");b.ExpandIcon=true;b.AddThemeConstantOverride("icon_max_width",18);
            if(enabled)shortcuts[Key.F]=b;
        }
        if (phase=="turn") return;
        if (phase=="opening") { Btn("Passer  ·  Échap", Next, 1450, 856, 185); return; }
        if (phase is "action" or "enemy-choice") return;
        if (panel is "journal" or "meter" or "menu")
        {
            Btn("Retour", () => Browse(""), 1080, 675, 150);
            if (panel == "menu" && bound == null)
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
        if(ShowingVictory){VictoryButtons();return;}
        if (Ended)
        {
            if(developerMode) Btn("Bilan des dégâts", () => Browse("meter"), 618, 566, 205);
            Btn("Continuer   →", Finish, developerMode?840:724, 566, developerMode?205:224); return;
        }
        if(TutorialAction is null or ClearingEncounter.InspectAction)
        {
            var f=HorizonLayout.R(1510,21,112,38);Btn("◉ Fiches",()=>Profile(),f.Position.X,f.Position.Y,f.Size.X,command:true).Size=f.Size;
        }
        if(TutorialAction==null)
        {
            var st=HorizonLayout.R(1630,21,105,38);var owner=party.Select(u=>u.Combatant).FirstOrDefault(c=>VisibleStatuses(c).Length>0)??roster.Select(u=>u.Combatant).FirstOrDefault(c=>VisibleStatuses(c).Length>0);
            Btn("✦ États",()=>{if(owner!=null)OpenStatus(new StatusHit(owner.Id,null,default));},st.Position.X,st.Position.Y,st.Size.X,owner==null?"Aucun état actif":null,command:true).Size=st.Size;
        }
        var j=HorizonLayout.R(1743,21,145,38);Btn("Journal",()=>Browse("journal"),j.Position.X,j.Position.Y,j.Size.X,command:true).Size=j.Size;
        if(developerMode) Btn("Compteur de dégâts", () => Browse("meter"), 1440,58,188);
        if (Active is not { } a) return;
        var id = a.Combatant.Id;
        var options = new List<(string Label, Action Act, string? Reason)>();
        void Add(string text, Action act, string? reason = null) => options.Add((text, act, reason));
        string? LessonLock(string key) => TutorialAction is { } required && required != key
            ? "Disponible après cette étape du tutoriel." : null;
        void Cast(CombatantSkillRuntimeDto skill, string? register = null)
        {
            var order = new Order(skill.Key, id, Register: register);
            Pick(order, skill.LegalTargetIds ?? [], skill.TargetPreviews, skill.DisplayName);
        }
        heading = a.Combatant.DisplayName;
        switch (panel)
        {
            case "target":
                heading = hint + "   ·   Choisis une cible";
                break;
            case "register":
                heading = "Choisis un élément";
                var spell = a.Combatant.Skills.Single(s => s.Key == hint);
                foreach (var r in spell.RegisterChoices!) Add(BattleDossierPanel.ElementLabel(r), () => Cast(spell, r));
                break;
            case "move":
                RankControls();
                return;
            case "mobile":
                heading = "Garde mobile";
                foreach (var r in view.CounterGuard!.MobileRanks!)
                    Add(Rank(r), () => Submit(new("counter", id, Rank: r)));
                break;
            case "items":
                BattleItemControls(id);
                return;
            case "art-direction":
                heading="Télékinésie · Choisis une direction";
                var tele=a.Arts?.FirstOrDefault(art=>art.Key==CombatArts.TelekinesisSkill);
                if(selection?.Order.Target is { } selected && tele?.Directions?.GetValueOrDefault(selected) is { } choices)
                {
                    foreach(var direction in choices)
                    {
                        var order=selection.Order with {Register=direction};
                        Add(direction=="advance"?"Avancer":"Repousser",()=>Submit(order));
                    }
                }
                break;
            case "arts":
                foreach(var art in a.Arts??[])
                    Add(art.DisplayName,()=>
                    {
                        var order=new Order(art.Key,id);
                        Pick(order,art.LegalTargetIds,art.TargetPreviews,art.DisplayName);
                    },LessonLock("arts")??art.UnavailableReason);
                heading=options.Count==0?"Aucun Art utilisable en combat":
                    a.Arts?.FirstOrDefault()?.UnavailableReason ?? "Arts    ·    Une utilisation par personnage et par combat";
                break;
            case "skills":
                foreach (var s in a.Combatant.Skills.Where(s => !TacticalBasicAttack.IsAnyBasicKey(s.Key)
                    && s.Key is not ("skill.basic.guard" or "action.basic.guard")
                    && !CharacterArts.IsCombatArtKey(s.Key)))
                {
                    var cd = a.SkillCooldowns.GetValueOrDefault(s.Key);
                    Add(s.DisplayName + (cd > 0 ? $" · {cd} t." : ""), () =>
                    {
                        if (s.RegisterChoices?.Count > 0) { panel = "register"; page = 0; hint = s.Key; Controls(); }
                        else Cast(s);
                    }, LessonLock(s.Key) ?? s.UnavailableReason ?? (cd > 0 ? "Recharge" : s.LegalTargetIds?.Count > 0 ? null : "Aucune cible"));
                }
                if (view.CounterGuard is { } c && c.PorteurId == id)
                    Add("Contre-garde", () =>
                    {
                        if (c.MobileRanks?.Count > 0) Browse("mobile");
                        else if (c.DesignationTargets?.Count > 0) Pick(new("counter", id), c.DesignationTargets, null, "Protection");
                        else Submit(new("counter", id));
                    }, LessonLock("counter") ?? (c.Available ? null : c.UnavailableReason ?? "Indisponible"));
                heading = options.Count==0?"Aucun talent actif":"Talents";
                break;
            default:
                Add("Attaque", Attack, a.BasicAttack?.LegalTargetIds.Count > 0 ? LessonLock(TacticalBasicAttack.Key) : "Hors de portée");
                Add("Talents  ›", () => Browse("skills"), LessonLock(PorteurInnate.Key));
                if(CharacterArts.IsEligible(a.Combatant.SourceDefinitionKey))
                    Add("Arts  ›", () => Browse("arts"), !view.ArtsIntroduced?NativeProfile.ArtsLockedReason:LessonLock("arts"));
                Add("Objets  ›", () => Browse("items"), LessonLock("item"));
                Add("Se déplacer", () => Browse("move"), LessonLock("move") ?? (a.LegalMoveRanks?.Count > 0 ? null : "Aucun rang"));
                Add("Attendre", () => Submit(new("pass", id)), LessonLock("pass"));
                break;
        }
        if(panel=="target")
        {
            dock=HorizonLayout.Action;
            var back=HorizonLayout.ActionBack;
            Btn("Retour  Échap",CancelTarget,back.Position.X,back.Position.Y,back.Size.X,command:true).Size=back.Size;
            return;
        }
        bool mainPanel=panel is "" or "inspect";
        if(!mainPanel)
        {
            // Leave room for names and costs on both painted registers.
            const int perPage=5;
            if(options.Count>perPage)
            {
                int pages=(options.Count+perPage-1)/perPage;
                page%=pages;
                options=options.Skip(page*perPage).Take(perPage).ToList();
                Add($"Suite  {page+1}/{pages}",()=>{page=(page+1)%pages;Controls();});
            }
            Add("‹ Actions",()=>Browse(""));
        }
        dock=mainPanel?HorizonLayout.SideDock(false):HorizonLayout.List(options.Count);
        for(int i=0;i<options.Count;i++)
        {
            var o=options[i];var r=mainPanel?HorizonLayout.Command(i,options.Count):HorizonLayout.ListRow(i,options.Count);
            var b=Btn(o.Label,o.Act,r.Position.X,r.Position.Y,r.Size.X,o.Reason,command:true);b.Size=r.Size;
            b.Alignment=HorizontalAlignment.Left;
            b.AddThemeFontSizeOverride("font_size",HorizonLayout.Font(mainPanel?21:19));
            var baseStyle=(StyleBoxFlat)b.GetThemeStylebox("normal");baseStyle.BgColor=new Color("111629c9");baseStyle.ContentMarginLeft=10;baseStyle.ContentMarginRight=8;
            if(mainPanel)
            {
                var key=o.Label switch {"Attaque"=>Key.A,"Talents  ›"=>Key.T,"Arts  ›"=>Key.R,"Objets  ›"=>Key.O,"Se déplacer"=>Key.D,"Attendre"=>Key.P,_=>Key.None};
                if(key!=Key.None)
                {
                    shortcuts[key]=b;
                    var tag=new Label{Text=key.ToString(),Position=new Vector2(r.Size.X-23,(r.Size.Y-18)/2),Size=new Vector2(18,18),HorizontalAlignment=HorizontalAlignment.Center,MouseFilter=Control.MouseFilterEnum.Ignore};tag.AddThemeFontSizeOverride("font_size",10);tag.AddThemeColorOverride("font_color",HorizonLayout.Muted);b.AddChild(tag);
                }
                b.Icon=HorizonAtlasIcon(o.Label switch{"Attaque"=>"blade","Talents  ›"=>"spark","Arts  ›"=>"eye","Objets  ›"=>"book","Se déplacer"=>"shift","Attendre"=>"clock",_=>"spark"});b.ExpandIcon=true;b.AddThemeConstantOverride("icon_max_width",19);
            }
            if(panel=="arts"&&o.Reason==null)
            {
                var art=a.Arts?.FirstOrDefault(v=>o.Label.StartsWith(v.DisplayName,StringComparison.Ordinal));
                if(art!=null){b.TooltipText=art.Description;b.Icon=HorizonSkillIcon(art.Key,"neutral");b.ExpandIcon=true;b.AddThemeConstantOverride("icon_max_width",32);}
            }
            if(panel=="skills")
                foreach(var skill in a.Combatant.Skills.Where(v=>o.Label.StartsWith(v.DisplayName)))
                {
                    if(o.Reason==null)b.TooltipText=BattleSkillDescriptions.WithoutBasePower(view.SkillDescriptions?.GetValueOrDefault(skill.Key)??skill.DisplayName);
                    b.Icon=HorizonSkillIcon(skill.Key,skill.EmotionalRegister);b.ExpandIcon=true;b.AddThemeConstantOverride("icon_max_width",32);
                    Color tint=BattleDossierPanel.RegisterColor(skill.EmotionalRegister);
                    b.AddThemeColorOverride("font_color",tint);
                    var style=new StyleBoxFlat{BgColor=new Color("171b2be6").Lerp(tint,.08f),BorderColor=tint};
                    style.BorderWidthBottom=2;
                    b.AddThemeStyleboxOverride("normal",style);
                }
            RegisterCard(b);
        }
    }
    public override void _UnhandledInput(InputEvent e)
    {
        if(HorizonModalInput(e)){GetViewport().SetInputAsHandled();return;}
        if(StatusInput(e)){GetViewport().SetInputAsHandled();return;}
        if(DreamInput(e)||ScriptedInput(e)||panel=="reward"||TutorialInput(e))return;
        if (busy || phase is "action" or "enemy-choice") return;
        if (ProfileInput(e) || RankInput(e) || BattleItemInput(e) || CardInput(e)) { GetViewport().SetInputAsHandled(); return; }
        if(e is InputEventMouseMotion motion && panel=="target" && selection!=null)
        {
            var hovered=UnitAt(GetGlobalTransformWithCanvas().AffineInverse()*motion.Position);
            if(selection.Targets.Contains(hovered))keyboardTarget=hovered;
        }
        if (e is InputEventKey { Pressed: true, Echo: false } k)
        {
            if (k.Keycode == Key.Escape)
            {
                if (duration > 0) Next();
                else if(panel=="target")CancelTarget();
                else Browse(panel == "" && !Ended ? (bound == null ? "menu" : "journal") : "");
                return;
            }
            if (duration > 0 || Ended) return;
            if (panel=="target" && selection is { Targets.Length: > 0 } choice)
            {
                if (k.Keycode is Key.Left or Key.Right)
                {
                    int n=choice.Targets.Length, index=Array.IndexOf(choice.Targets,keyboardTarget);
                    int step=k.Keycode==Key.Right?1:-1;
                    keyboardTarget=choice.Targets[index<0 ? (step>0?0:n-1) : (index+n+step)%n];
                    GetViewport().SetInputAsHandled();
                    return;
                }
                if (keyboardTarget!=Guid.Empty && k.Keycode is Key.Enter or Key.KpEnter)
                {
                    GetViewport().SetInputAsHandled();
                    Choose(keyboardTarget);
                    return;
                }
            }
            if (panel == "target" && k.Keycode is >= Key.Key1 and <= Key.Key9)
            {
                var i = (int)k.Keycode - (int)Key.Key1;
                if (i < selection!.Targets.Length) Choose(selection.Targets[i]);
                return;
            }
            if (panel != "") return;
            if(shortcuts.TryGetValue(k.Keycode,out var button)&&!button.Disabled)button.EmitSignal(Button.SignalName.Pressed);
        }
        if (e is InputEventMouseButton { Pressed: true } m && phase == "ready")
        {
            if (m.ButtonIndex == MouseButton.Right) { if(panel=="target")CancelTarget();else Browse(""); return; }
            if (m.ButtonIndex != MouseButton.Left || panel is not ("" or "target" or "inspect")) return;
            // Unhandled mouse events are in viewport coordinates, even with window stretching.
            var id=UnitAt(GetGlobalTransformWithCanvas().AffineInverse()*m.Position);
            if (id == Guid.Empty) return;
            if (selection != null) Choose(id);
            else if(TutorialAction==ClearingEncounter.InspectAction)OpenTutorialProfile(id);
            else
            {
                var unit=roster.Single(u=>u.Combatant.Id==id);
                if(panel=="inspect"&&inspecting==id){Browse("");return;}
                inspecting=id;Browse("inspect","Essentiel");
            }
        }
    }
}
