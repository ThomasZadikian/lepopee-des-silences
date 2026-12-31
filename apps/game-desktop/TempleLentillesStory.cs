using Godot;
using System.Text.Json;
using Leds.GameEngine.Application.Runs;

public partial class TempleLentilles
{
    sealed record LensLine(string Key,string Text,string Action);
    LensLine[] lensLines=[];
    readonly Dictionary<string,Texture2D> lensPortraits=new();
    readonly string[] lensActors=["porteur","mane","thomas","mina"];
    readonly ExplorationVeil lensVeil=new(()=>NativeProfile.ArtsIntroduced);
    Sprite2D redStone=null!,demoBlock=null!,demoBear=null!,lessonHalo=null!,blessingAura=null!;
    Node2D lessonFx=null!;
    ColorRect lensTint=null!;
    ShaderMaterial lensGroundShader=null!,lensTintShader=null!;
    readonly BattleArtSeal lessonSeal=new();
    Vector2 redFoot,blockStart,blockEnd,steleStand,minaMark;
    CampGrid? dynamicGrid;
    string[] lensPages=[];
    int lineIndex,pageIndex,actionActor;
    string storyAction="",storyNotice="";
    float actionTime,noticeUntil;
    bool storyMode,storyStarted,storyFinished,connected,transitioning,storyAutoplay;
    string? storyCapturePath,storyCaptureCue;bool storyCaptureSent;
    int campArrival=2;
    Button returnBubble=null!;
    const float ActionSealDuration=2.2f;
    bool LensVeilVisible=>lensVeil.Active&&!arrivalActive&&!notebook.IsOpen&&!dialog.Visible&&!transitioning&&!PuzzleBusy&&quickArts?.IsOpen!=true;

    void BuildStory(JsonElement data)
    {
        lensLines=data.GetProperty("artsDialogue").EnumerateArray().Select(e=>new LensLine(
            e[0].GetString()!,e[1].GetString()!,e.GetArrayLength()>2?e[2].GetString()!:"")).ToArray();
        foreach(var k in lensActors)lensPortraits[k]=GD.Load<Texture2D>($"res://assets/{k}-neutral.webp");
        redFoot=NearestWalkable(arrivalMarks[0]+new Vector2(48,32));
        blockStart=NearestWalkable(new(1700,800));blockEnd=NearestWalkable(new(1620,865));
        steleStand=NearestWalkable(scenery.Pieces.Single(p=>p.Id=="relief-droit").Foot+new Vector2(-72,16));
        minaMark=NearestWalkable(firstLamp+new Vector2(0,66));
        Sprite2D Prop(string path,float w)
        {
            var t=GD.Load<Texture2D>(path);
            var s=new Sprite2D{Texture=t,Centered=false,Scale=Vector2.One*(w/t.GetWidth()),Visible=false,
                TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps};world.AddChild(s);return s;
        }
        redStone=Prop("res://assets/temple/atrium/pierre-rouge.webp",44);
        redStone.Material=new CanvasItemMaterial{LightMode=CanvasItemMaterial.LightModeEnum.Unshaded};
        demoBlock=Prop("res://assets/temple/atrium/column-fallen.webp",110);demoBlock.Show();
        SetProp(demoBlock,NativeProfile.ArtsIntroduced?blockEnd:blockStart);
        var bearSheet=GD.Load<Texture2D>("res://assets/combat-fx/png/bear.png");
        demoBear=new Sprite2D{Texture=new AtlasTexture{Atlas=bearSheet,Region=new Rect2(0,240,240,240),FilterClip=true},
            Centered=false,Scale=Vector2.One*.48f,Visible=false};world.AddChild(demoBear);
        var white=Image.CreateEmpty(2,2,false,Image.Format.Rgba8);white.Fill(Colors.White);
        lensGroundShader=ExplorationVeilMaterials.Ground();
        lessonHalo=new Sprite2D{Texture=ImageTexture.CreateFromImage(white),Centered=false,
            Scale=ExplorationVeil.GroundRadius*1.12f,ZIndex=-1997,Material=lensGroundShader,Visible=false};world.AddChild(lessonHalo);
        lessonFx=new Node2D{ZIndex=-1996,Material=new CanvasItemMaterial{LightMode=CanvasItemMaterial.LightModeEnum.Unshaded,BlendMode=CanvasItemMaterial.BlendModeEnum.Add}};
        lessonSeal.Load(path=>GD.Load<Texture2D>("res://assets/"+path));lessonFx.Draw+=DrawLessonFx;world.AddChild(lessonFx);
        var tintLayer=new CanvasLayer{Layer=1};AddChild(tintLayer);
        lensTintShader=ExplorationVeilMaterials.Overlay();
        lensTint=new ColorRect{Material=lensTintShader,MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false};
        tintLayer.AddChild(lensTint);lensTint.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        blessingAura=NativeBlessingAura.Create(world);
        returnBubble=NativeUi.ExplorationButton("Galerie du temple  ›",new Rect2(Vector2.Zero,new(245,42)),()=>Go(entrance),17);
        hud.AddChild(returnBubble);returnBubble.Hide();
    }
    static void SetProp(Sprite2D sprite,Vector2 pos,float lift=0)
    {
        var size=sprite.Texture.GetSize()*sprite.Scale;
        sprite.Position=pos-new Vector2(size.X*.5f,size.Y+lift);sprite.ZIndex=TempleAtriumScenery.Depth(pos.Y);
    }
    void PlaceBlock(Vector2 at)
    {
        SetProp(demoBlock,at);RebuildLensGrid();
    }
    void StartStory()
    {
        storyStarted=true;lineIndex=0;PresentLensLine();
    }
    void PresentLensLine()
    {
        if(lineIndex>=lensLines.Length){CompleteStory();return;}
        dialog.Show();dialog.Choices.Hide();letterTime=0;pageIndex=0;
        var l=lensLines[lineIndex];lensPages=NativeUi.Paginate(l.Text).ToArray();
        FaceSpeaker(l.Key);RefreshLensLine();
    }
    void FaceSpeaker(string key)
    {
        int i=Array.IndexOf(lensActors,key);
        if(i<0)return;
        for(int j=0;j<4;j++)if(j!=i)Face(j,stagedFeet[i]-stagedFeet[j]);
    }
    string LensSpeaker(string key)=>key switch
    {
        "porteur"=>PalaceHeroNames.Display("character.player.self",NativeProfile.DisplayName),
        "mane"=>"Hizumi Mastore","thomas"=>"Satyr Omoncul","mina"=>"Mina Omoncul","narration"=>"",_=>"Les Arts"
    };
    void RefreshLensLine()
    {
        if(!dialog.Visible||!storyStarted||storyFinished||storyAction!="")return;
        var line=lensLines[lineIndex];var page=lensPages[pageIndex];
        int n=NativeUi.VisibleCharacters(page,letterTime);
        dialog.Present(LensSpeaker(line.Key),page[..n],n<page.Length?"Entrée / clic : afficher":"Entrée / clic : continuer",lensPortraits.GetValueOrDefault(line.Key),false);
    }
    void AdvanceLensLine()
    {
        if(!storyStarted||storyFinished||storyAction!=""||!dialog.Visible)return;
        if(NativeUi.VisibleCharacters(lensPages[pageIndex],letterTime)<lensPages[pageIndex].Length)
        {letterTime=999;RefreshLensLine();return;}
        if(pageIndex+1<lensPages.Length){pageIndex++;letterTime=0;RefreshLensLine();return;}
        var cue=lensLines[lineIndex].Action;lineIndex++;
        if(cue==""){PresentLensLine();return;}
        storyAction=cue;actionTime=0;dialog.Hide();
        actionActor=cue switch{"approach" or "move"=>3,"read" or "read-return"=>2,"heal"=>1,_=>0};
        if(cue=="approach")StartStageWalk(3,minaMark);
        if(cue=="read")StartStageWalk(2,steleStand);
        if(cue=="read-return")StartStageWalk(2,arrivalMarks[2]);
        if(cue=="veil")SetProp(redStone,redFoot);
        if(cue=="heal")Face(1,stagedFeet[0]-stagedFeet[1]);
    }
    void StartStageWalk(int index,Vector2 target)
    {
        stagePaths[index]=new Queue<Vector2>(Grid.Path(stagedFeet[index],target));
    }
    bool StageWalk(int i,float dt)
    {
        var old=stagedFeet[i];float remaining=Speed*dt;
        while(remaining>0&&stagePaths[i].TryPeek(out var point))
        {
            float d=stagedFeet[i].DistanceTo(point);
            if(d<=remaining){stagedFeet[i]=point;stagePaths[i].Dequeue();remaining-=d;}
            else{stagedFeet[i]=stagedFeet[i].MoveToward(point,remaining);remaining=0;}
        }
        var delta=stagedFeet[i]-old;stageMoved[i]=delta.Length();stageSteps[i]+=stageMoved[i];
        if(stageMoved[i]>.01f)Face(i,delta);
        return stagePaths[i].Count==0;
    }
    void EndCue(){storyAction="";actionTime=0;redStone.Hide();demoBear.Hide();lessonHalo.Hide();lensTint.Hide();PresentLensLine();}
    void TickStory(float dt)
    {
        if(!storyMode||!arrivalReady)return;
        if(!storyStarted)
        {if(arrivalReadyClock>.9f)StartStory();return;}
        if(storyFinished)return;
        letterTime+=dt;
        if(storyAction=="")
        {
            RefreshLensLine();
            if(storyCapturePath!=null)
            {
                if(storyCaptureCue=="dialogue"&&lineIndex==3&&pageIndex==0)
                {letterTime=999;RefreshLensLine();CaptureStory();return;}
                letterTime=999;AdvanceLensLine();
            }
            else if(storyAutoplay&&letterTime>lensPages[pageIndex].Length/34f+.85f)AdvanceLensLine();
            return;
        }
        actionTime+=dt;
        switch(storyAction)
        {
            case "approach":
                if(StageWalk(3,dt)&&actionTime>.7f){Face(3,firstLamp-stagedFeet[3]);EndCue();}
                break;
            case "veil":
                if(actionTime>=.45f&&!NativeProfile.Inventory.Collected(NativePrologueInventory.LensRedSite))redStone.Show();
                if(actionTime>=1.15f&&stagePaths[0].Count==0&&stagedFeet[0].DistanceTo(redFoot)>8)StartStageWalk(0,redFoot);
                if(actionTime>=1.15f&&StageWalk(0,dt)&&stagedFeet[0].DistanceTo(redFoot)<18&&redStone.Visible)
                {
                    NativeProfile.Inventory.Collect(NativePrologueInventory.LensRedSite);
                    redStone.Hide();storyNotice="Objet obtenu : Pierre gravée rouge ×1";noticeUntil=arrivalClock+4;
                }
                if(actionTime>=2.8f&&stagePaths[0].Count==0)EndCue();
                break;
            case "read":
                if(!StageWalk(2,dt)){actionTime=0;break;}
                Face(2,scenery.Pieces.Single(p=>p.Id=="relief-droit").Foot-stagedFeet[2]);
                if(actionTime>ActionSealDuration)EndCue();
                break;
            case "read-return":
                if(StageWalk(2,dt)){Face(2,firstLamp-stagedFeet[2]);EndCue();}
                break;
            case "move":
                demoBear.Show();var t=Mathf.Clamp((actionTime-.3f)/1.1f,0,1);
                var push=Mathf.SmoothStep(0,1,(actionTime-1.4f)/1.1f);
                var bearFoot=stagedFeet[3].Lerp(blockStart,t)+(blockEnd-blockStart)*push;
                var frame=actionTime<1.4f?4+((int)(actionTime*8)%8):12+((int)(actionTime*9)%4);
                ((AtlasTexture)demoBear.Texture).Region=new Rect2((frame%4)*240,(frame/4)*240,240,240);
                SetProp(demoBear,bearFoot,18);
                SetProp(demoBlock,blockStart.Lerp(blockEnd,push));Face(3,blockStart-stagedFeet[3]);
                if(actionTime>2.9f){PlaceBlock(blockEnd);EndCue();}
                break;
            case "heal":
                if(actionTime>ActionSealDuration)
                {
                    int healed=NativeProfile.Inventory.DemonstrateSoothe("porteur");
                    if(healed>0){storyNotice=$"Apaisement : {healed} PV restaurés.";noticeUntil=arrivalClock+3.5f;}
                    EndCue();
                }
                break;
        }
        RenderLessonEffects();
        if(storyCapturePath!=null&&storyCaptureCue==storyAction&&actionTime>(storyAction=="move"?1.80f:.80f))CaptureStory();
    }
    void CaptureStory()
    {
        if(storyCaptureSent)return;
        storyCaptureSent=true;CallDeferred(nameof(ExportCapture),storyCapturePath!);
    }
    void DrawLessonFx()
    {
        if(storyAction is "veil" or "read" or "move" or "heal"&&actionTime>0)
        {
            lessonSeal.Draw(lessonFx,stagedFeet[actionActor],100,BattleArtSeal.Sample(actionTime,.9f,ActionSealDuration,reduced));
            if(storyAction=="heal")
            {
                float a=Mathf.Sin(Mathf.Pi*Mathf.Clamp(actionTime/ActionSealDuration,0,1));
                for(int i=0;i<12;i++)
                {
                    var p=stagedFeet[0]+new Vector2(Mathf.Sin(i*2.7f+actionTime)*24,-12-(i*11+actionTime*35)%63);
                    lessonFx.DrawCircle(p,2.4f,new Color(.72f,1,.70f,a*.8f));
                }
            }
        }
    }
    void RenderLessonEffects()
    {
        bool show=LensVeilVisible||storyAction=="veil"&&actionTime>.2f;
        lessonHalo.Visible=lensTint.Visible=show;
        if(show)
        {
            lessonHalo.Position=foot-ExplorationVeil.GroundRadius*1.12f;
            lensGroundShader.SetShaderParameter("pulse",reduced?.78f:.79f+.13f*Mathf.Sin(arrivalClock*3.2f));
            lensTintShader.SetShaderParameter("foot",world.GetGlobalTransformWithCanvas()*foot/viewport);
            lensTintShader.SetShaderParameter("radius",ExplorationVeil.GroundRadius*world.Scale/viewport);
            var positions=VisibleLensFinds().ToList();
            if(redStone.Visible)positions.Insert(0,world.GetGlobalTransformWithCanvas()*redFoot/viewport);
            var fixedPositions=positions.Concat(Enumerable.Repeat(new Vector2(-10,-10),5)).Take(5).ToArray();
            lensTintShader.SetShaderParameter("revealed",fixedPositions);lensTintShader.SetShaderParameter("pulse",.75f);
        }
        lessonFx.QueueRedraw();
    }
    void CompleteStory()
    {
        if(storyFinished)return;
        NativeProfile.Inventory.CompleteLensLesson();NativeProfile.Inventory.AnchorDiscovery(NativePrologueInventory.TempleSecretsQuest,redFoot);storyFinished=true;storyMode=false;dialog.Hide();
        storyNotice="";noticeUntil=0;NativeProfile.QuestNotices.Inform("Les Arts sont désormais accessibles.");
        FinishArrivalPreview();SaveLens();
    }
    void VerifyStory()
    {
        void Require(bool good,string message){if(!good)throw new InvalidOperationException(message);}
        var old=NativeProfile.Inventory;
        NativeProfile.Inventory=new NativePrologueInventory(55,85);
        storyMode=true;StartArrival(null);
        for(int i=0;i<5000&&arrivalActive;i++)
        {
            TickArrival(.05f);
            if(dialog.Visible&&storyAction=="")_UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.Enter});
        }
        Require(!arrivalActive&&storyFinished&&NativeProfile.ArtsIntroduced&&!artsButton.Disabled&&
            NativeProfile.Inventory.Count(Leds.GameEngine.Domain.Runs.EngravedStones.RedKey)==1&&NativeProfile.Inventory.Vitality==65,
            "Fin réelle du dialogue : quatre démonstrations, objet rouge et Arts acquis.");
        Require(NativeProfile.Inventory.TempleSecretsRewarded&&NativeProfile.Inventory.Quests.IsFollowed(NativePrologueInventory.ArtsQuest)&&NativeProfile.Inventory.ArtsDiscoveries.Length==0,"La vraie leçon accorde sa récompense et démarre la pratique à zéro.");
        notebook.VerifySootheCommand();
        var saved=NativeProfile.Inventory.Export();
        Require(NativePrologueInventory.Valid(saved)&&NativePrologueInventory.Equivalent(saved,NativePrologueInventory.Restore(saved).Export())&&
            NativeProfile.Inventory.CompleteLensLesson()==null,"Récompense unique et reprise de la leçon.");
        var checkpoint=NativePrologueTravel.Destination("lentilles",foot,4,2);
        NativePrologueTravel.VerifyCheckpoint(checkpoint);
        Require(dynamicGrid!=null&&!Grid.Can(blockEnd),"Le bloc déplacé conserve son empreinte au sol.");
        GD.Print("LENTILLES_ARTS_LESSON_OK : dialogue paginé, quatre démonstrations, soin 10 PV, pierre unique, Arts débloqués et sauvegarde.");
        NativeProfile.Inventory=old;
    }
    void VerifyLensFlow()
    {
        try
        {
            if(!connected||foot!=entrance||NativeProfile.ArtsIntroduced)throw new InvalidOperationException("Arrivée réelle depuis la galerie.");
            storyMode=true;StartArrival(null);
            for(int i=0;i<5000&&arrivalActive;i++)
            {
                TickArrival(.05f);
                if(dialog.Visible&&storyAction=="")_UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.Enter});
            }
            if(arrivalActive||!NativeProfile.ArtsIntroduced||!NativeProfile.Inventory.Collected(NativePrologueInventory.LensRedSite))
                throw new InvalidOperationException("La scène doit donner les Arts et la pierre.");
            NativePrologueTravel.VerifyCheckpoint(NativePrologueTravel.Destination("lentilles",foot,4,campArrival));
            NativePrologueTravel.UpdateProofBag(GetTree());
            NativePrologueTravel.SetStage(GetTree(),"gallery-after-lentilles");
            Go(entrance);for(int i=0;i<1300&&!transitioning;i++)Tick(.05f,false);
            if(!transitioning)throw new InvalidOperationException("Remontée vers la galerie inaccessible.");
            GD.Print("LENTILLES_BACKTRACK_OK : descente réelle, leçon unique, retour par l’escalier nord.");
        }
        catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }
    NativePrologueSave.Snapshot LensCheckpoint()=>NativePrologueTravel.Destination("lentilles",foot,4,campArrival);
    bool TrySaveLens()
    {
        if(NativePrologueSave.SuppressWrites)return true;
        if(!connected||arrivalActive||PuzzleBusy||transitioning)return false;
        return NativePrologueSave.Write(LensCheckpoint());
    }
    void SaveLens()=>TrySaveLens();
    void OpenManualSave()
    {
        if(!connected||preview||arrivalActive||PuzzleBusy||transitioning||notebook.IsOpen||quickArts.BlocksMovement)return;
        dialog.Hide();path.Clear();pendingPuzzle=null;NativeManualSaveOverlay.Open(this,LensCheckpoint());
    }
    void ReturnToGallery()
    {
        if(!connected||transitioning||arrivalActive||!ExplorationPassageSequence.InReach(foot,entrance,Grid))return;
        transitioning=true;path.Clear();quickArts.CancelContext();if(lensVeil.Active)lensVeil.Toggle();CallDeferred(nameof(PassToGallery));
    }
    void PassToGallery()=>NativePrologueTravel.Pass(GetTree(),NativePrologueTravel.Destination("gallery",NativePrologueTravel.GalleryLensReturn,4,campArrival),LensLeg(foot,entrance));
}
