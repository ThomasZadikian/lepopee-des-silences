using Godot;
using System.Text.Json;

// World objects described by map data use the campaign catalog and stable
// collection receipts. No per-room inventory or bespoke reward script.
internal sealed class SceneGatherables
{
    internal sealed record Spot(string Site,TempleAtriumScenery.Piece Piece,Button Button,Sprite2D? Halo);
    internal IReadOnlyList<Spot> Spots=>spots;
    readonly List<Spot> spots=[];
    readonly Node owner;
    readonly Node2D world;
    readonly Control hud;
    readonly Func<NativePrologueInventory> inventory;
    readonly Func<Vector2> player;
    readonly Func<bool> free,stopped;
    readonly Action<Vector2> go;
    readonly Action stop,save;
    readonly bool reduced;
    Spot? pending;
    float noticeTime;
    string notice="";
    const float Reach=44;
    internal static SceneGatherables? Mount(JsonElement map,Node owner,Node2D world,Control hud,TempleAtriumScenery scenery,
        Func<NativePrologueInventory> inventory,Func<Vector2> player,Func<bool> free,Func<bool> stopped,
        Action<Vector2> go,Action stop,Action save,bool reduced)
        =>map.TryGetProperty("gatherables",out var entries)
        ?new(entries,owner,world,hud,scenery,inventory,player,free,stopped,go,stop,save,reduced):null;
    SceneGatherables(JsonElement entries,Node owner,Node2D world,Control hud,TempleAtriumScenery scenery,
        Func<NativePrologueInventory> inventory,Func<Vector2> player,Func<bool> free,Func<bool> stopped,
        Action<Vector2> go,Action stop,Action save,bool reduced)
    {
        this.owner=owner;this.world=world;this.hud=hud;this.inventory=inventory;this.player=player;
        this.free=free;this.stopped=stopped;this.go=go;this.stop=stop;this.save=save;this.reduced=reduced;
        var ids=new HashSet<string>();
        var glow=new GradientTexture2D{Width=96,Height=96,Fill=GradientTexture2D.FillEnum.Radial,FillFrom=new(.5f,.5f),FillTo=new(1,.5f),
            Gradient=new Gradient{Offsets=[0,.4f,1],Colors=[new(.35f,.86f,1,.27f),new(.25f,.76f,1,.12f),new(.15f,.6f,1,0)]}};
        foreach(var entry in entries.EnumerateArray())
        {
            var site=entry.GetProperty("site").GetString()!;
            var piece=scenery.Pieces.Single(p=>p.Id==entry.GetProperty("piece").GetString());
            var definition=CampaignPickupCatalog.Require(site);
            if(!ids.Add(site)||definition.GrantOnly||piece.Radius!=Vector2.Zero||!scenery.Grid.Can(piece.Foot))
                throw new InvalidDataException("Objet récoltable invalide : "+site);
            Button button=NativeUi.ExplorationButton("E · "+entry.GetProperty("verb").GetString(),new Rect2(Vector2.Zero,new(152,36)),font:17);
            Sprite2D? halo=null;
            if(entry.TryGetProperty("glow",out var g)&&g.GetBoolean())
            {
                halo=new Sprite2D{Name="Lueur_"+site,Texture=glow,Position=piece.Foot-new Vector2(0,piece.Size.Y*.42f),
                    Scale=Vector2.One*(piece.Size.X*1.65f/96),ZIndex=piece.Sprite.ZIndex-1,
                    Material=new CanvasItemMaterial{BlendMode=CanvasItemMaterial.BlendModeEnum.Add}};
                world.AddChild(halo);
            }
            var spot=new Spot(site,piece,button,halo);spots.Add(spot);
            hud.AddChild(button);button.Hide();button.Pressed+=()=>Approach(spot);
        }
        hud.Draw+=()=>
        {
            if(noticeTime<=0||!free())return;
            NativeUi.DrawPanel(hud,NativeUi.ExplorationNotification);
            hud.DrawString(ThemeDB.FallbackFont,new Vector2(1080,59),notice,HorizontalAlignment.Left,548,19,NativeUi.Text);
        };
        Layout(0);
    }
    bool Available(Spot p)=>!inventory().Collected(p.Site);
    bool Near(Spot p)=>player().DistanceTo(p.Piece.Foot)<=Reach;
    internal void Cancel()=>pending=null;
    internal bool HandleInput(InputEvent e)
    {
        if(!free()){Cancel();return false;}
        if(e is InputEventKey{Pressed:true,Echo:false} k&&GameControls.Interact(k))
        {
            var p=spots.Where(s=>Available(s)&&Near(s)).OrderBy(s=>player().DistanceSquaredTo(s.Piece.Foot)).FirstOrDefault();
            if(p!=null){Approach(p);return true;}
        }
        if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left} mouse)
        {
            var at=world.GetGlobalTransformWithCanvas().AffineInverse()*mouse.Position;
            var p=spots.Where(Available).FirstOrDefault(s=>new Rect2(s.Piece.Sprite.Position,s.Piece.Size).Grow(8).HasPoint(at));
            if(p!=null){Approach(p);return true;}
            Cancel();
        }
        return false;
    }
    void Approach(Spot p)
    {
        if(!free()||!Available(p))return;
        if(Near(p)){Collect(p);return;}
        go(p.Piece.Foot);pending=p;
    }
    void Collect(Spot p)
    {
        Cancel();if(!free()||!Near(p)||!Available(p))return;
        stop();
        if(inventory().Collect(p.Site) is not {} item)return;
        notice="Objet obtenu : "+item.DisplayName+" ×1";noticeTime=3.5f;
        ExplorationSoundscape.Cue(owner,"pickup",p.Piece.Foot,-12);
        save();Layout(0);
    }
    internal void Tick(float dt)
    {
        noticeTime=Math.Max(0,noticeTime-dt);
        if(pending is {} p&&stopped()){Cancel();if(Near(p))Collect(p);}
    }
    internal void Layout(float time)
    {
        var viewport=owner.GetViewport().GetVisibleRect().Size;
        foreach(var p in spots)
        {
            bool available=Available(p);
            p.Piece.Sprite.Visible=available;
            if(p.Halo!=null){p.Halo.Visible=available;p.Halo.Modulate=new Color(1,1,1,reduced?1:.85f+.14f*Mathf.Sin(time*1.7f+spots.IndexOf(p)*1.3f));}
            p.Button.Visible=available&&free()&&Near(p);
            if(p.Button.Visible)
            {
                var at=world.Transform*(p.Piece.Foot-new Vector2(0,p.Piece.Size.Y+10));
                p.Button.Position=new(Mathf.Clamp(at.X-p.Button.Size.X*.5f,12,viewport.X-p.Button.Size.X-12),Mathf.Clamp(at.Y-p.Button.Size.Y,105,viewport.Y-p.Button.Size.Y-12));
            }
        }
    }
}
