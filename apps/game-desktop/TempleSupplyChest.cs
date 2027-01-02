using Godot;

// Reusable small chest. Its closed sprite and collision footprint are
// authored as a real scenery piece; opening swaps the art at the same feet.
internal sealed class TempleSupplyChest
{
    const string PieceId="coffre-provisions";
    readonly Node2D world;
    readonly Control hud;
    readonly Node owner;
    readonly TempleAtriumScenery.Piece piece;
    readonly TempleAtriumScenery scenery;
    readonly TempleChestLoot.Chest data;
    readonly Func<Vector2> player;
    readonly Func<CampGrid> grid;
    readonly Func<bool> free;
    readonly Func<bool> stopped;
    readonly Action<Vector2> go;
    readonly Action stop,save;
    readonly Button bubble;
    readonly Texture2D closed,opened;
    bool pending,shownOpen;
    float noticeEnd,animation,interactionLock;
    string notice="";
    internal Vector2 Foot=>piece.Foot;
    internal Vector2 Stand{get;}
    internal bool IsOpen=>NativeProfile.Inventory.SupplyChestOpened(data.Room);
    internal bool OpenSprite=>shownOpen;
    internal bool InteractionLocked=>interactionLock>0;
    internal string Notice=>notice;
    internal Texture2D CurrentTexture=>piece.Sprite.Texture;

    internal static TempleSupplyChest? Mount(string room,Node owner,Node2D world,Control hud,TempleAtriumScenery scenery,
        Func<Vector2> player,Func<CampGrid> grid,Func<bool> free,Func<bool> stopped,Action<Vector2> go,Action stop,Action save)
    {
        if(TempleChestLoot.ForRoom(room) is not {} data)return null;
        return new(data,owner,world,hud,scenery,player,grid,free,stopped,go,stop,save);
    }
    TempleSupplyChest(TempleChestLoot.Chest data,Node owner,Node2D world,Control hud,TempleAtriumScenery scenery,
        Func<Vector2> player,Func<CampGrid> grid,Func<bool> free,Func<bool> stopped,Action<Vector2> go,Action stop,Action save)
    {
        this.data=data;this.owner=owner;this.world=world;this.hud=hud;this.player=player;this.grid=grid;this.free=free;this.stopped=stopped;this.go=go;this.stop=stop;this.save=save;
        this.scenery=scenery;
        piece=scenery.Pieces.Single(p=>p.Id==PieceId);closed=piece.Sprite.Texture;
        opened=GD.Load<Texture2D>("res://assets/temple/coffres/ouvert.webp")??throw new InvalidDataException("Coffre ouvert manquant.");
        Stand=Foot+new Vector2(0,64);
        if(!grid().Can(Stand)||grid().Can(Foot-new Vector2(0,piece.Radius.Y*.38f)))
            throw new InvalidDataException("Appui ou collision du coffre invalide : "+data.Room);
        bubble=NativeUi.ExplorationButton("E · Ouvrir le coffre",new Rect2(Vector2.Zero,new(235,42)),Approach,17);
        hud.AddChild(bubble);bubble.Hide();
        hud.Draw+=()=>{
            if(noticeEnd<=0||!free())return;
            NativeUi.DrawPanel(hud,NativeUi.ExplorationNotification);
            hud.DrawString(ThemeDB.FallbackFont,NativeUi.ExplorationNotification.Position+new Vector2(14,32),notice,HorizontalAlignment.Left,NativeUi.ExplorationNotification.Size.X-28,NativeTypography.Body,NativeUi.Text);
        };
        RefreshSprite();
    }
    void RefreshSprite()
    {
        shownOpen=IsOpen&&animation<=0;
        var tex=shownOpen?opened:closed;
        if(piece.Sprite.Texture==tex)return;
        piece.Sprite.Texture=tex;
        var size=new Vector2(piece.Size.X,piece.Size.X*tex.GetHeight()/tex.GetWidth());
        piece.Sprite.Scale=size/tex.GetSize();piece.Sprite.Position=Foot-new Vector2(size.X*.5f,size.Y);
        piece.Sprite.ZIndex=TempleAtriumScenery.Depth(Foot.Y);
    }
    bool Near=>scenery.ReachPiece(player(),piece,grid());
    bool Eligible=>free()&&NativeProfile.ArtsIntroduced;
    internal bool HandleInput(InputEvent e)
    {
        // Consume E even if another contact lies in range during the chest's
        // feedback; do not overwrite the receipt with "coffre vide".
        if(InteractionLocked&&GameControls.Interact(e))return true;
        if(!Eligible){pending=false;return false;}
        if(e is InputEventKey{Pressed:true,Echo:false} k)
        {
            if(GameControls.Interact(k)&&Near){Approach();return true;}
            return false;
        }
        if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left} mouse)
        {
            var at=world.GetGlobalTransformWithCanvas().AffineInverse()*mouse.Position;
            var bounds=new Rect2(piece.Sprite.Position,piece.Sprite.Texture.GetSize()*piece.Sprite.Scale);
            if(bounds.Grow(9).HasPoint(at)){Approach();return true;}
            pending=false;
        }
        return false;
    }
    void Approach()
    {
        if(!Eligible||InteractionLocked)return;
        if(Near){Open();return;}
        go(Stand);pending=true;
    }
    internal void Cancel()=>pending=false;
    internal void Hide()=>bubble.Hide();
    void Open()
    {
        pending=false;if(InteractionLocked)return;stop();
        if(IsOpen){notice="Le coffre est vide.";noticeEnd=2.2f;return;}
        var loot=NativeProfile.Inventory.OpenSupplyChest(data.Room);
        if(loot.Length==0)return;
        NativeProfile.Inventory.AnchorDiscovery(data.Id,Foot);
        noticeEnd=0;animation=.18f;interactionLock=InteractionApproach.ChestLockSeconds;
        save();
    }
    internal void Tick(float dt)
    {
        noticeEnd=Math.Max(0,noticeEnd-dt);
        animation=Math.Max(0,animation-dt);
        interactionLock=Math.Max(0,interactionLock-dt);
        if(pending&&stopped())
        {pending=false;if(Eligible&&Near)Open();}
        RefreshSprite();
    }
    internal void Layout()
    {
        if(!Eligible||!Near||InteractionLocked){bubble.Hide();return;}
        bubble.Text=IsOpen?"E · Examiner le coffre":"E · Ouvrir le coffre";
        bubble.Visible=true;var p=world.Transform*(Foot-new Vector2(0,95));
        var viewport=owner.GetViewport().GetVisibleRect().Size;
        bubble.Position=new(Mathf.Clamp(p.X-118,24,viewport.X-259),Mathf.Clamp(p.Y,115,viewport.Y-145));
    }
}
