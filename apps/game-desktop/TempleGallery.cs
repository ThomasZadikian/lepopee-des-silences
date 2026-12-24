using Godot;
using System.Text.Json;

// Standalone authored-map preview. Not connected to the prologue until the
// layout is approved and the next lower room has a deliberate story handoff.
public partial class TempleGallery : Node2D
{
    const float Speed=185;
    static readonly int[] Rows=[0,1,2,4,3];
    readonly Queue<Vector2> path=new();
    readonly bool reduced=OS.GetCmdlineUserArgs().Contains("--reduced-motion");
    Node2D world=null!;
    TempleAtriumScenery scenery=null!;
    PicturalCharacterLight light=null!;
    Sprite2D hero=null!;
    Vector2 extent,viewport,foot,entrance,west,junction,stairs;
    float steps;
    int row=3;
    bool flip,preview;
    int previewLeg;
    float previewWait;
    Button notebookButton=null!,artsButton=null!,menuButton=null!;
    Control hud=null!;
    ExplorerNotebook notebook=null!;
    NativeConversationOverlay dialog=null!;
    CampGrid Grid=>scenery.Grid;

    public override void _Ready()
    {
        try
        {
            using var doc=JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://assets/temple/gallery.json"));
            var data=doc.RootElement;
            extent=new(data.GetProperty("width").GetSingle(),data.GetProperty("height").GetSingle());
            entrance=Point(data.GetProperty("entrance"));west=Point(data.GetProperty("west"));
            junction=Point(data.GetProperty("junction"));stairs=Point(data.GetProperty("stairs"));
            foot=entrance;viewport=GetViewportRect().Size;
            world=new();AddChild(world);
            scenery=new(world,data,extent,reduced);
            // The very same painted atlas supplies occlusion silhouettes for
            // solid cutaway walls, so the hero passes *behind* the masonry.
            foreach(var occlusion in data.GetProperty("occlusions").EnumerateArray())
            {
                var polygon=occlusion.GetProperty("polygon").EnumerateArray().Select(p=>Point(p)*extent).ToArray();
                var mask=new Polygon2D{Polygon=polygon,Texture=scenery.Plate,
                    UV=polygon.Select(p=>p/extent*scenery.Plate.GetSize()).ToArray(),
                    ZIndex=TempleAtriumScenery.Depth(occlusion.GetProperty("depth").GetSingle()*extent.Y)+2,
                    TextureFilter=CanvasItem.TextureFilterEnum.Linear};
                world.AddChild(mask);
            }
            light=new(scenery.Plate);
            hero=new Sprite2D{Centered=false,Texture=new AtlasTexture{Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath("porteur")),Region=new(0,0,128,128)}};
            ExplorationCharsets.Configure(hero);world.AddChild(hero);
            BuildUi();Layout(0,0);
            var args=OS.GetCmdlineUserArgs();
            if(args.Contains("--gallery-smoke")){Verify();GetTree().Quit();return;}
            preview=args.Contains("--gallery-preview");
            if(preview){previewWait=.8f;hud.QueueRedraw();}
            var capture=Array.IndexOf(args,"--gallery-capture");
            if(capture>=0){foot=junction;Layout(0,0);CallDeferred(nameof(ExportCapture),args.ElementAtOrDefault(capture+1)??"user://gallery.png");}
        }
        catch(Exception ex){GD.PushError("Galerie : "+ex);GetTree().Quit(1);}
    }

    static Vector2 Point(JsonElement e)=>new(e[0].GetSingle(),e[1].GetSingle());

    void BuildUi()
    {
        var canvas=new CanvasLayer{Layer=2};AddChild(canvas);
        hud=new Control{Size=viewport,MouseFilter=Control.MouseFilterEnum.Ignore};canvas.AddChild(hud);
        hud.Draw+=()=>{
            if(notebook.IsOpen||dialog.Visible)return;
            NativeUi.DrawExplorationTitle(hud,"Galerie du temple");
            NativeUi.DrawExplorationObjective(hud,NativeProfile.TempleDepthObjective);
            if(foot.DistanceTo(stairs)<72)
            {
                var pos=world.Transform*(stairs-new Vector2(0,124));
                const float width=242;
                NativeUi.DrawBubble(hud,new(Mathf.Clamp(pos.X-width/2,24,viewport.X-width-24),Mathf.Clamp(pos.Y,115,viewport.Y-145)),width,"E · Escalier descendant");
            }
        };
        notebookButton=NativeUi.ExplorationButton("Carnet",NativeUi.NotebookSlot);
        artsButton=NativeUi.ExplorationButton("Arts",NativeUi.ArtsSlot,()=>notebook.OpenArts());
        menuButton=NativeUi.ExplorationButton("Menu",NativeUi.MenuSlot,()=>Present("Menu","Cette carte est une proposition jouable, sans raccordement au scénario."));
        hud.AddChild(notebookButton);hud.AddChild(artsButton);hud.AddChild(menuButton);
        notebook=new ExplorerNotebook(notebookButton,()=>ExplorerNotebook.Party(NativeProfile.DisplayName,4),()=>{});
        hud.AddChild(notebook);artsButton.Disabled=!NativeProfile.ArtsIntroduced;
        NativeUi.VerifyExplorationNavigation(notebookButton,artsButton,menuButton);
        dialog=new NativeConversationOverlay(viewport);hud.AddChild(dialog);dialog.Hide();
    }

    void Present(string title,string text)
    {
        path.Clear();dialog.Show();dialog.Present(title,text,"Entrée / Échap : fermer",null,false);
        notebookButton.Hide();artsButton.Hide();menuButton.Hide();hud.QueueRedraw();
    }
    void CloseDialog(){dialog.Hide();notebookButton.Show();artsButton.Show();menuButton.Show();hud.QueueRedraw();}
    public override void _UnhandledInput(InputEvent e)
    {
        if(preview)return;
        if(dialog.Visible)
        {
            if(e is InputEventKey{Pressed:true,Keycode:Key.Enter or Key.Escape or Key.E}||
                e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left})CloseDialog();
            return;
        }
        if(notebook.HandleHotkey(e)||notebook.IsOpen)return;
        if(e is InputEventKey{Pressed:true,Echo:false} k)
        {
            if(k.Keycode==Key.E&&foot.DistanceTo(stairs)<72)Present("Escalier descendant","La descente se poursuit vers le niveau inférieur.");
            else if(k.Keycode==Key.Escape)Present("Menu","Cette carte est une proposition jouable, sans raccordement au scénario.");
        }
        if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left})Go(world.GetLocalMousePosition());
    }

    void Go(Vector2 at)
    {
        if(!Grid.Can(at))return;
        var route=Grid.Path(foot,at);
        if(route.Length==0&&foot.DistanceTo(at)>18)return;
        path.Clear();foreach(var p in route)path.Enqueue(p);
    }

    public override void _Process(double delta)
    {
        if(scenery==null)return;
        var dt=(float)Math.Min(delta,.08);
        if(preview&&path.Count==0)
        {
            previewWait-=dt;
            if(previewWait<=0&&previewLeg<3)
            {
                Go(previewLeg switch{0=>west,1=>junction,_=>stairs});
                previewLeg++;previewWait=.25f;
            }
        }
        Tick(dt,!preview);
    }

    void Tick(float dt,bool controls)
    {
        var old=foot;
        if(!notebook.IsOpen&&!dialog.Visible)
        {
            var keys=controls?new Vector2(
                (Input.IsKeyPressed(Key.D)||Input.IsKeyPressed(Key.Right)?1:0)-(Input.IsKeyPressed(Key.Q)||Input.IsKeyPressed(Key.A)||Input.IsKeyPressed(Key.Left)?1:0),
                (Input.IsKeyPressed(Key.S)||Input.IsKeyPressed(Key.Down)?1:0)-(Input.IsKeyPressed(Key.Z)||Input.IsKeyPressed(Key.W)||Input.IsKeyPressed(Key.Up)?1:0)):Vector2.Zero;
            if(keys!=Vector2.Zero)
            {
                path.Clear();var move=keys.Normalized()*Speed*dt;
                if(Grid.Can(foot+Vector2.Right*move.X))foot.X+=move.X;
                if(Grid.Can(foot+Vector2.Down*move.Y))foot.Y+=move.Y;
            }
            else
            {
                float remaining=Speed*dt;
                while(remaining>0&&path.TryPeek(out var point))
                {
                    float d=foot.DistanceTo(point);
                    if(d<=remaining){foot=point;path.Dequeue();remaining-=d;}
                    else{foot=foot.MoveToward(point,remaining);remaining=0;}
                }
            }
        }
        var change=foot-old;float travelled=change.Length();
        if(travelled>.01f)
        {
            steps+=travelled;
            row=Rows[Mathf.RoundToInt(Mathf.Atan2(Mathf.Abs(change.X),change.Y)*4/Mathf.Pi)];
            flip=change.X<0;
        }
        Layout(travelled,dt);
    }

    void Layout(float moved,float dt)
    {
        float fit=Math.Min(viewport.X/extent.X,viewport.Y/extent.Y);
        world.Scale=Vector2.One*fit;world.Position=(viewport-extent*fit)*.5f;
        float depth=Mathf.Clamp((foot.Y/extent.Y-.33f)/.63f,0,1);
        float size=TempleScene.HeroCellSize*(reduced?1:Mathf.Lerp(1,.8f+.3f*depth,.45f));
        ExplorationCharsets.Place(hero,foot,size,row,ExplorationCharsets.Frame(steps,moved>.01f),flip);
        hero.ZIndex=TempleAtriumScenery.Depth(foot.Y)+1;
        light.Apply(hero,foot/extent,.42f);
        scenery.Update(foot,dt,0,flip);
        hud.QueueRedraw();
    }

    void Verify()
    {
        void Require(bool good,string fact){if(!good)throw new InvalidOperationException(fact);}
        Require(scenery.LayerCount==16,"seize groupes de rendu réellement présents");
        Require(Grid.Can(entrance)&&Grid.Can(west)&&Grid.Can(junction)&&Grid.Can(stairs),"points de passage au sol");
        Require(!Grid.Can(new Vector2(extent.X*.08f,extent.Y*.94f))&&!Grid.Can(new Vector2(extent.X*.92f,extent.Y*.88f)),"zone hors architecture infranchissable");
        var scene=GetTree().CurrentScene;
        foreach(var destination in new[]{west,junction,stairs,entrance})
        {
            Require(Grid.Path(foot,destination).Length>0,"liaison réellement praticable "+destination);
            Go(destination);
            for(int i=0;i<2000&&path.Count>0;i++){Tick(.05f,false);Require(Grid.Can(foot),"pas hors zone praticable");}
            Require(foot.DistanceTo(destination)<20&&GetTree().CurrentScene==scene,"trajet continu sans changement de scène");
        }
        Require(scenery.Pieces.Where(p=>p.Radius.X>0).All(p=>!Grid.Can(p.Foot-new Vector2(0,p.Radius.Y*.38f))),"collisions des accessoires au sol");
        GD.Print($"TEMPLE_GALLERY_OK : 16 couches, {scenery.Pieces.Count} accessoires, {scenery.WalkableCells} cellules, entrée → salle ouest → escalier → entrée sans transition.");
    }

    async void ExportCapture(string destination)
    {
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        var status=GetViewport().GetTexture().GetImage().SavePng(destination);
        GD.Print("Galerie capture : "+status);GetTree().Quit(status==Error.Ok?0:1);
    }
}
