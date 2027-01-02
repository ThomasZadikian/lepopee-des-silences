using Godot;

public partial class TempleGrotto
{
    enum StoryPhase { None, RunePrompt, RuneCast, RuneDialogue, RuneRead, PlantFade, PlantShake, CreatureRun, Swim,
        EyeHover, EyeDive, Mutation, Charge, BattleReady,
        AftermathObserve, AftermathRetreat, AftermathOrbit, AftermathVanish, AftermathGather,
        AftermathDialogue, AftermathPout, AftermathDoor, AftermathContinue, AftermathReturn }
    StoryPhase phase;
    bool StoryBusy=>phase!=StoryPhase.None;
    internal static readonly Vector2 RuneStand=new(540,310),PlantStand=new(1310,775);
    string? pendingTarget;
    NativeConversationOverlay dialog=null!;
    Button runeBubble=null!,runeReadBubble=null!,plantBubble=null!,returnBubble=null!;
    ColorRect fade=null!;
    readonly string[] actorKeys=["porteur","mane","thomas","mina"];
    Sprite2D[] actors=[];
    readonly Vector2[] actorFeet=new Vector2[4];
    readonly int[] actorRows=new int[4];
    readonly bool[] actorFlips=new bool[4];
    Sprite2D little=null!,large=null!,eye=null!;
    Texture2D largeRestSheet=null!,largeChargeSheet=null!;
    Node2D fx=null!;
    BattleArtSeal seal=new();
    Texture2D satyrPortrait=null!;
    readonly Dictionary<string,Texture2D> storyPortraits=[];
    string[] lines=[],pages=[];
    int lineIndex,pageIndex,swimPart;
    float phaseTime,letterTime,lizardSteps;
    Vector2 littleFoot,largeFoot,eyeOrigin;
    readonly Queue<Vector2> creaturePath=new();
    bool storyProof,battleRequested;
    bool PlantStage=>phase>=StoryPhase.PlantFade&&phase<=StoryPhase.BattleReady;
    bool AftermathStage=>phase>=StoryPhase.AftermathObserve;
    Vector2 StoryCameraFocus=>phase switch
    {
        StoryPhase.RunePrompt or StoryPhase.RuneCast or StoryPhase.RuneDialogue or StoryPhase.RuneRead=>(scenery.Extent*.5f).Lerp(RuneStand,.17f),
        StoryPhase.PlantFade or StoryPhase.PlantShake=> (scenery.Extent*.5f).Lerp(PlantStand,.30f),
        StoryPhase.EyeHover or StoryPhase.EyeDive or StoryPhase.Swim=> (scenery.Extent*.5f).Lerp(littleFoot,.27f),
        StoryPhase.Mutation or StoryPhase.Charge or StoryPhase.BattleReady=>scenery.Extent*.5f,
        StoryPhase.AftermathDoor=>(scenery.Extent*.5f).Lerp(scenery.DoorApproach,.31f),
        >=StoryPhase.AftermathObserve=>(scenery.Extent*.5f).Lerp(AftermathCenter(),.28f),
        _=>(scenery.Extent*.5f).Lerp((foot+littleFoot)*.5f,.24f)
    };
    float StoryZoom=>AftermathStage?(phase==StoryPhase.AftermathDoor?1.06f:1.12f):phase is StoryPhase.EyeHover or StoryPhase.EyeDive?1.18f:(int)phase>=(int)StoryPhase.Mutation?1.02f:1.10f;

    const string RunesText="Ces runes semblent être un langage ancien. D’après mon sort, l’enchaînement de ces quatre symboles voudrait dire : « Le bleu ferme la voie, le rouge ouvre les yeux. »";
    const string RunesReaction="Je n’ai jamais aimé les énigmes. Pourquoi les anciens peuples ne pouvaient-ils pas parler simplement ?";
    const string RunesAfterPlant="Ça parle évidemment des plantes au sud, ça aurait été plus simple de le dire directement...";

    void BuildStory()
    {
        if(!scenery.Grid.Can(RuneStand)||!scenery.Grid.Can(PlantStand)||
           scenery.Grid.Path(scenery.Arrival,RuneStand).Length==0||scenery.Grid.Path(scenery.Arrival,PlantStand).Length==0)
            throw new InvalidDataException("Les interactions de la grotte doivent être accessibles.");
        runeBubble=ArtInteractionMarker.Create("thomas",()=>Approach("runes"));
        runeReadBubble=ObservationMarker.Create("Relire les runes",()=>Approach("runes"));
        plantBubble=NativeUi.ExplorationButton("E · Examiner la plante",new Rect2(Vector2.Zero,new(233,40)),()=>Approach("plant"),17);
        returnBubble=NativeUi.ExplorationButton("Revenir à la Folie  ›",new Rect2(Vector2.Zero,new(233,40)),()=>Go(scenery.Entrance),17);
        foreach(var b in new[]{runeBubble,runeReadBubble,plantBubble,returnBubble}){hud.AddChild(b);b.Hide();}
        dialog=new NativeConversationOverlay(GetViewportRect().Size);hud.AddChild(dialog);dialog.Hide();
        dialog.GuiInput+=e=>{
            if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left}){AdvanceText();dialog.AcceptEvent();}
        };
        satyrPortrait=GD.Load<Texture2D>("res://assets/thomas-neutral.webp");
        storyPortraits["Satyr Omoncul"]=satyrPortrait;
        storyPortraits["Hizumi Mastore"]=GD.Load<Texture2D>("res://assets/mane-neutral.webp");
        storyPortraits["Mina Omoncul"]=GD.Load<Texture2D>("res://assets/mina-neutral.webp");
        storyPortraits[connected?NativeProfile.DisplayName:"Porteur"]=GD.Load<Texture2D>("res://assets/porteur-neutral.webp");
        var fadeLayer=new CanvasLayer{Layer=25};AddChild(fadeLayer);
        fade=new ColorRect{Color=Colors.Black,MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false};fadeLayer.AddChild(fade);
        fade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        actors=[hero,..actorKeys.Skip(1).Select(key=>{
            var sprite=new Sprite2D{Name="Scene_"+key,Centered=false,Visible=false,Texture=new AtlasTexture{
                Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath(key)),Region=new(0,0,128,128)}};
            ExplorationCharsets.Configure(sprite);world.AddChild(sprite);return sprite;
        })];
        little=Creature("SalamandrePetite","res://assets/temple/grotte/salamandre-petite.webp",new Rect2(0,0,128,64));
        large=Creature("SalamandreGeante","res://assets/hall-pixel/prologue-salamandre.webp",BattleCharsets.Cell(0));
        largeRestSheet=((AtlasTexture)large.Texture).Atlas;
        // Both sheets are ready before the scene begins. Only the charge uses
        // the run cycle; mutation and the confrontation retain their idle art.
        largeChargeSheet=GD.Load<Texture2D>("res://assets/temple/grotte/salamandre-geante-charge.webp");
        eye=Creature("OeilDuVisionnaire","res://assets/hall-pixel/dream-eye.webp",BattleCharsets.Cell(0));
        fx=new Node2D{Name="EffetsEvenement",ZIndex=1901,
            Material=new CanvasItemMaterial{LightMode=CanvasItemMaterial.LightModeEnum.Unshaded,BlendMode=CanvasItemMaterial.BlendModeEnum.Add}};
        world.AddChild(fx);seal.Load(path=>GD.Load<Texture2D>("res://assets/"+path));fx.Draw+=DrawStoryEffects;
    }

    Sprite2D Creature(string name,string path,Rect2 region)
    {
        var s=new Sprite2D{Name=name,Centered=false,Visible=false,Texture=new AtlasTexture{
            Atlas=GD.Load<Texture2D>(path),Region=region,FilterClip=true},TextureFilter=CanvasItem.TextureFilterEnum.Nearest};
        world.AddChild(s);return s;
    }

    bool TryStoryClick(Vector2 at)
    {
        if(!CanExplore||arts.BlocksMovement)return false;
        if(new Rect2(432,150,151,82).HasPoint(at)){Approach("runes");return true;}
        if(!inventory.Grotto.PlantTriggered&&scenery.PlantBounds.Grow(10).HasPoint(at)){Approach("plant");return true;}
        return false;
    }
    bool RuneInReach=>InteractionApproach.Reaches(foot,RuneStand,scenery.Grid)||arts.ContextOwner=="thomas"&&arts.Contains(foot,RuneStand);
    bool TryStoryNear()
    {
        if(!CanExplore||arts.BlocksMovement)return false;
        // Use the very same reach as the hint: Érudition, not just the short
        // ordinary interaction radius, makes the highlighted runes actionable.
        if(RuneInReach){Approach("runes");return true;}
        if(!inventory.Grotto.PlantTriggered&&InteractionApproach.Reaches(foot,PlantStand,scenery.Grid)){Approach("plant");return true;}
        return false;
    }
    Vector2 Stand(string target)=>target=="runes"?RuneStand:PlantStand;
    void Approach(string target)
    {
        if(!CanExplore||arts.BlocksMovement||target=="plant"&&inventory.Grotto.PlantTriggered)return;
        var at=Stand(target);
        if(foot.DistanceTo(at)<24||(target=="runes"&&arts.ContextOwner=="thomas"&&arts.Contains(foot,at)))
        {Interact(target);return;}
        Go(at);if(path.Count>0)pendingTarget=target;
    }
    void Interact(string target)
    {
        if(!CanExplore)return;
        path.Clear();pendingTarget=null;
        if(target=="plant"){StartPlantStory();return;}
        bool quick=arts.ContextOwner=="thomas";
        StopArts();
        inventory.Grotto.ObserveRunes();SaveGrotto();
        if(inventory.Grotto.RunesAnalyzed)
        {
            phase=StoryPhase.RuneRead;SetText("","Le bleu ferme la voie, le rouge ouvre les yeux.");return;
        }
        if(quick){StartAnalysis();return;}
        phase=StoryPhase.RunePrompt;
        SetText("","Quatre runes sont tracées sur la paroi. Utiliser l’Analyse de Satyr pour les déchiffrer ?");
        ClearChoices();
        dialog.AddChoice("Annuler",FinishDialogue);
        var button=dialog.AddChoice("Analyse · 10 PM",StartAnalysis);
        button.Disabled=inventory.ManaFor("thomas")<10||inventory.VitalityFor("thomas")<=0;
        button.TooltipText=button.Disabled?"Satyr n’a pas assez de mana ou est K.O.":"Déchiffrer les runes avec Érudition.";
    }
    void StopArts()
    {
        arts.CancelContext();if(veil.Active)veil.Toggle();path.Clear();pendingTarget=null;
    }

    void ClearChoices()
    {
        foreach(var child in dialog.Choices.GetChildren()){dialog.Choices.RemoveChild(child);child.QueueFree();}
        dialog.Choices.Hide();
    }
    string speaker="";
    void SetText(string name,string text)
    {
        speaker=name;pages=NativeUi.Paginate(text).ToArray();pageIndex=0;letterTime=0;
        dialog.Show();dialog.Choices.Hide();RefreshText();
    }
    void RefreshText()
    {
        if(!dialog.Visible||pages.Length==0)return;
        var page=pages[pageIndex];int n=NativeUi.VisibleCharacters(page,letterTime);
        bool hasChoices=phase==StoryPhase.RunePrompt&&n==page.Length&&pageIndex==pages.Length-1;
        dialog.Present(speaker,page[..n],n<page.Length?"Entrée / clic : afficher":hasChoices?"":"Entrée / clic : continuer",
            storyPortraits.GetValueOrDefault(speaker),hasChoices);
    }
    void AdvanceText()
    {
        if(!dialog.Visible||pages.Length==0)return;
        if(NativeUi.VisibleCharacters(pages[pageIndex],letterTime)<pages[pageIndex].Length){letterTime=999;RefreshText();return;}
        if(pageIndex+1<pages.Length){pageIndex++;letterTime=0;RefreshText();return;}
        if(phase==StoryPhase.RunePrompt)return;
        if(phase is StoryPhase.AftermathDialogue or StoryPhase.AftermathContinue){AdvanceAftermathDialogue();return;}
        if(phase==StoryPhase.RuneDialogue&&++lineIndex<lines.Length){SetText("Satyr Omoncul",lines[lineIndex]);return;}
        FinishDialogue();
    }
    bool HandleStoryInput(InputEvent e)
    {
        if(!StoryBusy)return false;
        if(dialog.Visible&&e is InputEventKey{Pressed:true,Echo:false} k)
        {
            if(phase==StoryPhase.RunePrompt&&k.IsActionPressed(GameControls.Cancel)){FinishDialogue();return true;}
            if(GameControls.Advance(k))
            {
                if(phase==StoryPhase.RunePrompt&&dialog.Choices.Visible&&GetViewport().GuiGetFocusOwner() is Button b&&!b.Disabled)
                    b.EmitSignal(Button.SignalName.Pressed);
                else AdvanceText();
            }
        }
        return true;
    }

    void StartAnalysis()
    {
        if(!inventory.AnalyzeGrottoRunes())
        {
            phase=StoryPhase.RuneRead;ClearChoices();SetText("","Satyr ne peut pas utiliser son Art pour le moment.");return;
        }
        inventory.AnchorDiscovery("grotto.runes",RuneStand);
        StopArts();ClearChoices();dialog.Hide();phaseTime=0;phase=StoryPhase.RuneCast;ExplorationSoundscape.Cue(this,"rune",null,-15);
        actorFeet[2]=NearestWalkable(foot+new Vector2(57,9),foot);
        ActorFace(2,new Vector2(512,181)-actorFeet[2]);actors[2].Show();
        lines=inventory.Grotto.PlantTriggered?[RunesText,RunesReaction,RunesAfterPlant]:[RunesText,RunesReaction];
    }
    void FinishDialogue()
    {
        ClearChoices();dialog.Hide();actors[2].Hide();phase=StoryPhase.None;phaseTime=0;SaveGrotto();
    }

    Vector2 NearestWalkable(Vector2 desired,params Vector2[] excluded)
    {
        var grid=scenery.Grid;
        return Enumerable.Range(0,grid.Rows).SelectMany(y=>Enumerable.Range(0,grid.Columns)
            .Where(x=>grid.Can(x,y)).Select(x=>new Vector2(x*grid.Unit,y*grid.Unit)))
            .Where(p=>!excluded.Any(q=>p.DistanceTo(q)<41)).OrderBy(p=>p.DistanceSquaredTo(desired)).First();
    }
    void ActorFace(int i,Vector2 v)
    {
        if(v.LengthSquared()<.01f)return;
        actorRows[i]=Rows[Mathf.RoundToInt(Mathf.Atan2(Mathf.Abs(v.X),v.Y)*4/Mathf.Pi)];actorFlips[i]=v.X<0;
    }

    void StartPlantStory()
    {
        if(inventory.Grotto.PlantTriggered||StoryBusy)return;
        StopArts();phase=StoryPhase.PlantFade;phaseTime=0;battleRequested=false;fade.Show();
        var desired=new[]{new Vector2(1280,770),new Vector2(1230,746),new Vector2(1260,810),new Vector2(1350,744)};
        for(int i=0;i<4;i++)
        {
            actorFeet[i]=NearestWalkable(desired[i],actorFeet.Take(i).ToArray());
            ActorFace(i,scenery.PlantFoot-actorFeet[i]);actors[i].Show();
        }
        foot=actorFeet[0];littleFoot=NearestWalkable(new(1320,760),actorFeet);
        creaturePath.Clear();little.Hide();large.Hide();eye.Hide();
        scenery.ShakePlant(0);
    }
    void PhaseTo(StoryPhase next)
    {
        phase=next;phaseTime=0;
        if(next==StoryPhase.PlantShake)ExplorationSoundscape.Cue(this,"foliage",littleFoot,-13);
        if(next==StoryPhase.Swim)ExplorationSoundscape.Cue(this,"splash",littleFoot,-12);
        if(next==StoryPhase.EyeDive)ExplorationSoundscape.Cue(this,"veil",littleFoot,-12);
        if(next==StoryPhase.Mutation)ExplorationSoundscape.Cue(this,"rumble",littleFoot,-13);
        if(next==StoryPhase.AftermathDoor)ExplorationSoundscape.Cue(this,"door",scenery.DoorApproach,-10);
    }
    void PathCreature(Vector2 from,Vector2 to)
    {
        creaturePath.Clear();
        foreach(var p in scenery.Grid.Path(from,to))creaturePath.Enqueue(p);
        if(creaturePath.Count==0&&from.DistanceTo(to)>12)throw new InvalidOperationException("Trajet de salamandre inaccessible.");
    }
    bool WalkCreature(ref Vector2 p,float dt,float speed)
    {
        var old=p;float remaining=speed*dt;
        while(remaining>0&&creaturePath.TryPeek(out var q))
        {
            float d=p.DistanceTo(q);p=p.MoveToward(q,remaining);remaining-=Math.Min(d,remaining);
            if(p.DistanceTo(q)<.001f)creaturePath.Dequeue();
        }
        lizardSteps+=p.DistanceTo(old);return creaturePath.Count==0;
    }
    void LookAtCreature(Vector2 p)
    {
        for(int i=0;i<4;i++)ActorFace(i,p-actorFeet[i]);
    }

    void TickStory(float dt)
    {
        phaseTime+=dt;letterTime+=dt;
        if(AftermathStage){TickAftermath(dt);return;}
        switch(phase)
        {
            case StoryPhase.RunePrompt:case StoryPhase.RuneDialogue:case StoryPhase.RuneRead:RefreshText();break;
            case StoryPhase.RuneCast:
                if(phaseTime>=1.35f){phase=StoryPhase.RuneDialogue;lineIndex=0;SetText("Satyr Omoncul",lines[0]);}
                break;
            case StoryPhase.PlantFade:
                fade.Modulate=new Color(1,1,1,Mathf.Sin(Mathf.Clamp(phaseTime/.75f,0,1)*Mathf.Pi)*.95f);
                if(phaseTime>=.75f){fade.Hide();PhaseTo(StoryPhase.PlantShake);}
                break;
            case StoryPhase.PlantShake:
                scenery.ShakePlant(Mathf.SmoothStep(0,1,phaseTime/.35f));
                if(phaseTime>=1.0f)
                {
                    scenery.ShakePlant(0);scenery.MarkPlantEmerged();
                    little.Show();lizardSteps=0;LookAtCreature(littleFoot);PathCreature(littleFoot,new(900,800));PhaseTo(StoryPhase.CreatureRun);
                }
                break;
            case StoryPhase.CreatureRun:
                if(WalkCreature(ref littleFoot,dt,170))
                {swimPart=0;PhaseTo(StoryPhase.Swim);}
                LookAtCreature(littleFoot);break;
            case StoryPhase.Swim:
                Vector2 target=swimPart==0?new(843,800):new(843,760);
                var old=littleFoot;littleFoot=littleFoot.MoveToward(target,92*dt);lizardSteps+=old.DistanceTo(littleFoot);
                LookAtCreature(littleFoot);
                if(littleFoot.DistanceTo(target)<.1f)
                {
                    if(swimPart==0)swimPart++;
                    else
                    {
                        eyeOrigin=littleFoot-new Vector2(0,145);eye.Show();PhaseTo(StoryPhase.EyeHover);
                    }
                }
                break;
            case StoryPhase.EyeHover:
                if(phaseTime>=1.45f)PhaseTo(StoryPhase.EyeDive);
                break;
            case StoryPhase.EyeDive:
                if(phaseTime>=.65f){eye.Hide();largeFoot=littleFoot;large.Show();PhaseTo(StoryPhase.Mutation);}
                break;
            case StoryPhase.Mutation:
                scenery.SetRed(Mathf.SmoothStep(0,1,phaseTime/1.55f));
                if(phaseTime>=2.1f)
                {
                    scenery.SetRed(1);little.Hide();largeFoot=littleFoot;
                    PathCreature(new(900,760),new(1160,750));
                    var rest=creaturePath.ToArray();creaturePath.Clear();creaturePath.Enqueue(new(900,760));foreach(var q in rest)creaturePath.Enqueue(q);
                    PhaseTo(StoryPhase.Charge);
                }
                break;
            case StoryPhase.Charge:
                if(WalkCreature(ref largeFoot,dt,182)){PhaseTo(StoryPhase.BattleReady);}
                LookAtCreature(largeFoot);break;
            case StoryPhase.BattleReady:
                if(phaseTime>=.7f&&!battleRequested)
                {
                    if(!inventory.Grotto.Begin())throw new InvalidOperationException("Rencontre déjà déclenchée.");
                    battleRequested=true;
                    if(!storyProof)CallDeferred(nameof(OpenSalamanderBattle));
                }
                break;
        }
    }

    void OpenSalamanderBattle()
    {
        if(transitioning||!inventory.Grotto.Pending)return;
        if(connected&&!TryCheckpoint()){checkFailed=true;phase=StoryPhase.None;return;}
        transitioning=true;checkFailed=false;
        if(FlowProof)NativePrologueTravel.SetStage(GetTree(),"grotto-proof-combat");
        var checkpoint=connected?NativePrologueTravel.Destination("grotte",foot,4,campArrival):null;
        try{BattleScreen.OpenGrotto(GetTree(),inventory,checkpoint);}
        catch(Exception ex)
        {
            transitioning=false;checkFailed=true;phase=StoryPhase.None;
            GD.PushError("Rencontre de la salamandre : "+ex);
            if(FlowProof)GetTree().Quit(1);
        }
    }

    void PlaceCreature(Sprite2D sprite,Vector2 pos,Rect2 region,Vector2 pivot,float scale,bool mirrored,float lift=0)
    {
        ((AtlasTexture)sprite.Texture).Region=region;
        sprite.Scale=Vector2.One*scale;
        sprite.Position=pos-new Vector2(pivot.X,pivot.Y)*scale-new Vector2(0,lift);
        sprite.FlipH=mirrored;sprite.ZIndex=TempleAtriumScenery.Depth(pos.Y)+2;
    }
    void LayoutStory()
    {
        void Bubble(Button b,Vector2 pt,bool show)
        {
            b.Visible=show;var p=world.Transform*pt;
            b.Position=new(Mathf.Clamp(p.X-b.CustomMinimumSize.X*.5f,20,viewport.X-b.CustomMinimumSize.X-20),Mathf.Clamp(p.Y-70,105,viewport.Y-140));
        }
        ArtInteractionMarker.Place(runeBubble,world.Transform,new Vector2(510,232),viewport,
            CanExplore&&!arts.BlocksMovement&&!inventory.Grotto.RunesAnalyzed,QuestUi.ObjectiveSymbol(inventory.Grotto.RunesObserved),near:RuneInReach);
        ObservationMarker.Place(runeReadBubble,world.Transform,new Vector2(510,232),viewport,
            CanExplore&&!arts.BlocksMovement&&inventory.Grotto.RunesAnalyzed,true,near:RuneInReach);
        Bubble(plantBubble,PlantStand,CanExplore&&!arts.BlocksMovement&&!inventory.Grotto.PlantTriggered&&InteractionApproach.Reaches(foot,PlantStand,scenery.Grid));
        returnBubble.Hide();
        if(AftermathStage)LayoutAftermathActors();
        else if(PlantStage)
        {
            for(int i=0;i<4;i++)
            {
                float lift=phase==StoryPhase.CreatureRun&&phaseTime<.55f&&!reduced?Mathf.Sin(phaseTime/.55f*Mathf.Pi)*9:0;
                ExplorationCharsets.Place(actors[i],actorFeet[i],Cell,actorRows[i],0,actorFlips[i],lift);
                actors[i].ZIndex=TempleAtriumScenery.Depth(actorFeet[i].Y)+1;
            }
        }
        else if((phase is StoryPhase.RuneCast or StoryPhase.RuneDialogue)&&actors[2].Visible)
        {
            ExplorationCharsets.Place(actors[2],actorFeet[2],Cell,actorRows[2],0,actorFlips[2]);actors[2].ZIndex=TempleAtriumScenery.Depth(actorFeet[2].Y)+1;
        }
        if(little.Visible)
        {
            int frame=phase is StoryPhase.CreatureRun or StoryPhase.Swim?(int)(lizardSteps/6)%8:0;
            PlaceCreature(little,littleFoot,new Rect2(frame%4*128,frame/4*64,128,64),new(64,54),.48f,false,phase==StoryPhase.Swim?-2:0);
            little.Modulate=new Color(1,1,1,phase==StoryPhase.Mutation?1-Mathf.SmoothStep(0,1,phaseTime/.9f):1);
        }
        if(AftermathStage&&eye.Visible)LayoutAftermathEye();
        else if(eye.Visible)
        {
            float p=phase==StoryPhase.EyeDive?Mathf.SmoothStep(0,1,phaseTime/.65f):0;
            var at=eyeOrigin.Lerp(littleFoot,p);
            if(phase==StoryPhase.EyeHover&&!reduced)at+=new Vector2(0,Mathf.Sin(phaseTime*3)*6);
            PlaceCreature(eye,at,BattleCharsets.Cell((int)(clock*5)%4),new(96,132),.64f,false);
            eye.ZIndex=1950;eye.Modulate=new Color(1,1,1,phase==StoryPhase.EyeHover?Mathf.SmoothStep(0,1,phaseTime/.45f):1);
        }
        if(large.Visible)
        {
            float scale=phase==StoryPhase.Mutation?Mathf.Lerp(.30f,1.08f,Mathf.SmoothStep(.15f,1.5f,phaseTime)):1.08f;
            bool charging=phase==StoryPhase.Charge;
            int frame=charging?(int)(lizardSteps/14)%4:(int)(clock*3)%4;
            var atlas=(AtlasTexture)large.Texture;
            var sheet=charging?largeChargeSheet:largeRestSheet;
            if(atlas.Atlas!=sheet)atlas.Atlas=sheet;
            PlaceCreature(large,largeFoot,BattleCharsets.Cell(frame),new(96,132),scale,true);
            large.Modulate=new Color(1,1,1,phase==StoryPhase.Mutation?Mathf.SmoothStep(0,1,phaseTime/.7f):1);
        }
        fx.QueueRedraw();
    }
    void DrawStoryEffects()
    {
        if(phase==StoryPhase.RuneCast)
            seal.Draw(fx,actorFeet[2],84,BattleArtSeal.Sample(phaseTime,.7f,1.35f,reduced));
        if((phase is StoryPhase.Swim or StoryPhase.EyeHover or StoryPhase.EyeDive)&&!reduced)
        {
            float radius=10+((clock*26)%22);
            fx.DrawSetTransform(littleFoot,0,new(1,.48f));
            fx.DrawArc(Vector2.Zero,radius,0,Mathf.Tau,40,new Color(.28f,.8f,.9f,.38f*(1-(radius-10)/22)),1.5f,true);
            fx.DrawSetTransform(Vector2.Zero);
        }
        if(AftermathStage)DrawAftermathEffects();
        if(phase==StoryPhase.Mutation)
        {
            float pulse=Mathf.Sin(Mathf.Clamp(phaseTime/2.1f,0,1)*Mathf.Pi);
            for(int i=0;i<23;i++)
            {
                float angle=i*2.399f+phaseTime*1.5f;
                var p=largeFoot+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)*.6f)*(18+(i%7)*7+phaseTime*28)-new Vector2(0,phaseTime*22);
                fx.DrawCircle(p,1.1f+i%3*.55f,new Color(1,.18f,.18f,pulse*.65f),true);
            }
        }
    }

    void VerifyStoryOrder()
    {
        var unchanged=NativeProfile.Inventory.Export();storyProof=true;
        _UnhandledInput(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=world.GetGlobalTransformWithCanvas()*new Vector2(510,183)});
        for(int i=0;i<2400&&!StoryBusy;i++)Tick(.05f,false);
        if(phase!=StoryPhase.RunePrompt||inventory.Grotto.RunesAnalyzed)throw new Exception("Le choix Analyse doit rester facultatif.");
        _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.Escape});
        var distant=Enumerable.Range(0,scenery.Grid.Rows).SelectMany(y=>Enumerable.Range(0,scenery.Grid.Columns)
            .Select(x=>new Vector2(x*scenery.Grid.Unit,y*scenery.Grid.Unit)))
            .Where(p=>scenery.Grid.Can(p)&&!scenery.IsWater(p)&&p.DistanceTo(RuneStand)>80&&arts.Contains(p,RuneStand))
            .OrderBy(p=>p.DistanceSquaredTo(RuneStand)).First(p=>scenery.Grid.Path(foot,p).Length>0);
        Go(distant);for(int i=0;i<2400&&path.Count>0;i++)Tick(.05f,false);
        int mana=inventory.ManaFor("thomas");
        arts.VerifyKeyboardPalette("thomas");Layout(0,0);
        if(!runeBubble.Visible||arts.ContextOwner!="thomas"||foot.DistanceTo(RuneStand)<=58||!arts.Contains(foot,RuneStand))
            throw new Exception("Le halo doit proposer l’Analyse à sa portée réelle.");
        _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E});
        if(phase!=StoryPhase.RuneCast||!inventory.Grotto.RunesAnalyzed||inventory.ManaFor("thomas")!=mana-10||lines.Length!=2)
            throw new Exception("Analyse via E : effet, coût et portée annoncée.");
        TickStory(1.4f);
        VerifyRuneDialoguePages([RunesText,RunesReaction]);
        if(inventory.AnalyzeGrottoRunes())throw new Exception("L’inscription ne doit pas consommer deux fois.");
        Go(distant);for(int i=0;i<2400&&path.Count>0;i++)Tick(.05f,false);Layout(0,0);
        if(!runeReadBubble.Visible||runeBubble.Visible)throw new Exception("Une loupe de relecture reste visible à distance.");
        var afterRunes=inventory.Export();
        runeReadBubble.EmitSignal(Button.SignalName.Pressed);
        for(int i=0;i<2400&&!StoryBusy;i++)Tick(.05f,false);
        if(phase!=StoryPhase.RuneRead||!dialog.Visible)throw new Exception("Relire les runes depuis la loupe.");
        for(int i=0;i<50&&StoryBusy;i++){_UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.Enter});Tick(.05f,false);}
        if(StoryBusy||!NativePrologueInventory.Equivalent(afterRunes,inventory.Export()))throw new Exception("Relire ne débite rien et ne paie rien.");
        GD.Print("GROTTO_RUNE_REREAD_OK");
        foot=PlantStand;StartPlantStory();AdvancePlantProof();
        if(!inventory.Grotto.Pending||scenery.RedMix<.99f||!scenery.PlantEmerged||!battleRequested)
            throw new Exception("La métamorphose doit atteindre le vrai combat et allumer la grotte en rouge.");
        var saved=inventory.Export();inventory=NativePrologueInventory.Restore(saved);
        if(!inventory.Grotto.Pending||!inventory.Grotto.RunesAnalyzed||!NativePrologueInventory.Valid(saved))throw new Exception("Intention de combat durable.");
        if(!NativePrologueInventory.Equivalent(unchanged,NativeProfile.Inventory.Export()))throw new Exception("Aperçu doit rester isolé.");
        GD.Print("GROTTO_STORY_OK : rune et analyse facultative, 10 PM, cinématique, œil, mutation rouge et intention durable.");
    }

    void VerifyRuneDialoguePages(string[] expectedLines)
    {
        var expected=expectedLines.SelectMany(NativeUi.Paginate).ToArray();
        var shown=new List<string>();
        for(int i=0;i<100&&StoryBusy;i++)
        {
            if(!dialog.Visible||phase!=StoryPhase.RuneDialogue||speaker!="Satyr Omoncul")throw new Exception("Réplique de Satyr attendue.");
            if(NativeUi.VisibleCharacters(pages[pageIndex],letterTime)==pages[pageIndex].Length)shown.Add(pages[pageIndex]);
            _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.Enter});
        }
        if(StoryBusy||!shown.SequenceEqual(expected))throw new Exception("Toutes les pages de Satyr doivent être affichées dans l’ordre avant de rendre la main.");
        GD.Print($"GROTTO_RUNES_DIALOGUE_PAGES_OK : {expectedLines.Length} répliques, {shown.Count} pages par Entrée.");
    }

    void AdvancePlantProof()
    {
        if(largeChargeSheet.GetSize()!=new Vector2(768,144)||largeRestSheet.GetSize()!=new Vector2(768,576)||
           ((AtlasTexture)little.Texture).Atlas.GetSize()!=new Vector2(512,128))
            throw new Exception("Dimensions des planches de la salamandre incorrectes.");
        using var img=largeChargeSheet.GetImage();if(img.IsCompressed())img.Decompress();img.Convert(Image.Format.Rgba8);
        var bytes=img.GetData();
        var drawings=new HashSet<string>();
        for(int i=0;i<4;i++)
        {
            var b=ExplorationCharsets.Coverage(bytes,768,i*192,0,192,144);
            if(b.Opaque<100||b.Top<1||b.Left<1||b.Right>191||Math.Abs(b.Bottom-132)>2)
                throw new Exception($"Charge de la salamandre tronquée ou ancre incorrecte : {i}/{b}.");
            drawings.Add(ExplorationCharsets.CellHash(bytes,768,i*192,0,192,144));
        }
        var frames=new HashSet<int>();bool mutation=false,ready=false;
        for(int i=0;i<1200&&!battleRequested;i++)
        {
            Tick(.05f,false);
            if(!large.Visible)continue;
            var atlas=(AtlasTexture)large.Texture;
            bool charging=phase==StoryPhase.Charge;
            mutation|=phase==StoryPhase.Mutation;ready|=phase==StoryPhase.BattleReady;
            if(atlas.Atlas!=(charging?largeChargeSheet:largeRestSheet)||atlas.Region.Size!=new Vector2(192,144)||
               atlas.Region.Position.Y!=0||!large.FlipH||large.Position.DistanceTo(largeFoot-new Vector2(96,132)*large.Scale.X)>.01f||
               (charging&&Math.Abs(large.Scale.X-1.08f)>.001f))
                throw new Exception("La salamandre doit conserver son appui, son échelle et sa planche propre à chaque phase.");
            if(charging)frames.Add((int)atlas.Region.Position.X/192);
        }
        if(!battleRequested)throw new Exception("La cinématique de la salamandre ne se termine pas.");
        if(drawings.Count!=4||frames.Count!=4||!mutation||!ready)
            throw new Exception("La cinématique doit jouer les quatre poses de charge et retrouver le repos ensuite.");
        GD.Print("GROTTO_SALAMANDER_CHARGE_OK : quatre poses de course distinctes, pivot 96/132, échelle et orientation conservées, mutation et repos sur la planche de combat.");
    }

    void VerifyConnectedFlow()
    {
        try
        {
            var stage=NativePrologueTravel.Stage(GetTree());
            if(stage=="grotto-proof-folie")
            {
                if(inventory.Grotto.Presented||inventory.Grotto.Pending||!arriving)throw new Exception("La première entrée réelle doit commencer par la présentation.");
                for(int i=0;i<200&&arriving;i++)Tick(.05f,false);
                if(CanExplore||inventory.Grotto.Presented||!arrivalDialogue.Active)
                    throw new Exception("La présentation ne doit pas rendre la main avant les échanges.");
                var arrivalFoot=foot;
                arrivalDialogue.VerifyPages(dt=>Tick(dt,false),_UnhandledInput,WelcomeLines(),()=>{
                    Go(PlantStand);
                    if(CanExplore||inventory.Grotto.Presented||path.Count>0||foot!=arrivalFoot||inventory.Grotto.PlantTriggered)
                        throw new Exception("La conversation d’arrivée doit suspendre déplacements et événement.");
                });
                GD.Print("GROTTO_ARRIVAL_DIALOGUE_OK : six répliques, Mina au bord de l’eau, exploration rendue ensuite.");
                foreach(var key in new[]{"porteur","mina","thomas","mane"})
                    if(inventory.VitalityFor(key)!=inventory.MaxVitalityFor(key)||inventory.ManaFor(key)!=inventory.MaxManaFor(key))
                        throw new Exception("La première entrée dans la grotte doit restaurer le groupe.");
                GD.Print("GROTTO_FULL_RECOVERY_OK");
                if(arriving||!inventory.Grotto.Presented)throw new Exception("Présentation initiale inachevée.");
                if(!inventory.ExpeditionStoryRewarded||inventory.LatestDiscovery is not {Percent:6,Gains.Count:4}||
                    inventory.CompleteTempleExpedition()||QuestRegistry.Prologue("Ouvrir",inventory,"Grotte de la Salamandre").Single(q=>q.Id==QuestTracking.Main).Title!=QuestRegistry.DepthsTitle)
                    throw new Exception("Récompense principale d’entrée dans la grotte manquante ou répétée.");
                GD.Print("TEMPLE_EXPEDITION_MAIN_NATIVE_OK");
                // The plant intentionally comes first: no Art or rune required.
                Approach("plant");for(int i=0;i<2400&&!StoryBusy;i++)Tick(.05f,false);
                if(!PlantStage||inventory.Grotto.RunesAnalyzed)throw new Exception("La plante doit déclencher l’événement avant les runes.");
                AdvancePlantProof();
                GD.Print("GROTTO_PLANT_FIRST_OK : arrivée réelle, plante avant les runes, métamorphose et transition.");
            }
            else if(stage=="grotto-proof-combat")
            {
                if(!inventory.Grotto.Resolved||inventory.Grotto.RunesAnalyzed||scenery.RedMix<.99f||inventory.Grotto.Pending)
                    throw new Exception("La victoire doit conserver la grotte rouge et l’analyse facultative.");
                NativePrologueTravel.VerifyCheckpoint(NativePrologueTravel.Destination("grotte",foot,4,campArrival));
                if(!inventory.Grotto.AftermathPending||phase!=StoryPhase.AftermathObserve)throw new Exception("Le retour réel du combat doit déclencher la scène de l’œil.");
                VerifyAftermathProof();
                NativePrologueTravel.VerifyCheckpoint(NativePrologueTravel.Destination("grotte",foot,4,campArrival));
                Approach("runes");for(int i=0;i<2400&&!StoryBusy;i++)Tick(.05f,false);
                if(phase!=StoryPhase.RunePrompt)throw new Exception("Les runes restent lisibles après la rencontre.");
                int before=inventory.ManaFor("thomas");StartAnalysis();
                if(lines.Length!=3||lines[^1]!=RunesAfterPlant||inventory.ManaFor("thomas")!=before-10)
                    throw new Exception("La réplique conditionnelle de Satyr est absente.");
                TickStory(1.4f);VerifyRuneDialoguePages([RunesText,RunesReaction,RunesAfterPlant]);
                NativePrologueTravel.VerifyCheckpoint(NativePrologueTravel.Destination("grotte",foot,4,campArrival));
                NativePrologueTravel.SetStage(GetTree(),"grotto-proof-return-folie");
                Go(scenery.Entrance);for(int i=0;i<2000&&!transitioning;i++)Tick(.05f,false);
                if(!transitioning)throw new Exception("Le retour à la Folie doit conserver les événements.");
                GD.Print("GROTTO_RUNES_AFTER_BATTLE_OK : victoire, analyse tardive, réplique conditionnelle, retour.");
            }
            else if(stage=="grotto-proof-reentry")
            {
                NativePrologueTravel.VerifyBag(GetTree());
                if(foot!=NativePrologueTravel.GrottoReentry||!CanExplore||StoryBusy||eye.Visible||scenery.DoorClosed||
                    !inventory.Grotto.AftermathComplete||scenery.RedMix<.99f||scenery.GasMix<=0||
                    actors.Skip(1).Any(actor=>actor.Visible))
                    throw new Exception("Le retour ultérieur doit conserver la porte ouverte sans rejouer la rencontre ni le dialogue.");
                GD.Print("GROTTO_AFTERMATH_REENTRY_OK : scène non rejouée, porte, gaz et inventaire conservés.");
                GD.Print("GROTTO_FLOW_OK : Folie, scène, combat victorieux, analyse tardive, sauvegarde et retour.");
                GetTree().Quit();
            }
            else throw new Exception("Étape de vérification Grotte inattendue : "+stage);
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
}
