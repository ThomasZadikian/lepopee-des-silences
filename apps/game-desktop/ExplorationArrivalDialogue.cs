using Godot;

/// <summary>A short, live arrival conversation: staged companions on walkable
/// ground, the shared painted dialogue, and a single completion callback.
/// The room owns progression; no save or encounter is committed mid-scene.</summary>
internal sealed class ExplorationArrivalDialogue
{
    internal sealed record Line(string Speaker,string Text,string? Portrait=null);
    readonly NativeConversationOverlay overlay;
    readonly ColorRect fade;
    readonly Sprite2D[] actors;
    readonly Vector2[] feet=new Vector2[3];
    readonly Vector2[] directions=new Vector2[3];
    readonly Queue<Vector2> minaRoute=new();
    readonly Dictionary<string,Texture2D> portraits=[];
    readonly CampGrid grid;
    readonly float size;
    readonly bool reduced;
    readonly Func<Vector2,bool> canStand;
    float elapsed,letterTime,minaStride;
    readonly DialogueCursor<Line> speech=new(l=>l.Text,NativeUi.Paginate);
    bool ending;
    Action? complete;
    internal bool Active {get;private set;}
    internal bool Reading=>Active&&overlay.Visible&&!ending;
    internal string Speaker=>Reading?speech.Current.Speaker:"";
    internal string Page=>Reading?speech.Page:"";
    internal bool FullyWritten=>Reading&&NativeUi.VisibleCharacters(Page,letterTime,NativeUi.CinematicCharacterRate)==Page.Length;
    internal IReadOnlyList<(Vector2 Foot,float Scale)> VisibleCompanions=>actors.Select((a,i)=>(a,i)).Where(x=>x.a.Visible)
        .Select(x=>(feet[x.i],size/ExplorationCharsets.Cell)).ToArray();
    internal bool AllOnGround=>feet.All(canStand)&&feet.SelectMany((p,i)=>feet.Skip(i+1).Select(q=>p.DistanceTo(q))).All(d=>d>=40);

    internal ExplorationArrivalDialogue(Node owner,Node2D world,Control hud,CampGrid grid,float size,bool reduced,Func<Vector2,bool>? ground=null)
    {
        this.grid=grid;this.size=size;this.reduced=reduced;canStand=ground??grid.Can;
        actors=new[]{"mane","thomas","mina"}.Select(key=>{
            var sprite=new Sprite2D{Name="Arrivee_"+key,Visible=false,Centered=false,Texture=new AtlasTexture{
                Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath(key)),Region=new(0,0,128,128)}};
            ExplorationCharsets.Configure(sprite);world.AddChild(sprite);return sprite;
        }).ToArray();
        overlay=new NativeConversationOverlay(hud.Size);hud.AddChild(overlay);overlay.Hide();
        overlay.GuiInput+=e=>{
            if(Reading&&e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left}){Advance();overlay.AcceptEvent();}
        };
        var layer=new CanvasLayer{Layer=25};owner.AddChild(layer);
        fade=new ColorRect{Color=Colors.Black,MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false};
        layer.AddChild(fade);fade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    Vector2 Find(Vector2 desired,Vector2 from,IEnumerable<Vector2> excluded)
    {
        bool Legal(Vector2 p)=>canStand(p)&&excluded.All(q=>q.DistanceTo(p)>=40);
        if(Legal(desired)&&grid.Path(from,desired).Length>0)return desired;
        var candidates=from y in Enumerable.Range(0,grid.Rows) from x in Enumerable.Range(0,grid.Columns)
            where grid.Can(x,y) let p=new Vector2(x*grid.Unit,y*grid.Unit)
            where Legal(p)&&p.DistanceTo(desired)<180 orderby p.DistanceSquaredTo(desired) select p;
        foreach(var p in candidates)if(grid.Path(from,p).Length>0)return p;
        throw new InvalidDataException("Aucun appui praticable pour la mise en scène d’arrivée.");
    }

    internal void Begin(Vector2 hero,Vector2[] positions,Line[] script,Action onComplete,Vector2? minaObservation=null)
    {
        if(Active||positions.Length!=3||script.Length==0)throw new InvalidOperationException("Scène d’arrivée invalide.");
        for(int i=0;i<3;i++)
        {
            feet[i]=Find(positions[i],hero,new[]{hero}.Concat(feet.Take(i)));
            directions[i]=hero-feet[i];actors[i].Hide();
        }
        minaRoute.Clear();minaStride=0;
        if(minaObservation is {} at)
        {
            var target=Find(at,feet[2],new[]{hero,feet[0],feet[1]});
            foreach(var p in grid.Path(feet[2],target))minaRoute.Enqueue(p);
        }
        speech.Start(script);complete=onComplete;elapsed=letterTime=0;
        ending=false;Active=true;overlay.Hide();fade.Modulate=new Color(1,1,1,0);fade.Show();
    }
    void ShowLine()
    {
        letterTime=0;overlay.Show();Refresh();
    }
    void Refresh()
    {
        var current=speech.Current;var text=speech.Page;
        int n=NativeUi.VisibleCharacters(text,letterTime,NativeUi.CinematicCharacterRate);
        Texture2D? portrait=null;
        if(current.Portrait is {} id)
        {
            if(!portraits.TryGetValue(id,out portrait))portraits[id]=portrait=GD.Load<Texture2D>("res://assets/"+id+"-neutral.webp");
        }
        overlay.Present(current.Speaker,text[..n],n<text.Length?"Entrée / clic : afficher":"Entrée / clic : continuer",portrait,false);
    }
    void Advance()
    {
        if(!Reading)return;
        if(!FullyWritten){letterTime=999;Refresh();return;}
        var move=speech.Advance();
        if(move==DialogueCursor<Line>.Move.Page){letterTime=0;Refresh();return;}
        if(move==DialogueCursor<Line>.Move.Line){ShowLine();return;}
        if(move!=DialogueCursor<Line>.Move.Completed)return;
        ending=true;elapsed=0;overlay.Hide();fade.Show();
    }
    internal bool HandleInput(InputEvent e)
    {
        if(!Active)return false;
        if(Reading&&e is InputEventKey{Pressed:true,Echo:false,Keycode:Key.Enter or Key.Space or Key.E})Advance();
        return true;
    }
    internal void Tick(float dt)
    {
        if(!Active)return;
        elapsed+=dt;
        float half=reduced?.10f:.28f;
        if(ending)
        {
            fade.Modulate=new Color(1,1,1,Mathf.Clamp(elapsed<half?elapsed/half:2-elapsed/half,0,1));
            if(elapsed>=half)foreach(var a in actors)a.Hide();
            if(elapsed>=2*half)
            {
                fade.Hide();Active=false;speech.Clear();var done=complete;complete=null;done?.Invoke();
            }
            return;
        }
        if(!overlay.Visible)
        {
            fade.Modulate=new Color(1,1,1,Mathf.Clamp(elapsed<half?elapsed/half:2-elapsed/half,0,1));
            if(elapsed>=half)foreach(var a in actors)a.Show();
            if(elapsed<half*2){Place(0);return;}
            fade.Hide();
            float moved=0;
            if(minaRoute.Count>0)
            {
                var old=feet[2];
                feet[2]=ExplorationMovement.Follow(old,minaRoute,100*dt,canStand,out moved);
                minaStride+=moved;if(moved>.01f)directions[2]=feet[2]-old;
            }
            Place(moved);
            if(elapsed>=half*2+.35f&&minaRoute.Count==0)
            {
                if(minaStride>0)directions[2]=Vector2.Down;
                Place(0);ShowLine();
            }
            return;
        }
        letterTime+=dt;Refresh();Place(0);
    }
    void Place(float minaMoved)
    {
        int[] rows=[0,1,2,4,3];
        for(int i=0;i<3;i++)
        {
            var d=directions[i];var r=rows[Mathf.Clamp(Mathf.RoundToInt(Mathf.Atan2(Mathf.Abs(d.X),d.Y)*4/Mathf.Pi),0,4)];
            ExplorationCharsets.Place(actors[i],feet[i],size,r,i==2?ExplorationCharsets.Frame(minaStride,minaMoved>.01f):0,d.X<0);
            actors[i].ZIndex=TempleAtriumScenery.Depth(feet[i].Y)+1;
        }
    }

    // Exercise every displayed page through the same key event the user uses.
    internal void VerifyPages(Action<float> tick,Action<InputEvent> input,Line[] expected,Action checkLocked)
    {
        var expectedPages=expected.SelectMany(l=>NativeUi.Paginate(l.Text).Select(p=>(l.Speaker,p))).ToArray();
        int n=0;
        for(int i=0;i<300&&!Reading&&Active;i++){checkLocked();tick(.05f);}
        while(Reading)
        {
            checkLocked();
            if(!AllOnGround||VisibleCompanions.Count!=3||n>=expectedPages.Length||
               (Speaker,Page)!=expectedPages[n])throw new InvalidOperationException("Page ou placement inattendu dans la scène d’arrivée.");
            var key=new InputEventKey{Pressed=true,Keycode=Key.Enter};
            if(!FullyWritten)input(key);
            if(!FullyWritten)throw new InvalidOperationException("Entrée doit d’abord finir l’écriture.");
            input(key);n++;
        }
        for(int i=0;i<100&&Active;i++){checkLocked();tick(.05f);}
        if(n!=expectedPages.Length||Active||VisibleCompanions.Count!=0)
            throw new InvalidOperationException("La scène d’arrivée ne s’est pas terminée correctement.");
    }
}
