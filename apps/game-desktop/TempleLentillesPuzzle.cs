using Godot;
using System.Text.Json;
using Leds.GameEngine.Application.Runs;
using Leds.GameEngine.Domain.Runs;

public partial class TempleLentilles
{
    enum PuzzlePhase { None,NotePrompt,RockPrompt,ReadCast,Parchment,Discussion,MovingRock,RatPrompt,RatHeal }
    sealed record LensFind(string Site,string Label,Vector2 Foot,Sprite2D Sprite,Button Bubble);
    readonly List<LensFind> hiddenStones=[];
    PuzzlePhase puzzlePhase;
    string? pendingPuzzle;
    Vector2 noteStand,rockStand,rockStart,rockMoved,puzzleOriginal,puzzleFocus;
    Sprite2D sealedRock=null!;
    LightOccluder2D rockShadow=null!;
    Button noteBubble=null!,noteReadBubble=null!,rockBubble=null!,translateChoice=null!,moveChoice=null!;
    NativeConversationOverlay puzzleDialog=null!;
    Control parchmentOverlay=null!;
    Label parchmentText=null!;
    ColorRect puzzleFade=null!;
    Node2D puzzleFx=null!;
    LensLine[] puzzleLines=[];
    string puzzleNote="",puzzleTitle="";
    string[] puzzlePages=[];
    int puzzlePage,puzzleLine;
    float puzzleLetter,puzzleTime;
    bool puzzleStaged,puzzleRepeat;
    bool PuzzleBusy=>puzzlePhase!=PuzzlePhase.None;
    bool PuzzleStage=>puzzleStaged&&PuzzleBusy;
    bool PuzzleFree=>NativeProfile.ArtsIntroduced&&!arrivalActive&&!dialog.Visible&&!notebook.IsOpen&&!transitioning&&!PuzzleBusy;
    const float PuzzleReach=InteractionApproach.Radius;
    static readonly Vector2 RockRadius=new(95,36);
    Vector2 RockPosition=>NativeProfile.Inventory.LensRockMoved?rockMoved:rockStart;

    Vector2 NoteTarget=>scenery.Pieces.Single(p=>p.Id=="table-fouille").Foot;
    bool QuickTargetReady(string target)=>quickArts!=null&&PuzzleFree&&
        (target=="note"?quickArts.ContextOwner=="thomas"&&!NativeProfile.Inventory.LensNoteTranslated&&quickArts.Contains(foot,NoteTarget):
         target=="rock"&&quickArts.ContextOwner=="mina"&&!NativeProfile.Inventory.LensRockMoved&&quickArts.Contains(foot,rockStart));
    IEnumerable<Vector2> QuickTargetPositions()
    {
        if(quickArts==null)yield break;
        if(QuickTargetReady("note"))yield return NoteTarget;
        if(QuickTargetReady("rock"))yield return rockStart;
        if(RatQuickReady)yield return ratFoot;
    }
    bool TryQuickTargetInput(InputEvent e)
    {
        if(quickArts==null||!quickArts.ContextActive||!PuzzleFree)return false;
        if(e is InputEventKey{Pressed:true,Echo:false} k&&k.Keycode is Key.E or Key.Enter)
        {
            if(QuickTargetReady("note")){UseQuickNote();return true;}
            if(QuickTargetReady("rock")){UseQuickRock();return true;}
            if(RatQuickReady){UseQuickRat();return true;}
            return true;
        }
        if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left} m)
        {
            var at=world.GetGlobalTransformWithCanvas().AffineInverse()*m.Position;
            var desk=scenery.Pieces.Single(p=>p.Id=="table-fouille").Sprite;
            if(RatQuickReady&&at.DistanceTo(ratFoot)<55){UseQuickRat();return true;}
            if(QuickTargetReady("note")&&new Rect2(desk.Position,desk.Texture.GetSize()*desk.Scale).Grow(18).HasPoint(at)){UseQuickNote();return true;}
            if(QuickTargetReady("rock")&&new Rect2(sealedRock.Position,sealedRock.Texture.GetSize()*sealedRock.Scale).Grow(18).HasPoint(at)){UseQuickRock();return true;}
        }
        return false;
    }
    void UseQuickNote()
    {
        if(!QuickTargetReady("note"))return;
        NativeProfile.Inventory.ObserveLensNote();
        if(!NativeProfile.Inventory.ReadLensNote())return;
        NativeProfile.Inventory.AnchorDiscovery("lens.note",NoteTarget);NativeProfile.Inventory.AnchorDiscovery(NativePrologueInventory.ArtsQuest,NoteTarget);
        quickArts.CancelContext();puzzleRepeat=false;puzzlePhase=PuzzlePhase.ReadCast;ExplorationSoundscape.Cue(this,"rune",noteStand,-15);BeginPuzzleStage(noteStand);
    }
    void UseQuickRock()
    {
        if(!QuickTargetReady("rock"))return;
        NativeProfile.Inventory.ObserveLensRock();
        if(!NativeProfile.Inventory.MoveLensRock())return;
        NativeProfile.Inventory.AnchorDiscovery("lens.rock",rockStart);NativeProfile.Inventory.AnchorDiscovery(NativePrologueInventory.ArtsQuest,rockStart);
        quickArts.CancelContext();puzzlePhase=PuzzlePhase.MovingRock;ExplorationSoundscape.Cue(this,"rune",rockStart,-16);BeginPuzzleStage(rockStand);
    }

    void BuildPuzzle(JsonElement data)
    {
        noteStand=Point(data.GetProperty("noteStand"));rockStand=Point(data.GetProperty("rockStand"));
        rockStart=Point(data.GetProperty("rock"));rockMoved=Point(data.GetProperty("rockMoved"));
        puzzleNote=data.GetProperty("note").GetString()!;
        puzzleLines=data.GetProperty("discussion").EnumerateArray().Select(e=>new LensLine(e[0].GetString()!,e[1].GetString()!,"")).ToArray();
        Sprite2D Prop(string texture,float width)
        {
            var t=GD.Load<Texture2D>(texture)??throw new InvalidDataException("Objet peint manquant : "+texture);
            var sprite=new Sprite2D{Texture=t,Centered=false,Scale=Vector2.One*(width/t.GetWidth()),
                TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps};world.AddChild(sprite);return sprite;
        }
        sealedRock=Prop("res://assets/temple/atrium/moss-rock.webp",220);
        rockShadow=new LightOccluder2D{Name="RocherEscalier-Ombre",OccluderLightMask=1,
            Occluder=new OccluderPolygon2D{Polygon=[new(-75,0),new(-92,-35),new(-40,-99),new(38,-105),new(83,-45),new(80,0)],Closed=true}};
        world.AddChild(rockShadow);PositionRock(RockPosition);
        foreach(var f in data.GetProperty("hiddenFinds").EnumerateArray())
        {
            var site=f.GetProperty("site").GetString()!;var label=f.GetProperty("label").GetString()!;
            var at=Point(f.GetProperty("at"));var sprite=Prop(f.GetProperty("texture").GetString()!,42);
            sprite.Material=new CanvasItemMaterial{LightMode=CanvasItemMaterial.LightModeEnum.Unshaded};SetProp(sprite,at);sprite.Hide();
            var bubble=NativeUi.ExplorationButton("E · "+label,new Rect2(Vector2.Zero,new(247,42)),()=>ApproachPuzzle(site),17);
            hud.AddChild(bubble);bubble.Hide();hiddenStones.Add(new(site,label,at,sprite,bubble));
        }
        noteBubble=ArtInteractionMarker.Create("thomas",()=>{if(QuickTargetReady("note"))UseQuickNote();else ApproachPuzzle("note");});
        rockBubble=ArtInteractionMarker.Create("mina",()=>{if(QuickTargetReady("rock"))UseQuickRock();else ApproachPuzzle("rock");});
        noteReadBubble=ObservationMarker.Create("Relire la fiche",()=>ApproachPuzzle("note"));
        hud.AddChild(noteReadBubble);hud.AddChild(noteBubble);hud.AddChild(rockBubble);noteBubble.Hide();rockBubble.Hide();
        puzzleDialog=new NativeConversationOverlay(viewport);hud.AddChild(puzzleDialog);puzzleDialog.Hide();
        puzzleDialog.GuiInput+=e=>{if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left}){AdvancePuzzle();puzzleDialog.AcceptEvent();}};
        BuildParchment();
        var layer=new CanvasLayer{Layer=21};AddChild(layer);
        puzzleFade=new ColorRect{Color=Colors.Black,Size=viewport,Visible=false,MouseFilter=Control.MouseFilterEnum.Ignore};layer.AddChild(puzzleFade);
        puzzleFx=new Node2D{ZIndex=-1996,Material=new CanvasItemMaterial{LightMode=CanvasItemMaterial.LightModeEnum.Unshaded,BlendMode=CanvasItemMaterial.BlendModeEnum.Add}};
        var recoveryStars=GD.Load<Texture2D>(ResourceRestorationVisuals.TexturePath(ResourceRestorationVisuals.Health));
        world.AddChild(puzzleFx);puzzleFx.Draw+=()=>{
            if(!PuzzleStage)return;
            int actor=puzzlePhase==PuzzlePhase.ReadCast?2:puzzlePhase==PuzzlePhase.MovingRock?3:puzzlePhase==PuzzlePhase.RatHeal?1:-1;
            if(actor>=0)lessonSeal.Draw(puzzleFx,stagedFeet[actor],100,BattleArtSeal.Sample(Math.Max(0,puzzleTime-.35f),1.25f,2.7f,reduced));
            if(puzzlePhase==PuzzlePhase.RatHeal)
            {
                float t=puzzleTime-.8f;
                if(t>=0&&t<ResourceRestorationVisuals.Frames/(float)ResourceRestorationVisuals.Fps)
                {
                    int f=reduced?ResourceRestorationVisuals.StillFrame:Math.Clamp((int)(t*ResourceRestorationVisuals.Fps),0,ResourceRestorationVisuals.Frames-1);
                    puzzleFx.DrawTextureRectRegion(recoveryStars,new Rect2(ratFoot-new Vector2(32,55),new Vector2(64,64)),ResourceRestorationVisuals.Frame(f));
                }
            }
        };
        if(hiddenStones.Count!=3||hiddenStones.Any(f=>!scenery.Grid.Can(f.Foot))||!scenery.Grid.Can(noteStand)||!scenery.Grid.Can(rockStand))
            throw new InvalidDataException("Appuis de l’énigme invalides.");
    }

    void BuildParchment()
    {
        parchmentOverlay=new Control{Name="ParcheminTraduit",Size=viewport,ZIndex=82,MouseFilter=Control.MouseFilterEnum.Stop,Visible=false};
        parchmentOverlay.AddChild(new BackBufferCopy{Name="SceneCopy",CopyMode=BackBufferCopy.CopyModeEnum.Viewport});
        var blurShader=new Shader{Code="""
            shader_type canvas_item;
            render_mode unshaded;
            uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_linear_mipmap;
            void fragment(){COLOR=vec4(textureLod(screen,SCREEN_UV,4.1).rgb,1.);}
            """};
        parchmentOverlay.AddChild(new ColorRect{Size=viewport,MouseFilter=Control.MouseFilterEnum.Ignore,Material=new ShaderMaterial{Shader=blurShader}});
        var paperRect=new Rect2((viewport.X-1080)*.5f,30,1080,810);
        var paper=new TextureRect{Name="VieuxParchemin",ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,
            Texture=GD.Load<Texture2D>("res://assets/temple/lentilles/parchemin-fouilles.webp"),Position=paperRect.Position,
            MouseFilter=Control.MouseFilterEnum.Ignore,TextureFilter=CanvasItem.TextureFilterEnum.Linear};parchmentOverlay.AddChild(paper);paper.Size=paperRect.Size;
        var heading=new Label{Text="Fiche des fouilleurs",Position=paperRect.Position+new Vector2(110,75),Size=new(860,52),HorizontalAlignment=HorizontalAlignment.Center,
            MouseFilter=Control.MouseFilterEnum.Ignore,LabelSettings=new LabelSettings{Font=Veilles.Title,FontSize=43,FontColor=new Color("#65412e")}};
        parchmentOverlay.AddChild(heading);
        var lines=new List<string>();string line="";
        foreach(var word in puzzleNote.Split(' ',StringSplitOptions.RemoveEmptyEntries))
        {
            string candidate=line.Length==0?word:line+" "+word;
            if(line.Length>0&&Veilles.Title.GetStringSize(candidate,HorizontalAlignment.Left,-1,35).X>810)
            {lines.Add(line);line=word;}else line=candidate;
        }
        if(line.Length>0)lines.Add(line);
        parchmentText=new Label{Name="TexteTraduit",Text=string.Join("\n",lines),Position=paperRect.Position+new Vector2(135,168),
            Size=new(810,500),AutowrapMode=TextServer.AutowrapMode.Off,VerticalAlignment=VerticalAlignment.Top,
            LabelSettings=new LabelSettings{Font=Veilles.Title,FontSize=35,FontColor=new Color("#4c3227"),LineSpacing=12},MouseFilter=Control.MouseFilterEnum.Ignore};
        parchmentOverlay.AddChild(parchmentText);parchmentText.Size=new(810,500);
        var close=NativeUi.ExplorationButton("Continuer",new Rect2(viewport.X*.5f-115,849,230,58),CloseParchment,23);
        parchmentOverlay.AddChild(close);hud.AddChild(parchmentOverlay);
    }

    void PositionRock(Vector2 at,float lift=0)
    {
        SetProp(sealedRock,at,lift);
        rockShadow.Position=at-new Vector2(0,lift);
    }
    void RebuildLensGrid()
    {
        var basic=scenery.Grid;
        var blockFoot=demoBlock.Position+new Vector2(demoBlock.Texture.GetWidth()*demoBlock.Scale.X*.5f,demoBlock.Texture.GetHeight()*demoBlock.Scale.Y);
        var rockFoot=RockPosition;
        bool Walkable(Vector2 p)=>basic.Can(p)&&((p-blockFoot)/new Vector2(55,23)).LengthSquared()>1&&
            ((p-rockFoot)/RockRadius).LengthSquared()>1;
        var mask=new bool[basic.Rows*basic.Columns];
        for(int y=0;y<basic.Rows;y++)for(int x=0;x<basic.Columns;x++)
        {
            var p=new Vector2(x*basic.Unit,y*basic.Unit);
            mask[y*basic.Columns+x]=Walkable(p);
        }
        dynamicGrid=new CampGrid(basic.Columns,basic.Rows,basic.Unit,mask,Walkable);
    }

    bool FindVisible(LensFind f)=>LensVeilVisible&&ExplorationVeil.Contains(foot,f.Foot)&&!NativeProfile.Inventory.Collected(f.Site);
    IEnumerable<Vector2> VisibleLensFinds()=>hiddenStones.Where(FindVisible).Select(f=>world.GetGlobalTransformWithCanvas()*f.Foot/viewport);
    void HidePuzzleHints()
    {
        noteBubble?.Hide();noteReadBubble?.Hide();rockBubble?.Hide();ratBubble?.Hide();supplyChest?.Hide();
        foreach(var f in hiddenStones){f.Bubble.Hide();f.Sprite.Hide();}
    }
    void LayoutPuzzleHints()
    {
        if(noteBubble==null)return;
        void Bubble(Button b,Vector2 at,bool show)
        {
            b.Visible=show;var p=world.Transform*(at-new Vector2(0,85));float w=b.CustomMinimumSize.X;
            b.Position=new(Mathf.Clamp(p.X-w*.5f,24,viewport.X-w-24),Mathf.Clamp(p.Y,115,viewport.Y-145));
        }
        var bag=NativeProfile.Inventory;
        bool free=PuzzleFree&&!quickArts.BlocksMovement;
        ArtInteractionMarker.Place(noteBubble,world.Transform,NoteTarget,viewport,
            free&&!bag.LensNoteTranslated,QuestUi.ObjectiveSymbol(bag.ArtsIntroduced),offset:35,near:PuzzleNear("note"));
        ObservationMarker.Place(noteReadBubble,world.Transform,NoteTarget,viewport,
            free&&bag.LensNoteTranslated,true,offset:35,near:PuzzleNear("note"));
        ArtInteractionMarker.Place(rockBubble,world.Transform,rockStart,viewport,
            free&&!bag.LensRockMoved,QuestUi.ObjectiveSymbol(bag.ArtsIntroduced),offset:42,near:PuzzleNear("rock"));
        foreach(var f in hiddenStones)
        {
            f.Sprite.Visible=FindVisible(f);Bubble(f.Bubble,f.Foot,PuzzleFree&&f.Sprite.Visible&&InteractionApproach.Reaches(foot,f.Foot,Grid));
        }
        if(pendingPuzzle!=null&&hiddenStones.FirstOrDefault(f=>f.Site==pendingPuzzle) is LensFind pending&&!FindVisible(pending))
        {pendingPuzzle=null;path.Clear();}
    }

    Vector2 PuzzleStand(string target)=>target switch{"note"=>noteStand,"rock"=>rockStand,"rat"=>ratFoot,_=>hiddenStones.Single(f=>f.Site==target).Foot};
    Vector2 PuzzleAnchor(string target)=>target switch{"note"=>NoteTarget,"rock"=>rockStart,_=>PuzzleStand(target)};
    bool PuzzleNear(string target)=>PuzzleNearAt(target,foot);
    bool PuzzleNearAt(string target,Vector2 from)=>target switch
    {
        "note"=>scenery.ReachPiece(from,scenery.Pieces.Single(p=>p.Id=="table-fouille"),Grid),
        "rock"=>InteractionApproach.Reaches(from,rockStart,p=>Grid.Can(p)||scenery.Grid.Can(p)&&((p-rockStart)/RockRadius).LengthSquared()<=1),
        _=>InteractionApproach.Reaches(from,PuzzleAnchor(target),Grid)
    };
    bool PuzzleAvailable(string target)=>PuzzleFree&&(target=="note"||target=="rat"&&!NativeProfile.Inventory.LensRatHealed||target=="rock"&&!NativeProfile.Inventory.LensRockMoved||hiddenStones.Any(f=>f.Site==target&&FindVisible(f)));
    void ApproachPuzzle(string target)
    {
        if(!PuzzleAvailable(target))return;
        Vector2 stand=PuzzleStand(target);
        if(PuzzleNear(target)){path.Clear();pendingPuzzle=null;InteractPuzzle(target);return;}
        // The original staging stand may lie behind another prop (the
        // excavation crate near the note). Keep the staging anchor, but find
        // a real clear contact point around the item to open the prompt.
        var candidates=new[]{stand}.Concat(new[]{48f,72f,InteractionApproach.Radius-2}.SelectMany(radius=>
            InteractionApproach.NearestRing(PuzzleAnchor(target),radius,24,foot,Grid.Can)))
            .Distinct().Where(p=>Grid.Can(p)&&PuzzleNearAt(target,p)).OrderBy(p=>p==stand?0:1).ThenBy(p=>foot.DistanceSquaredTo(p));
        foreach(var point in candidates)
        {
            Go(point);if(path.Count>0){pendingPuzzle=target;return;}
        }
    }
    bool TryPuzzleNear()
    {
        if(!PuzzleFree)return false;
        var target=new[]{"note","rock","rat"}.Concat(hiddenStones.Where(FindVisible).Select(f=>f.Site))
            .Where(s=>PuzzleAvailable(s)&&PuzzleNear(s))
            .OrderBy(s=>foot.DistanceSquaredTo(PuzzleAnchor(s))).FirstOrDefault();
        if(target==null)return false;
        ApproachPuzzle(target);return true;
    }
    bool TryPuzzleClick(Vector2 at)
    {
        if(!PuzzleFree)return false;
        if(RatAvailable&&at.DistanceTo(ratFoot)<55){ApproachPuzzle("rat");return true;}
        foreach(var f in hiddenStones.Where(FindVisible))
            if(new Rect2(f.Sprite.Position,f.Sprite.Texture.GetSize()*f.Sprite.Scale).Grow(15).HasPoint(at)){ApproachPuzzle(f.Site);return true;}
        if(new Rect2(sealedRock.Position,sealedRock.Texture.GetSize()*sealedRock.Scale).Grow(12).HasPoint(at)&&!NativeProfile.Inventory.LensRockMoved)
        {ApproachPuzzle("rock");return true;}
        var desk=scenery.Pieces.Single(p=>p.Id=="table-fouille").Sprite;
        if(new Rect2(desk.Position,desk.Texture.GetSize()*desk.Scale).Grow(16).HasPoint(at))
        {ApproachPuzzle("note");return true;}
        return false;
    }

    void Notice(string text){NativeProfile.QuestNotices.Inform(text);hud.QueueRedraw();}
    void InteractPuzzle(string target)
    {
        if(!PuzzleAvailable(target))return;
        if(!PuzzleNear(target))return;
        path.Clear();pendingPuzzle=null;
        if(target=="note"){InspectNote();return;}
        if(target=="rock"){InspectRock();return;}
        if(target=="rat"){InspectRat();return;}
        var find=hiddenStones.Single(f=>f.Site==target);
        if(!FindVisible(find))return;
        var item=NativeProfile.Inventory.Collect(target);
        if(item==null)return;
        NativeProfile.Inventory.AnchorDiscovery(target,find.Foot);NativeProfile.Inventory.AnchorDiscovery(NativePrologueInventory.ArtsQuest,find.Foot);
        find.Sprite.Hide();find.Bubble.Hide();SaveLens();
    }

    void ClearPuzzleChoices()
    {
        foreach(var child in puzzleDialog.Choices.GetChildren()){puzzleDialog.Choices.RemoveChild(child);child.QueueFree();}
        puzzleDialog.Choices.Hide();
    }
    void SetPuzzleText(string title,string text)
    {
        puzzleTitle=title;puzzlePages=NativeUi.Paginate(text).ToArray();puzzlePage=0;puzzleLetter=0;
        puzzleDialog.Show();puzzleDialog.Choices.Hide();RefreshPuzzleText();
    }
    void RefreshPuzzleText()
    {
        if(!puzzleDialog.Visible)return;
        var page=puzzlePages[puzzlePage];var n=NativeUi.VisibleCharacters(page,puzzleLetter);
        var portrait=puzzlePhase==PuzzlePhase.Discussion?lensPortraits.GetValueOrDefault(puzzleLines[puzzleLine].Key):null;
        bool choices=puzzlePhase is PuzzlePhase.NotePrompt or PuzzlePhase.RockPrompt or PuzzlePhase.RatPrompt&&n==page.Length&&puzzlePage==puzzlePages.Length-1;
        puzzleDialog.Present(puzzleTitle,page[..n],n<page.Length?"Entrée / clic : afficher":choices?"":"Entrée / clic : continuer",portrait,choices);
    }
    void InspectNote()
    {
        var bag=NativeProfile.Inventory;bag.ObserveLensNote();SaveLens();
        if(bag.LensNoteTranslated){puzzleRepeat=true;ShowParchment();return;}
        puzzlePhase=PuzzlePhase.NotePrompt;ClearPuzzleChoices();
        translateChoice=puzzleDialog.AddChoice("Érudition · 10 PM",BeginRead);
        translateChoice.Disabled=bag.ManaFor("thomas")<10||!ExplorationVeil.Contains(foot,NoteTarget);
        translateChoice.TooltipText=bag.ManaFor("thomas")<10?"Mana insuffisante.":!ExplorationVeil.Contains(foot,NoteTarget)?"Approchez-vous de la fiche.":"Déchiffrer cette langue avec l’Art de Satyr.";
        puzzleDialog.AddChoice("Se retirer",EndPuzzle);
        SetPuzzleText("Atelier de l’architecte","Une fiche a été laissée sur l’atelier. Elle est écrite dans une langue que vous ne reconnaissez pas.");
    }
    void InspectRock()
    {
        var bag=NativeProfile.Inventory;if(bag.LensRockMoved)return;
        bag.ObserveLensRock();SaveLens();
        puzzlePhase=PuzzlePhase.RockPrompt;ClearPuzzleChoices();
        moveChoice=puzzleDialog.AddChoice("Télékinésie · 10 PM",BeginMoveRock);
        moveChoice.Disabled=bag.ManaFor("mina")<10||!ExplorationVeil.Contains(foot,rockStart);
        moveChoice.TooltipText=bag.ManaFor("mina")<10?"Mana insuffisante.":!ExplorationVeil.Contains(foot,rockStart)?"Approchez-vous du rocher.":"Demander à Mina de déplacer le rocher.";
        puzzleDialog.AddChoice("Fermer",EndPuzzle);
        SetPuzzleText("Escalier descendant","Un énorme rocher obstrue l’escalier. Il semble avoir été placé ici volontairement.");
    }

    void BeginPuzzleStage(Vector2 focus)
    {
        quickArts?.CancelContext();puzzleOriginal=foot;puzzleFocus=focus;puzzleTime=0;puzzleStaged=false;
        path.Clear();pendingPuzzle=null;puzzleDialog.Hide();HidePuzzleHints();
        puzzleFade.Show();puzzleFade.Color=Colors.Transparent;
    }
    void StagePuzzleParty()
    {
        stagedFeet=[puzzleOriginal,
            NearestWalkable(puzzleFocus+new Vector2(-72,48)),
            NearestWalkable(puzzleFocus+new Vector2(72,-30)),
            NearestWalkable(puzzlePhase==PuzzlePhase.MovingRock?puzzleOriginal+new Vector2(-72,-38):puzzleFocus+new Vector2(72,52))];
        // Keep the Porteur at his actual approach point, choose distinct walkable
        // places for the companions if one preferred mark overlaps him.
        for(int i=1;i<4;i++)if(stagedFeet.Take(i).Any(p=>p.DistanceTo(stagedFeet[i])<45))
            stagedFeet[i]=Enumerable.Range(0,Grid.Rows).SelectMany(y=>Enumerable.Range(0,Grid.Columns)
                .Where(x=>Grid.Can(x,y)).Select(x=>new Vector2(x*Grid.Unit,y*Grid.Unit)))
                .Where(p=>stagedFeet.Take(i).All(q=>q.DistanceTo(p)>=45)&&p.DistanceTo(puzzleFocus)<160)
                .OrderBy(p=>p.DistanceTo(stagedFeet[i])).First();
        stageMoved=new float[4];stageSteps=new float[4];stageRows=new int[4];stageFlips=new bool[4];
        foreach(var actor in arrivalActors)actor.Show();
        for(int i=0;i<4;i++)Face(i,puzzleFocus-stagedFeet[i]);
        puzzleStaged=true;
    }
    void BeginRead()
    {
        if(puzzlePhase!=PuzzlePhase.NotePrompt||!PuzzleNear("note")||!ExplorationVeil.Contains(foot,NoteTarget)||!NativeProfile.Inventory.ReadLensNote())return;
        NativeProfile.Inventory.AnchorDiscovery("lens.note",NoteTarget);NativeProfile.Inventory.AnchorDiscovery(NativePrologueInventory.ArtsQuest,NoteTarget);
        puzzleRepeat=false;puzzlePhase=PuzzlePhase.ReadCast;ExplorationSoundscape.Cue(this,"rune",noteStand,-15);BeginPuzzleStage(noteStand);
    }
    void ShowParchment()
    {
        puzzleDialog.Hide();puzzlePhase=PuzzlePhase.Parchment;parchmentOverlay.Show();
        parchmentOverlay.GetChildren().OfType<Button>().Single().GrabFocus();
        HidePuzzleHints();
    }
    void CloseParchment()
    {
        if(puzzlePhase!=PuzzlePhase.Parchment)return;
        parchmentOverlay.Hide();
        if(puzzleRepeat){EndPuzzle();return;}
        puzzlePhase=PuzzlePhase.Discussion;puzzleLine=0;PresentDiscussion();
    }
    void PresentDiscussion()
    {
        ClearPuzzleChoices();
        var line=puzzleLines[puzzleLine];var message=line.Key=="mina"&&NativeProfile.Inventory.LensRockMoved?
            "C’était donc ce rocher que ma peluche a déplacé ! Les fouilleurs l’avaient bien mis là pour sceller le passage.":line.Text;
        FaceSpeaker(line.Key);SetPuzzleText(LensSpeaker(line.Key),message);
    }
    void AdvancePuzzle()
    {
        if(!puzzleDialog.Visible)return;
        if(NativeUi.VisibleCharacters(puzzlePages[puzzlePage],puzzleLetter)<puzzlePages[puzzlePage].Length)
        {puzzleLetter=999;RefreshPuzzleText();return;}
        if(puzzlePage+1<puzzlePages.Length){puzzlePage++;puzzleLetter=0;RefreshPuzzleText();return;}
        if(puzzlePhase==PuzzlePhase.Discussion)
        {
            if(++puzzleLine==puzzleLines.Length)EndPuzzle();else PresentDiscussion();
        }
    }
    bool HandlePuzzleInput(InputEvent e)
    {
        if(!PuzzleBusy)return false;
        if(e is InputEventKey{Pressed:true,Echo:false} k)
        {
            if(puzzlePhase==PuzzlePhase.Parchment&&k.Keycode is Key.E or Key.Enter or Key.Space or Key.Escape)CloseParchment();
            else if(puzzlePhase is PuzzlePhase.NotePrompt or PuzzlePhase.RockPrompt or PuzzlePhase.RatPrompt&&k.IsActionPressed(GameControls.Cancel))EndPuzzle();
            else if(puzzleDialog.Visible&&GameControls.Advance(k))
            {
                if(puzzlePhase is PuzzlePhase.NotePrompt or PuzzlePhase.RockPrompt or PuzzlePhase.RatPrompt&&puzzleDialog.Choices.Visible&&GetViewport().GuiGetFocusOwner() is Button b&&!b.Disabled)b.EmitSignal(Button.SignalName.Pressed);
                else AdvancePuzzle();
            }
        }
        return true;
    }

    void BeginMoveRock()
    {
        if(puzzlePhase!=PuzzlePhase.RockPrompt||!PuzzleNear("rock")||!ExplorationVeil.Contains(foot,rockStart)||!NativeProfile.Inventory.MoveLensRock())return;
        NativeProfile.Inventory.AnchorDiscovery("lens.rock",rockStart);NativeProfile.Inventory.AnchorDiscovery(NativePrologueInventory.ArtsQuest,rockStart);
        puzzlePhase=PuzzlePhase.MovingRock;ExplorationSoundscape.Cue(this,"rune",rockStart,-16);BeginPuzzleStage(rockStand);
        // Keep the old collision mask while movement is scripted and locked;
        // only commit the new obstacle footprint once the animation settles.
    }

    void TickPuzzle(float dt)
    {
        arrivalClock+=dt;puzzleLetter+=dt;
        if(puzzlePhase is PuzzlePhase.ReadCast or PuzzlePhase.MovingRock or PuzzlePhase.RatHeal)
        {
            puzzleTime+=dt;
            // Black flash places the four characters using the same staged,
            // foot-anchored convention as the introduction.
            if(!puzzleStaged&&puzzleTime>=.25f)StagePuzzleParty();
            float fade=puzzleTime<.25f?Mathf.SmoothStep(0,1,puzzleTime/.25f):1-Mathf.SmoothStep(0,1,(puzzleTime-.25f)/.32f);
            puzzleFade.Color=new Color(0,0,0,fade);if(puzzleTime>.57f)puzzleFade.Hide();
            if(puzzlePhase==PuzzlePhase.ReadCast&&puzzleTime>=2.1f){ShowParchment();}
            else if(puzzlePhase==PuzzlePhase.RatHeal&&puzzleTime>=2.7f){Notice("Le petit rat se relève et reprend sa course.");EndPuzzle();return;}
            else if(puzzlePhase==PuzzlePhase.MovingRock&&puzzleStaged)
            {
                demoBear.Show();float approach=Mathf.SmoothStep(0,1,(puzzleTime-.65f)/.9f);
                float carry=Mathf.SmoothStep(0,1,(puzzleTime-1.6f)/1.45f);
                var bearFoot=stagedFeet[3].Lerp(rockStart,approach)+(rockMoved-rockStart)*carry;
                var frame=puzzleTime<1.6f?4+((int)(puzzleTime*8)%8):12+((int)(puzzleTime*9)%4);
                ((AtlasTexture)demoBear.Texture).Region=new Rect2((frame%4)*240,(frame/4)*240,240,240);
                SetProp(demoBear,bearFoot,18);
                PositionRock(rockStart.Lerp(rockMoved,carry),Mathf.Sin(Mathf.Pi*carry)*45);
                if(puzzleTime>=3.55f)
                {ExplorationSoundscape.Cue(this,"rock",rockMoved,-12);PositionRock(rockMoved);RebuildLensGrid();Notice("Le passage est dégagé.");EndPuzzle();return;}
            }
        }
        RefreshPuzzleText();
        if(PuzzleStage)LayoutPuzzleParty(dt);else Layout(0,dt);
        puzzleFx.QueueRedraw();hud.QueueRedraw();
    }
    void LayoutPuzzleParty(float dt)
    {
        float fit=Math.Min(viewport.X/extent.X,viewport.Y/extent.Y);
        float zoom=reduced?1:1.28f;world.Scale=Vector2.One*(fit*zoom);
        var target=viewport*.5f-puzzleFocus*world.Scale;var min=viewport-extent*world.Scale;
        world.Position=new Vector2(min.X>0?min.X*.5f:Mathf.Clamp(target.X,min.X,0),min.Y>0?min.Y*.5f:Mathf.Clamp(target.Y,min.Y,0));
        var bodies=new MapAtmosphere.Body[4];var companions=new List<(Vector2 Foot,float Scale)>();
        for(int i=0;i<4;i++)
        {
            var at=stagedFeet[i];float depth=Mathf.Clamp((at.Y/extent.Y-.33f)/.63f,0,1);
            float size=TempleScene.HeroCellSize*(reduced?1:Mathf.Lerp(1,.8f+.3f*depth,.45f));
            var actor=arrivalActors[i];actor.Visible=i==0||puzzlePhase switch {PuzzlePhase.ReadCast=>i==2,PuzzlePhase.MovingRock=>i==3,PuzzlePhase.RatHeal=>i==1,_=>true};
            ExplorationCharsets.Place(actor,at,size,stageRows[i],0,stageFlips[i]);actor.ZIndex=TempleAtriumScenery.Depth(at.Y)+1;
            bodies[i]=new(at,actor.Visible?27:0,0);
            if(i==0){foot=at;lights.Update(foot,size/128,stageFlips[0],dt);}
            else if(actor.Visible)companions.Add((at,size/128));
        }
        lights.UpdateCompanions(world,companions);NativeBlessingAura.Place(blessingAura,hero,arrivalClock,reduced);
        scenery.Update(foot,dt,zoom-1,stageFlips[0],stagedBodies:bodies,cameraFocus:puzzleFocus);
        notebookButton.Hide();artsButton.Hide();menuButton.Hide();returnBubble.Hide();HidePuzzleHints();
        lessonHalo.Hide();lensTint.Hide();folieMarker?.Update(arrivalClock,false);
    }
    void EndPuzzle()
    {
        bool staged=puzzleStaged;puzzlePhase=PuzzlePhase.None;puzzleStaged=false;puzzleRepeat=false;
        puzzleDialog.Hide();parchmentOverlay.Hide();puzzleFade.Hide();demoBear.Hide();puzzleFx.QueueRedraw();
        if(staged){foot=puzzleOriginal;foreach(var actor in arrivalActors.Skip(1))actor.Hide();}
        Layout(0,0);SaveLens();
    }
    void VerifyPuzzle()
    {
        void Require(bool good,string message){if(!good)throw new InvalidOperationException(message);}
        var old=NativeProfile.Inventory;var oldFoot=foot;
        try
        {
            // Legacy shipped save: no individual resources or new puzzle flags.
            // JSON round-trip uses the old scalar Mana and acquired site.
            var legacyJson="""
                {"Vitality":60,"Mana":61,"Pickups":[{"Site":"cristal-tente","ItemId":"deac90d9-607e-4381-9c64-61697c24e034","CreatedAtUtc":"2026-12-24T12:00:00Z","Consumed":false}],"ArtsIntroduced":false}
                """;
            var legacy=JsonSerializer.Deserialize<NativePrologueInventory.Snapshot>(legacyJson);
            var upgraded=NativePrologueInventory.Restore(legacy);
            Require(upgraded.Mana==179&&upgraded.Vitality==510&&upgraded.Collected("cristal-tente")&&!upgraded.Collected("cristal-sentier")&&!upgraded.ArtsIntroduced&&
                upgraded.ManaFor("mina")>0&&!upgraded.LensNoteObserved&&!upgraded.LensRockMoved,"Migration des anciennes sauvegardes sans duplication ni recharge du Porteur.");
            upgraded.IntroduceArtsFromStory();
            var state=upgraded.Export();
            Require(state.Companions!=null,"Ressources individuelles présentes.");
            NativeProfile.Inventory=NativePrologueInventory.Restore(state with{Companions=state.Companions!.Select(c=>c with{Vitality=c.Vitality-20}).ToArray()});
            var bag=NativeProfile.Inventory;PositionRock(rockStart);PlaceBlock(blockEnd);foot=entrance;Layout(0,0);
            Require(Grid.Path(entrance,exit).Length==0&&Grid.Path(entrance,rockStand).Length>0&&Grid.Path(entrance,noteStand).Length>0,
                "Rocher infranchissable et atelier accessible sans Art.");
            Require(noteBubble.Visible&&noteBubble.Text=="?"&&rockBubble.Visible&&rockBubble.Text=="?"&&
                ratBubble.Visible&&ratBubble.Text=="?"&&hiddenStones.All(f=>!f.Bubble.Visible&&!f.Sprite.Visible),
                "Repères communs des étapes après la leçon, sans révéler l’Art requis ni les caches du Voile.");
            int satyrBefore=bag.ManaFor("thomas");
            quickArts.VerifyKeyboardPalette("thomas");Layout(0,0);
            Require(quickArts.ContextOwner=="thomas"&&quickArts.Projected&&quickArts.Caster.Visible&&
                ExplorationArtPalette.GroundRadius==ExplorationVeil.GroundRadius&&!QuickTargetReady("note"),"Palette clavier, portée commune, compagnon et hors-portée.");
            _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E});
            Require(!bag.LensNoteTranslated&&bag.ManaFor("thomas")==satyrBefore,"Pas d’effet ni de coût hors portée.");
            _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.Escape});Layout(0,0);
            Require(!quickArts.ContextActive&&!quickArts.Caster.Visible&&!quickArts.Projected,"Annulation de la sélection sans coût.");
            foreach(var find in hiddenStones)
            {
                Require(!find.Sprite.Visible&&!FindVisible(find),"Une pierre est visible sans Voile.");
                Go(find.Foot);for(int i=0;i<1800&&path.Count>0;i++)Tick(.05f,false);
                Require(foot.DistanceTo(find.Foot)<18,"Trouvaille accessible par la vraie marche.");
                _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E});
                Require(!bag.Collected(find.Site),"Impossible de ramasser un objet invisible.");
                lensVeil.Advance(10);notebook.VerifyVeilCommand();Layout(0,0);
                Require(find.Sprite.Visible&&FindVisible(find)&&hiddenStones.Where(f=>f!=find).All(f=>!f.Sprite.Visible),"Le Voile doit être local.");
                // Same selection/interaction route as actual keyboard and click.
                _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E});
                Require(bag.Collected(find.Site)&&!FindVisible(find),"Ramassage réel et disparition de la pierre.");
                Layout(0,0);Require(!find.Sprite.Visible,"La pierre prise ne doit plus être rendue.");
                notebook.VerifyVeilCommand();Layout(0,0);
            }
            Require(bag.Count(EngravedStones.RedKey)==1&&bag.Count(EngravedStones.BlueKey)==1&&bag.Count(EngravedStones.GreenKey)==1&&
                bag.Items.Single(i=>i.DefinitionKey==EngravedStones.GreenKey).IsGroupHeal,"Les trois pierres sont des objets réels et notre pierre verte conserve la cible de groupe.");
            notebook.VerifyGreenStoneCommand();
            Require(bag.Vitality==630&&bag.Count(EngravedStones.GreenKey)==0&&bag.Collected(NativePrologueInventory.LensHiddenGreenSite),"Soin groupe via le Carnet, objet consommé sans réapparition.");
            int hizumi=bag.ManaFor("mane");
            quickArts.VerifyKeyboardPalette("mane");Layout(0,0);
            Require(quickArts.IsOpen&&quickArts.Projected&&quickArts.Caster.Visible,"Apaisement présente le groupe et sa zone.");
            quickArts.HandleInput(new InputEventKey{Pressed=true,Keycode=Key.Enter});
            for(int i=0;i<24;i++)Layout(0,.05f);
            Require(bag.Vitality==730&&bag.ManaFor("mane")==hizumi-35&&!quickArts.ContextActive,"Apaisement choisi depuis la palette, soin et fermeture de la zone.");
            var restored=NativePrologueInventory.Restore(bag.Export());
            Require(NativePrologueInventory.Equivalent(restored.Export(),bag.Export())&&restored.Collect(NativePrologueInventory.LensHiddenGreenSite)==null,"Le soin et le ramassage survivent à la reprise.");

            // Actual approach and choice through the same painted dialogue.
            ApproachPuzzle("note");for(int i=0;i<1800&&!PuzzleBusy;i++)Tick(.05f,false);
            Require(puzzlePhase==PuzzlePhase.NotePrompt&&bag.LensNoteObserved&&!bag.LensNoteTranslated,"Observer ne traduit pas la fiche.");
            int satyr=bag.ManaFor("thomas"),mina=bag.ManaFor("mina");
            EndPuzzle();Require(bag.ManaFor("thomas")==satyr&&!bag.LensNoteTranslated,"Refuser ne coûte rien.");
            // The player can now choose from the quick palette at the full
            // common range, without walking directly to the workshop stand.
            foot=new Vector2(560,688);Layout(0,0);
            quickArts.VerifyKeyboardPalette("thomas");Layout(0,0);
            Require(quickArts.Projected&&QuickTargetReady("note")&&foot.DistanceTo(noteStand)>PuzzleReach,"Érudition sélectionnable à la portée réelle du Voile.");
            _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E});
            Require(puzzlePhase==PuzzlePhase.ReadCast&&bag.ManaFor("thomas")==satyr-10&&bag.LensNoteTranslated,"Érudition réelle et coût unique.");
            for(int i=0;i<100&&puzzlePhase==PuzzlePhase.ReadCast;i++)TickPuzzle(.05f);
            Require(puzzlePhase==PuzzlePhase.Parchment&&parchmentOverlay.Visible&&parchmentText.Text.Replace("\n"," ")==puzzleNote&&arrivalActors.All(a=>a.Visible),"Parchemin complet et groupe.");
            _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.Enter});Require(puzzlePhase==PuzzlePhase.Discussion,"La traduction lance la discussion.");
            var expectedPuzzlePages=puzzleLines.SelectMany(l=>NativeUi.Paginate(l.Text).Select(page=>(LensSpeaker(l.Key),page))).ToArray();
            var shownPuzzlePages=new List<(string,string)>();
            for(int i=0;i<100&&PuzzleBusy;i++)
            {
                Require(puzzleDialog.Visible&&puzzlePhase==PuzzlePhase.Discussion,"La discussion doit rester visible jusqu’à validation de chaque page.");
                if(NativeUi.VisibleCharacters(puzzlePages[puzzlePage],puzzleLetter)==puzzlePages[puzzlePage].Length)
                    shownPuzzlePages.Add((puzzleTitle,puzzlePages[puzzlePage]));
                _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.Enter});
            }
            Require(!PuzzleBusy&&arrivalActors.Skip(1).All(a=>!a.Visible)&&bag.ManaFor("thomas")==satyr-10,"Scène complète, retour exploration.");
            Require(shownPuzzlePages.SequenceEqual(expectedPuzzlePages),"Les quatre répliques après traduction doivent s’afficher intégralement, dans l’ordre.");
            GD.Print($"LENTILLES_NOTE_DIALOGUE_PAGES_OK : {puzzleLines.Length} répliques, {shownPuzzlePages.Count} pages par Entrée.");
            foot=entrance;Layout(0,0);
            var reread= hud.GetChildren().OfType<ObservationButton>().SingleOrDefault(b=>b.TooltipText.Contains("fiche"));
            Require(reread is {Visible:true},"Loupe de relecture de la fiche visible à distance.");
            reread!.EmitSignal(Button.SignalName.Pressed);for(int i=0;i<1800&&!PuzzleBusy;i++)Tick(.05f,false);
            Require(puzzlePhase==PuzzlePhase.Parchment&&puzzleRepeat,"Relire le texte sans nouvelle traduction.");
            CloseParchment();Require(bag.ManaFor("thomas")==satyr-10&&!PuzzleBusy,"Relire ne relance ni dialogue ni coût.");

            // Telekinesis releases the actual physically blocked staircase,
            // not just an icon or a quest flag.
            ApproachPuzzle("rock");for(int i=0;i<1800&&!PuzzleBusy;i++)Tick(.05f,false);
            Require(puzzlePhase==PuzzlePhase.RockPrompt&&Grid.Path(entrance,exit).Length==0,"Le passage reste fermé avant l’action.");
            EndPuzzle();quickArts.VerifyKeyboardPalette("mina");Layout(0,0);
            Require(quickArts.Caster.Visible&&QuickTargetReady("rock"),"Mina et la cible sont visibles dans la portée commune.");
            var hit=world.GetGlobalTransformWithCanvas()*rockStart;
            _UnhandledInput(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=hit});
            Require(puzzlePhase==PuzzlePhase.MovingRock&&bag.ManaFor("mina")==mina-10&&Grid.Path(entrance,exit).Length==0,"Coût de Mina et maintien des collisions pendant le mouvement.");
            for(int i=0;i<120&&PuzzleBusy;i++)TickPuzzle(.05f);
            Require(!PuzzleBusy&&bag.LensRockMoved&&Grid.Path(entrance,exit).Length>0&&!Grid.Can(rockMoved),"Rocher déplacé et masque physique mis à jour.");
            // Check the former rock interaction directly after the real Art animation.
            _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E});
            Require(!PuzzleBusy&&!rockBubble.Visible&&!PuzzleAvailable("rock"),"Le rocher déplacé ne doit plus intercepter le joueur.");
            Go(exit);for(int i=0;i<1000&&path.Count>0;i++)Tick(.05f,false);
            Require(foot.DistanceTo(exit)<20,"L’escalier dégagé est réellement atteignable.");
            var complete=bag.Export();
            NativePrologueTravel.VerifyCheckpoint(NativePrologueTravel.Destination("lentilles",foot,4,2));
            NativeProfile.Inventory=NativePrologueInventory.Restore(complete);
            PositionRock(RockPosition);RebuildLensGrid();
            Require(Grid.Path(entrance,exit).Length>0&&NativeDiscoveries.Read(NativeProfile.Inventory).Any(e=>e.Key=="temple.lentilles-passage"&&e.Resolved)&&
                !NativeProfile.Inventory.MoveLensRock()&&!NativeProfile.Inventory.ReadLensNote()&&NativePrologueInventory.Equivalent(complete,NativeProfile.Inventory.Export()),
                "Journal résolu, reprise ouverte, ni coût ni scène dupliqués.");
            // No invented regeneration, and unaffordable actions never mutate
            // the world: the way back remains open.
            var depleted=complete with{LensNoteTranslated=false,LensRockMoved=false,Companions=complete.Companions!.Select(c=>c.Key is "thomas" or "mina"?c with{Mana=0}:c).ToArray()};
            NativeProfile.Inventory=NativePrologueInventory.Restore(depleted);PositionRock(RockPosition);RebuildLensGrid();foot=rockStand;Layout(0,0);
            Require(!NativeProfile.Inventory.ReadLensNote()&&!NativeProfile.Inventory.MoveLensRock()&&Grid.Path(rockStand,entrance).Length>0&&Grid.Path(entrance,exit).Length==0,
                "Mana épuisée : pas de résolution gratuite, retour possible.");
            NativeProfile.Inventory=NativePrologueInventory.Restore(complete);
            PositionRock(RockPosition);RebuildLensGrid();foot=ratNest;Layout(0,0);
            var practice=NativeProfile.Inventory;int ratMana=practice.ManaFor("mane");
            Require(Grid.Can(ratNest)&&Grid.Path(entrance,ratNest).Length>0&&practice.ArtsDiscoveries.Length==3,
                "Le rat est accessible et les trois autres Arts sont comptabilisés.");
            _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E});
            Require(puzzlePhase==PuzzlePhase.RatPrompt,"Le rat blessé est interactif avec E.");
            EndPuzzle();Require(!practice.LensRatHealed&&practice.ManaFor("mane")==ratMana,"Refus gratuit.");
            quickArts.VerifyKeyboardPalette("mane");Layout(0,0);
            var creature=quickArts.FindChild("Art-creature",true,false) as Button;
            Require(creature!=null&&!creature.Disabled,"Apaisement peut aussi cibler une créature.");
            creature!.EmitSignal(Button.SignalName.Pressed);Layout(0,0);
            Require(RatQuickReady,"Créature à portée, ciblage explicite.");
            _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E});
            Require(puzzlePhase==PuzzlePhase.RatHeal&&practice.LensRatHealed&&practice.ManaFor("mane")==ratMana-35&&practice.ArtsQuestCompleted,
                "Apaisement termine la quête avec le vrai ciblage.");
            for(int i=0;i<100&&PuzzleBusy;i++){TickPuzzle(.05f);TickRat(.05f);}
            Require(!PuzzleBusy&&!RatAvailable&&practice.Count(ClearingEncounter.HerbKey)==2,"Récompenses et reprise du contrôle.");
            var ratBefore=ratFoot;bool ran=false;
            for(int i=0;i<100;i++){TickRat(.05f);Require(Grid.Can(ratFoot),"Rat hors du sol praticable.");ran|=ratFoot.DistanceTo(ratBefore)>40;}
            Require(ran,"Le rat guéri se déplace réellement dans la salle.");
            Require(NativePrologueInventory.Equivalent(practice.Export(),NativePrologueInventory.Restore(practice.Export()).Export()),"État guéri sauvegardé.");
            GD.Print("TEMPLE_ARTS_QUEST_NATIVE_OK");
            var chest=supplyChest??throw new InvalidOperationException("Coffre des lentilles absent.");
            Require(!chest.IsOpen&&Grid.Path(foot,chest.Stand).Length>0,"Coffre fermé et accessible.");
            var chestHit=world.GetGlobalTransformWithCanvas()*chest.Foot;
            _UnhandledInput(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=chestHit});
            for(int i=0;i<1800&&path.Count>0;i++)Tick(.05f,false);
            for(int i=0;i<7;i++)Tick(.05f,false);
            Require(chest.IsOpen&&chest.OpenSprite&&practice.Count(ClearingEncounter.HerbKey)==3&&practice.Count(ExpeditionFinds.ManaHerbKey)==1,
                "Clic, approche, ouverture et butin.");
            var withChest=practice.Export();
            _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E});
            Require(NativePrologueInventory.Equivalent(withChest,practice.Export())&&chest.InteractionLocked&&chest.Notice!="Le coffre est vide.","E ne remplace pas le butin pendant les deux secondes.");
            chest.Tick(2f);_UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E});
            Require(!chest.InteractionLocked&&NativePrologueInventory.Equivalent(withChest,practice.Export())&&chest.Notice=="Le coffre est vide.","Coffre définitivement vide après le verrou.");
            GD.Print("TEMPLE_SUPPLY_CHEST_LENTILLES_OK");
            GD.Print("EXPLORATION_QUICK_ARTS_OK : R, flèches et Entrée, cibles à portée, halo, compagnon, clic, annulation et soin.");
            GD.Print("ART_INTERACTION_MARKERS_OK : Érudition, Télékinésie, Apaisement, aucune cache révélée avant le Voile.");
            GD.Print("LENTILLES_PUZZLE_OK : trois caches uniques, soin groupe 120 PV, parchemin, Érudition et Télékinésie 10 PM, passage physique, relire et reprise, migration.");
        }
        finally
        {
            if(PuzzleBusy)EndPuzzle();NativeProfile.Inventory=old;foot=oldFoot;
            PositionRock(RockPosition);PlaceBlock(old.ArtsIntroduced?blockEnd:blockStart);Layout(0,0);
        }
    }

    void ExportPuzzleCapture(string destination,string cue)
    {
        NativeProfile.Inventory=new NativePrologueInventory(60,85);
        NativeProfile.Inventory.IntroduceArtsFromStory();PlaceBlock(blockEnd);PositionRock(rockStart);RebuildLensGrid();
        if(cue=="palette"){foot=noteStand;Layout(0,0);quickArts.TogglePalette();Layout(0,0);}
        else if(cue=="target"){foot=new Vector2(448,768);Layout(0,0);quickArts.SelectOwner("thomas");Layout(0,0);}
        else if(cue=="find")
        {foot=hiddenStones[2].Foot+new Vector2(-32,0);notebookButton.Show();artsButton.Disabled=false;lensVeil.Toggle();Layout(0,0);}
        else if(cue=="rock")
        {foot=rockStand;Layout(0,0);}
        else if(cue is "cleared" or "moving")
        {
            foot=rockStand;Layout(0,0);InspectRock();puzzleLetter=999;RefreshPuzzleText();moveChoice.EmitSignal(Button.SignalName.Pressed);
            for(int i=0;i<(cue=="moving"?46:100)&&PuzzleBusy;i++)TickPuzzle(.05f);
            if(!PuzzleBusy)Layout(0,0);
        }
        else
        {
            foot=noteStand;Layout(0,0);InspectNote();puzzleLetter=999;RefreshPuzzleText();translateChoice.EmitSignal(Button.SignalName.Pressed);
            for(int i=0;i<100&&puzzlePhase==PuzzlePhase.ReadCast;i++)TickPuzzle(.05f);
            if(cue=="discussion"){CloseParchment();puzzleLetter=999;RefreshPuzzleText();}
        }
        CallDeferred(nameof(ExportCapture),destination);
    }

    int physicalQuickStage=-1;Vector2 physicalQuickStart;
    int physicalSatyrMana,physicalMinaMana;
    void BeginPhysicalQuickSmoke()
    {
        NativeProfile.Inventory=new NativePrologueInventory(60,85);
        NativeProfile.Inventory.IntroduceArtsFromStory();PlaceBlock(blockEnd);PositionRock(rockStart);RebuildLensGrid();
        foot=new Vector2(560,688);physicalQuickStart=foot;
        physicalSatyrMana=NativeProfile.Inventory.ManaFor("thomas");physicalMinaMana=NativeProfile.Inventory.ManaFor("mina");
        physicalQuickStage=0;Layout(0,0);
        GD.Print("PHYSICAL_QUICK_READY");
    }
    void TickPhysicalQuickSmoke()
    {
        if(physicalQuickStage<0)return;
        void Require(bool good,string message){if(!good)throw new InvalidOperationException(message);}
        if(physicalQuickStage==0&&quickArts.IsOpen){physicalQuickStage=1;GD.Print("PHYSICAL_QUICK_KEYBOARD_MENU");}
        if(physicalQuickStage==1)
        {
            Require(foot==physicalQuickStart,"Les flèches ne doivent pas déplacer le Porteur pendant la palette.");
            if(quickArts.ContextOwner=="thomas"&&!quickArts.IsOpen)
            {Require(NativeProfile.Inventory.ManaFor("thomas")==physicalSatyrMana,"La sélection ne prélève rien.");physicalQuickStage=2;GD.Print("PHYSICAL_QUICK_KEYBOARD_SELECTED");}
        }
        else if(physicalQuickStage==2&&quickArts.IsOpen){physicalQuickStage=3;GD.Print("PHYSICAL_QUICK_MOUSE_MENU");}
        else if(physicalQuickStage==3)
        {
            Require(foot==physicalQuickStart,"Le clic sur la palette ne déplace pas le Porteur.");
            if(!quickArts.IsOpen&&quickArts.ContextOwner=="mina")
            {Require(NativeProfile.Inventory.ManaFor("mina")==physicalMinaMana,"La sélection de Mina est gratuite.");physicalQuickStage=4;GD.Print("PHYSICAL_QUICK_MOUSE_SELECTED");}
        }
        else if(physicalQuickStage==4&&!quickArts.ContextActive&&!quickArts.IsOpen){physicalQuickStage=5;GD.Print("PHYSICAL_QUICK_CANCELLED");}
        else if(physicalQuickStage==5&&quickArts.ContextOwner=="thomas"){physicalQuickStage=6;GD.Print("PHYSICAL_QUICK_TARGET_READY");}
        else if(physicalQuickStage==6&&puzzlePhase==PuzzlePhase.ReadCast)
        {
            Require(NativeProfile.Inventory.ManaFor("thomas")==physicalSatyrMana-10&&NativeProfile.Inventory.ManaFor("mina")==physicalMinaMana&&
                NativeProfile.Inventory.LensNoteTranslated,"Le clic réel doit coûter 10 PM exactement au bon héros.");
            GD.Print("PHYSICAL_QUICK_INPUT_OK : R, flèches maintenues sans déplacement, Entrée, clic menu, annulation et clic cible.");GetTree().Quit();
        }
    }

}
