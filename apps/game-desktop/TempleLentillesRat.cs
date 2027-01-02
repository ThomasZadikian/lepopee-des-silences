using Godot;

public partial class TempleLentilles
{
    Sprite2D templeRat=null!;
    Button ratBubble=null!;
    Vector2 ratNest,ratFoot;
    Vector2[] ratCircuit=[];
    readonly Queue<Vector2> ratPath=new();
    int ratNext;
    float ratClock,ratRest;
    bool ratFlip;
    bool RatAvailable=>PuzzleFree&&!NativeProfile.Inventory.LensRatHealed;
    bool RatInRange=>RatAvailable&&quickArts.Contains(foot,ratFoot);
    bool RatQuickReady=>RatInRange&&quickArts.ContextOwner=="mane"&&!quickArts.IsOpen;

    void BuildTempleRat()
    {
        // The first projector near the northern entrance; choose an accessible
        // point just beside its support, not on the pillar or a passage.
        ratNest=NearestWalkable(firstLamp+new Vector2(90,45));
        ratFoot=ratNest;
        ratCircuit=[..new Vector2[]{new(90,160),new(-155,150),new(-155,10),new(60,-55)}
            .Select(offset=>NearestWalkable(ratNest+offset)).Where(p=>p.DistanceTo(ratNest)>40).Distinct(),ratNest];
        var atlas=GD.Load<Texture2D>("res://assets/temple/lentilles/rat-temple.png")
            ??throw new InvalidDataException("Charset du rat manquant.");
        templeRat=new Sprite2D{Name="RatBlessé",Texture=new AtlasTexture{Atlas=atlas,Region=new Rect2(0,0,64,64),FilterClip=true},
            Centered=false,Scale=Vector2.One*.82f,TextureFilter=CanvasItem.TextureFilterEnum.Nearest};
        world.AddChild(templeRat);
        ratBubble=ArtInteractionMarker.Create("mane",()=>{if(RatQuickReady)UseQuickRat();else ApproachPuzzle("rat");});
        hud.AddChild(ratBubble);ratBubble.Hide();
        PaintRat(0);
    }
    void PaintRat(int frame)
    {
        if(templeRat==null)return;
        ((AtlasTexture)templeRat.Texture).Region=new Rect2(frame%3*64,frame/3*64,64,64);
        templeRat.FlipH=ratFlip;
        // Feet are anchored to the same 56th row in every drawn pose.
        templeRat.Position=ratFoot-new Vector2(32,56)*templeRat.Scale;
        templeRat.ZIndex=TempleAtriumScenery.Depth(ratFoot.Y)+1;
    }
    void TickRat(float dt)
    {
        if(templeRat==null)return;
        if(!NativeProfile.Inventory.LensRatHealed)
        {ratFoot=ratNest;ratPath.Clear();ratNext=0;ratRest=0;ratClock=0;ratFlip=false;PaintRat(0);return;}
        if(puzzlePhase==PuzzlePhase.RatHeal){PaintRat(puzzleTime<1.6f?1:2);return;}
        if(!PuzzleFree||quickArts.BlocksMovement){PaintRat(2);return;}
        ratClock+=dt;
        if(ratPath.Count==0)
        {
            ratRest-=dt;
            if(ratRest<=0)
            {
                var route=Grid.Path(ratFoot,ratCircuit[ratNext++%ratCircuit.Length]);
                foreach(var pos in route)ratPath.Enqueue(pos);
                if(route.Length==0)ratRest=.5f;
            }
        }
        var previous=ratFoot;
        if(ratPath.Count>0)ratFoot=ExplorationMovement.Follow(ratFoot,ratPath,155*dt,Grid.Can,out _);
        var delta=ratFoot-previous;
        if(Mathf.Abs(delta.X)>.01f)ratFlip=delta.X<0;
        if(delta.Length()>.01f)PaintRat(3+(int)(ratClock*9)%3);
        else PaintRat(2);
        if(delta.Length()>.01f&&ratPath.Count==0)ratRest=1.2f;
    }
    void LayoutRatHint()
    {
        if(ratBubble==null)return;
        ArtInteractionMarker.Place(ratBubble,world.Transform,ratFoot,viewport,
            RatAvailable&&!quickArts.BlocksMovement,QuestUi.ObjectiveSymbol(NativeProfile.Inventory.ArtsIntroduced),near:PuzzleNear("rat"));
    }
    void InspectRat()
    {
        if(!RatAvailable)return;
        puzzlePhase=PuzzlePhase.RatPrompt;ClearPuzzleChoices();
        var heal=puzzleDialog.AddChoice($"Apaisement · {Leds.GameEngine.Application.Runs.CharacterArts.For("mane").Single().ExplorationManaCost} PM",BeginRatHeal);
        heal.Disabled=NativeProfile.Inventory.ManaFor("mane")<Leds.GameEngine.Application.Runs.CharacterArts.For("mane").Single().ExplorationManaCost||NativeProfile.Inventory.VitalityFor("mane")==0||!ExplorationVeil.Contains(foot,ratFoot);
        puzzleDialog.AddChoice("Se retirer",EndPuzzle);
        SetPuzzleText("Petit rat blessé","Le petit rat peine à se relever. Hizumi pourrait apaiser sa douleur.");
    }
    void BeginRatHeal()
    {
        if(puzzlePhase!=PuzzlePhase.RatPrompt||!InteractionApproach.Reaches(foot,ratFoot,Grid)||!ExplorationVeil.Contains(foot,ratFoot))return;
        HealRat();
    }
    void UseQuickRat()
    {
        if(RatQuickReady)HealRat();
    }
    void HealRat()
    {
        var bag=NativeProfile.Inventory;
        if(!bag.HealLensRat())return;
        bag.AnchorDiscovery(NativePrologueInventory.ArtsQuest,ratFoot);
        quickArts.CancelContext();puzzlePhase=PuzzlePhase.RatHeal;
        ExplorationSoundscape.Cue(this,"rune",ratFoot,-15);
        BeginPuzzleStage(ratFoot);
    }
}
