using Godot;

public partial class TempleAnnex
{
    bool IsRelicRoom=>RoomId=="chambre-cachee";
    bool RelicDialogueOpen=>relicSpeech.Lines.Length>0;
    readonly DialogueCursor<(string Key,string Name,string Text)> relicSpeech=new(l=>l.Text,t=>[t]);
    bool relicClaimNotice;
    bool relicPending;
    Vector2 relicFoot;
    Sprite2D? relicSprite;
    Label? relicMarker;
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
        relicSprite=new Sprite2D{Name="BreloqueEmpereur",Texture=GD.Load<Texture2D>("res://assets/temple/annexes/emperor-trinket.webp"),
            Scale=Vector2.One*.25f,ZIndex=TempleAtriumScenery.Depth(relicFoot.Y),Position=relicFoot};
        world.AddChild(relicSprite);relicSprite.Visible=NativeProfile.Inventory.RelicAvailable;
        relicMarker=new Label{Name="RelicMarker",Text="?",Size=new(34,32),MouseFilter=Control.MouseFilterEnum.Ignore,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        relicMarker.AddThemeFontSizeOverride("font_size",25);relicMarker.AddThemeColorOverride("font_color",NativeUi.Gold);
        relicMarker.AddThemeColorOverride("font_outline_color",new Color("1b1322"));relicMarker.AddThemeConstantOverride("outline_size",4);hud.AddChild(relicMarker);
        relicDialog=new NativeConversationOverlay(GetViewportRect().Size);hud.AddChild(relicDialog);relicDialog.Hide();
        relicDialog.GuiInput+=e=>{if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left}){AdvanceRelic();relicDialog.AcceptEvent();}};
    }
    void LayoutRelic()
    {
        if(relicSprite==null||relicMarker==null)return;
        relicSprite.Visible=NativeProfile.Inventory.RelicAvailable;
        relicMarker.Visible=relicSprite.Visible&&foot.DistanceTo(relicFoot)<120&&CanExplore;
        relicMarker.Position=world.Transform*relicFoot-new Vector2(17,52);
    }
    bool RelicInput(InputEvent e)
    {
        if(!IsRelicRoom||!connected)return false;
        if(RelicDialogueOpen)
        {
            if(e is InputEventKey{Pressed:true,Echo:false} k&&GameControls.Advance(k))AdvanceRelic();
            return true;
        }
        if(!CanExplore||!NativeProfile.Inventory.RelicAvailable)return false;
        if(e is InputEventKey{Pressed:true,Echo:false} key&&GameControls.Interact(key)&&foot.DistanceTo(relicFoot)<80){InteractRelic();return true;}
        if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left} mouse)
        {
            var point=world.GetGlobalTransformWithCanvas().AffineInverse()*mouse.Position;
            if(point.DistanceTo(relicFoot)<52)
            {
                if(foot.DistanceTo(relicFoot)<80)InteractRelic();
                else{Go(relicFoot);relicPending=true;}
                return true;
            }
            relicPending=false;
        }
        return false;
    }
    void TickRelic()
    {
        if(relicPending&&path.Count==0&&foot.DistanceTo(relicFoot)<80){relicPending=false;InteractRelic();}
    }
    void InteractRelic()
    {
        if(!NativeProfile.Inventory.RelicAvailable||encounterOpening||transitioning)return;
        path.Clear();relicPending=false;arts.CancelContext();if(veil.Active)veil.Toggle();
        if(NativeProfile.Inventory.RelicDefeated){StartRelicDialogue();return;}
        encounterOpening=true;
        CallDeferred(nameof(OpenRelicBattle));
    }
    void OpenRelicBattle()
    {
        try{BattleScreen.OpenEmperorGhost(GetTree(),NativeProfile.Inventory,Checkpoint());}
        catch(Exception ex){encounterOpening=false;GD.PushError(ex.ToString());}
    }
    void StartRelicDialogue()
    {
        if(!NativeProfile.Inventory.RelicAvailable||!NativeProfile.Inventory.RelicDefeated||RelicDialogueOpen)return;
        path.Clear();arts.CancelContext();relicClaimNotice=false;relicSpeech.Start(RelicLines);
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
            Save();relicClaimNotice=true;relicDialog!.Present("Découverte","Breloque de l’empereur obtenue.","Entrée / clic : continuer",null,false);return;
        }
        relicDialog!.Hide();relicSpeech.Clear();relicClaimNotice=false;
        foreach(var sprite in relicCompanions)sprite.QueueFree();relicCompanions.Clear();Save();
    }
    internal void VerifyRelicWalk()
    {
        if(!IsRelicRoom||!NativeProfile.Inventory.RelicAvailable||relicSprite?.Visible!=true)throw new Exception("La breloque doit être visible après les livres.");
        Go(relicFoot);for(int i=0;i<2000&&path.Count>0;i++)Tick(.05f,false);
        if(foot.DistanceTo(relicFoot)>5)throw new Exception("Breloque inaccessible.");
        _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E});
        if(!encounterOpening||NativeProfile.Inventory.RelicClaimed)throw new Exception("Combat de la breloque non déclenché.");
    }
    internal void VerifyRelicDialogue()
    {
        if(!NativeProfile.Inventory.RelicDefeated||NativeProfile.Inventory.RelicClaimed||!RelicDialogueOpen||relicCompanions.Count!=3)
            throw new Exception("Scène après victoire invalide.");
        var before=NativeProfile.Inventory.Experience.Read("porteur").Total;
        for(int i=0;i<5;i++)AdvanceRelic();
        if(RelicDialogueOpen||!NativeProfile.Inventory.RelicClaimed||NativeProfile.Inventory.Experience.Read("porteur").Total!=before+40||
            NativeProfile.Inventory.ClaimRelic()||QuestRegistry.Prologue("Test",NativeProfile.Inventory,link.Title).Single(q=>q.Id==NativePrologueInventory.LibraryRelicQuest).State!=QuestState.Complete)
            throw new Exception("Récompense et conclusion de quête incorrectes.");
    }
}
