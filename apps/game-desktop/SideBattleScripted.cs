using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.SharedBuildingBlocks.Time;

public partial class SideBattle
{
    // These are the exact historic Hall guardian cues. They do not decide combat outcomes.
    private const string RewriteStart = "HimlitRewriteStart", RewriteDistort = "HimlitRewriteDistortion",
        RewriteDialogue = "HimlitRewriteDialogue", RewriteWave = "HimlitRewriteWave",
        RewriteComplete = "HimlitRewriteComplete", DialoguePhase = "script-dialogue";
    private const string ClosingLine = "PLACEHOLDER";
    private const string AnalysisLine = "Je suis au delà de votre compréhension";
    private Guid rewriteActor;
    private string? rewritePose, scriptDialogue;
    private bool dialogueConsumed,scriptReveal;
    private string[] scriptPages=[];
    private int scriptPage;
    private string ScriptPage=>scriptPages.Length==0?"":scriptPages[scriptPage];
    private int ScriptedCount=>scriptReveal?ScriptPage.Length:NativeUi.VisibleCharacters(ScriptPage,elapsed);
    private void ResetScriptedReplay()
    {
        rewriteActor = Guid.Empty; rewritePose = scriptDialogue = null; dialogueConsumed = false;
        scriptReveal=false;scriptPages=[];scriptPage=0;
    }

    private static float ScriptedDuration(string kind, bool still) => kind switch
    {
        RewriteStart => still ? .4f : 2.15f,
        RewriteDistort => still ? .22f : .52f,
        RewriteDialogue => still ? .18f : .81f,
        RewriteWave => still ? .4f : .85f,
        RewriteComplete => still ? .18f : .4f,
        _ => 0
    };

    // Called after dequeue. All harms/rank changes remain the regular replay's responsibility.
    private bool TryBeginScriptedCue()
    {
        if (cue is null) return false;
        var length = ScriptedDuration(cue.Kind, reduced);
        if (length <= 0) return false;
        rewriteActor = cue.ActorId;
        if (cue.Kind == RewriteStart) rewritePose = "rise";
        if (cue.Kind == RewriteDialogue) rewritePose = "cross";
        dialogueConsumed = false;
        paint.Prepare(cue, Tex);
        Phase("action", length);
        return true;
    }

    // Before dequeuing the next event; true stops queue advance. The dialogue is never
    // driven by elapsed time, including reduced motion. Click or keyboard both validate.
    private bool CompleteScriptedCue()
    {
        if (cue is null) return false;
        if (phase == DialoguePhase)
        {
            if (!dialogueConsumed) return true;
            scriptDialogue = null; dialogueConsumed = false;
            return false;
        }

        string? text = cue.Kind == RewriteDialogue && !dialogueConsumed ? ClosingLine :
            !dialogueConsumed && IsGuardianAnalysis(cue, roster
                .Where(u => u.Combatant.SourceDefinitionKey == Run.HallExitGuardEnemyKey)
                .Select(u => u.Combatant.Id)) ? AnalysisLine : null;
        if (cue.Kind == RewriteStart) rewritePose = "levitated";
        if (cue.Kind == RewriteDialogue) rewritePose = "crossed";
        if (cue.Kind == RewriteComplete) { rewriteActor = Guid.Empty; rewritePose = null; }
        if (text == null) return false;

        // Analysis may carry real damage, and the final wave must wait for this gate.
        scriptDialogue = text;scriptPages=NativeUi.Paginate(text).ToArray();scriptPage=0;scriptReveal=false;
        Phase(DialoguePhase, 0);
        return true;
    }

    private static bool IsGuardianAnalysis(TacticalCombatEventDto e, IEnumerable<Guid> guardians) =>
        e.SkillKey == ThomasTalents.Analyst &&
        guardians.Any(id => e.TargetId == id || e.Impacts.Any(impact => impact.CombatantId == id));

    private void AdvanceScriptedDialogue()
    {
        if (phase != DialoguePhase || dialogueConsumed) return;
        if(ScriptedCount<ScriptPage.Length){scriptReveal=true;UpdateScriptedChoice();return;}
        if(scriptPage+1<scriptPages.Length){scriptPage++;elapsed=0;scriptReveal=false;UpdateScriptedChoice();return;}
        dialogueConsumed = true;
        Next();
    }

    private bool ScriptedControls()
    {
        if (phase != DialoguePhase) return false;
        var row=NativeUi.ConversationChoices(NativeUi.ConversationFrame);
        var b=new NativeDialogueButton{Text=ScriptedCount<ScriptPage.Length?"Afficher":"Continuer",
            Position=new(row.End.X-172,row.Position.Y),Size=new(172,row.Size.Y),ZIndex=50,CaptionFontSize=NativeUi.ConversationChoiceFont(NativeUi.ConversationFrame)};
        b.Pressed+=()=>{if(!busy&&!b.IsQueuedForDeletion())AdvanceScriptedDialogue();};
        buttons.Add(b);AddChild(b);
        return true;
    }

    private void UpdateScriptedChoice()
    {
        if(phase!=DialoguePhase||buttons.Count!=1)return;
        var label=ScriptedCount<ScriptPage.Length?"Afficher":"Continuer";
        if(buttons[0].Text!=label){buttons[0].Text=label;buttons[0].QueueRedraw();}
    }

    private bool ScriptedInput(InputEvent e)
    {
        if (phase != DialoguePhase) return false;
        if (e is InputEventKey { Pressed: true, Echo: false } key && key.Keycode is Key.Enter or Key.Space)
            AdvanceScriptedDialogue();
        else if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left} mouse&&NativeUi.ConversationFrame.HasPoint(mouse.Position))
            AdvanceScriptedDialogue();
        // Escape does not skip the wave gate.
        return true;
    }

    private Vector2? ScriptedOffset(Guid id)
    {
        if (rewriteActor != id || rewritePose == null || !frames.TryGetValue(id, out var actor)) return null;
        // The script's cast pose is decorative, not a rank or target change.
        var lift = actor.Bounds.Size.Y * .62f;
        if (rewritePose == "rise")
            return new Vector2(0, -lift * (reduced ? 1f : Mathf.SmoothStep(0,.68f,elapsed)));
        if (rewritePose == "levitated") return new Vector2(0, -lift);
        var gap = new Vector2(Canvas.X * .33f, Canvas.Y * .52f);
        if (rewritePose == "cross")
        {
            var progress = reduced ? 1f : Mathf.SmoothStep(0,1,elapsed / Math.Max(.001f,duration));
            return (gap - actor.Foot) * progress - new Vector2(0,lift*(1-progress) + Mathf.Sin(progress*Mathf.Pi)*.28f*actor.Bounds.Size.Y);
        }
        return gap - actor.Foot;
    }

    private bool DrawScriptedDialogue()
    {
        if (phase != DialoguePhase || scriptDialogue == null) return false;
        DrawRect(new Rect2(Vector2.Zero, Canvas), new Color(.06f,.04f,.08f,.36f));
        NativeUi.DrawConversation(this,"Him’Lit",ScriptPage[..ScriptedCount],
            "",Tex("dialogue-portraits/himlit-neutral.webp"));
        return true;
    }

    // The scenario owner confirms the cinematic and advances after this special verdict.
    private static string ScriptedVerdict(string status) => status switch
    {
        "Completed" => "Victoire",
        "Escaped" => "Fuite réussie",
        "ScriptedDefeat" => "Défaite scénarisée",
        _ => "Défaite"
    };

    // Exercise the real tactical driver and exact cue contract; leave the production route disconnected.
    private static void VerifyScriptedReplay()
    {
        var ally = Combatant.CreateAlly("hero","Porteur","Protagonist",100);
        var enemy = Combatant.CreateEnemy(Run.HallExitGuardEnemyKey,"Him’Lit","Boss",180);
        var battle = TacticalCombat.Create(CombatId.New(),new RunId(Guid.NewGuid()),new RoomId(Guid.NewGuid()),new NodeId(Guid.NewGuid()),
            [(ally,new SideBattlePosition(SideBattleRank.Front,0))],[(enemy,new SideBattlePosition(SideBattleRank.Front,0))],
            DateTime.UtcNow, emotionalAffinityMatrix: EmotionalAffinityMatrixSnapshot.Create("script-replay-test",
                from attack in ElementalCombatRules.LegacyTypes.ToArray() from defense in ElementalCombatRules.LegacyTypes.ToArray()
                select new EmotionalAffinityRuleSnapshot(attack, defense, DamageEffectiveness.Neutral, 1)));
        battle.AdvanceToNextCombatant();
        var driver = new TacticalEnemyTurnDriver(new CombatSkillEffectResolver(), new SystemClock(), []);
        var replay = driver.PlayWhileEnemyHasInitiative(battle).Events;
        var cues = replay.Where(e => ScriptedDuration(e.Kind,false) > 0).ToArray();
        if (cues.First().Kind != RewriteStart || cues[^3].Kind != RewriteDialogue ||
            cues[^2].Kind != RewriteWave || cues[^1].Kind != RewriteComplete ||
            cues.Skip(1).SkipLast(3).Any(e => e.Kind != RewriteDistort || e.RankChanges?.Count != 1) ||
            cues.SelectMany(e => e.Impacts).Sum(h => h.VitalityDelta) != 99 ||
            ally.CurrentVitality != 1 || battle.Status != CombatStatus.ScriptedDefeat)
            throw new Exception("Le protocole de réécriture du moteur ne correspond plus à la scène.");
        if (ScriptedVerdict("ScriptedDefeat") != "Défaite scénarisée" ||
            !IsGuardianAnalysis(new("Skill",ally.Id.Value,"Porteur",ThomasTalents.Analyst,"Analyse",enemy.Id.Value,[]),[enemy.Id.Value]) ||
            IsGuardianAnalysis(new("Skill",ally.Id.Value,"Porteur","action.basic.attack","Attaque",enemy.Id.Value,[]),[enemy.Id.Value]))
            throw new Exception("Le dialogue ou le verdict du gardien a régressé.");
        GD.Print("HIMLIT_SCRIPT_REPLAY_OK");
    }
}
