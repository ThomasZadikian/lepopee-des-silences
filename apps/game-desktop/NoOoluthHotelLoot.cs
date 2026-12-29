using Godot;
using Leds.GameEngine.Domain.Runs;

internal sealed partial class NoOoluthHotel
{
    // Apple is visually on the eastern table; its interaction anchor is the
    // reachable edge, and the crystal is on the floor near Iridia.
    internal static readonly Vector2 AppleArt=new(1201,444),AppleReach=new(1195,504),CrystalFoot=new(565,580);
    readonly Func<NativePrologueInventory> bag;
    readonly Action checkpoint;
    readonly Action<int> currencySpeech;
    Sprite2D? apple,crystal,veilHalo;
    ColorRect? veilScreen;
    ShaderMaterial? veilGroundMaterial,veilScreenMaterial;
    bool showingVeil;
    string? pendingLoot;
    Resident? currencyResident;
    Vector2 currencyAt;
    readonly Queue<Vector2> currencyRoute=new();
    CampGrid? currencyGrid;
    bool currencyReturning,currencySpeaking;
    float currencyStride;
    readonly Dictionary<int,Sprite2D> residentSprites=[];
    internal bool CurrencyBusy=>currencyResident!=null;
    internal bool CanRevealCrystal=>Floor==0&&showingVeil&&!bag().HotelCrystalCollected&&ExplorationVeil.Contains(Foot,CrystalFoot);
    internal bool AppleVisible=>Floor==0&&!bag().Collected(NativePrologueInventory.HotelAppleSite);
    internal void StopPath(){path.Clear();pendingResident=null;pendingLoot=null;}
    void MountLoot()
    {
        pendingLoot=null;showingVeil=false;currencyResident=null;currencyRoute.Clear();currencySpeaking=currencyReturning=false;
        apple=null;crystal=null;
        if(Floor==0)
        {
            var t=GD.Load<Texture2D>("res://assets/noooluth-hotel/apple.png");apple=new Sprite2D{Texture=t,Position=AppleArt,Scale=Vector2.One*(21f/t.GetSize().Y),ZIndex=603,Visible=AppleVisible};layers[10].AddChild(apple);
            var c=CampItemArt.Crystal();crystal=new Sprite2D{Texture=c,Position=CrystalFoot-new Vector2(0,12),Scale=Vector2.One*1.12f,Modulate=new Color(.55f,.46f,.65f),ZIndex=(int)CrystalFoot.Y+110,Visible=false};layers[9].AddChild(crystal);
        }
        using var img=Image.CreateEmpty(2,2,false,Image.Format.Rgba8);img.Fill(Colors.White);
        veilGroundMaterial=ExplorationVeilMaterials.Ground();veilScreenMaterial=ExplorationVeilMaterials.Overlay();
        veilHalo=new Sprite2D{Texture=ImageTexture.CreateFromImage(img),Centered=false,Scale=ExplorationVeil.GroundRadius*1.12f,Material=veilGroundMaterial,ZIndex=-1000,Visible=false};layers[4].AddChild(veilHalo);
        veilScreen=new ColorRect{Size=NoOoluthHotelLayout.Extent,MouseFilter=Control.MouseFilterEnum.Ignore,Material=veilScreenMaterial,ZIndex=2000,Visible=false};layers[15].AddChild(veilScreen);
    }
    internal void SetVeil(bool active)
    {
        showingVeil=active;
        if(veilHalo==null||veilScreen==null)return;
        if(crystal!=null)crystal.Visible=CanRevealCrystal;
        if(apple!=null)apple.Visible=AppleVisible;
        veilHalo.Visible=veilScreen.Visible=active;
        if(pendingLoot=="crystal"&&!CanRevealCrystal){pendingLoot=null;path.Clear();}
        if(!active)return;
        veilHalo.Position=Foot-ExplorationVeil.GroundRadius*1.12f;
        float pulse=reduced?.75f:.75f+.16f*Mathf.Sin(elapsed*3.2f);
        veilGroundMaterial!.SetShaderParameter("pulse",pulse);veilScreenMaterial!.SetShaderParameter("pulse",pulse);
        var size=NoOoluthHotelLayout.Extent;
        veilScreenMaterial.SetShaderParameter("foot",Foot/size);veilScreenMaterial.SetShaderParameter("radius",ExplorationVeil.GroundRadius/size);
        veilScreenMaterial.SetShaderParameter("revealed",new[]{CanRevealCrystal?CrystalFoot/size:new Vector2(-10,-10),new(-10,-10),new(-10,-10),new(-10,-10),new(-10,-10)});
    }
    bool LootNear(string id)=>id=="crystal"?CanRevealCrystal&&Foot.DistanceTo(CrystalFoot)<58:AppleVisible&&Foot.DistanceTo(AppleReach)<67;
    bool CollectLoot(string id)
    {
        if(!LootNear(id))return false;
        StopPath();
        if(id=="crystal")
        {
            if(!bag().CollectHotelCrystal())return false;
            bag().AnchorDiscovery("hotel.crystal",CrystalFoot);
            crystal!.Hide();ShowLootNotice("15 éclats du Palais obtenus");checkpoint();BeginCurrencyApproach();
        }
        else
        {
            if(bag().Collect(NativePrologueInventory.HotelAppleSite)==null)return false;
            apple!.Hide();checkpoint();ShowLootNotice("Pomme ×1 obtenue");
        }
        return true;
    }
    string lootNotice="";float lootNoticeTime;
    void ShowLootNotice(string text){lootNotice=text;lootNoticeTime=3;}
    internal string LootNotice=>lootNoticeTime>0?lootNotice:"";
    internal string? NearbyLoot=>LootNear("crystal")?"crystal":LootNear("apple")?"apple":null;
    bool LootClick(Vector2 at)
    {
        string? id=CanRevealCrystal&&CrystalFoot.DistanceTo(at)<35?"crystal":AppleVisible&&AppleArt.DistanceTo(at)<36?"apple":null;
        if(id==null)return false;if(CollectLoot(id))return true;
        Vector2 centre=id=="crystal"?CrystalFoot:AppleReach;
        var points=new[]{centre}.Concat(Enumerable.Range(0,16).Select(i=>centre+Vector2.Right.Rotated(i*Mathf.Tau/16)*30)).Where(grid.Can).OrderBy(p=>Foot.DistanceSquaredTo(p));
        foreach(var p in points){var route=grid.Path(Foot,p);if(route.Length==0)continue;StopPath();foreach(var step in route)path.Enqueue(step);pendingLoot=id;break;}
        return true;
    }
    internal void BeginCurrencyApproach()
    {
        if(Floor!=0||CurrencyBusy)return;
        currencyGrid=NoOoluthHotelLayout.Grid(0);
        foreach(var n in Residents.Where(n=>n.Floor==0&&n.Id!=0).OrderBy(n=>n.Foot.DistanceSquaredTo(Foot)))
        {
            var direction=(n.Foot-Foot).Normalized();var destination=Foot+direction*48;
            var route=currencyGrid.Path(n.Foot,destination);
            if(route.Length==0)continue;
            currencyResident=n;currencyAt=n.Foot;currencyReturning=currencySpeaking=false;currencyStride=0;currencyRoute.Clear();foreach(var p in route)currencyRoute.Enqueue(p);return;
        }
        // If a wall makes every approach unavailable, the nearest resident
        // calls out from their legal position instead of teleporting through it.
        currencyResident=Residents.Where(n=>n.Floor==0).OrderBy(n=>n.Foot.DistanceSquaredTo(Foot)).First();currencyAt=currencyResident.Foot;currencySpeaking=true;currencySpeech(currencyResident.Id);
    }
    internal void ReturnCurrencyResident()
    {
        if(currencyResident is not {} n)return;
        currencySpeaking=false;currencyReturning=true;currencyRoute.Clear();
        foreach(var p in currencyGrid!.Path(currencyAt,n.Foot))currencyRoute.Enqueue(p);
    }
    void AdvanceCurrency(float dt)
    {
        lootNoticeTime=Math.Max(0,lootNoticeTime-dt);
        if(currencyResident is not {} n||currencySpeaking)return;
        var previous=currencyAt;currencyAt=ExplorationMovement.Follow(currencyAt,currencyRoute,105*dt,currencyGrid!.Can,out float moved);currencyStride+=moved;
        if(residentSprites.TryGetValue(n.Id,out var sprite)){
            NoOoluthResidentArt.Place(sprite,currencyAt,moved>.001f?(currencyAt-previous).Normalized():(Foot-currencyAt).Normalized(),currencyStride,moved>.001f);
        }
        if(currencyRoute.Count!=0)return;
        if(currencyReturning){if(residentSprites.TryGetValue(n.Id,out sprite)){NoOoluthResidentArt.Place(sprite,n.Foot,Vector2.Down);}currencyResident=null;currencyReturning=false;return;}
        currencySpeaking=true;currencySpeech(n.Id);
    }
    internal void VerifyLootApproach(bool isCrystal,NoOoluthWeather.Climate climate)
    {
        string id=isCrystal?"crystal":"apple";
        if(!LootNear(id)||!CollectLoot(id))throw new Exception("Objet hôtel inaccessible : "+id);
        for(int i=0;i<500&&CurrencyBusy&&!currencySpeaking;i++)AdvanceCurrency(.06f);
    }
}
