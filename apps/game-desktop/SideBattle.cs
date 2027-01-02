using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Domain.Common;
using Unit = Leds.GameEngine.Application.Combats.Dtos.TacticalCombatantRuntimeDto;
using Order = SideBattleSession.Order;

public partial class SideBattle : Control
{
    private BattleStage stage;
    private CampaignMusic.Track battleTheme=CampaignMusic.Track.Combat;
    private bool configured;
    internal bool IsClearing=>stage==BattleStage.Clearing;
    [Signal] public delegate void FinishedEventHandler(string result);
    private IBattleSession session = null!;
    private IBattleSession? bound;
    private BattleReplay replay=null!;
    private Dictionary<Guid,BattleProjection.Frame>? movement;
    private bool finished;
    private string backdrop = "training/island-stage.svg";
    private string roomName = "Île · Atelier de combat";

    private Leds.GameEngine.Domain.Runs.RunItem? collectedHerb;
    internal void Configure(BattleStage context,IBattleSession? battle,string? title,Leds.GameEngine.Domain.Runs.RunItem? herb=null,CampaignMusic.Track theme=CampaignMusic.Track.Combat)
    {
        if(IsInsideTree()||configured)throw new InvalidOperationException("Configurer le combat avant son entrée en scène, une seule fois.");
        if(battle==null&&context is not (BattleStage.Training or BattleStage.Clearing))
            throw new InvalidOperationException("Une salle de campagne exige son combat persistant.");
        if(battle!=null&&context==BattleStage.Training)
            throw new InvalidOperationException("Un combat de campagne ne peut pas être remplacé par l'atelier.");
        stage=context;battleTheme=theme;configured=true;bound=battle;
        collectedHerb=herb;
        roomName=title??(IsClearing?"La Clairière":"Île · Atelier de combat");
        backdrop=context switch
        {
            BattleStage.Marsh=>"noooluth-regional/marsh-2-calm.webp",
            BattleStage.MinaDream=>"mina-dream/arena.png",
            BattleStage.ProloguePreview or BattleStage.PrologueEncounter=>"battle-stage/prologue-souterrain.webp",
            BattleStage.GrottoEncounter or BattleStage.GrottoPreview=>"battle-stage/prologue-grotte-rouge.webp",
            BattleStage.AnnexEncounter when title==TempleAnnexLinks.Find("annexe-faille-nord")?.Title=>"temple/annexes/faille-nord/architecture.webp",
            BattleStage.AnnexEncounter when title?.StartsWith("Chambre retirée",StringComparison.Ordinal)==true=>"battle-stage/prologue-fantome.webp",
            BattleStage.AnnexEncounter=>"battle-stage/prologue-annex.webp",
            _=>"training/island-stage.svg"
        };
    }
    private TacticalCombatRuntimeDto view = null!;
    private Unit[] roster = [];
    private BattleProjection.Seat[] seats = [];
    private Dictionary<Guid, BattleProjection.Frame> frames = [];
    private readonly Dictionary<string, Texture2D> textures = [];
    private readonly Queue<TacticalCombatEventDto> queue = new();
    private readonly List<string> journal = [];
    private readonly Dictionary<Guid, int> life = [];
    private readonly Dictionary<Guid,float> hitAt=[];
    private MapAtmosphere? air;
    private MapAtmosphere.Body[] bodies = [];
    private readonly BattlePaint paint = new();
    private TacticalCombatEventDto? cue;
    private float elapsed, duration, motionDuration, impactHold, impactShownAt, autoWait, contactAt, visualClock;
    private float impactAudioAt=-1;
    private float actionScale=1, feedbackUntil, feedbackFade=.18f, recoveryTime;
    private float ActionClock=>elapsed/actionScale;
    private float ActionContact=>contactAt/actionScale;
    private float ActionMotion=>motionDuration/actionScale;
    private float ActionFeedbackAlpha=>BattleMotionTiming.FeedbackOpacity(elapsed,feedbackUntil,feedbackFade);
    private int flurryStrike;
    private (Guid Request,Order Order)? pendingOrder;
    private string preset = "", phase = "", panel = "", hint = "";
    private bool automatic, reduced, busy, smoke, hit, nativeVisualCapture;
    private Guid inspecting;
    private (Guid Battle, int Round, Guid Actor) announced;
    private Unit? Active => roster.FirstOrDefault(u => u.Combatant.Id == view.ActiveCombatantId);
    private string? TutorialAction => IsClearing && !Ended ?
        (view.RoundNumber==4 && !inspectionLessonComplete ? ClearingEncounter.InspectAction : ClearingEncounter.RequiredAction(view.RoundNumber)) : null;
    private bool Ended => view.Status != "Active";
    private Vector2 Canvas => HorizonLayout.Logical;
    private const float ArenaScale=1.5f;
    private Dictionary<Guid,BattleProjection.Frame> ProjectFormation(BattleProjection.Seat[] formation) =>
        stage==BattleStage.MinaDream?ProjectDreamFormation(formation):HorizonLayout.Project(formation, Canvas, ArenaScale, stage is BattleStage.ProloguePreview or BattleStage.PrologueEncounter or BattleStage.GrottoEncounter or BattleStage.GrottoPreview or BattleStage.AnnexEncounter
            ? BattleProjection.FloorProfile.PrologueUnderground : BattleProjection.FloorProfile.Historical);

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
        "dream-eye" => "mina-dream/eye.png",
        _ when ResourceLoader.Exists("res://assets/training/" + figure + ".webp") => "training/" + figure + ".webp",
        _ => "combat-illustre/art/" + figure + ".webp"
    };
    public override void _Ready()
    {
        try
        {
            if(!configured)throw new InvalidOperationException("La scène de combat doit être créée par BattleScreen.");
            var args = OS.GetCmdlineUserArgs();
            developerMode = args.Contains("--developer");
            nativeVisualCapture=DisplayServer.GetName()!="headless"&&args.Any(a=>a.StartsWith("--horizon-capture="));
            reduced = PlayerPreferences.Current.Reduced;
            string? audioMap=IsClearing?"clairiere":stage switch
            {
                BattleStage.PrologueEncounter or BattleStage.ProloguePreview=>"folie",
                BattleStage.GrottoEncounter or BattleStage.GrottoPreview=>"grotte",
                BattleStage.AnnexEncounter=>"galerie",
                _=>null
            };
            if(audioMap!=null)ExplorationSoundscape.Attach(this,audioMap,()=>Canvas*.5f);

            smoke = args.Contains("--clearing-intro-smoke") || args.Contains("--training-smoke") ||
                IsClearing&&args.Contains("--desktop-flow-smoke") || args.Contains("--horizon-proof-smoke")||args.Any(a=>a.StartsWith("--horizon-capture="));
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
            else
            {
                Tex(backdrop);
                // Retain original painted background; only ambient illumination is animated.
                if(stage==BattleStage.MinaDream)dreamSky=new MinaDreamSky(this);
                if(bound!=null&&stage is not (BattleStage.MinaDream or BattleStage.ProloguePreview or BattleStage.PrologueEncounter or BattleStage.GrottoEncounter or BattleStage.GrottoPreview))air=new MapAtmosphere(this,
                    [new(new(720,460),new(390,85),-.28f,new Color(1,.70f,.36f,.025f)),
                    new(new(1240,520),new(320,70),.15f,new Color(.5f,.47f,1,.025f))],
                    [],15,1,2,20,reduced);
            }
            if(stage is BattleStage.GrottoEncounter or BattleStage.GrottoPreview)Tex(SalamanderBreathAtlas);
            if(stage is BattleStage.Clearing or BattleStage.Marsh or BattleStage.GrottoEncounter or BattleStage.PrologueEncounter or BattleStage.AnnexEncounter)
                victoryWash??=Watercolor(Tex("combat-tome/indigo.webp"));
            CaptureCameraDecor();
            if(IsClearing||stage is BattleStage.Marsh or BattleStage.AnnexEncounter)
                air?.SetNaturalLight(WorldClock.NaturalLight(stage==BattleStage.Marsh?NativeProfile.NoOoluth.SeasonElapsed:NativeProfile.WorldTime.Elapsed));
            ConfigureDepth(args);
            paint.Load(Tex);
            artSeal.Load(Tex);
            Reset(IsClearing ? ClearingEncounter.Key : args.FirstOrDefault(v => v.StartsWith("--battle-preset="))?.Split('=')[1] ?? "melee");
            if(stage==BattleStage.PrologueEncounter&&args.Contains("--folie-encounter-flow-smoke")&&
                NativePrologueTravel.Stage(GetTree())=="folie-proof-combat")
            {
                smoke=true;
                CallDeferred(nameof(VerifyFolieFlowDeferred));
            }
            else if(stage==BattleStage.GrottoEncounter&&args.Contains("--grotte-flow-smoke")&&NativePrologueTravel.Stage(GetTree())=="grotto-proof-combat")
            {
                smoke=true;CallDeferred(nameof(VerifyFolieFlowDeferred));
            }
            else if(stage==BattleStage.Training&&(args.Contains("--horizon-proof-smoke")||args.Any(a=>a.StartsWith("--horizon-capture="))))CallDeferred(nameof(HorizonProofDeferred));
            else if (smoke) CallDeferred(nameof(VerifyDeferred));
        }
        catch (Exception e) { GD.PushError(e.ToString()); GetTree().Quit(1); }
    }

    private async void VerifyDeferred()
    {
        try
        {
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            if(stage==BattleStage.Training)await VerifyCombatPages();
            Verify();
        }
        catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }

    private void Reset(string key)
    {
        ResetStatusWindow();
        preset = key;
        if(!IsClearing&&bound==null)
        {
            bool lavis=key is BattleCharsetReference.Arts or BattleCharsetReference.Talents or BattleCharsetReference.Analysis or BattleCharsetReference.Earth or BattleCharsetReference.Wind or BattleCharsetReference.MinaEarth or BattleCharsetReference.MinaWind or BattleCharsetReference.MinaDark or BattleCharsetReference.HizumiLight or BattleCharsetReference.HizumiWater or BattleCharsetReference.Horizon;
            backdrop=lavis||key==BattleCharsetReference.Key?"battle-stage/prologue-souterrain.webp":"training/island-stage.svg";
            roomName=key==BattleCharsetReference.Horizon?"Folie · Preuve Horizon":lavis?"Temple · Atelier du lavis":key==BattleCharsetReference.Key?"Temple · comparaison des charsets":"Île · Atelier de combat";
            Tex(backdrop);
        }
        session = bound ?? SideBattleSession.Start(key,collectedHerb);
        if(collectedHerb!=null&&!session.View.UsableBattleItems.Any(i=>i.ItemId==collectedHerb.Id.Value&&i.Quantity==1))
            throw new InvalidOperationException("L’herbe réellement récoltée n’a pas été transférée au combat.");
        collectedHerb=null;ResetTutorial();
        finished=false;movement=null;flurryStrike=0;pendingOrder=null;ResetScriptedReplay();
        queue.Clear(); journal.Clear(); life.Clear();hitAt.Clear();portraitTargets.Clear();ResetImpactFeedback();
        cue = null; panel = hint = ""; selection = null; page = 0; horizonReturn=null; horizonTab="Essentiel";
        Sync();
        CampaignMusic.From(this)?.BeginBattle(this,view.Status,battleTheme);
        // Opening AI activations have already been committed. Reconstruct the visual start
        // without changing the engine or replaying an action in the session.
        replay=BattleReplay.Open(view,session.Opening);RebuildPresentation();
        Enqueue(session.Opening);
        var extra = seats.Any(s => s.Boss) ? 2.7f :
            view.Enemies.Max(e => e.Combatant.Rarity?.ToLowerInvariant() switch
            { "chromatic" => 1.9f, "legendary" => 1.7f, "epic" => 1f, "rare" => .4f, "uncommon" => .16f, _ => 0 });
        if(stage==BattleStage.MinaDream){dreamBeat=0;dreamGaze=false;DreamNext();}
        else Phase("opening", reduced ? .58f : 1.2f + extra);
    }
    private void Sync()
    {
        view = session.View;SyncReward();
        replay=BattleReplay.Open(view,[]);RebuildPresentation();
    }
    private void RebuildPresentation()
    {
        roster=replay.Units.ToArray();
        seats=roster.Select(u=>BattleProjection.From(u,u.Combatant.Side=="Player")).ToArray();
        frames = ProjectFormation(seats);
        LayoutLabels();
        bodies = new MapAtmosphere.Body[seats.Length];
        foreach(var s in seats)
        {
            if(BattleCharsets.Heights.ContainsKey(s.Figure))PixelSheet(s.Figure);
            else Tex(Art(s.Figure));
            if(s.Figure=="wolf"){ExpressiveSheet("wolf");ExpressiveSheet("wolf",true);}
            else if(ExpressiveBattlePoses.Hero(s.Figure))ExpressiveSheet(s.Figure);
        }
        RefreshParty();
    }
    private void RefreshParty()
    {
        party=roster.Where(u=>u.Combatant.Side=="Player"&&!MinaEarthTalents.IsGolem(u.Combatant.SourceDefinitionKey)).ToArray();
        life.Clear();
        foreach(var u in roster)life[u.Combatant.Id]=u.Combatant.CurrentVitality;
    }
    private void Phase(string name, float length)
    {
        if(automatic)GD.Print($"Film {Engine.GetProcessFrames()} {name}");
        phase = name; elapsed = 0; duration = length; motionDuration=length; impactHold=0; impactShownAt=0; impactAudioAt=-1; contactAt=length*.44f; hit = false; autoWait = 1.42f;
        actionScale=1;feedbackUntil=length;feedbackFade=.18f;recoveryTime=0;
        if(name=="verdict")
        {
            PrepareVictory();
            CampaignMusic.From(this)?.ResolveBattle(this,stage,view.Status);
        }
        UpdateCamera();Controls(); QueueRedraw();
    }
    private void Enqueue(IEnumerable<TacticalCombatEventDto> events)
    {
        foreach (var e in TurnManaPresentation.Coalesce(events)) queue.Enqueue(e);
    }
    private void Next()
    {
        if(phase=="enemy-choice"){StartActionCue();return;}
        if(phase=="action"&&cue!=null)
        {
            Contact();
            replay.Finish(cue,session.View,queue);
            RebuildPresentation();movement=null;
            if(ShowGuardLesson(cue))return;
        }
        if(CompleteScriptedCue())return;
        // Preserve the authoritative replay state, but duration-only snapshots
        // must not masquerade as attacks or stop the player with an empty banner.
        ReplayQuietSnapshots();
        if (queue.TryDequeue(out cue))
        {
            if (cue.Kind == "Turn") { BeginTurn(); return; }
            var changed=seats.Select(s=>BattleReplay.ChangedRank(cue,s.Id) switch {
                "front"=>s with {Rank=0},"middle"=>s with {Rank=1},"back"=>s with {Rank=2},_=>s}).ToArray();
            movement=changed.SequenceEqual(seats)?null:ProjectFormation(changed);
            if(TryBeginScriptedCue())return;
            if(cue.Kind!="Tick"&&!cue.Automatic&&cue.SkillKey is not ("action.basic.guard" or "skill.basic.guard")&&
                seats.Any(x=>x.Id==cue.ActorId&&!x.Ally))
            {
                Phase("enemy-choice",cue.SentinelSeal!=null?1.12f:.34f);
            }
            else StartActionCue();
            return;
        }
        Sync();
        if(stage==BattleStage.MinaDream&&DreamNext())return;
        if (!Ended && Active is { } actor && announced != (view.Id, view.RoundNumber, actor.Combatant.Id))
        {
            announced = (view.Id, view.RoundNumber, actor.Combatant.Id);
            cue = TacticalCombatEventDto.Turn(actor.Combatant.Id, actor.Combatant.DisplayName);
            BeginTurn();
            return;
        }
        Phase(Ended ? "verdict" : "ready", 0);
    }
    private void ReplayQuietSnapshots()
    {
        while(queue.TryPeek(out var quiet)&&SilentTick(quiet))
        {
            queue.Dequeue();replay.Contact(quiet);replay.Finish(quiet,session.View,queue);
            RebuildPresentation();
        }
    }
    private void BeginTurn()
    {
        Phase("turn",HorizonLayout.TurnDuration(reduced));
        ResetImpactFeedback();
        if(cue==null)return;
        // Explicit and synthetic player announcements share one boundary.
        if(session.View.ActiveCombatantId==cue.ActorId)
            announced=(session.View.Id,session.View.RoundNumber,cue.ActorId);
        if(cue.Impacts.Count==0)return;
        CaptureFeedbackAnchors(cue);
        replay.Contact(cue);replay.Finish(cue,session.View,queue);RebuildPresentation();
        impactHold=Math.Max(.25f,duration-feedbackFade);hit=true;impactShownAt=0;
        LayoutImpactReadouts(cue);
        foreach(var target in FeedbackTargets(cue))
            journal.Add($"{cue.ActorName} · {string.Join(" · ",target.Lines.Select(l=>l.Text))}");
    }

    private void StartActionCue()
    {
        if(cue==null)return;
        string? beat=null;
        if(cue.SkillKey=="skill.porteur.rafale")
        {
            bool another=queue.TryPeek(out var following)&&following.SkillKey==cue.SkillKey&&following.ActorId==cue.ActorId;
            beat=flurryStrike==0?"first":another?"middle":"end";
            flurryStrike=another?flurryStrike+1:0;
        }
        else flurryStrike=0;
        paint.Prepare(cue,Tex,beat);
        var timing=BattleMotionTiming.For(cue,reduced);
        queue.TryPeek(out var followingFeedback);
        var visibleFeedback=PrepareCueFeedback(cue,followingFeedback);
        var presentation=BattleMotionTiming.Present(cue,paint.Duration(timing.Contact),reduced,feedbackComboContinues,visibleFeedback);
        Phase("action",presentation.Total);
        motionDuration=presentation.Motion;
        contactAt=presentation.Contact;
        impactHold=presentation.ImpactHold;
        actionScale=presentation.Scale;
        feedbackUntil=presentation.FeedbackUntil;
        feedbackFade=BattleMotionTiming.FeedbackFade;
        recoveryTime=presentation.Rest;
        approach=null;
        approach=PlanApproach(cue);
        CaptureFeedbackAnchors(cue);
        LayoutImpactReadouts(visibleFeedback);
        PlanCamera();
        if(cue.SkillKey==PorteurInnate.Key||cue.SkillKey==PrologueEnemySkills.FlameBreath)
            ExplorationSoundscape.Cue(this,"flame",null,-13);
        else if(ArtSealActive)ExplorationSoundscape.Cue(this,"rune",null,-20);
    }
    private void Contact()
    {
        if (hit || cue == null) return;
        hit = true;
        if(HasAudibleImpact(cue))
        {
            impactAudioAt=elapsed;
            ExplorationSoundscape.Cue(this,"impact",null,-17);
        }
        impactShownAt=elapsed;
        // A slow frame may cross the contact threshold late. Do not lose the
        // real reading window even if the animation clock has already advanced.
        if(impactHold>0&&elapsed>=contactAt)
        {
            feedbackUntil=Math.Max(feedbackUntil,FeedbackStart+impactHold+feedbackFade);
            duration=feedbackUntil+recoveryTime;
        }
        if(IsClearing && air!=null && cue.TargetId is Guid victim && frames.TryGetValue(victim,out var targetFrame)
            && frames.TryGetValue(cue.ActorId,out var sourceFrame) && cue.Impacts.Any(i=>i.VitalityDelta>0&&!i.Missed&&!i.Dodged))
            air.KickUp(targetFrame.Foot,sourceFrame.Foot-targetFrame.Foot);
        // Preserve the actual last screen/world anchor before the lethal hit
        // changes projection. Death is still effective at engine contact.
        CaptureFeedbackAnchors(cue);
        foreach(var impact in cue.Impacts)
        {
            if(!impact.Missed&&!impact.Dodged&&(impact.VitalityDelta>0||impact.GuardAbsorbed>0))
                hitAt[impact.CombatantId]=visualClock;
            if(impact.Defeated&&seats.Any(s=>s.Id==impact.CombatantId&&!s.Ally))
                delayedEnemyDeaths.Add(impact.CombatantId);
        }
        replay.Contact(cue);roster=replay.Units.ToArray();
        RefreshParty();
        var action = ActionName(cue);
        var targets=FeedbackTargets(cue);
        foreach(var target in targets)
            journal.Add($"{cue.ActorName} · {action} → {FeedbackName(target.Id)} : {string.Join(" · ",target.Lines.Select(l=>l.Text))}");
        if(ArtResult(cue) is {} result)journal.Add($"{cue.ActorName} · {action} : {result}");
        else if(targets.Length==0&&!SilentTick(cue))journal.Add($"{cue.ActorName} · {action}");
    }
    private static string ActionName(TacticalCombatEventDto e)
    {
        if(e.SkillName!=null)return e.SkillName;
        if(e.Kind=="Tick")
        {
            var names=e.Impacts.Select(i=>i.PeriodicEffect?.Name).OfType<string>().Distinct().ToArray();
            if(names.Length>0)return string.Join(" · ",names);
            if(e.MinaDetonations is {Count:>0})return "Détonation";
            return "Effet déclenché";
        }
        return e.Kind switch {"Move"=>"Déplacement · "+Rank(e.Rank),"Item"=>"Objet","Interrupt"=>"Interruption",_=>"Fin du tour"};
    }
    private static string Rank(string? key) => key switch { "front" => "Avant", "middle" => "Milieu", "back" => "Arrière", _ => "" };
    private static string Readout(TacticalImpactDto h)=>string.Join(" · ",ImpactLines(h,false).Select(l=>l.Text));
    private async void Submit(Order order)
    {
        if (busy || phase != "ready" || Ended) return;
        if (TutorialAction is { } lesson && order.Key != lesson) return;
        if(pendingOrder is {} pending&&pending.Order!=order){hint="Réessaie la dernière commande en attente.";Controls();return;}
        busy = true;
        try
        {
            TacticalCombatResponse result;
            if(session is NativeCampaignSession campaign)
            {
                var request=pendingOrder??(Guid.NewGuid(),order);
                pendingOrder=request;
                result=await campaign.SendAsync(request.Item1,request.Item2);
            }
            else result=await session.Send(order);
            pendingOrder=null;
            if (!IsInsideTree()) return;
            // Analyse only reveals knowledge. Never interrupt the action flow
            // by opening a dossier: the player explicitly chooses when to read it.
            Enqueue(result.Events);
            if (result.Events.Count == 0) journal.Add($"{Active?.Combatant.DisplayName} · Fin du tour");
            panel = hint = ""; selection = null; page = 0; Next();
        }
        catch (Exception e) when (e is ConflictException or DomainException)
        {
            pendingOrder=null;
            if (!IsInsideTree()) return;
            Sync();
            hint = e.Message; panel = ""; selection = null; Phase(Ended ? "verdict" : "ready", 0);
        }
        catch (OperationCanceledException) { if (IsInsideTree()) QueueFree(); }
        catch (Exception e) { GD.PushError(e.ToString()); automatic = false; if (IsInsideTree()) { hint = "Commande interrompue"; Controls(); } }
        finally { busy = false; }
    }
    // One presentation clock for timed replay in the actual frame loop and its native proof.
    private void AdvanceReplayTime(float dt)
    {
        elapsed += dt;visualClock+=dt;UpdateScriptedChoice();
        if (phase == "action" && elapsed >= contactAt) Contact();
        if (duration > 0 && elapsed >= duration) Next();
    }
    public override void _Process(double delta)
    {
        if (smoke || view == null) return;
        var dt = (float)delta;
        AdvanceReplayTime(dt);
        TickTutorial(dt);
        if(ShowingVictory)FadeButtons();
        if(automatic && IsClearing && phase=="verdict" && elapsed>2.6f && view.Status=="Completed" && !finished)
        {
            Finish();
            return;
        }
        if (phase == "ready" && automatic && !HorizonModalOpen && !StatusOpen && !TutorialModal && !busy && (autoWait -= dt) <= 0 && Active is { } actor)
        {
            if (selection != null) { Choose(selection.Targets.First()); }
            else if (TutorialAction == PorteurInnate.Key)
            {
                if(panel!="skills"){Browse("skills");autoWait=1.6f;return;}
                var spell=actor.Combatant.Skills.Single(s=>s.Key==PorteurInnate.Key);
                Pick(new(PorteurInnate.Key,actor.Combatant.Id),spell.LegalTargetIds??[],spell.TargetPreviews,spell.DisplayName);
                autoWait=2.4f;
            }
            else if(TutorialAction=="item")
            {
                if(panel!="items"){Browse("items");autoWait=1.6f;}
                else
                {
                    var item=view.UsableBattleItems.Single(i=>i.DefinitionKey==ClearingEncounter.HerbKey);
                    Pick(new("item",actor.Combatant.Id,Item:item.ItemId),item.LegalTargetIds??[],item.TargetPreviews,item.DisplayName);
                    autoWait=2.4f;
                }
            }
            else if(TutorialAction==ClearingEncounter.InspectAction)
                return; // Even here the player must explicitly open the dossier.
            else if(TutorialAction=="move")
            {
                if(panel!="move"){Browse("move");autoWait=1.6f;}
                else Submit(new("move",actor.Combatant.Id,Rank:"back"));
            }
            else if (!IsClearing && view.RoundNumber == 1 && journal.Count < 2) Submit(new("pass", actor.Combatant.Id));
            else if (actor.BasicAttack?.LegalTargetIds.Count > 0) { Attack(); autoWait = 2.4f; } // Capture only: allow a whole halo pulse before confirmation.
            else Submit(new("pass", actor.Combatant.Id));
        }
        if (air != null)
        {
            for (int i = 0; i < seats.Length; i++)
            {
                var id = seats[i].Id;
                var (ground,lift)=GroundContact(id);
                float radius=frames[id].Bounds.Size.X*.54f;
                if(IsClearing&&seats[i].Figure=="wolf")radius*=ExpressiveBattlePoses.WolfScale;
                bodies[i] = new(ground,life[id]>0?radius:0,lift);
            }
            // Annex atmosphere keeps its additive light and motes, while
            // contact shadows are drawn beneath figures and spell pigments by
            // the common temple draw pass (not above it at positive Z).
            air.Update(dt, stage==BattleStage.AnnexEncounter ? [] : bodies);
        }
        UpdateCamera(dt);
        dreamSky?.Tick(visualClock,reduced);
        UpdateSalamanderHeat();
        QueueRedraw();
    }
    public override void _ExitTree()=>CampaignMusic.From(this)?.EndBattle(this);

    private void Finish()
    {
        if(finished||(stage is BattleStage.Marsh or BattleStage.MinaDream or BattleStage.PrologueEncounter or BattleStage.GrottoEncounter or BattleStage.GrottoPreview or BattleStage.AnnexEncounter)&&phase!="verdict"||OpenReward())return;
        if (phase == "verdict"){finished=true;CampaignMusic.From(this)?.EndBattle(this);EmitSignal(SignalName.Finished, view.Status);}
        if ((bound == null || stage==BattleStage.ProloguePreview) && IsInsideTree() && GetTree().CurrentScene == this)
        {
            if(IsClearing&&phase=="verdict"&&view.Status=="Completed")
            {
                var hero=view.Allies.Single().Combatant;
                if(NativeProfile.NewPrologue)NativeProfile.Inventory.SyncPorteurAfterTutorial(hero.CurrentVitality,hero.Mana);
                else NativeProfile.Inventory=new(hero.CurrentVitality,hero.Mana);
                if(session is SideBattleSession tutorial)NativeProfile.Inventory.CommitExperience(tutorial,"clearing.wolf");
                ClearingIntro.OpenAfterBattle(GetTree());
            }
            else {if(IsClearing)NativeProfile.NewPrologue=false;GetTree().ChangeSceneToFile(NativeProfile.MenuScene);}
        }
    }
}
