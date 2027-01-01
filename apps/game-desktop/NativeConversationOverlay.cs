using Godot;

/// <summary>Interactive adapter to the exact same painted renderer used by
/// the Camp and cinematic conversations. Owns presentation and button layout,
/// not story progression or save state.</summary>
internal sealed partial class NativeConversationOverlay : Control
{
    internal readonly HBoxContainer Choices;
    readonly bool readingMode;
    bool Reading=>readingMode&&_portrait==null;
    internal Rect2 Frame=>Reading?NativeUi.ObservationFrame:NativeUi.ConversationFrame;
    string _speaker="",_text="",_action="";
    Texture2D? _portrait;

    internal NativeConversationOverlay(Vector2 viewport,bool readingMode=false)
    {
        this.readingMode=readingMode;
        Size=viewport;MouseFilter=MouseFilterEnum.Stop;ZIndex=80;
        var row=NativeUi.ConversationChoices(Frame);
        Choices=new HBoxContainer{Position=row.Position,Size=row.Size,Alignment=BoxContainer.AlignmentMode.End,
            MouseFilter=MouseFilterEnum.Ignore,Visible=false};
        Choices.AddThemeConstantOverride("separation",16);
        AddChild(Choices);
    }

    internal Button AddChoice(string label,Action choose)
    {
        var font=ThemeDB.FallbackFont;
        float width=Mathf.Max(132,font.GetStringSize(label,HorizontalAlignment.Left,-1,17).X+26);
        var button=new NativeDialogueButton{Text=label,CustomMinimumSize=new(width,NativeUi.ConversationChoices(Frame).Size.Y)};
        button.Pressed+=choose;Choices.AddChild(button);
        return button;
    }

    Control? pause;
    PreferencesPanel? audioPreferences;
    Button? audioChoice;
    // The full settings panel is available at the title and No’Ooluth;
    // audio must also be accessible in every prologue pause without a reload.
    void EnsurePauseAudio()
    {
        if(Choices.GetChildren().OfType<Button>().Any(b=>b.Text=="Paramètres"))return;
        if(audioChoice!=null&&IsInstanceValid(audioChoice)&&audioChoice.GetParent()==Choices)return;
        audioPreferences??=new PreferencesPanel(this,(_,_)=>{},audioOnly:true);
        audioChoice=AddChoice("Audio",audioPreferences.Open);
        audioChoice.Name="Audio";
    }
    void RemovePauseAudio()
    {
        if(audioChoice!=null&&IsInstanceValid(audioChoice)&&audioChoice.GetParent()==Choices)
        {Choices.RemoveChild(audioChoice);audioChoice.QueueFree();}
        audioChoice=null;
    }
    internal void PresentPause(ExplorerNotebook book,Action resume)
    {
        if(pause!=null){RemoveChild(pause);pause.QueueFree();}
        pause=book.PauseView(this,resume);
        EnsurePauseAudio();
        Choices.MoveToFront();Choices.Position=new(65,868);Choices.Size=new(1542,54);
        Choices.Visible=true;Show();QueueRedraw();
        Choices.GetChildren().OfType<Button>().FirstOrDefault(b=>b.Text=="Reprendre")?.GrabFocus();
    }

    internal void Present(string speaker,string text,string action,Texture2D? portrait,bool showChoices)
    {
        if(pause!=null)
        {
            RemoveChild(pause);pause.QueueFree();pause=null;
            RemovePauseAudio();
            var row=NativeUi.ConversationChoices(Frame);Choices.Position=row.Position;Choices.Size=row.Size;QueueRedraw();
        }
        if(Choices.Visible!=showChoices)
        {
            Choices.Visible=showChoices;
            if(showChoices&&Choices.GetChildCount()>0)
                ((Button)Choices.GetChild(Choices.GetChildCount()-1)).GrabFocus();
        }
        if(_speaker==speaker&&_text==text&&_action==action&&_portrait==portrait)return;
        _speaker=speaker;_text=text;_action=action;_portrait=portrait;
        var choices=NativeUi.ConversationChoices(Frame);Choices.Position=choices.Position;Choices.Size=choices.Size;QueueRedraw();
    }
    public override void _Draw()
    {
        if(pause!=null)return;
        if(Reading)NativeUi.DrawObservation(this,_speaker,_text,_action);
        else NativeUi.DrawConversation(this,_speaker,_text,_action,_portrait);
    }
}
