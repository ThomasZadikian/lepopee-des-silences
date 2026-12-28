using Godot;

// Shared by the title and No’Ooluth. Keep a draft until the player accepts.
internal sealed partial class PreferencesPanel : Control
{
    readonly List<Button> actions=[];
    readonly Label volume,hint;
    readonly Button motion,depth,contrast,text;
    readonly Button[] shortcuts=new Button[3];
    readonly string[] names=["Carnet","Carte","Arts"];
    readonly Action<PlayerPreferences,PlayerPreferences> applied;
    PlayerPreferences draft=PlayerPreferences.Current;
    Control? previous;
    int capture=-1;
    const string Help="Tab ou ↑ ↓   Naviguer      ·      Entrée   Modifier      ·      Échap   Annuler";

    internal PreferencesPanel(Node host,Action<PlayerPreferences,PlayerPreferences> onApply)
    {
        applied=onApply;
        Name="Parametres";Hide();
        var layer=new CanvasLayer{Layer=40};host.AddChild(layer);layer.AddChild(this);
        MouseFilter=MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var page=new Control{Size=new(1020,820),MouseFilter=MouseFilterEnum.Ignore};
        AddChild(page);page.SetAnchorsAndOffsetsPreset(LayoutPreset.Center,LayoutPresetMode.KeepSize);
        page.Draw+=()=>
        {
            Veilles.ArchivePanel(page,new(Vector2.Zero,page.Size),new("101325fa"),TitleMenuStyle.Gold);
            foreach(float y in new[]{102,493,683})
                page.DrawLine(new(90,y),new(930,y),new("d8b57677"),1,true);
        };
        Label Words(string label,int x,int y,int width,int height,int size,bool title=false,bool centered=false)
        {
            var l=TitleMenuStyle.Label(label,new(x,y,width,height),size,title?TitleMenuStyle.Gold:TitleMenuStyle.Ivory,
                title?Veilles.Title:ThemeDB.FallbackFont);
            if(!centered)l.HorizontalAlignment=HorizontalAlignment.Left;
            page.AddChild(l);return l;
        }
        Button Add(string id,string label,int x,int y,int width,Action press)
        {
            var b=NativeUi.ExplorationButton(label,new(x,y,width,49),press,21);
            b.Name=id;b.AccessibilityName=label;page.AddChild(b);actions.Add(b);return b;
        }
        Words("Paramètres",90,20,840,74,55,true,true);
        void Row(int y,string title,string description)
        {
            Words(title,93,y,535,36,24);
            Words(description,93,y+36,560,26,17).AddThemeColorOverride("font_color",new Color("ccc4bb"));
        }
        Row(115,"Volume général","Ajuster le son du jeu avec les flèches gauche et droite.");
        Add("Moins","−",675,122,60,()=>Adjust(-10)).AccessibilityName="Baisser le volume";
        volume=Words("",739,122,124,49,22,false,true);
        Add("Plus","+",867,122,60,()=>Adjust(10)).AccessibilityName="Augmenter le volume";
        Row(190,"Mouvements réduits","Atténuer les effets de caméra et les animations d’ambiance.");
        motion=Add("Mouvement","",675,197,252,()=>Change(draft with{ReduceMotion=!draft.ReduceMotion}));
        Row(265,"Parallaxe de la jungle","Décaler la brume et le feuillage pendant la marche.");
        depth=Add("Profondeur","",675,272,252,()=>Change(draft with{Parallax=!draft.Parallax}));
        Row(340,"Contraste renforcé","Accentuer les textes, les cadres et les tracés de la carte.");
        contrast=Add("Contraste","",675,347,252,()=>Change(draft with{Contrast=!draft.Contrast}));
        Row(415,"Dialogues instantanés","Afficher chaque page entière dès le début de la réplique.");
        text=Add("Lecture","",675,422,252,()=>Change(draft with{InstantText=!draft.InstantText}));
        Words("Raccourcis d’exploration",90,499,840,54,34,true,true);
        for(int i=0;i<3;i++)
        {
            int index=i;
            shortcuts[i]=Add(names[i],"",93+index*290,561,254,()=>Listen(index));
        }
        hint=Words(Help,60,624,900,44,18,false,true);
        Add("Defaut","Par défaut",93,720,217,()=>Change(new()));
        Add("Annuler","Annuler",425,720,228,Cancel);
        Add("Appliquer","Appliquer",675,720,252,Apply);
    }

    public override void _Draw()=>DrawRect(new(Vector2.Zero,Size),new Color("040616bc"));

    internal void Open()
    {
        if(Visible)return;
        previous=GetViewport().GuiGetFocusOwner();
        Show();Change(PlayerPreferences.Current);actions[0].GrabFocus();
    }
    void Adjust(int delta)=>Change(draft with{Volume=Math.Clamp(draft.Volume+delta,0,100)});
    void Change(PlayerPreferences next)
    {
        draft=next;capture=-1;hint.Text=Help;
        volume.Text=$"{next.Volume} %";
        void Toggle(Button b,string name,bool on,bool locked=false)
        {
            b.Disabled=locked;
            b.Text=(on?"Activé":"Désactivé")+(locked?"  ·  imposé":"");
            b.AccessibilityName=name+" · "+b.Text;
        }
        Toggle(motion,"Mouvements réduits",next.Reduced,PlayerPreferences.ForceReduced);
        Toggle(depth,"Parallaxe",next.Depth,PlayerPreferences.ForceFlat||next.Reduced);
        Toggle(contrast,"Contraste",next.Contrast);
        Toggle(text,"Lecture instantanée",next.InstantText);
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
        if(!Visible||e is not InputEventKey k)return;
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
        if(i<=1&&k.Keycode is Key.Left or Key.Right){Adjust(k.Keycode==Key.Left?-10:10);return;}
        if(k.Keycode is not (Key.Up or Key.Down or Key.Tab or Key.Left or Key.Right))return;
        int step=k.Keycode is Key.Up or Key.Left||k.Keycode==Key.Tab&&k.ShiftPressed?-1:1;
        do i=(i+step+actions.Count)%actions.Count;while(actions[i].Disabled);
        actions[i].GrabFocus();
    }
}
