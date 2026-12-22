using Godot;
using Leds.GameEngine.Domain.Runs.Spatial;

/// <summary>Developer-only projection proof, not a playable run or event engine.</summary>
public partial class PalacePaintLab : Node2D
{
    PalaceGeometry room=null!;
    Node2D world=null!;
    Sprite2D porter=null!, column=null!;
    readonly Queue<SpatialCell> route=new();
    SpatialCell at;
    Vector2 feet;
    float zoom=1, stride;
    bool follow, mirrored;
    int row;
    const float Speed=178;
    public override void _Ready(){
        try{
            PalaceGeometry.Smoke();
            var args=OS.GetCmdlineUserArgs();
            if(args.Contains("--palace-smoke")){GD.Print("PALACE_GEOMETRY_OK : Hall et Palier, ancres et trajets du domaine.");GetTree().Quit();return;}
            room=new PalaceGeometry(args.Contains("--palier-paint"));
            world=new Node2D();AddChild(world);
            Art(room.IsPalier?"palier-painted.webp":"hall-painted.webp",new(),PalaceGeometry.Frame);
            if(room.IsPalier){
                var p=room.WorldToPixels(0,-10);
                Art("pupitre.png",p-new Vector2(49,105),new(98,105),2);
                Art("face.png",p-new Vector2(77,169),new(154,98),3);
            }else{
                var p=room.WorldToPixels(-21.9,17.3);
                column=Art("colonne.webp",p-new Vector2(25,232),new(50,232),2);
                column.Modulate=new Color(.725f,.663f,.6f);
            }
            at=room.Profile.Entry;feet=room.CellToPixels(at);
            var atlas=new AtlasTexture{Atlas=GD.Load<Texture2D>("res://assets/porteur-walk.png"),Region=new Rect2(0,0,128,128)};
            porter=new Sprite2D{Texture=atlas,Centered=false,ZIndex=2};world.AddChild(porter);
            var layer=new CanvasLayer();AddChild(layer);
            var label=new Label{Position=new(28,27),Text=room.IsPalier?"Palier · atelier de rendu":"Hall · atelier de rendu"};
            label.AddThemeStyleboxOverride("normal",NativeUi.Surface());label.AddThemeColorOverride("font_color",NativeUi.Text);
            label.AddThemeFontSizeOverride("font_size",27);layer.AddChild(label);
            var hint=new Label{Position=new(28,865),Text="Flèches / ZQSD ou clic · V : vue · Échap : retour   |   Pas d’événement dans cet atelier"};
            hint.AddThemeStyleboxOverride("normal",NativeUi.Surface());hint.AddThemeFontSizeOverride("font_size",20);layer.AddChild(hint);
            Layout(false);
        }catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }
    Sprite2D Art(string name,Vector2 top,Vector2 size,int z=0){
        var tex=GD.Load<Texture2D>("res://assets/palace/"+name);
        var s=new Sprite2D{Texture=tex,Position=top,Centered=false,Scale=size/tex.GetSize(),ZIndex=z};
        world.AddChild(s);return s;
    }
    public override void _UnhandledInput(InputEvent e){
        if(porter==null)return;
        if(e is InputEventKey{Pressed:true,Echo:false} k){
            if(k.Keycode==Key.V){follow=!follow;return;}
            if(k.Keycode==Key.Escape){GetTree().ChangeSceneToFile(NativeProfile.MenuScene);return;}
        }
        if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left}){
            var grid=room.Profile.Grid;
            var target=room.PixelToCell(world.GetLocalMousePosition());
            if(grid.FindPath(at,target) is not {Count:>1} path)return;
            route.Clear();foreach(var cell in path.Skip(1))route.Enqueue(cell);
        }
    }
    public override void _Process(double delta){
        if(porter==null)return;
        float dt=(float)Math.Min(delta,.05);
        int dx=(Input.IsKeyPressed(Key.D)||Input.IsKeyPressed(Key.Right)?1:0)-(Input.IsKeyPressed(Key.Q)||Input.IsKeyPressed(Key.A)||Input.IsKeyPressed(Key.Left)?1:0);
        int dy=(Input.IsKeyPressed(Key.S)||Input.IsKeyPressed(Key.Down)?1:0)-(Input.IsKeyPressed(Key.Z)||Input.IsKeyPressed(Key.W)||Input.IsKeyPressed(Key.Up)?1:0);
        if(route.Count==0&&(dx!=0||dy!=0)){
            var cell=new SpatialCell(at.Column+dx,at.Row+dy);
            if(room.Profile.Grid.CanStep(at,cell))route.Enqueue(cell);
        }
        var old=feet;
        if(route.TryPeek(out var next)){
            var goal=room.CellToPixels(next);
            feet=feet.MoveToward(goal,Speed*dt);
            if(feet==goal){route.Dequeue();at=next;}
        }
        var d=feet-old;
        bool moving=d.LengthSquared()>0;
        if(moving){
            stride+=d.Length();mirrored=d.X<0;
            int[] dirs=[0,1,2,4,3];
            row=dirs[(int)Mathf.Round(Mathf.Atan2(Mathf.Abs(d.X),d.Y)*4/Mathf.Pi)];
        }
        zoom=Mathf.MoveToward(zoom,follow?1.48f:1,dt*1.5f);
        Layout(moving);
    }
    void Layout(bool moving){
        var f=PalaceGeometry.Frame;
        world.Scale=Vector2.One*zoom;
        world.Position=new(Mathf.Clamp(f.X/2-feet.X*zoom,f.X*(1-zoom),0),Mathf.Clamp(f.Y/2-feet.Y*zoom,f.Y*(1-zoom),0));
        var atlas=(AtlasTexture)porter.Texture;
        atlas.Region=new Rect2((moving?(int)(stride/3.5f)%16+1:0)*128,row*128,128,128);
        var size=119f;
        porter.Position=feet-new Vector2(size/2,size*114/128);
        porter.Scale=Vector2.One*(size/128);porter.FlipH=mirrored;
        if(column!=null)porter.ZIndex=feet.Y<room.WorldToPixels(-21.9,17.3).Y?1:3;
        else porter.ZIndex=feet.Y<room.WorldToPixels(0,-10).Y?1:4;
    }
}
