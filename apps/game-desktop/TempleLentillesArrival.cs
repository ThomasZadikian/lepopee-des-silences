using Godot;
using System.Text.Json;

public partial class TempleLentilles
{
    // The camera and staged arrival are shared with the authored lesson.
    readonly List<Sprite2D> arrivalActors=[];
    Vector2[] arrivalStart=[],arrivalMarks=[],stagedFeet=[];
    int[] stageRows=[];
    bool[] stageFlips=[];
    float[] stageSteps=[],stageMoved=[];
    Queue<Vector2>[] stagePaths=[];
    Vector2 firstLamp;
    float arrivalClock,arrivalReadyClock;
    bool arrivalActive,arrivalReady,arrivalCaptureSent;
    string? arrivalCapturePath;
    ColorRect? arrivalFade;

    void BuildArrival(JsonElement data)
    {
        arrivalStart=data.GetProperty("starts").EnumerateArray().Select(Point).Select(NearestWalkable).ToArray();
        arrivalMarks=data.GetProperty("marks").EnumerateArray().Select(Point).Select(NearestWalkable).ToArray();
        arrivalStart[0]=entrance;
        if(arrivalStart.Distinct().Count()!=4||arrivalMarks.Distinct().Count()!=4||
            arrivalStart.SelectMany((a,i)=>arrivalStart.Skip(i+1).Select(b=>a.DistanceTo(b))).Any(d=>d<46)||
            arrivalStart.Zip(arrivalMarks).Any(p=>Grid.Path(p.First,p.Second).Length==0))
            throw new InvalidDataException("Appuis de la présentation des Arts invalides.");
        firstLamp=lights.Lenses.Single(l=>l.Id==data.GetProperty("projector").GetString()).Base;
        arrivalActors.Add(hero);
        foreach(var key in new[]{"mane","thomas","mina"})
        {
            var sprite=new Sprite2D{Name="Arrivee-"+key,Centered=false,Visible=false,
                Texture=new AtlasTexture{Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath(key)),Region=new(0,0,128,128)}};
            ExplorationCharsets.Configure(sprite);world.AddChild(sprite);arrivalActors.Add(sprite);
        }
    }
    void StartArrival(string? capture)
    {
        if(arrivalActive)return;
        path.Clear();arrivalClock=arrivalReadyClock=0;arrivalActive=true;arrivalReady=arrivalCaptureSent=false;arrivalCapturePath=capture;
        stagedFeet=arrivalStart.ToArray();stageRows=new int[4];stageFlips=new bool[4];stageSteps=new float[4];stageMoved=new float[4];
        stagePaths=arrivalStart.Zip(arrivalMarks).Select(p=>new Queue<Vector2>(Grid.Path(p.First,p.Second))).ToArray();
        foreach(var actor in arrivalActors)actor.Show();
        var layer=new CanvasLayer{Layer=21};AddChild(layer);
        arrivalFade=new ColorRect{Color=Colors.Black,Size=viewport,MouseFilter=Control.MouseFilterEnum.Ignore};layer.AddChild(arrivalFade);
        LayoutArrival(0);
    }
    float CameraDuration=>reduced?.70f:5.8f;
    void TickArrival(float dt)
    {
        arrivalClock+=dt;
        if(arrivalClock>=CameraDuration&&!arrivalReady)
        {
            for(int i=0;i<4;i++)
            {
                var old=stagedFeet[i];
                float remaining=arrivalClock-CameraDuration>=i*.22f?Speed*dt:0;
                while(remaining>0&&stagePaths[i].TryPeek(out var point))
                {
                    float d=stagedFeet[i].DistanceTo(point);
                    if(d<=remaining){stagedFeet[i]=point;stagePaths[i].Dequeue();remaining-=d;}
                    else{stagedFeet[i]=stagedFeet[i].MoveToward(point,remaining);remaining=0;}
                }
                var delta=stagedFeet[i]-old;stageMoved[i]=delta.Length();stageSteps[i]+=stageMoved[i];
                if(stageMoved[i]>.01f)Face(i,delta);
                if(stagePaths[i].Count==0)Face(i,firstLamp-stagedFeet[i]);
            }
            if(stagePaths.All(p=>p.Count==0)){arrivalReady=true;arrivalReadyClock=0;}
        }
        else if(arrivalReady){arrivalReadyClock+=dt;Array.Fill(stageMoved,0);}
        TickStory(dt);if(!arrivalActive)return;
        LayoutArrival(dt);if(storyMode)RenderLessonEffects();
        if(arrivalReady&&arrivalReadyClock>.9f&&arrivalCapturePath!=null&&!arrivalCaptureSent)
        {arrivalCaptureSent=true;CallDeferred(nameof(ExportCapture),arrivalCapturePath);}
    }
    void Face(int index,Vector2 delta)
    {
        if(delta.LengthSquared()<.01f)return;
        stageRows[index]=Rows[Mathf.RoundToInt(Mathf.Atan2(Mathf.Abs(delta.X),delta.Y)*4/Mathf.Pi)];
        stageFlips[index]=delta.X<0;
    }
    void LayoutArrival(float dt)
    {
        float fit=Math.Min(viewport.X/extent.X,viewport.Y/extent.Y);
        float zoom=1;Vector2 focus=extent*.5f;
        if(!reduced)
        {
            if(arrivalClock<CameraDuration)
            {
                var pan=Mathf.SmoothStep(0,1,(arrivalClock-.8f)/2.6f);
                var pullback=Mathf.SmoothStep(0,1,(arrivalClock-3.5f)/1.8f);
                focus=entrance.Lerp(new Vector2(640,650),pan).Lerp(extent*.5f,pullback);
                zoom=Mathf.Lerp(1.46f,1,pullback);
            }
            else if(arrivalReady)
            {
                float approach=Mathf.SmoothStep(0,1,arrivalReadyClock/.75f);
                focus=(extent*.5f).Lerp(firstLamp,approach);zoom=Mathf.Lerp(1,1.30f,approach);
            }
        }
        world.Scale=Vector2.One*(fit*zoom);
        var wanted=viewport*.5f-focus*world.Scale;
        var minimum=viewport-extent*world.Scale;
        world.Position=new Vector2(minimum.X>0?minimum.X*.5f:Mathf.Clamp(wanted.X,minimum.X,0),
            minimum.Y>0?minimum.Y*.5f:Mathf.Clamp(wanted.Y,minimum.Y,0));
        var bodies=new MapAtmosphere.Body[4];
        var companions=new List<(Vector2 Foot,float Scale)>();
        for(int i=0;i<4;i++)
        {
            var at=stagedFeet[i];float depth=Mathf.Clamp((at.Y/extent.Y-.33f)/.63f,0,1);
            float size=TempleScene.HeroCellSize*(reduced?1:Mathf.Lerp(1,.8f+.3f*depth,.45f));
            var actor=arrivalActors[i];
            ExplorationCharsets.Place(actor,at,size,stageRows[i],ExplorationCharsets.Frame(stageSteps[i],stageMoved[i]>.01f),stageFlips[i]);
            actor.ZIndex=TempleAtriumScenery.Depth(at.Y)+1;bodies[i]=new(at,27,0);
            if(i==0){foot=at;lights.Update(foot,size/128,stageFlips[0],dt);}
            else companions.Add((at,size/128));
        }
        lights.UpdateCompanions(world,companions);
        NativeBlessingAura.Place(blessingAura,hero,arrivalClock,reduced);
        scenery.Update(foot,dt,zoom-1,stageFlips[0],stagedBodies:bodies,cameraFocus:focus);
        if(arrivalFade!=null)arrivalFade.Modulate=new Color(1,1,1,1-Mathf.SmoothStep(0,reduced?.70f:.55f,arrivalClock));
        notebookButton.Hide();artsButton.Hide();menuButton.Hide();returnBubble.Hide();HidePuzzleHints();hud.QueueRedraw();
    }
    void FinishArrivalPreview()
    {
        if(!arrivalReady)return;
        arrivalActive=arrivalReady=false;row=stageRows[0];flip=stageFlips[0];
        foreach(var sprite in arrivalActors.Skip(1))sprite.Hide();
        if(arrivalFade!=null){arrivalFade.GetParent().QueueFree();arrivalFade=null;}
        Layout(0,0);
    }
    void VerifyArrival()
    {
        void Require(bool good,string error){if(!good)throw new InvalidOperationException(error);}
        var inventory=NativeProfile.Inventory.Export();
        Require(entrance.X>extent.X*.8f&&entrance.Y<extent.Y*.4f&&exit.Y>extent.Y*.75f,"L'arrivée doit se faire par l'escalier nord.");
        StartArrival(null);
        Require(stagedFeet[0]==entrance&&arrivalActors.All(a=>a.Visible)&&lights.SealLayer.IsVisibleInTree(),"Quatre sprites à l'entrée, sceaux actifs.");
        Vector2 start=foot;var camera=world.Position;bool movedCamera=false,whole=false;
        for(int i=0;i<500&&!arrivalReady;i++)
        {
            Go(exit);_UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.Escape});
            TickArrival(.05f);
            if(arrivalClock<CameraDuration)Require(foot==start,"Pas de déplacement joueur pendant la présentation.");
            if(world.Position.DistanceTo(camera)>1)movedCamera=true;
            if(world.Scale.X<=Math.Min(viewport.X/extent.X,viewport.Y/extent.Y)+.001f)whole=true;
            Require(stagedFeet.All(Grid.Can)&&!notebook.IsOpen&&!dialog.Visible&&!notebookButton.Visible,"Déplacements scénarisés praticables et contrôles verrouillés.");
        }
        Require(arrivalReady&&stagedFeet.SequenceEqual(arrivalMarks)&&arrivalActors.All(a=>a.Visible)&&whole&&(reduced||movedCamera),
            "Tous les compagnons doivent atteindre leur position réelle autour du premier projecteur.");
        for(int i=0;i<4;i++)Require(arrivalActors[i].ZIndex==TempleAtriumScenery.Depth(stagedFeet[i].Y)+1,
            "Tri de profondeur de chaque compagnon.");
        for(int i=0;i<20;i++)TickArrival(.05f);
        FinishArrivalPreview();
        Require(!arrivalActive&&arrivalActors.Skip(1).All(a=>!a.Visible)&&artsButton.Disabled&&
            NativePrologueInventory.Equivalent(inventory,NativeProfile.Inventory.Export()),"Retour au Porteur seul, ni Art ni progression inventés.");
        GD.Print("LENTILLES_ARRIVAL_SEALS_OK : entrée nord, caméra, marche à quatre, sceaux au sol, aucune progression inventée.");
    }
}
