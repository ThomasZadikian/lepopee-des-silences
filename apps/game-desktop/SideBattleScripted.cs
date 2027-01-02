using Godot;
using Leds.GameEngine.Application.Combats.Dtos;

public partial class SideBattle
{
    // Generic replay dialogue gate. The event supplies speaker and text;
    // no historical enemy-specific script is baked into the renderer.
    private const string ScriptDialogueKind = "ScriptDialogue", DialoguePhase = "script-dialogue";
    private bool dialogueConsumed,scriptReveal;
    private string? scriptDialogue;
    private string[] scriptPages=[];
    private int scriptPage;
    private string ScriptPage=>scriptPages.Length==0?"":scriptPages[scriptPage];
    private int ScriptedCount=>scriptReveal?ScriptPage.Length:NativeUi.VisibleCharacters(ScriptPage,elapsed);
    private void ResetScriptedReplay()
    {
        scriptDialogue=null;dialogueConsumed=false;scriptReveal=false;scriptPages=[];scriptPage=0;
    }
    private bool TryBeginScriptedCue()
    {
        if(cue?.Kind!=ScriptDialogueKind)return false;
        dialogueConsumed=false;
        Phase("action",reduced?.1f:.18f);
        return true;
    }
    private bool CompleteScriptedCue()
    {
        if(cue?.Kind!=ScriptDialogueKind)return false;
        if(phase==DialoguePhase)
        {
            if(!dialogueConsumed)return true;
            scriptDialogue=null;dialogueConsumed=false;return false;
        }
        if(dialogueConsumed||string.IsNullOrWhiteSpace(cue.SkillName))return false;
        scriptDialogue=cue.SkillName;scriptPages=NativeUi.Paginate(scriptDialogue).ToArray();scriptPage=0;scriptReveal=false;
        Phase(DialoguePhase,0);
        return true;
    }
    private void AdvanceScriptedDialogue()
    {
        if(phase!=DialoguePhase||dialogueConsumed)return;
        if(ScriptedCount<ScriptPage.Length){scriptReveal=true;UpdateScriptedChoice();return;}
        if(scriptPage+1<scriptPages.Length){scriptPage++;elapsed=0;scriptReveal=false;UpdateScriptedChoice();return;}
        dialogueConsumed=true;Next();
    }
    private bool ScriptedControls()
    {
        if(phase!=DialoguePhase)return false;
        var row=NativeUi.ConversationChoices(NativeUi.ConversationFrame);
        var b=new NativeDialogueButton{Text=ScriptedCount<ScriptPage.Length?"Afficher":"Continuer",
            Position=new(row.End.X-172,row.Position.Y),Size=new(172,row.Size.Y),ZIndex=50,CaptionFontSize=NativeUi.ConversationChoiceFont(NativeUi.ConversationFrame)};
        b.Pressed+=()=>{if(!busy&&!b.IsQueuedForDeletion())AdvanceScriptedDialogue();};
        buttons.Add(b);AddChild(b);return true;
    }
    private void UpdateScriptedChoice()
    {
        if(phase!=DialoguePhase||buttons.Count!=1)return;
        var label=ScriptedCount<ScriptPage.Length?"Afficher":"Continuer";
        if(buttons[0].Text!=label){buttons[0].Text=label;buttons[0].QueueRedraw();}
    }
    private bool ScriptedInput(InputEvent e)
    {
        if(phase!=DialoguePhase)return false;
        if(e is InputEventKey{Pressed:true,Echo:false} k&&k.Keycode is Key.Enter or Key.Space)AdvanceScriptedDialogue();
        else if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left} mouse&&NativeUi.ConversationFrame.HasPoint(mouse.Position))AdvanceScriptedDialogue();
        return true;
    }
    private bool DrawScriptedDialogue()
    {
        if(phase!=DialoguePhase||scriptDialogue==null||cue==null)return false;
        DrawRect(new Rect2(Vector2.Zero,Canvas),new Color(.06f,.04f,.08f,.36f));
        var seat=seats.FirstOrDefault(x=>x.Id==cue.ActorId);
        NativeUi.DrawConversation(this,cue.ActorName,ScriptPage[..ScriptedCount],"",seat==null?null:Tex(PortraitPath(seat,true)));
        return true;
    }
    // Scripted defeat remains a first-class outcome, independently of the dialogue gate.
    private static string ScriptedVerdict(string status)=>status switch
    {
        "Completed"=>"Victoire",
        "Escaped"=>"Fuite réussie",
        "ScriptedDefeat"=>"Défaite scénarisée",
        _=>"Défaite"
    };
    private static void VerifyScriptedReplay()
    {
        if(ScriptedVerdict("ScriptedDefeat")!="Défaite scénarisée"||ScriptedVerdict("Completed")!="Victoire")
            throw new InvalidOperationException("Verdicts scénarisés et ordinaires distincts.");
        GD.Print("SCRIPTED_VERDICT_OK");
    }
}
