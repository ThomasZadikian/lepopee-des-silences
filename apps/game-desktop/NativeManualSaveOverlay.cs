using Godot;

// A single painted save list for the traversable maps. It owns temporary UI
// state only; the captured value is the same validated checkpoint as autosave.
internal sealed partial class NativeManualSaveOverlay : Control
{
    const string LayerName="NativeManualSaves";
    Node owner=null!;
    CanvasLayer layer=null!;
    Node.ProcessModeEnum previousMode;
    NativeSaveArchive archive=null!;
    Func<int?,NativeSaveArchive.Entry?> write=null!;
    VBoxContainer content=null!;
    Label hint=null!;
    readonly List<Button> rows=[];
    Rect2 panel;
    bool closed,confirming;
    int? replaceId;

    internal static bool Open(Node owner,NativePrologueSave.Snapshot snapshot)
    {
        if(NativePrologueSave.SuppressWrites)return false;
        return Open(owner,snapshot,NativePrologueSave.Archive,id=>NativePrologueSave.WriteManual(snapshot,id));
    }

    static bool Open(Node owner,NativePrologueSave.Snapshot snapshot,NativeSaveArchive archive,Func<int?,NativeSaveArchive.Entry?> write)
    {
        if(!NativePrologueSave.Valid(snapshot)||snapshot.Completed||!owner.IsInsideTree()||owner.HasNode(LayerName))return false;
        var layer=new CanvasLayer{Name=LayerName,Layer=94,ProcessMode=ProcessModeEnum.Always};
        var control=new NativeManualSaveOverlay{owner=owner,layer=layer,archive=archive,write=write,
            previousMode=owner.ProcessMode,ProcessMode=ProcessModeEnum.Always,MouseFilter=MouseFilterEnum.Stop};
        owner.AddChild(layer);layer.AddChild(control);
        owner.ProcessMode=ProcessModeEnum.Disabled;
        owner.GetViewport().SetInputAsHandled();
        return true;
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var size=GetViewportRect().Size;
        panel=new Rect2((size-new Vector2(1020,680))/2,new(1020,680));
        content=new VBoxContainer{Position=panel.Position+new Vector2(34,28),Size=panel.Size-new Vector2(68,56),MouseFilter=MouseFilterEnum.Stop};
        content.AddThemeConstantOverride("separation",12);AddChild(content);
        Rebuild();
    }
    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero,GetViewportRect().Size),new Color(.015f,.012f,.026f,.68f));
        Veilles.ArchivePanel(this,panel,new Color(new Color("171527"),.97f),new Color(NativeUi.Gold,.76f));
    }

    Label Text(string text,int font=21,bool gold=false,bool heading=false)
    {
        var label=new Label{Text=text,AutowrapMode=TextServer.AutowrapMode.WordSmart};
        label.AddThemeColorOverride("font_color",gold?NativeUi.Gold:NativeUi.Text);
        label.AddThemeFontSizeOverride("font_size",NativeTypography.FromLegacy(font));
        if(heading)label.AddThemeFontOverride("font",Veilles.Title);
        return label;
    }
    Button MakeButton(string label,Action action,bool enabled=true,int height=55)
    {
        var button=new Button{Text=label,Alignment=HorizontalAlignment.Left,CustomMinimumSize=new(0,height),Disabled=!enabled};
        NativeUi.StyleButton(button);button.AddThemeFontSizeOverride("font_size",NativeTypography.Body);button.Pressed+=action;return button;
    }

    void Reset()
    {
        foreach(var child in content.GetChildren()){content.RemoveChild(child);child.QueueFree();}
        rows.Clear();
    }
    void Rebuild(string message="Les sauvegardes manuelles sont indépendantes de la sauvegarde automatique.")
    {
        confirming=false;replaceId=null;Reset();
        content.AddChild(Text("Sauvegarder la partie",39,true,true));
        hint=Text(message,21);content.AddChild(hint);
        var create=MakeButton("✦   Nouvelle sauvegarde",()=>Save(null),height:62);content.AddChild(create);
        content.AddChild(Text("Sauvegardes manuelles",22,true));
        var scroll=new ScrollContainer{SizeFlagsVertical=SizeFlags.ExpandFill,HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled,FollowFocus=true};
        content.AddChild(scroll);
        var list=new VBoxContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};list.AddThemeConstantOverride("separation",8);scroll.AddChild(list);
        IReadOnlyList<(int Id,NativeSaveArchive.ReadResult Save)> entries;
        try{entries=archive.Manuals();}
        catch(Exception e)when(e is IOException or UnauthorizedAccessException)
        {
            hint.Text="Impossible de lire les sauvegardes. Vérifiez l’accès au dossier.";create.Disabled=true;entries=[];
        }
        if(entries.Count==0)list.AddChild(Text("Aucune sauvegarde manuelle.",20));
        foreach(var item in entries)
        {
            if(item.Save.Entry is not {} entry)
            {list.AddChild(MakeButton($"Sauvegarde {item.Id} · illisible (conservée)",()=>{},false,70));continue;}
            string recovery=item.Save.Status==NativeSaveArchive.Status.Recovered?" · secourue":"";
            var button=MakeButton($"{NativeSavePresentation.Name(entry)}{recovery}\n{NativeSavePresentation.Details(entry)}",()=>Confirm(entry),height:78);
            rows.Add(button);list.AddChild(button);
        }
        var quit=MakeButton("Reprendre",Close);content.AddChild(quit);
        var focus=new List<Button>();if(!create.Disabled)focus.Add(create);focus.AddRange(rows);focus.Add(quit);
        LinkFocus(focus);focus[0].GrabFocus();
    }
    static void LinkFocus(IReadOnlyList<Button> buttons)
    {
        for(int i=0;i<buttons.Count;i++)
        {
            if(i>0)buttons[i].FocusNeighborTop=buttons[i].GetPathTo(buttons[i-1]);
            if(i+1<buttons.Count)buttons[i].FocusNeighborBottom=buttons[i].GetPathTo(buttons[i+1]);
        }
    }
    void Confirm(NativeSaveArchive.Entry selected)
    {
        confirming=true;replaceId=selected.Id;Reset();
        content.AddChild(Text("Remplacer cette sauvegarde ?",39,true,true));
        content.AddChild(Text($"{NativeSavePresentation.Name(selected)}\n{NativeSavePresentation.Details(selected)}",26));
        content.AddChild(Text("Cet enregistrement manuel contiendra votre progression actuelle. La sauvegarde automatique et les autres enregistrements restent inchangés.",23));
        content.AddChild(new Control{SizeFlagsVertical=SizeFlags.ExpandFill});
        var confirm=MakeButton("Remplacer la sauvegarde",()=>Save(replaceId));content.AddChild(confirm);
        var cancel=MakeButton("Annuler",()=>Rebuild());content.AddChild(cancel);LinkFocus([confirm,cancel]);cancel.GrabFocus();
    }
    void Save(int? id)
    {
        if(id!=null&&!confirming)return;
        var saved=write(id);
        Rebuild(saved is null?"Impossible d’enregistrer la partie. Les sauvegardes existantes ont été conservées.":
            "✓  Partie enregistrée · "+NativeSavePresentation.Date(saved));
    }
    void Close()
    {
        if(closed)return;closed=true;owner.ProcessMode=previousMode;
        GetViewport().SetInputAsHandled();owner.RemoveChild(layer);layer.QueueFree();
    }
    public override void _UnhandledInput(InputEvent e)
    {
        if(e is InputEventKey{Pressed:true,Echo:false,Keycode:Key.Escape})
        {GetViewport().SetInputAsHandled();if(confirming)Rebuild();else Close();}
    }

    // Exercise the real Control, focus, confirmation callbacks and disabled
    // scene, against a temporary archive rather than the player's filesystem.
    internal static void Verify(Node owner)
    {
        string path=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"iw-save-ui-"+Guid.NewGuid().ToString("N"));
        var store=new NativeSaveArchive(path);
        var snapshot=new NativePrologueSave.Snapshot(NativePrologueSave.Version,"camp","Alix",208,864,false,3,
            CampArrival:2,Bag:new NativePrologueInventory().Export());
        var previousMode=owner.ProcessMode;
        try
        {
            var old=store.CreateManual(snapshot with{Name="Bérénice"},37)!;
            if(!Open(owner,snapshot,store,id=>id is {} key?store.ReplaceManual(key,snapshot,100)?store.Manual(key).Entry:null:store.CreateManual(snapshot,100)))
                throw new InvalidOperationException("Ouverture du vrai menu de sauvegarde refusée.");
            var overlay=(NativeManualSaveOverlay)owner.GetNode(LayerName).GetChild(0);
            if(owner.ProcessMode!=ProcessModeEnum.Disabled||overlay.rows.Count!=1||overlay.content.GetChild(2) is not Button create)
                throw new InvalidOperationException("Le menu doit figer la scène et lister les manuelles.");
            create.EmitSignal(Button.SignalName.Pressed);
            if(store.Manuals().Count!=2||store.Manual(old.Id).Entry?.Snapshot.Name!="Bérénice")throw new InvalidOperationException("Nouvelle sauvegarde destructive.");
            overlay.rows.Last().EmitSignal(Button.SignalName.Pressed);
            if(!overlay.confirming||overlay.replaceId!=old.Id||store.Manual(old.Id).Entry?.Snapshot.Name!="Bérénice")
                throw new InvalidOperationException("Remplacement sans confirmation préalable.");
            ((Button)overlay.content.GetChild(5)).EmitSignal(Button.SignalName.Pressed); // Annuler
            if(overlay.confirming||store.Manual(old.Id).Entry?.Snapshot.Name!="Bérénice")throw new InvalidOperationException("Annulation destructive.");
            overlay.rows.Last().EmitSignal(Button.SignalName.Pressed);
            ((Button)overlay.content.GetChild(4)).EmitSignal(Button.SignalName.Pressed); // Remplacer
            if(store.Manual(old.Id).Entry?.Snapshot.Name!="Alix"||store.Automatic().Occupied)throw new InvalidOperationException("Remplacement manuel isolé invalide.");
            overlay.Close();
            if(owner.ProcessMode!=previousMode||owner.HasNode(LayerName))throw new InvalidOperationException("Exploration non rendue après sauvegarde.");
            GD.Print("NATIVE_MANUAL_SAVE_UI_OK : nouvelle sauvegarde, confirmation, annulation et reprise du contrôle réelles.");
        }
        finally
        {
            if(owner.HasNode(LayerName))((NativeManualSaveOverlay)owner.GetNode(LayerName).GetChild(0)).Close();
            if(Directory.Exists(path))Directory.Delete(path,true);
        }
    }
}
