using Godot;

public partial class TempleAnnex
{
    bool IsRelicRoom=>RoomId=="chambre-cachee";
    bool RelicDialogueOpen=>relicSpeech.Lines.Length>0;
    readonly DialogueCursor<(string Key,string Name,string Text)> relicSpeech=new(l=>l.Text,NativeUi.Paginate);
    bool relicClaimNotice;
    bool relicPending;
    bool relicAmbush;
    float relicWarningTime,relicAmbushTime;
    Vector2 relicAmbushStart,relicAmbushTarget,relicLastDirection=Vector2.Up;
    Sprite2D? relicShadow;
    const float RelicWarningRadius=185f,RelicAmbushDuration=1.35f;
    const string RelicWarning="Hizumi : Je ressens un regard malveillant sur nous...";
    Vector2 relicFoot;
    Sprite2D? relicSprite;
    Button? relicMarker;
    Node2D? relicContact;
    NativeConversationOverlay? relicDialog;
    readonly List<Sprite2D> relicCompanions=[];
    static readonly (string Key,string Name,string Text)[] RelicLines=[
        ("mane","Hizumi","Cette guerre a dû être dramatique pour créer ce genre d’apparition."),
        ("mina","Mina","Les fantômes n’existent pas, normalement. Ça ressemble plutôt à une sorte de sortilège ou de malédiction sur l’objet."),
        ("thomas","Satyr","La magie n’existait pas à cette époque, donc une malédiction sur un objet, encore moins. Déjà qu’à notre époque, cela semble impossible d’en lier une à un objet durant autant de temps."),
        ("mina","Mina","Oui, oui, je sais… (Elle râle.) Bon, ramassons cet objet.")
    ];
    void BuildRelicUi()
    {
        if(!IsRelicRoom)return;
        relicFoot=Grid.Recover(new Vector2(1330,760),link.Entry);
        // A small steel trinket rests flat on the paving, not as an upright
        // inventory icon. The rim catches the lantern without emitting light.
        relicContact=new Node2D{Name="BreloqueContact",Position=relicFoot,ZIndex=TempleAtriumScenery.Depth(relicFoot.Y)};
        relicContact.Draw+=()=>{
            var shadow=new Vector2(18,6);
            for(int i=4;i>=1;i--)
            {
                var poly=Enumerable.Range(0,32).Select(n=>new Vector2(Mathf.Cos(n*Mathf.Tau/32),Mathf.Sin(n*Mathf.Tau/32))*(shadow+new Vector2(i*2,i))).ToArray();
                relicContact.DrawColoredPolygon(poly,new Color(0,0,0,.12f));
            }
        };
        world.AddChild(relicContact);
        relicSprite=new Sprite2D{Name="BreloqueEmpereur",Texture=GD.Load<Texture2D>("res://assets/temple/annexes/emperor-trinket.webp"),
            Scale=new(.36f,.20f),Rotation=-.12f,Position=new(0,-5),Material=new CanvasItemMaterial{LightMode=CanvasItemMaterial.LightModeEnum.Unshaded},
            Modulate=new Color(.73f,.70f,.63f),TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps};
        relicContact.AddChild(relicSprite);relicContact.Visible=NativeProfile.Inventory.RelicAvailable;
        // Reuse the validated enemy atlas as a dark, ground-anchored apparition.
        // It is never a separate encounter or an item granted before victory.
        relicShadow=new Sprite2D{Name="OmbreFantome",Texture=new AtlasTexture{
            Atlas=GD.Load<Texture2D>("res://assets/hall-pixel/fantome-guerres.webp"),Region=new(0,0,192,144),FilterClip=true},
            Centered=false,Scale=Vector2.One*.95f,TextureFilter=CanvasItem.TextureFilterEnum.Nearest,
            Visible=false,Material=new CanvasItemMaterial{LightMode=CanvasItemMaterial.LightModeEnum.Unshaded}};
        world.AddChild(relicShadow);
        relicMarker=QuestUi.CreateMarkerButton("?","Examiner la breloque",()=>
        {
            if(!connected||!CanExplore||!NativeProfile.Inventory.RelicAvailable)return;
            if(InteractionApproach.Reaches(foot,relicFoot,Grid))InteractRelic();
            else{Go(relicFoot);relicPending=path.Count>0;}
        });
        relicMarker.Name="RelicMarker";hud.AddChild(relicMarker);
        relicDialog=new NativeConversationOverlay(GetViewportRect().Size);hud.AddChild(relicDialog);relicDialog.Hide();
        relicDialog.GuiInput+=e=>
        {
            if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left}||
               e is InputEventKey{Pressed:true,Echo:false} k&&GameControls.Advance(k))
            {AdvanceRelic();relicDialog.AcceptEvent();}
        };
    }
    void LayoutRelic()
    {
        if(relicSprite==null||relicContact==null||relicMarker==null)return;
        bool available=NativeProfile.Inventory.RelicAvailable;
        relicContact.Visible=available;
        relicSprite.Visible=available;
        QuestUi.PlaceMarker(relicMarker,world.Transform,relicFoot,GetViewportRect().Size,
            available&&CanExplore,offset:2,near:InteractionApproach.Reaches(foot,relicFoot,Grid));
    }
    bool RelicInput(InputEvent e)
    {
        if(!IsRelicRoom||!connected)return false;
        if(RelicDialogueOpen)
        {
            if(e is InputEventKey{Pressed:true,Echo:false} k&&GameControls.Advance(k)||e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left})
            {AdvanceRelic();GetViewport().SetInputAsHandled();}
            return true;
        }
        if(!CanExplore||!NativeProfile.Inventory.RelicAvailable)return false;
        if(e is InputEventKey{Pressed:true,Echo:false} key&&GameControls.Interact(key)&&InteractionApproach.Reaches(foot,relicFoot,Grid)){InteractRelic();return true;}
        if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left} mouse)
        {
            var point=world.GetGlobalTransformWithCanvas().AffineInverse()*mouse.Position;
            if(point.DistanceTo(relicFoot)<52)
            {
                if(InteractionApproach.Reaches(foot,relicFoot,Grid))InteractRelic();
                else{Go(relicFoot);relicPending=true;}
                return true;
            }
            relicPending=false;
        }
        return false;
    }
    void TickRelic(float dt,Vector2 previous)
    {
        if(!IsRelicRoom||!connected)return;
        var motion=foot-previous;if(motion.LengthSquared()>.01f)relicLastDirection=motion.Normalized();
        if(NativeProfile.Inventory.RelicAvailable&&!NativeProfile.Inventory.RelicDefeated&&
            foot.DistanceTo(relicFoot)<=RelicWarningRadius&&ExplorationMovement.Clear(foot,relicFoot,Grid.Can))
            WarnRelic();
        if(relicPending&&path.Count==0&&InteractionApproach.Reaches(foot,relicFoot,Grid)){relicPending=false;InteractRelic();}
    }
    void InteractRelic()
    {
        if(!NativeProfile.Inventory.RelicAvailable||encounterOpening||transitioning)return;
        path.Clear();relicPending=false;arts.CancelContext();if(veil.Active)veil.Toggle();
        if(NativeProfile.Inventory.RelicDefeated){StartRelicDialogue();return;}
        WarnRelic();
        encounterOpening=true;relicAmbush=true;relicAmbushTime=0;
        relicAmbushTarget=foot;
        var forward=(relicFoot-foot).LengthSquared()>4?(relicFoot-foot).Normalized():relicLastDirection;
        var behind=-forward;
        // Prefer a spawn several metres behind the player and verify the
        // actual swept floor before animating. Search shorter clear approaches
        // only if a wall would hide the apparition.
        var candidates=new[]{240f,210f,170f,130f,85f}.SelectMany(radius=>
            InteractionApproach.Ring(foot,radius,24,behind)
                .Where(p=>Grid.Can(p)&&ExplorationMovement.Clear(p,foot,Grid.Can))
                .OrderByDescending(p=>(p-foot).Normalized().Dot(behind))).ToArray();
        relicAmbushStart=candidates.FirstOrDefault(foot);
        if(candidates.Length>0)
        {
            var rear=candidates.FirstOrDefault(p=>(p-foot).Normalized().Dot(behind)>.45f,foot);
            if(rear!=foot)relicAmbushStart=rear;
        }
        PaintRelicShadow(relicAmbushStart,0);
    }
    void WarnRelic()
    {
        if(!NativeProfile.Inventory.ObserveRelicWarning())return;
        relicWarningTime=4.5f;Save();
    }
    void DrawRelicWarning()
    {
        if(relicWarningTime<=0||RelicDialogueOpen)return;
        NativeUi.DrawBubble(hud,new Vector2((hud.Size.X-486)/2,hud.Size.Y-148),486,RelicWarning);
    }
    void PaintRelicShadow(Vector2 at,float alpha)
    {
        if(relicShadow==null)return;
        relicShadow.Visible=true;
        relicShadow.Position=at-new Vector2(96,132)*relicShadow.Scale;
        relicShadow.ZIndex=TempleAtriumScenery.Depth(at.Y)+3;
        relicShadow.Modulate=new Color(.12f,.15f,.23f,alpha);
        relicShadow.FlipH=relicAmbushTarget.X>relicAmbushStart.X;
    }
    void TickRelicAmbush(float dt)
    {
        relicWarningTime=Math.Max(0,relicWarningTime-dt);
        if(!relicAmbush)return;
        relicAmbushTime=Math.Min(RelicAmbushDuration,relicAmbushTime+dt);
        float appear=Mathf.Clamp(relicAmbushTime/.5f,0,1);
        float charge=Mathf.Clamp((relicAmbushTime-.5f)/(RelicAmbushDuration-.5f),0,1);
        float motion=charge*charge;
        var at=relicAmbushStart.Lerp(relicAmbushTarget,motion);
        PaintRelicShadow(at,appear*(.86f+.14f*charge));
        if(relicAmbushTime<RelicAmbushDuration)return;
        relicAmbush=false;relicWarningTime=0;relicShadow?.Hide();
        CallDeferred(nameof(OpenRelicBattle));
    }
    void OpenRelicBattle()
    {
        try{BattleScreen.OpenEmperorGhost(GetTree(),NativeProfile.Inventory,Checkpoint());}
        catch(Exception ex){encounterOpening=false;relicShadow?.Hide();GD.PushError(ex.ToString());}
    }
    void StartRelicDialogue()
    {
        if(!NativeProfile.Inventory.RelicAvailable||!NativeProfile.Inventory.RelicDefeated||RelicDialogueOpen)return;
        path.Clear();arts.CancelContext();GetViewport().GuiGetFocusOwner()?.ReleaseFocus();relicClaimNotice=false;relicSpeech.Start(RelicLines);
        var offsets=new[]{new Vector2(-85,-18),new Vector2(72,-30),new Vector2(5,-90)};
        var keys=new[]{"mane","mina","thomas"};
        for(int i=0;i<keys.Length;i++)
        {
            var at=Grid.Recover(foot+offsets[i],link.Entry);
            var sprite=new Sprite2D{Centered=false,Texture=new AtlasTexture{Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath(keys[i])),Region=new(0,0,128,128)}};
            ExplorationCharsets.Configure(sprite);world.AddChild(sprite);
            ExplorationCharsets.Place(sprite,at,TempleScene.HeroCellSize,row,0,false);sprite.ZIndex=TempleAtriumScenery.Depth(at.Y)+1;
            light.Apply(sprite,at/extent,.42f);relicCompanions.Add(sprite);
        }
        ShowRelicLine();
    }
    void ShowRelicLine()
    {
        var line=relicSpeech.Current;
        relicDialog!.Present(line.Name,relicSpeech.Page,"Entrée / clic : continuer",GD.Load<Texture2D>($"res://assets/{line.Key}-neutral.webp"),false);
        // Present only refreshes the painted overlay. It deliberately does
        // not show it; this scene had left it hidden, locking movement with
        // no visible dialogue or clickable surface after the victory.
        relicDialog.MoveToFront();relicDialog.Show();
    }
    void AdvanceRelic()
    {
        if(!RelicDialogueOpen)return;
        if(!relicClaimNotice)
        {
            var move=relicSpeech.Advance();
            if(move is DialogueCursor<(string,string,string)>.Move.Page or DialogueCursor<(string,string,string)>.Move.Line){ShowRelicLine();return;}
            if(move!=DialogueCursor<(string,string,string)>.Move.Completed)return;
            if(!NativeProfile.Inventory.ClaimRelic())throw new InvalidOperationException("Breloque non récupérable.");
            NativeProfile.Inventory.AnchorDiscovery(NativePrologueInventory.LibraryRelicQuest,relicFoot);
            Save();relicClaimNotice=true;relicDialog!.Present("Découverte","Breloque de l’empereur obtenue.","Entrée / clic : continuer",null,false);relicDialog.Show();return;
        }
        relicDialog!.Hide();relicSpeech.Clear();relicClaimNotice=false;
        foreach(var sprite in relicCompanions)sprite.QueueFree();relicCompanions.Clear();GetViewport().GuiGetFocusOwner()?.ReleaseFocus();Save();Layout(0,0);
    }
    internal void VerifyRelicWalk()
    {
        if(!IsRelicRoom||!NativeProfile.Inventory.RelicAvailable||relicSprite?.Visible!=true)throw new Exception("La breloque doit être visible après les livres.");
        if(foot.DistanceTo(relicFoot)<=120||relicMarker is not {Visible:true}||relicContact is not {Visible:true}||
            relicSprite.Material is not CanvasItemMaterial{LightMode:CanvasItemMaterial.LightModeEnum.Unshaded})
            throw new Exception("Le repère de quête et la breloque doivent rester lisibles à distance dans l’obscurité.");
        var savedBag=NativeProfile.Inventory;
        NativeProfile.Inventory=new NativePrologueInventory();LayoutRelic();
        if(relicMarker.Visible||relicSprite.Visible||relicContact.Visible)throw new Exception("Breloque révélée avant la quête.");
        NativeProfile.Inventory=savedBag;LayoutRelic();
        GD.Print("RELIC_DISTANT_MARKER_OK : repère de quête à distance, objet au sol lisible, aucun indice avant les livres.");
        Go(relicFoot);for(int i=0;i<2000&&path.Count>0;i++)Tick(.05f,false);
        if(foot.DistanceTo(relicFoot)>5)throw new Exception("Breloque inaccessible.");
        if(!NativeProfile.Inventory.RelicWarningSeen||relicWarningTime<=0||
            !NativePrologueInventory.Restore(NativeProfile.Inventory.Export()).RelicWarningSeen||
            NativeProfile.Inventory.ObserveRelicWarning())throw new Exception("Avertissement de Hizumi absent, non sauvegardé ou répété.");
        var start=foot;var before=NativeProfile.Inventory.Export();
        _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E});
        if(!encounterOpening||!relicAmbush||NativeProfile.Inventory.RelicClaimed||
            relicShadow?.Visible!=true||relicAmbushStart.DistanceTo(foot)<130||
            (relicAmbushStart-foot).Normalized().Dot(relicLastDirection)>-.35f)
            throw new Exception("L’ombre doit apparaître à distance derrière le Porteur.");
        for(int i=0;i<15;i++)Tick(.05f,false);
        if(!relicAmbush||foot!=start||relicShadow?.Modulate.A<.5f||
            !NativePrologueInventory.Equivalent(before,NativeProfile.Inventory.Export()))
            throw new Exception("L’approche de l’ombre ne doit ni déplacer le joueur ni donner la récompense.");
        for(int i=0;i<30&&relicAmbush;i++)Tick(.05f,false);
        if(!encounterOpening||relicAmbush||foot!=start||relicShadow?.Visible==true)
            throw new Exception("La charge ne déclenche pas le combat au point de contact.");
        GD.Print("RELIC_AMBUSH_OK : avertissement unique sauvegardé, apparition arrière, charge avant combat, appui inchangé.");
    }
    internal async Task VerifyRelicDialogue(Vector2 expectedFoot,bool verifyReward=true)
    {
        if(!NativeProfile.Inventory.RelicDefeated||NativeProfile.Inventory.RelicClaimed||!RelicDialogueOpen||relicCompanions.Count!=3||
            relicDialog is not {Visible:true}||!relicDialog.IsVisibleInTree())
            throw new Exception("Scène après victoire invisible ou invalide.");
        if(foot!=expectedFoot||!CanProcess()||world.GetNodeOrNull("Passage_porteur")!=null||
            GetTree().Root.GetNodeOrNull("PassageChargement")!=null)
            throw new Exception("Le retour du combat a déplacé le Porteur ou bloque les entrées.");
        var before=NativeProfile.Inventory.Experience.Read("porteur").Total;
        // Real input delivery instead of calling AdvanceRelic directly.
        // Confirm that both the painted GUI surface and the keyboard can
        // advance a visible, paginated conversation.
        var viewport=GetViewport();
        var position=relicDialog.GetGlobalTransformWithCanvas()*NativeUi.ConversationFrame.GetCenter();
        viewport.PushInput(new InputEventMouseMotion{Position=position,GlobalPosition=position},true);
        viewport.PushInput(new InputEventMouseButton{ButtonIndex=MouseButton.Left,ButtonMask=MouseButtonMask.Left,Position=position,GlobalPosition=position,Pressed=true},true);
        viewport.PushInput(new InputEventMouseButton{ButtonIndex=MouseButton.Left,Position=position,GlobalPosition=position,Pressed=false},true);
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        if(relicSpeech.LineIndex==0&&relicSpeech.PageIndex==0)throw new Exception("Le clic réel ne fait pas avancer le dialogue du Fantôme.");
        if(!verifyReward)return;
        int pages=1;
        while(RelicDialogueOpen&&pages++<32)
        {
            if(!relicDialog.IsVisibleInTree()||foot!=expectedFoot||CanExplore)
                throw new Exception("Dialogue visible, position et verrou narratif attendus.");
            var prior=(relicSpeech.LineIndex,relicSpeech.PageIndex,relicClaimNotice);
            viewport.PushInput(new InputEventKey{Keycode=Key.Enter,PhysicalKeycode=Key.Enter,Pressed=true},true);
            viewport.PushInput(new InputEventKey{Keycode=Key.Enter,PhysicalKeycode=Key.Enter,Pressed=false},true);
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            if(RelicDialogueOpen&&prior==(relicSpeech.LineIndex,relicSpeech.PageIndex,relicClaimNotice))
                throw new Exception("Entrée réelle bloquée sur une page du Fantôme.");
        }
        if(RelicDialogueOpen||relicDialog.Visible||relicCompanions.Count!=0||!CanExplore||!NativeProfile.Inventory.RelicClaimed||
            NativeProfile.Inventory.Experience.Read("porteur").Total!=before+40||
            NativeProfile.Inventory.ClaimRelic()||QuestRegistry.Prologue("Test",NativeProfile.Inventory,link.Title).Single(q=>q.Id==NativePrologueInventory.LibraryRelicQuest).State!=QuestState.Complete)
            throw new Exception("Récompense, reprise du contrôle et conclusion de quête incorrectes.");
        var start=foot;
        Input.ParseInputEvent(new InputEventKey{Keycode=Key.Down,PhysicalKeycode=Key.Down,Pressed=true});Input.FlushBufferedEvents();
        try{for(int i=0;i<5;i++)Tick(.05f,true);}
        finally{Input.ParseInputEvent(new InputEventKey{Keycode=Key.Down,PhysicalKeycode=Key.Down,Pressed=false});Input.FlushBufferedEvents();}
        if(start.DistanceTo(foot)<15||!Grid.Can(foot))throw new Exception("Le déplacement ne reprend pas après le dialogue.");
        GD.Print("GHOST_VISIBLE_DIALOGUE_INPUT_OK : retour réel au même appui, clic, Entrée, pagination, récompense unique et marche rendue.");
    }
}
