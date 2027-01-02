using Godot;

// Shared by the title, No’Ooluth and the other native pause menus.
// Keep a draft until the player accepts. The universal audio-only panel
// leaves all display and keyboard preferences untouched.
internal sealed partial class PreferencesPanel : Control
{
    readonly List<Button> actions=[];
    readonly Label[] volumes=new Label[5];
    readonly Label hint;
    readonly Button? motion,depth,contrast,text,display;
    bool lastWindowMode;
    readonly Button[] shortcuts=new Button[3];
    readonly string[] names=["Carnet","Carte","Arts"];
    readonly Action<PlayerPreferences,PlayerPreferences> applied;
    readonly bool audioOnly;
    PlayerPreferences draft=PlayerPreferences.Current;
    Control? previous;
    int capture=-1;
    const string Help="Tab ou ↑ ↓   Naviguer      ·      Entrée   Modifier      ·      Échap   Annuler";

    internal PreferencesPanel(Node host,Action<PlayerPreferences,PlayerPreferences> onApply,bool audioOnly=false)
    {
        applied=onApply;this.audioOnly=audioOnly;
        Name=audioOnly?"ReglagesAudio":"Parametres";Hide();
        var layer=new CanvasLayer{Layer=40};host.AddChild(layer);layer.AddChild(this);
        MouseFilter=MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        int width=audioOnly?900:1380,height=audioOnly?680:820;
        var page=new Control{Size=new(width,height),MouseFilter=MouseFilterEnum.Ignore};
        AddChild(page);page.SetAnchorsAndOffsetsPreset(LayoutPreset.Center,LayoutPresetMode.KeepSize);
        page.Draw+=()=>
        {
            Veilles.ArchivePanel(page,new(Vector2.Zero,page.Size),new("101325fa"),TitleMenuStyle.Gold);
            foreach(float y in audioOnly?new[]{102,493,563}:new[]{102,493,683})
                page.DrawLine(new(72,y),new(width-72,y),new("d8b57677"),1,true);
            if(!audioOnly)page.DrawLine(new(694,120),new(694,475),new("d8b57655"),1,true);
        };
        Label Words(string label,int x,int y,int w,int h,int size,bool title=false,bool centered=false)
        {
            var l=TitleMenuStyle.Label(label,new(x,y,w,h),size,title?TitleMenuStyle.Gold:TitleMenuStyle.Ivory,
                title?Veilles.Title:ThemeDB.FallbackFont);
            if(!centered)l.HorizontalAlignment=HorizontalAlignment.Left;
            page.AddChild(l);return l;
        }
        Button Add(string id,string label,int x,int y,int w,Action press)
        {
            var b=NativeUi.ExplorationButton(label,new(x,y,w,49),press,21);
            b.Name=id;b.AccessibilityName=label;page.AddChild(b);actions.Add(b);return b;
        }
        Words(audioOnly?"Réglages audio":"Paramètres",72,20,width-144,74,55,true,true);

        // A familiar pair of +/- controls for each gain, also adjustable
        // with Left/Right from either button of its row.
        string[] labels=["Volume général","Musique","Ambiances","Effets sonores","Bruits de pas"];
        string[] descriptions=["Tous les sons du jeu","Thème du titre, exploration et combat",
            "Sons ambiants et événements du décor","Arts, interactions, combat","Pas et bruits du déplacement"];
        string[] ids=["","Musique","Ambiance","Effets","Pas"];
        int audioX=audioOnly?95:72,minusX=audioOnly?510:440;
        if(!audioOnly)Words("Audio",72,105,566,46,30,true);
        for(int i=0;i<volumes.Length;i++)
        {
            int channel=i,y=(audioOnly?122:155)+i*63;
            Words(labels[i],audioX,y,minusX-audioX-12,31,23);
            Words(descriptions[i],audioX,y+31,minusX-audioX-12,24,16)
                .AddThemeColorOverride("font_color",new Color("ccc4bb"));
            Add(ids[i]+"Moins","−",minusX,y+3,55,()=>Adjust(channel,-10)).AccessibilityName="Baisser · "+labels[i];
            volumes[i]=Words("",minusX+58,y+3,85,49,22,false,true);
            Add(ids[i]+"Plus","+",minusX+148,y+3,55,()=>Adjust(channel,10)).AccessibilityName="Augmenter · "+labels[i];
        }
        if(!audioOnly)
        {
            Words("Affichage et confort",724,105,580,46,30,true);
            void Row(int y,string title,string description)
            {
                Words(title,724,y,355,36,23);
                Words(description,724,y+34,353,24,16)
                    .AddThemeColorOverride("font_color",new Color("ccc4bb"));
            }
            Row(155,"Mouvements réduits","Atténuer la caméra et les animations.");
            motion=Add("Mouvement","",1083,152,225,()=>Change(draft with{ReduceMotion=!draft.ReduceMotion}));
            Row(218,"Parallaxe de la jungle","Décaler la brume et le feuillage.");
            depth=Add("Profondeur","",1083,215,225,()=>Change(draft with{Parallax=!draft.Parallax}));
            Row(281,"Contraste renforcé","Renforcer les textes et les cadres.");
            contrast=Add("Contraste","",1083,278,225,()=>Change(draft with{Contrast=!draft.Contrast}));
            Row(344,"Dialogues instantanés","Afficher toute la réplique immédiatement.");
            text=Add("Lecture","",1083,341,225,()=>Change(draft with{InstantText=!draft.InstantText}));
            Row(407,"Mode d’affichage","F11 : basculer pendant le jeu.");
            display=Add("Affichage","",1083,404,225,()=>Change(draft with{Fullscreen=!draft.Fullscreen}));
            Words("Raccourcis d’exploration",72,499,width-144,54,34,true,true);
            for(int i=0;i<3;i++)
            {
                int index=i;
                shortcuts[i]=Add(names[i],"",93+index*414,561,366,()=>Listen(index));
            }
        }
        hint=Words(Help,60,audioOnly?504:624,width-120,44,NativeUi.ShortcutFontSize,false,true);
        Add("Defaut","Par défaut",audioOnly?82:93,audioOnly?585:720,217,ResetDraft);
        Add("Annuler","Annuler",audioOnly?350:760,audioOnly?585:720,218,Cancel);
        Add("Appliquer","Appliquer",audioOnly?600:1045,audioOnly?585:720,218,Apply);
    }

    public override void _Draw()=>DrawRect(new(Vector2.Zero,Size),new Color("040616bc"));

    internal void Open()
    {
        if(Visible)return;
        previous=GetViewport().GuiGetFocusOwner();
        lastWindowMode=PlayerPreferences.Current.Fullscreen;
        Show();Change(PlayerPreferences.Current);actions[0].GrabFocus();
    }
    void ResetDraft()
    {
        var defaults=new PlayerPreferences();
        Change(audioOnly?draft with{Volume=defaults.Volume,MusicVolume=defaults.MusicVolume,
            AmbienceVolume=defaults.AmbienceVolume,EffectsVolume=defaults.EffectsVolume,FootstepsVolume=defaults.FootstepsVolume}
            :defaults);
    }
    void Adjust(int channel,int delta)
    {
        int Shift(int value)=>Math.Clamp(value+delta,0,100);
        Change(channel switch
        {
            0=>draft with{Volume=Shift(draft.Volume)},
            1=>draft with{MusicVolume=Shift(draft.MusicVolume)},
            2=>draft with{AmbienceVolume=Shift(draft.AmbienceVolume)},
            3=>draft with{EffectsVolume=Shift(draft.EffectsVolume)},
            _=>draft with{FootstepsVolume=Shift(draft.FootstepsVolume)}
        });
    }
    void Change(PlayerPreferences next)
    {
        draft=next;capture=-1;hint.Text=Help;
        int[] values=[next.Volume,next.MusicVolume,next.AmbienceVolume,next.EffectsVolume,next.FootstepsVolume];
        for(int i=0;i<values.Length;i++)volumes[i].Text=$"{values[i]} %";
        if(audioOnly)return;
        void Toggle(Button b,string name,bool on,bool locked=false)
        {
            b.Disabled=locked;
            b.Text=(on?"Activé":"Désactivé")+(locked?"  ·  imposé":"");
            b.AccessibilityName=name+" · "+b.Text;
        }
        Toggle(motion!,"Mouvements réduits",next.Reduced,PlayerPreferences.ForceReduced);
        Toggle(depth!,"Parallaxe",next.Depth,PlayerPreferences.ForceFlat||next.Reduced);
        Toggle(contrast!,"Contraste",next.Contrast);
        Toggle(text!,"Lecture instantanée",next.InstantText);
        display!.Text=next.Fullscreen?"Plein écran":"Fenêtre maximisée";
        display.AccessibilityName="Mode d’affichage · "+display.Text;
        Key[] keys=[next.Book,next.Map,next.Arts];
        for(int i=0;i<3;i++)shortcuts[i].AccessibilityName=shortcuts[i].Text=names[i]+"   ·   "+keys[i];
    }
    void Listen(int index)
    {
        Change(draft);capture=index;
        shortcuts[index].Text=names[index]+"   ·   …";
        hint.Text="Appuyez sur une lettre libre. Échap conserve la touche actuelle.";
    }
    void Apply()
    {
        var old=PlayerPreferences.Current;
        // An F11 change is immediate and must not be undone by an unrelated
        // audio / accessibility draft. A deliberate mode selection still wins.
        if(audioOnly||draft.Fullscreen==lastWindowMode&&old.Fullscreen!=lastWindowMode)
            draft=draft with{Fullscreen=old.Fullscreen};
        if(!draft.Save()){hint.Text="Enregistrement impossible. Vérifiez le dossier du jeu ou annulez.";return;}
        Close();applied(old,draft);
    }
    void Cancel(){Change(PlayerPreferences.Current);Close();}
    void Close()
    {
        Hide();
        if(previous!=null&&IsInstanceValid(previous)&&previous.IsVisibleInTree())previous.GrabFocus();
        previous=null;
    }

    public override void _Input(InputEvent e)
    {
        if(!IsVisibleInTree()||e is not InputEventKey k)return;
        GetViewport().SetInputAsHandled();
        if(!k.Pressed||k.Echo)return;
        if(capture>=0)
        {
            if(k.Keycode==Key.Escape){Change(draft);return;}
            if(k.CtrlPressed||k.AltPressed||k.MetaPressed||k.ShiftPressed||!PlayerPreferences.Available(k.Keycode))
            {hint.Text="Choisissez une lettre seule, hors déplacement et interaction.";return;}
            var next=capture switch
            {
                0=>draft with{Book=k.Keycode},1=>draft with{Map=k.Keycode},_=>draft with{Arts=k.Keycode}
            };
            if(!next.Valid){hint.Text="Cette touche est déjà attribuée. Choisissez une autre lettre.";return;}
            Change(next);return;
        }
        if(k.Keycode==Key.Escape){Cancel();return;}
        int i=actions.FindIndex(b=>b.HasFocus());
        if(i<0){actions[0].GrabFocus();return;}
        if(k.Keycode is Key.Enter or Key.KpEnter or Key.Space){actions[i].EmitSignal(Button.SignalName.Pressed);return;}
        if(i<volumes.Length*2&&k.Keycode is (Key.Left or Key.Right)){Adjust(i/2,k.Keycode==Key.Left?-10:10);return;}
        if(k.Keycode is not (Key.Up or Key.Down or Key.Tab or Key.Left or Key.Right))return;
        int step=k.Keycode is Key.Up or Key.Left||k.Keycode==Key.Tab&&k.ShiftPressed?-1:1;
        do i=(i+step+actions.Count)%actions.Count;while(actions[i].Disabled);
        actions[i].GrabFocus();
    }
}
