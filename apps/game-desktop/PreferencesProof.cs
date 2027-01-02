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
        preferences.Press("MusiqueMoins");preferences.KeyPress(Key.Left);
        preferences.Press("AmbianceMoins");
        preferences.KeyPress(Key.Left);preferences.KeyPress(Key.Left);preferences.KeyPress(Key.Left);
        preferences.KeyPress(Key.Left);preferences.KeyPress(Key.Left);preferences.KeyPress(Key.Left);
        preferences.Press("EffetsMoins");preferences.Press("PasMoins");
        preferences.Press("Carte");preferences.KeyPress(Key.C); // conflict
        preferences.KeyPress(Key.E); // reserved
        preferences.KeyPress(Key.K);
        preferences.Press("Lecture");preferences.Press("Contraste");preferences.Press("Affichage");preferences.Press("Appliquer");
        var data=PlayerPreferences.Current;
        if(preferences.Visible||!open.HasFocus()||data.Volume!=90||!data.Contrast||!data.InstantText||!data.Fullscreen||
            data.MusicVolume!=80||data.AmbienceVolume!=0||data.EffectsVolume!=90||data.FootstepsVolume!=25||
            NativeUi.VisibleCharacters("Texte",0)!=5||GameControls.Label(GameControls.Map)!="K"||
            !new InputEventKey{Keycode=Key.K,Pressed=true}.IsActionPressed(GameControls.Map)||
            new InputEventKey{Keycode=Key.M,Pressed=true}.IsActionPressed(GameControls.Map))
            throw new Exception("Application des paramètres incorrecte.");
        VerifyAudioMix(data);
        if(music.Bus!=GameAudio.Music)throw new Exception("La musique du titre ne respecte pas son canal.");
        var file=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".json");
        try
        {
            if(!initial.Write(file)||!data.Write(file)||PlayerPreferences.Read(file)!=data||
                (data with{Map=data.Book}).Write(file)||PlayerPreferences.Read(file)!=data||
                (data with{FootstepsVolume=101}).Write(file))
                throw new Exception("Persistance ou contrôle des conflits incorrect.");
            File.WriteAllText(file,System.Text.Json.JsonSerializer.Serialize(new{data.ReduceMotion,data.Parallax,data.Contrast,
                data.InstantText,data.Volume,data.Book,data.Map,data.Arts}));
            var legacy=PlayerPreferences.Read(file);
            if(legacy.Volume!=data.Volume||legacy.Map!=data.Map||legacy.MusicVolume!=100||legacy.AmbienceVolume!=65||
                legacy.EffectsVolume!=100||legacy.FootstepsVolume!=35||legacy.Fullscreen)
                throw new Exception("Migration des anciens paramètres incorrecte.");
            File.WriteAllText(file,"{");
            if(PlayerPreferences.Read(file)!=initial)throw new Exception("Repli sur les réglages par défaut impossible.");
        }
        finally{File.Delete(file);}
        ShowPanel();preferences.Press("PasPlus");preferences.Press("Carnet");preferences.KeyPress(Key.Escape);
        if(!preferences.Visible)throw new Exception("Échap a fermé deux niveaux.");
        preferences.Press("Defaut");preferences.KeyPress(Key.Escape);
        if(PlayerPreferences.Current!=data||preferences.Visible)throw new Exception("L’annulation a modifié les préférences.");
        ShowPanel();preferences.Press("Defaut");preferences.Press("Appliquer");
        if(PlayerPreferences.Current!=initial||GameControls.Label(GameControls.Map)!="M")throw new Exception("Réglages initiaux perdus.");
        VerifyAudioMix(initial);
        VerifyPauseAudio(initial);
        NativeWindowDisplay.Verify();
        GD.Print("PREFERENCES_OK");
    }

    static void VerifyAudioMix(PlayerPreferences p)
    {
        void Assert(int bus,int level)
        {
            if(bus<0||AudioServer.IsBusMute(bus)!=(level==0)||
                Math.Abs(AudioServer.GetBusVolumeDb(bus)-Mathf.LinearToDb(Math.Max(1,level)/100f))>.01f)
                throw new Exception("Gain ou coupure du mixeur incorrecte.");
        }
        Assert(0,p.Volume);
        Assert(AudioServer.GetBusIndex(GameAudio.Music),p.MusicVolume);
        Assert(AudioServer.GetBusIndex(GameAudio.Ambience),p.AmbienceVolume);
        Assert(AudioServer.GetBusIndex(GameAudio.Effects),p.EffectsVolume);
        Assert(AudioServer.GetBusIndex(GameAudio.Footsteps),p.FootstepsVolume);
        Assert(AudioServer.GetBusIndex(GameAudio.CaveEffects),100);
        Assert(AudioServer.GetBusIndex(GameAudio.CaveFootsteps),100);
    }

    void VerifyPauseAudio(PlayerPreferences initial)
    {
        // Use the ordinary exploration overlay, including its real Audio
        // button, keyboard actions and modal closing path.
        var fixture=new Control{Size=GetViewportRect().Size};AddChild(fixture);
        var launcher=NativeUi.ExplorationButton("Carnet",NativeUi.NotebookSlot);
        fixture.AddChild(launcher);
        var book=new ExplorerNotebook(launcher,()=>ExplorerNotebook.Party("Porteur",1),()=>{});
        fixture.AddChild(book);
        var pause=new NativeConversationOverlay(GetViewportRect().Size);fixture.AddChild(pause);
        pause.AddChoice("Reprendre",pause.Hide);
        var custom=initial with{FootstepsVolume=80,MusicVolume=70,Contrast=true,Map=Key.K};
        if(!custom.Save())throw new Exception("Préférences de test non disponibles.");
        try
        {
            pause.PresentPause(book,pause.Hide);
            var button=pause.Choices.GetChildren().OfType<Button>().Single(b=>b.Text=="Audio");
            button.GrabFocus();button.EmitSignal(Button.SignalName.Pressed);
            var audio=(PreferencesPanel)pause.FindChild("ReglagesAudio",true,false);
            if(!audio.Visible||!pause.Visible)throw new Exception("Réglages audio indisponibles pendant la pause.");
            audio.Press("PasMoins");audio.KeyPress(Key.Escape);
            if(audio.Visible||!pause.Visible||PlayerPreferences.Current!=custom)
                throw new Exception("Annulation audio a modifié la progression des paramètres.");
            button.EmitSignal(Button.SignalName.Pressed);audio.Press("Defaut");audio.Press("Appliquer");
            var expected=custom with{Volume=initial.Volume,MusicVolume=initial.MusicVolume,AmbienceVolume=initial.AmbienceVolume,
                EffectsVolume=initial.EffectsVolume,FootstepsVolume=initial.FootstepsVolume};
            if(PlayerPreferences.Current!=expected||!pause.Visible||audio.Visible)
                throw new Exception("Les réglages audio de pause ont réinitialisé d'autres préférences.");
            VerifyAudioMix(expected);
            pause.Present("","Test","",null,true);
            if(pause.Choices.GetChildren().OfType<Button>().Any(b=>b.Text=="Audio"))
                throw new Exception("Le bouton audio appartient à la pause, pas aux dialogues.");
            GD.Print("AUDIO_CHANNELS_OK : canaux indépendants, anciens réglages, pause et annulation.");
        }
        finally
        {
            initial.Save();RemoveChild(fixture);fixture.QueueFree();
        }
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
