using Godot;

internal sealed partial class PreferencesPanel
{
    internal void Press(string name)
    {
        var b=actions.Single(x=>x.Name.ToString()==name);
        if(!Visible||b.Disabled)throw new InvalidOperationException("Réglage indisponible · "+name);
        b.GrabFocus();b.EmitSignal(Button.SignalName.Pressed);
    }
    internal void KeyPress(Key key)=>_Input(new InputEventKey{Keycode=key,Pressed=true});
}

public partial class MainMenu
{
    void VerifyPreferences()
    {
        var initial=PlayerPreferences.Current;
        var open=(Button)choices.GetChild(3);
        void ShowPanel(){open.GrabFocus();open.EmitSignal(Button.SignalName.Pressed);}
        ShowPanel();
        preferences.KeyPress(Key.Left);
        preferences.Press("Carte");preferences.KeyPress(Key.C); // conflict
        preferences.KeyPress(Key.E); // reserved
        preferences.KeyPress(Key.K);
        preferences.Press("Lecture");preferences.Press("Contraste");preferences.Press("Appliquer");
        var data=PlayerPreferences.Current;
        if(preferences.Visible||!open.HasFocus()||data.Volume!=90||!data.Contrast||!data.InstantText||
            NativeUi.VisibleCharacters("Texte",0)!=5||GameControls.Label(GameControls.Map)!="K"||
            !new InputEventKey{Keycode=Key.K,Pressed=true}.IsActionPressed(GameControls.Map)||
            new InputEventKey{Keycode=Key.M,Pressed=true}.IsActionPressed(GameControls.Map))
            throw new Exception("Application des paramètres incorrecte.");
        var file=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".json");
        try
        {
            if(!initial.Write(file)||!data.Write(file)||PlayerPreferences.Read(file)!=data||
                (data with{Map=data.Book}).Write(file)||PlayerPreferences.Read(file)!=data)
                throw new Exception("Persistance ou contrôle des conflits incorrect.");
            File.WriteAllText(file,"{");
            if(PlayerPreferences.Read(file)!=initial)throw new Exception("Repli sur les réglages par défaut impossible.");
        }
        finally{File.Delete(file);}
        ShowPanel();preferences.Press("Carnet");preferences.KeyPress(Key.Escape);
        if(!preferences.Visible)throw new Exception("Échap a fermé deux niveaux.");
        preferences.Press("Defaut");preferences.KeyPress(Key.Escape);
        if(PlayerPreferences.Current!=data||preferences.Visible)throw new Exception("L’annulation a modifié les préférences.");
        ShowPanel();preferences.Press("Defaut");preferences.Press("Appliquer");
        if(PlayerPreferences.Current!=initial||GameControls.Label(GameControls.Map)!="M")throw new Exception("Réglages initiaux perdus.");
        GD.Print("PREFERENCES_OK");
    }
}

public partial class NoOoluth
{
    void VerifyForestPreferences()
    {
        var progress=NativeProfile.NoOoluth.Export();var at=pose;
        var cells=cartography.ExploredCells;
        var ecology=scenery.Ecology;
        OpenMenu();
        if(menu.Choices.GetCombinedMinimumSize().X>NativeUi.ConversationChoices(menu.Frame).Size.X)
            throw new Exception("Le menu de pause déborde du cadre.");
        var button=menu.Choices.GetChildren().OfType<Button>().Single(b=>b.Text=="Paramètres");
        void ShowPanel(){button.GrabFocus();button.EmitSignal(Button.SignalName.Pressed);}
        ShowPanel();preferences.Press("Carnet");preferences.KeyPress(Key.J);
        if(!PlayerPreferences.ForceReduced)preferences.Press("Mouvement");
        preferences.Press("Appliquer");
        if(!menu.Visible||!button.HasFocus()||!reduced||notebookButton.Text!="Carnet · J"||
            !ReferenceEquals(ecology,scenery.Ecology)||!NoOoluthProgress.Equivalent(progress,NativeProfile.NoOoluth.Export())||
            pose!=at||!cells.SequenceEqual(cartography.ExploredCells))
            throw new Exception("Les réglages ont modifié la progression ou la position.");
        ShowPanel();preferences.Press("Defaut");preferences.Press("Appliquer");
        menu.Hide();
        GD.Print("PREFERENCES_FOREST_OK");
    }
}
