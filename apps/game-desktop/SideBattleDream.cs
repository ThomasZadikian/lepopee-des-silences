using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Tactical;

public partial class SideBattle
{
    MinaDreamSky? dreamSky;
    int dreamBeat,dreamPage;
    string dreamSpeaker="";
    string[] dreamPages=[];
    bool dreamReveal,dreamGaze;
    const string DreamDialoguePhase="dream-dialogue";
    // This one-on-one arena uses the approved painted staging positions, while
    // normal rank changes and the engine's projection DTO remain authoritative.
    Dictionary<Guid,BattleProjection.Frame> ProjectDreamFormation(BattleProjection.Seat[] formation)
    {
        var result=new Dictionary<Guid,BattleProjection.Frame>();
        foreach(var seat in formation)
        {
            float x=seat.Ally?650-seat.Rank*145:1005+seat.Rank*155;
            Vector2 foot=new(x,seat.Ally?600:578);
            float h=seat.Ally?108:198,w=seat.Ally?82:164;
            result[seat.Id]=new(foot,new Rect2(foot-new Vector2(w/2,h),new Vector2(w,h)));
        }
        return result;
    }
    Texture2D? dreamEyeGlow;
    void DrawDreamEyeLight()
    {
        if(stage!=BattleStage.MinaDream||seats.FirstOrDefault(s=>!s.Ally) is not {} eye||!frames.TryGetValue(eye.Id,out var frame))return;
        dreamEyeGlow??=new GradientTexture2D{Width=128,Height=128,Fill=GradientTexture2D.FillEnum.Radial,FillFrom=Vector2.One*.5f,FillTo=new(1,.5f),
            Gradient=new Gradient{Offsets=[0,.45f,1],Colors=[Colors.White,new Color(1,1,1,.4f),Colors.Transparent]}};
        var size=new Vector2(280,122)*(dreamGaze?1.12f:1);
        var color=dreamGaze?new Color(.57f,.24f,1,.22f):new Color(1,.64f,.28f,.22f);
        DrawTextureRect(dreamEyeGlow,new Rect2(frame.Foot+Offset(eye.Id)-size*.5f,size),false,color);
    }
    bool DreamNext()
    {
        if(session is not MinaDreamBattleSession dream)return false;
        void Dialogue(string speaker,string line)
        {
            dreamSpeaker=speaker;dreamPages=NativeUi.Paginate(line).ToArray();dreamPage=0;dreamReveal=false;
            Phase(DreamDialoguePhase,0);
        }
        void Replay(TacticalCombatEventDto e)
        {
            phase="dream-staging";Enqueue([e]);Next();
        }
        switch(dreamBeat++)
        {
            case 0: Dialogue("L’Œil","Bonjour Mina, enchanté de faire ta connaissance.");break;
            case 1: Replay(dream.MoveMinaBack());break;
            case 2: Dialogue("Mina","Qui me parle ?");break;
            case 3: Replay(dream.MoveEyeForward());break;
            case 4: Dialogue("L’Œil","C’est moi. Nous ne sommes que deux dans cette pièce. J’ai essayé de nombreuses fois de communiquer avec toi.");break;
            case 5: Dialogue("Mina","C’est toi qui as enlevé notre amie !");break;
            case 6: Dialogue("L’Œil","Exact. Mais j’ai mes raisons, et mes ordres. Rassure-toi, elle est en bonne santé.");break;
            case 7: Dialogue("Mina","Rends-la-moi.");break;
            case 8: Replay(dream.Attack());break;
            case 9: dreamGaze=true;Replay(dream.Gaze());break;
            case 10: Dialogue("L’Œil","J’aurais préféré ne pas en arriver là. Je n’aime pas les monologues, mais puisque tu n’arrives pas à rester calme…");break;
            case 11: Phase("verdict",0);break;
            default:return false;
        }
        return true;
    }
    string DreamPage=>dreamPages.Length==0?"":dreamPages[dreamPage];
    int DreamCharacters=>dreamReveal?DreamPage.Length:NativeUi.VisibleCharacters(DreamPage,elapsed);
    void AdvanceDreamDialogue()
    {
        if(phase!=DreamDialoguePhase)return;
        if(DreamCharacters<DreamPage.Length){dreamReveal=true;return;}
        if(dreamPage+1<dreamPages.Length){dreamPage++;elapsed=0;dreamReveal=false;return;}
        Next();
    }
    bool DreamControls()
    {
        if(stage!=BattleStage.MinaDream)return false;
        if(phase==DreamDialoguePhase){
            var row=NativeUi.ConversationChoices(NativeUi.ConversationFrame);
            var b=new NativeDialogueButton{Text="Continuer",Position=new(row.End.X-172,row.Position.Y),Size=new(172,row.Size.Y),ZIndex=50,CaptionFontSize=NativeUi.ConversationChoiceFont(NativeUi.ConversationFrame)};
            b.Pressed+=()=>{if(!b.IsQueuedForDeletion())AdvanceDreamDialogue();};buttons.Add(b);AddChild(b);
        }
        else if(phase=="verdict")Btn("Continuer   →",Finish,724,566,224);
        return true;
    }
    bool DreamInput(InputEvent e)
    {
        if(stage!=BattleStage.MinaDream)return false;
        if(e is InputEventKey{Pressed:true,Echo:false} k&&k.Keycode is Key.Enter or Key.E or Key.Space)
        {if(phase==DreamDialoguePhase)AdvanceDreamDialogue();else if(phase=="verdict")Finish();}
        else if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left} m&&phase==DreamDialoguePhase&&NativeUi.ConversationFrame.HasPoint(m.Position))AdvanceDreamDialogue();
        GetViewport().SetInputAsHandled();return true;
    }
    bool DrawDreamDialogue()
    {
        if(stage!=BattleStage.MinaDream||phase!=DreamDialoguePhase)return false;
        // Preserve the artwork in combat; dock it outside the battlefield actors.
        var portrait=GD.Load<Texture2D>(dreamSpeaker=="Mina"?"res://assets/mina-neutral.webp":"res://assets/mina-dream/eye.png");
        NativeUi.DrawConversation(this,dreamSpeaker,DreamPage[..DreamCharacters],"E / Entrée · Continuer",portrait,dreamGaze?1:-1);
        return true;
    }
    bool DreamFrozen(Guid id)=>stage==BattleStage.MinaDream&&dreamGaze&&
        roster.Any(u=>u.Combatant.Id==id&&u.Combatant.StatusEffects.Any(e=>e.Key==MinaDreamEye.Illusion));
    float DreamEyePulse()=>stage==BattleStage.MinaDream&&dreamGaze&&!reduced?1+.075f*Mathf.Sin(visualClock*5):1;
    Vector2? DreamEyeOffset(Guid id)
    {
        if(stage!=BattleStage.MinaDream||!dreamGaze||!seats.Any(s=>s.Id==id&&!s.Ally))return null;
        var target=seats.Single(s=>s.Ally);
        if(!frames.TryGetValue(id,out var eye)||!frames.TryGetValue(target.Id,out var mina))return null;
        float progress=phase=="action"&&cue?.SkillKey==MinaDreamEye.GazeKey?Mathf.SmoothStep(0,contactAt,elapsed):1;
        var delta=mina.Foot-eye.Foot+new Vector2(-88,-18);
        return delta*progress+Vector2.Up*(reduced?0:Mathf.Sin(progress*Mathf.Pi)*95);
    }
    internal bool DreamBattleEnded=>stage==BattleStage.MinaDream&&phase=="verdict";
    internal bool DreamBattleClosingLine=>stage==BattleStage.MinaDream&&phase==DreamDialoguePhase&&dreamBeat==11;
    internal bool DreamBattleDialoguing=>stage==BattleStage.MinaDream&&phase==DreamDialoguePhase;
    internal bool DreamBattleGazeVisible=>stage==BattleStage.MinaDream&&dreamGaze&&roster.Any(u=>DreamFrozen(u.Combatant.Id));
    internal bool DreamBattleBearContact
    {
        get
        {
            if(stage!=BattleStage.MinaDream||phase!="action"||cue?.Visual!=TacticalActionVisual.MinaBear||cue.TargetId is not Guid target)return false;
            if(Offset(cue.ActorId)!=Vector2.Zero||!paint.TrackIds(target).Contains("bear"))throw new InvalidOperationException("Mina doit rester en rang arrière et Ourson seul frapper la cible.");
            return ActionClock>=ActionContact;
        }
    }
    internal void RevealDreamProof(){dreamReveal=true;QueueRedraw();}
    internal void AdvanceDreamProof(float dt)
    {
        if(DreamBattleDialoguing){dreamReveal=true;AdvanceDreamDialogue();}
        else if(!DreamBattleEnded)AdvanceReplayTime(dt);
    }
}
