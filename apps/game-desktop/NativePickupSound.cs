using Godot;
using Leds.Catalog.Domain.Items;

// A single, non-spatial confirmation for committed item acquisitions. It is
// deliberately independent of the room soundscape (including No’Ooluth,
// which does not have a local soundscape definition) and respects Foley/Master.
public partial class NativePickupSound : Node
{
    const string AutoloadName="NativePickupSound";
    const string SamplePath="res://assets/audio/cues/pickup.wav";
    AudioStreamPlayer player=null!;
    bool proof;
    int playCount;

    public override void _Ready()
    {
        GameAudio.EnsureBuses();
        player=new AudioStreamPlayer{Name="Acquisition",Bus=GameAudio.Effects,
            Stream=GD.Load<AudioStreamWav>(SamplePath),VolumeDb=-4,MaxPolyphony=1};
        AddChild(player);
        NativePrologueInventory.ItemsAcquired+=OnAcquired;
    }
    public override void _ExitTree()
    {
        NativePrologueInventory.ItemsAcquired-=OnAcquired;
        if(player!=null)player.Stop();
    }

    static bool IsExploration(Node? scene)=>scene is ClearingIntro or Camp or TempleScene or TempleGallery or
        TempleLentilles or TempleAnnex or TempleFolie or TempleGrotto or TempleFern or TempleCorridor or NoOoluth;

    // Preview maps have their own isolated bag; normal routes use the live
    // profile. Do not confuse a detached simulation's grants with loot.
    static bool OwnsInventory(Node? scene,NativePrologueInventory source)=>scene switch
    {
        NoOoluth room=>room.OwnsPickupInventory(source),
        TempleFolie room=>room.OwnsPickupInventory(source),
        TempleFern room=>room.OwnsPickupInventory(source),
        TempleGrotto room=>room.OwnsPickupInventory(source),
        TempleCorridor room=>room.OwnsPickupInventory(source),
        _=>ReferenceEquals(source,NativeProfile.Inventory)
    };
    bool Enabled=>proof||(!ExplorationSoundscape.TestMode&&!OS.GetCmdlineUserArgs().Contains("--mute-sfx"));
    void OnAcquired(NativePrologueInventory source)
    {
        if(!Enabled)return;
        // CurrentScene may not yet be assigned while a room's _Ready runs
        // (e.g. explorer cape for the last room). Defer only that handoff.
        Node? scene=GetTree().CurrentScene;
        if(scene==null&&!proof)
        {
            Callable.From(()=>{var destination=GetTree().CurrentScene;if(IsExploration(destination)&&OwnsInventory(destination,source))Play();}).CallDeferred();
            return;
        }
        if((proof||IsExploration(scene))&&OwnsInventory(scene,source))Play();
    }
    void Play()
    {
        if(!Enabled||player.Stream==null)return;
        playCount++;
        // Rapid real pickups retrigger the short chime without overlapping
        // identical voices. A bundle (chest, quest) emits one receipt.
        player.Play();
    }

    // The opening cutscene grants a separate tutorial item before the native
    // prologue bag exists; use the same presentation at that authored commit.
    internal static void ScriptedPickup(Node owner)
    {
        if(owner.GetTree().Root.GetNodeOrNull<NativePickupSound>(AutoloadName) is {} sound)
            sound.Play();
    }

    internal static async Task VerifyRuntime(Node host)
    {
        var sound=host.GetTree().Root.GetNodeOrNull<NativePickupSound>(AutoloadName)??throw new InvalidOperationException("Lecteur d’acquisition absent.");
        var previous=NativeProfile.Inventory;var previousNotices=NativeProfile.QuestNotices;
        NativeProfile.QuestNotices=new();sound.proof=true;
        int count=sound.playCount;
        void Assert(bool condition,string context)
        {if(!condition)throw new InvalidOperationException("Son d’acquisition : "+context);}
        void Heard(int expected,string context)
        {Assert(sound.playCount==count+expected,context);if(expected>0)Assert(sound.player.Stream is AudioStreamWav wav&&wav.GetLength() is >=.2 and <=1&&
            sound.player.Bus==GameAudio.Effects&&sound.player.Playing,"lecture réelle, courte et bus Foley");}
        try
        {
            var bag=NativeProfile.Inventory=new NativePrologueInventory();
            Assert(bag.OpenSupplyChest("lentilles").Length==0,"coffre verrouillé");Heard(0,"aucun son sur refus");
            Assert(bag.Collect(NativePrologueInventory.HerbSites[0])!=null,"herbe reçue");Heard(1,"ramassage");
            Assert(bag.Collect(NativePrologueInventory.HerbSites[0])==null,"herbe unique");Heard(1,"aucun son sur doublon");
            NativeProfile.Inventory=bag=NativePrologueInventory.Restore(bag.Export());Heard(1,"aucun son sur restauration");
            Assert(bag.Collect(NativePrologueInventory.HerbSites[0])==null,"herbe restaurée");Heard(1,"aucun son sur reprise d’objet");
            Assert(bag.CompleteCampTeam(),"récompense multiple");Heard(2,"un seul son pour un lot de quatre objets");
            Assert(!bag.CompleteCampTeam(),"quête unique");Heard(2,"aucun son pour le lot répété");
            bag.IntroduceArtsFromStory();
            Assert(bag.CompleteTempleSecrets(),"jalon XP");Heard(2,"aucun son pour XP seule");
            Assert(bag.OpenSupplyChest("lentilles").Length==2,"coffre valide");Heard(3,"un son pour le coffre");
            Assert(bag.OpenSupplyChest("lentilles").Length==0,"coffre vide");Heard(3,"aucun son pour coffre vide");
            Assert(bag.CollectHotelCrystal(),"cristal reçu");Heard(4,"cristal de l’hôtel");
            Assert(!bag.CollectHotelCrystal(),"cristal unique");Heard(4,"aucun son pour cristal déjà reçu");
            Assert(bag.Collect(NativePrologueInventory.HotelAppleSite)!=null,"pomme reçue");Heard(5,"pomme de l’hôtel");
            bag.Collect(NativePrologueInventory.FolieKeySite);Heard(6,"clé reçue");
            bag.ObserveLensRock();bag.MoveLensRock();bag.Grotto.Present();bag.Grotto.Begin();bag.Grotto.Complete();bag.Grotto.FinishAftermath();bag.CompleteFernIntro();
            Assert(bag.OpenFernChest()!=null,"bague reçue");Heard(7,"coffre de la Faille");
            Assert(bag.OpenFernChest()==null,"bague unique");Heard(7,"aucun son pour la Faille déjà ouverte");
            Assert(bag.Collect(NativePrologueInventory.FernMushroomSites[0])!=null,"champignon reçu");Heard(8,"récolte de la grotte");
            Assert(bag.GrantExplorerKit(["porteur"],silent:true),"migration de l’équipement");Heard(8,"kit migré sans son");
            Assert(!bag.GrantExplorerKit(["porteur"]),"kit unique");Heard(8,"kit déjà acquis sans son");
            Assert(bag.GrantExplorerKit(["mina"]),"kit neuf");Heard(9,"kit réellement reçu");
            Assert(bag.Collect(NativePrologueInventory.ScoutCache)!=null,"cache de No’Ooluth");Heard(10,"cache de No’Ooluth");
            bag.GrantForestReward("alt-isolante");Heard(11,"équipement reçu");
            Assert(!bag.TryPurchase(ForestShop.Weapons,"shop-mina",1,out _,()=>false),"achat annulé");Heard(11,"aucun son sur rollback d’achat");
            Assert(bag.TryPurchase(ForestShop.Weapons,"shop-mina",1,out _),"achat confirmé");Heard(12,"achat confirmé");
            int notifications=NativeProfile.QuestNotices.PendingCount;
            var detached=new NativePrologueInventory();detached.Collect(NativePrologueInventory.HerbSites[0]);Heard(12,"inventaire de simulation isolé");
            Assert(NativeProfile.QuestNotices.PendingCount==notifications&&notifications>0,"file d’acquisition réelle uniquement");
            NativeProfile.Inventory=bag=NativePrologueInventory.Restore(bag.Export());Heard(12,"sauvegarde complète sans son");
            ScriptedPickup(host);Heard(13,"herbe scénarisée, même lecteur");
        }
        finally
        {
            NativeProfile.Inventory=previous;NativeProfile.QuestNotices=previousNotices;sound.proof=false;sound.player.Stop();
        }
        await Task.Delay(150);
        await host.ToSignal(host.GetTree(),SceneTree.SignalName.ProcessFrame);
        GD.Print("NATIVE_PICKUP_SOUND_OK : transactions validées, objets groupés, coffre vide, reprise, inventaire isolé et bus Foley.");
    }
}

// These five exploration previews own an isolated inventory before they become
// campaign scenes. No duplicate acquisition logic is introduced in the rooms.
public partial class NoOoluth{internal bool OwnsPickupInventory(NativePrologueInventory source)=>ReferenceEquals(source,inventory);}
public partial class TempleFolie{internal bool OwnsPickupInventory(NativePrologueInventory source)=>ReferenceEquals(source,inventory);}
public partial class TempleFern{internal bool OwnsPickupInventory(NativePrologueInventory source)=>ReferenceEquals(source,inventory);}
public partial class TempleGrotto{internal bool OwnsPickupInventory(NativePrologueInventory source)=>ReferenceEquals(source,inventory);}
public partial class TempleCorridor{internal bool OwnsPickupInventory(NativePrologueInventory source)=>ReferenceEquals(source,inventory);}
