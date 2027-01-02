using Leds.GameEngine.Application.Progression;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.Player.Domain.Players;
using Leds.Catalog.Domain.Npcs;
using Leds.Catalog.Domain.Items;
using Leds.GameEngine.Application.Runs;

// The prologue's local checkpoint preserves actual item instances and player resources.
// Palace campaign rewards remain outside this small scripted path.
internal sealed partial class NativePrologueInventory
{
    internal JourneyExperience Experience {get;private set;}=new();
    static readonly string[] Expedition=["porteur","mane","thomas","mina"];
    internal IReadOnlyList<ExperienceGain> LastGains {get;private set;}=[];
    // One receipt per committed acquisition/lot, never emitted while restoring
    // state, rejecting a duplicate, or granting experience alone.
    internal static event Action<NativePrologueInventory>? ItemsAcquired;
    void NotifyItemsAcquired(params string[] notices)
    {
        if(ReferenceEquals(this,NativeProfile.Inventory))
            foreach(var notice in notices)NativeProfile.QuestNotices.Acquire(notice);
        ItemsAcquired?.Invoke(this);
    }
    internal sealed record DiscoveryNotice(string Title,decimal? Percent,IReadOnlyList<ExperienceGain> Gains,string? Id=null,Godot.Vector2? WorldOrigin=null);
    internal DiscoveryNotice? LatestDiscovery {get;private set;}
    void Discover(string id,DiscoveryKind kind,IEnumerable<string>? present=null,int quest=0,string? title=null)
    {
        LastGains=Experience.Discover(id,kind,present??Expedition,quest);
        if(LastGains.Count==0)return;
        title??=id switch
        {
            "basile.alex"=>"Le crayon d’Alex",
            "hotel.crystal"=>"Le cristal de l’hôtel",
            FernChestSite=>"Le coffre de la Faille",
            "fern.rune"=>"La gravure sous les racines",
            "grotto.runes"=>"Les runes de la grotte",
            "lens.note"=>"La note de l’architecte",
            "lens.rock"=>"Le passage dégagé",
            "temple.inscription"=>"L’inscription du temple",
            "temple.prayer"=>"La bénédiction",
            _=>"Découverte sous le Voile"
        };
        LatestDiscovery=new(title,Experience.DiscoveryPercent(kind),LastGains,id);
    }

    internal void AnchorDiscovery(string id,Godot.Vector2 at)
    {if(LatestDiscovery is {} notice&&notice.Id==id&&notice.WorldOrigin==null)LatestDiscovery=notice with{WorldOrigin=at};}

    internal IReadOnlyList<ExperienceGain> CommitExperience(SideBattleSession session,string receipt)
    {
        LastGains=session.Experience.Commit(Experience,receipt,session.View);
        // The same unique victory receipt guards XP and resource recovery.
        // Both belong to the private transaction's exported snapshot.
        if(LastGains.Count>0)
            foreach(var ally in session.View.Allies)
            {
                var c=ally.Combatant;
                if(Resource(CombatOwner(c.SourceDefinitionKey)) is not {} member)continue;
                var gain=PreviewVictoryRecovery(c);
                member.SyncFromCombat(c.CurrentVitality+gain.Health,0,c.Mana+gain.Mana,0);
            }
        if(Godot.OS.GetCmdlineUserArgs().Any(a=>a.EndsWith("-smoke",StringComparison.Ordinal)))
        {
            if(LastGains.Count!=session.View.Allies.Count||LastGains.Any(g=>g.Amount<=0))
                throw new InvalidOperationException("Gains de victoire incomplets.");
            Godot.GD.Print($"JOURNEY_WIN {receipt} "+string.Join(" ",LastGains.Select(g=>$"{g.Owner}+{g.Amount}")));
        }
        return LastGains;
    }

    internal const string TrinketKey="item.intro.camp-trinket";
    internal const string PencilKey="item.intro.alex-pencil", PencilSite="temple-crayon-alex", BlueSite="temple-pierre-bleue", LensRedSite="lentilles-pierre-rouge";
    internal const string LensHiddenRedSite="lentilles-cache-rouge", LensHiddenBlueSite="lentilles-cache-bleue", LensHiddenGreenSite="lentilles-cache-verte";
    internal static readonly string[] LensHiddenSites=[LensHiddenRedSite,LensHiddenBlueSite,LensHiddenGreenSite];
    internal static readonly string[] AlexRewardSites=["basile-reward-herb-1","basile-reward-herb-2","basile-reward-red"];
    internal bool TemplePresented {get;private set;}
    internal void MarkTemplePresented()=>TemplePresented=true;
    internal bool HasAlexPencil=>collected.TryGetValue(PencilSite,out var pencil)&&pencil.Quantity>0;
    internal bool AlexPencilReturned=>Collected(PencilSite)&&!HasAlexPencil;
    internal bool ReturnAlexPencil(IEnumerable<string>? present=null)
    {
        if(!HasAlexPencil||AlexRewardSites.Any(Collected))return false;
        if(!ClaimReward(CampaignRewards.Alex,out _,present))return false;
        collected[PencilSite].ConsumeOne();
        return true;
    }
    internal void MarkCombatItemsConsumed(IEnumerable<Guid> ids)
    {
        var consumed=ids.ToHashSet();
        foreach(var item in Items.Where(i=>i.IsUsableInCombat&&consumed.Contains(i.Id.Value)).ToArray())item.ConsumeOne();
    }
    internal const string FolieFragmentSite="folie-fragment", FolieKeySite="folie-cle";
    internal static readonly string[] FolieHerbSites=["folie-herbe-1","folie-herbe-2"];
    internal static readonly string[] FolieSites=[..FolieHerbSites,FolieFragmentSite,FolieKeySite];
    internal static readonly string[] FernRedSites=["faille-pierre-rouge-1","faille-pierre-rouge-2"];
    internal const string FernChestSite="faille-coffre";
    internal static readonly string[] FernMushroomSites=["faille-nord-champignon-1","faille-nord-champignon-2","faille-nord-champignon-3"];
    internal static readonly string[] FernSites=[..FernRedSites,FernChestSite,..FernMushroomSites];
    internal const string HotelAppleSite="hotel-pomme";
    readonly PlayerProgression wallet=PlayerProgression.CreateDefault();
    internal int PalaceShards=>wallet.PalaceShardCount;
    internal bool HotelCrystalCollected {get;private set;}
    internal bool CollectHotelCrystal()
    {
        if(!ArtsIntroduced||HotelCrystalCollected)return false;
        wallet.AwardCurrency(HotelFinds.CrystalShards);
        HotelCrystalCollected=true;
        Discover("hotel.crystal",DiscoveryKind.Veil,["porteur"]);
        NotifyItemsAcquired($"{HotelFinds.CrystalShards} éclats du Palais");
        return true;
    }

    internal void RecordBasinObservation(string id,IEnumerable<string> present,string title)
        =>Discover(id,ExperienceRules.BasinKind(id),present,title:title);
    internal bool TrySpendPalaceShards(int amount)=>wallet.TrySpendCurrency(amount);
    internal const string LamplighterCache="noooluth-lamplighter";
    internal const string ScoutCache="noooluth-first-roof";
    internal const string MaintenanceSite="roots-maintenance",PinKey="roots-winch-pin";
    internal const string HuskSite="red-4-husk";
    internal bool HasHusk=>collected.TryGetValue(HuskSite,out var husk)&&husk.Quantity==1;
    internal bool LineBoots()
    {
        if(!HasHusk||!ExplorerEquipmentIntroduced||forestGear.Any(g=>g.DefinitionKey==NoOoluthEquipment.LinedBoots))return false;
        GrantForestReward(NoOoluthEquipment.LinedBoots);
        collected[HuskSite].ConsumeOne();
        return true;
    }
    static int PickupSiteLimit=>CampaignPickupCatalog.Count;
    internal static readonly string[] CrystalSites=["cristal-tente","cristal-sentier"];
    internal static readonly string[] HerbSites=["herbe-ouest","herbe-sud","herbe-est"];
    internal sealed record PickupRecord(string Site,Guid ItemId,DateTime CreatedAtUtc,bool Consumed=false);
    internal sealed record CompanionResource(string Key,int Vitality,int Mana);
    internal sealed record Snapshot(int Vitality,int Mana,PickupRecord[] Pickups,bool PriestessReceived=false,bool PriestessPending=false,bool PriestessInscriptionRead=false,bool ArtsIntroduced=false,string[]? CompanionConversations=null,bool CompanionsTutorialSeen=false,bool TemplePresented=false,CompanionResource[]? Companions=null,bool LensNoteObserved=false,bool LensNoteTranslated=false,bool LensRockObserved=false,bool LensRockMoved=false,string[]? AnalyzedEnemyKeys=null,FolieEncounterMeter.Snapshot? FolieEncounter=null,GrottoProgress.Snapshot? Grotto=null,bool FernIntroComplete=false,bool FernRuneObserved=false,bool FernPlantObserved=false,string? FernRingOwner=null,bool HotelCrystalCollected=false,int PalaceShards=0,ForestGear[]? ForestEquipment=null,string[]? ExplorerKitOwners=null,MerchantSupply[]? MerchantSupplies=null,JourneySnapshot? Experience=null,AnnexEncounterLedger.Room[]? AnnexEncounters=null,QuestTracking.Snapshot? Quests=null,string[]? TempleRooms=null,int LibraryBooks=-1,bool RelicDefeated=false,bool LensRatHealed=false,bool RelicWarningSeen=false,int BalanceVersion=0,double WalkingRecoveryDistance=0,double? Endurance=null,bool EnduranceExhausted=false);
    internal QuestTracking Quests {get;private set;}=new();
    internal FolieEncounterMeter FolieEncounters {get;}=new();
    internal AnnexEncounterLedger AnnexEncounters {get;}=new();
    internal GrottoProgress Grotto {get;}=new();
    internal bool FernIntroComplete {get;private set;}
    internal string? FernRingOwner {get;private set;}
    internal bool HasOldRing=>collected.TryGetValue(FernChestSite,out var ring)&&ring.Quantity==1;
    internal bool CanOpenFernChest=>FernIntroComplete&&!Collected(FernChestSite)&&Count(FolieFinds.OldKey)>0;
    internal RunItem? OpenFernChest()
    {
        if(!CanOpenFernChest)return null;
        var ring=CreatePickup(new PickupRecord(FernChestSite,Guid.NewGuid(),DateTime.UtcNow));
        collected[FolieKeySite].ConsumeOne();
        collected.Add(FernChestSite,ring);
        Discover(FernChestSite,DiscoveryKind.Puzzle);
        NotifyItemsAcquired(ring.DisplayName+" ×1");
        return ring;
    }
    static bool IsPartyKey(string? key)=>key=="porteur"||key!=null&&CompanionLimits.ContainsKey(key);
    static int RingBonus(string key,string? owner)=>key==owner?FernFinds.OldRingVitalityBonus:0;
    internal int MaxVitalityFor(string key)=>Resource(key)?.MaxVitality??0;
    internal bool EquipFernRing(string key)
    {
        if(!HasOldRing||!IsPartyKey(key)||FernRingOwner==key)return false;
        RemoveForestRing(key);FernRingOwner=key;UpdateRingCaps();return true;
    }
    internal bool UnequipFernRing(string key)
    {
        if(FernRingOwner!=key||!HasOldRing)return false;
        FernRingOwner=null;UpdateRingCaps();return true;
    }
    internal void RefreshTalentResources()=>UpdateRingCaps();
    void UpdateRingCaps()
    {
        endurance.Clamp(MaxEnduranceFor("porteur"));
        var p=EffectiveStatsFor("porteur");player.ReplaceEffectiveStats(p.MaxVitality,p.Mana,player.Charge);
        foreach(var (key,resource) in companions)
        {var stat=EffectiveStatsFor(key);resource.ReplaceEffectiveStats(stat.MaxVitality,stat.Mana,resource.Charge);}
    }
    internal bool FernRuneObserved {get;private set;}
    internal bool FernPlantObserved {get;private set;}
    internal bool ObserveFernRune()
    {
        if(!FernIntroComplete||FernRuneObserved)return false;
        FernRuneObserved=true;RecordObservation("fern.rune","La gravure sous les racines");return true;
    }
    internal bool ObserveFernPlant()
    {
        if(!FernIntroComplete||FernPlantObserved)return false;
        FernPlantObserved=true;RecordObservation("fern.plant","La plante des rêves");return true;
    }
    // A completed observation pays once in the same journey ledger, never
    // using separate XP or retroactively changing a previously recorded find.
    internal const string HearthObservationId="temple.atrium.hearth-observation",PaintingObservationId="temple.gallery.painting";
    internal bool RecordObservation(string id,string title,IEnumerable<string>? present=null)
    {
        if(Experience.HasDiscovery(id))return false;
        Discover(id,DiscoveryKind.Observation,present,title:title);
        return LastGains.Count>0;
    }
    internal bool CompleteFernIntro()
    {
        if(FernIntroComplete||!Grotto.AftermathComplete||!ArtsIntroduced||!LensRockMoved)return false;
        FernIntroComplete=true;return true;
    }
    internal bool AnalyzeGrottoRunes()=>Grotto.RunesObserved&&!Grotto.RunesAnalyzed&&
        TryApplyContextualArt("thomas","read-ancient-text",()=>
        {
            if(!Grotto.Analyze())return false;
            Discover("grotto.runes",DiscoveryKind.Lore);return true;
        });
    readonly HashSet<string> analyzedEnemies=new(StringComparer.OrdinalIgnoreCase);
    internal IReadOnlyCollection<string> KnownAnalyzedEnemyKeys=>analyzedEnemies;
    internal void RememberAnalyzedEnemy(string key)
    {
        if(ArtsIntroduced&&!string.IsNullOrWhiteSpace(key)&&key.Length<=180)analyzedEnemies.Add(key);
    }
    internal void SyncPorteurAfterTutorial(int hp,int mp)=>player.SyncFromCombat(hp,0,mp,0);
    static string CombatOwner(string key)=>CharacterArts.CanonicalOwner(key) switch
    {
        "character.player.self"=>"porteur","character.mina"=>"mina","character.thomas"=>"thomas","character.mane"=>"mane",_=>""
    };
    internal VictoryRecovery PreviewVictoryRecovery(Leds.GameEngine.Application.Combats.Dtos.CombatantRuntimeDto c)
    {
        var member=Resource(CombatOwner(c.SourceDefinitionKey));
        return member==null?default:VictoryRecovery.Calculate(c.CurrentVitality,member.MaxVitality,c.Mana,member.MaxMana);
    }

    internal void SyncCombatResources(TacticalCombat battle,bool allowBeforeArts=false)
    {
        if(!ArtsIntroduced&&!allowBeforeArts)return;
        foreach(var ally in battle.Allies)
        {
            var key=CombatOwner(ally.SourceDefinitionKey);
            Resource(key)?.SyncFromCombat(ally.CurrentVitality,0,ally.Mana,0);
        }
    }
    readonly Dictionary<string,RunItem> collected=new(StringComparer.Ordinal);
    readonly PlayerRuntimeState player;
    static readonly Dictionary<string,(int Vitality,int Mana)> CompanionLimits=CampaignStarterRoster.Create()
        .Where(e=>e.Slug is "mane" or "thomas" or "mina")
        .ToDictionary(e=>e.Slug,e=>(e.Stats.MaxVitality,e.Stats.Mana),StringComparer.Ordinal);
    readonly Dictionary<string,PlayerRuntimeState> companions=new(StringComparer.Ordinal);
    PlayerRuntimeState? Resource(string key)=>key=="porteur"?player:companions.GetValueOrDefault(key);
    internal int VitalityFor(string key)=>Resource(key)?.CurrentVitality??0;
    internal int ManaFor(string key)=>Resource(key)?.Mana??0;
    internal int MaxManaFor(string key)=>Resource(key)?.MaxMana??0;
    private readonly ExplorationEndurance endurance=new();
    internal int MaxEnduranceFor(string hero)=>Math.Max(1,ExplorationEndurance.BaseCapacity+GearBonuses(hero).Endurance);
    internal double Endurance=>endurance.Current;
    internal ExplorationEndurance.Frame PlanSprint(float dt,float budget,bool moving,bool held)
        =>endurance.Plan(dt,budget,moving,held,MaxEnduranceFor("porteur"));
    internal void CompleteSprint(ExplorationEndurance.Frame frame,float walked)
        =>endurance.Complete(frame,walked,MaxEnduranceFor("porteur"));
    private double walkingRecoveryDistance;
    private static readonly string[] SoloExploration=["porteur"], PartialExploration=["porteur","mane"],
        FullExploration=["porteur","mane","thomas","mina"], NoOoluthExploration=["porteur","thomas","mina"];
    internal static IReadOnlyList<string> ExplorationParty(int phase)=>phase>=3?FullExploration:phase>=2?PartialExploration:SoloExploration;
    internal static IReadOnlyList<string> ForestExplorationParty(bool hizumiMissing)=>hizumiMissing?NoOoluthExploration:FullExploration;

    // Same physical unit as the encounter meter. Fractional walking distance
    // survives room transitions and save/load, not animation/frame boundaries.
    internal void RecoverWalking(float distanceWorld,IReadOnlyCollection<string>? activeParty=null)
    {
        if(!float.IsFinite(distanceWorld)||distanceWorld<0)throw new ArgumentOutOfRangeException(nameof(distanceWorld));
        if(distanceWorld==0)return;
        var party=activeParty??FullExploration;
        bool NeedsRecovery(PlayerRuntimeState member)=>!member.IsDefeated&&(member.CurrentVitality<member.MaxVitality||member.Mana<member.MaxMana);
        if(!party.Any(key=>Resource(key) is {} member&&NeedsRecovery(member))){walkingRecoveryDistance=0;return;}
        double total=walkingRecoveryDistance+distanceWorld;
        var units=EncounterDistance.DefaultUnits;
        int steps=(int)Math.Min(int.MaxValue,Math.Floor(total/units));
        walkingRecoveryDistance=total%units;
        if(steps<=0)return;
        foreach(var key in party.Distinct(StringComparer.Ordinal))
        {
            if(Resource(key) is not {} member||member.IsDefeated)continue;
            int hp=Math.Min(steps,member.MaxVitality-member.CurrentVitality);
            int mp=Math.Min(steps,member.MaxMana-member.Mana);
            if(hp>0)member.Heal(hp);
            if(mp>0)member.GainMana(mp);
        }
        if(!party.Any(key=>Resource(key) is {} member&&NeedsRecovery(member)))walkingRecoveryDistance=0;
    }

    internal void RestoreAtInn(IEnumerable<string> activeParty)
    {
        if(activeParty.Contains("porteur"))endurance.Fill(MaxEnduranceFor("porteur"));
        foreach(var key in activeParty.Distinct(StringComparer.Ordinal))
            if(Resource(key) is {} member)member.SyncFromCombat(member.MaxVitality,member.Guard,member.MaxMana,member.Charge);
    }
    internal int MaxMana=>player.MaxMana;
    bool TrySpendArt(string key)
    {
        var art=CharacterArts.For(key).SingleOrDefault();
        var resource=Resource(key);
        if(!ArtsIntroduced||art==null||art.ManaPerSecond||art.ExplorationManaCost<=0||resource==null||resource.IsDefeated||resource.Mana<art.ExplorationManaCost)return false;
        resource.SpendMana(art.ExplorationManaCost);return true;
    }
    // Contextual interactions validate the target before committing the
    // effect. Refused/already-resolved targets never debit the caster.
    internal bool TryApplyContextualArt(string key,string action,Func<bool> apply)
    {
        var art=CharacterArts.For(key).SingleOrDefault();
        var resource=Resource(key);
        if(!ArtsIntroduced||art==null||art.ExplorationActionKey!=action||art.ManaPerSecond||
           art.ExplorationManaCost<=0||resource==null||resource.IsDefeated||resource.Mana<art.ExplorationManaCost)return false;
        if(!apply())return false;
        return TrySpendArt(key);
    }
    internal bool LensNoteObserved {get;private set;}
    internal bool LensNoteTranslated {get;private set;}
    internal bool LensRockObserved {get;private set;}
    internal bool LensRockMoved {get;private set;}
    internal void ObserveLensNote(){if(ArtsIntroduced)LensNoteObserved=true;}
    internal void ObserveLensRock(){if(ArtsIntroduced)LensRockObserved=true;}
    internal bool ReadLensNote()=>LensNoteObserved&&!LensNoteTranslated&&TryApplyContextualArt("thomas","read-ancient-text",()=>{LensNoteTranslated=true;Discover("lens.note",DiscoveryKind.Lore);CompleteArtsQuest();return true;});
    internal bool MoveLensRock()=>LensRockObserved&&!LensRockMoved&&TryApplyContextualArt("mina","move-heavy-object",()=>{LensRockMoved=true;Discover("lens.rock",DiscoveryKind.Puzzle);CompleteArtsQuest();return true;});

    internal bool CanSoothe(string key)
    {
        var target=Resource(key);
        return ArtsIntroduced&&ManaFor("mane")>=CharacterArts.For("mane").Single().ExplorationManaCost&&Resource("mane") is {IsDefeated:false}&&target!=null&&!target.IsDefeated&&target.CurrentVitality<target.MaxVitality;
    }
    // Guided introduction demonstrates the art without draining the player's
    // resources for an action the player cannot choose to cancel.
    internal int DemonstrateSoothe(string key)
    {
        var target=Resource(key);
        if(ArtsIntroduced||target==null||target.IsDefeated)return 0;
        int before=target.CurrentVitality;target.Heal(CampaignConsumableBalance.FieldSootheHealth);return target.CurrentVitality-before;
    }
    internal int Soothe(string key)
    {
        if(!CanSoothe(key)||!TrySpendArt("mane"))return 0;
        var target=Resource(key)!;int before=target.CurrentVitality;
        target.Heal(CampaignConsumableBalance.FieldSootheHealth);return target.CurrentVitality-before;
    }
    // Scripted demonstration is a one-off story gift, not a second consumable
    // generated each time the scene is revisited.
    internal RunItem? CompleteLensLesson()
    {
        var gift=Collect(LensRedSite);IntroduceArtsFromStory();CompleteTempleSecrets();return gift;
    }

    readonly HashSet<string> companionConversations=new(StringComparer.Ordinal);
    internal bool CompanionsTutorialSeen {get;private set;}
    internal bool KnowsConversation(string key)=>companionConversations.Contains(key);
    internal bool RecordCompanionConversation(string key)=>NativeCompanionNotes.IsSource(key)&&companionConversations.Add(key);
    internal bool CompanionsTutorialPending=>KnowsConversation(NativeCompanionNotes.HearthSource)&&!CompanionsTutorialSeen;
    internal void MarkCompanionsTutorialSeen(){if(KnowsConversation(NativeCompanionNotes.HearthSource))CompanionsTutorialSeen=true;}
    internal bool ArtsIntroduced {get;private set;}
    // Called at the completion of the authored introduction scene.
    internal void IntroduceArtsFromStory(){ArtsIntroduced=true;Quests.Discover(ArtsQuest);}
    internal bool PriestessInscriptionRead {get;private set;}
    internal void ObservePriestessInscription()
    {
        if(PriestessInscriptionRead)return;
        PriestessInscriptionRead=true;
        Discover("temple.inscription",DiscoveryKind.Lore);
    }
    internal bool PriestessReceived {get;private set;}
    internal bool PriestessPending {get;private set;}
    internal bool ReceivePriestessBlessing()
    {
        if(!PriestessInscriptionRead||PriestessReceived)return false;
        PriestessReceived=PriestessPending=true;
        Discover("temple.prayer",DiscoveryKind.Puzzle);
        return true;
    }

    // Only the authored scenario combat entry calls this BEFORE initiative,
    // never an isolated developer workshop. The combat owns the charge once
    // transferred; it cannot reappear in exploration after that encounter.
    internal bool TransferPriestessBlessing(TacticalCombat battle)
    {
        if(!PriestessPending||battle.Status!=CombatStatus.Active)return false;
        var hero=battle.Allies.SingleOrDefault(a=>a.SourceDefinitionKey=="character.player.self");
        if(hero==null||!hero.GrantPriestessBlessing())return false;
        PriestessPending=false;
        return true;
    }
    static PlayerCharacterStatBlock Stats=>PlayerCharacterStatBlock.CreateCampaignPorteur();
    internal int Vitality=>player.CurrentVitality;
    internal int Mana=>player.Mana;
    internal int MaxVitality=>player.MaxVitality;
    internal IEnumerable<RunItem> Items=>collected.Values.Concat(purchasedSupplies).Where(i=>i.Quantity>0);
    internal int Count(string key)=>Items.Where(i=>i.DefinitionKey==key).Sum(i=>i.Quantity);
    internal bool Collected(string site)=>collected.ContainsKey(site);
    internal static bool IsSite(string? site)=>CampaignPickupCatalog.Find(site)!=null;
    static bool CanConsume(string site)=>CampaignPickupCatalog.Find(site)?.CanConsume==true;

    internal NativePrologueInventory(int? vitality=null,int? mana=null)
    {
        var stats=Stats;
        player=PlayerRuntimeState.Create(stats.MaxVitality,[],currentVitality:vitality??stats.MaxVitality,
            mana:mana??stats.Mana,maxMana:stats.Mana);
        if(vitality==0)player.SyncFromCombat(0,0,mana??stats.Mana,0);
        foreach(var (key,limits) in CompanionLimits)
            companions[key]=PlayerRuntimeState.Create(limits.Vitality,[],mana:limits.Mana,maxMana:limits.Mana);
    }

    static RunItem CreatePickup(PickupRecord record)
    {
        var definition=CampaignPickupCatalog.Require(record.Site);
        return CampaignItemCatalog.Restore(definition.ItemKey,record.ItemId,record.CreatedAtUtc,definition.Origin,record.Consumed);
    }

    internal RunItem? Collect(string site,IEnumerable<string>? present=null)
    {
        if(CampaignPickupCatalog.Find(site) is not {} d||d.GrantOnly||Collected(site))return null;
        if(d.Requirement switch
        {
            CampaignPickupCatalog.Gate.Arts=>!ArtsIntroduced,
            CampaignPickupCatalog.Gate.Fern=>!FernIntroComplete,
            CampaignPickupCatalog.Gate.ExplorerKit=>!ExplorerEquipmentIntroduced,
            _=>false
        })return null;
        var item=CreatePickup(new PickupRecord(site,Guid.NewGuid(),DateTime.UtcNow));
        collected.Add(site,item);
        if(d.Discovery is {} kind)Discover(site,kind,present,title:item.DisplayName);
        if(d.StartsQuest is {} quest)Quests.Discover(quest);
        if(d.CompletesArt)CompleteArtsQuest();
        NotifyItemsAcquired(item.DisplayName+" ×1");
        return item;
    }

    internal Snapshot Export()=>new(Vitality,Mana,collected.OrderBy(p=>p.Key,StringComparer.Ordinal)
        .Select(p=>new PickupRecord(p.Key,p.Value.Id.Value,p.Value.CreatedAtUtc,p.Value.Quantity==0)).ToArray(),PriestessReceived,PriestessPending,PriestessInscriptionRead,ArtsIntroduced,companionConversations.Order(StringComparer.Ordinal).ToArray(),CompanionsTutorialSeen,TemplePresented,companions.OrderBy(c=>c.Key,StringComparer.Ordinal).Select(c=>new CompanionResource(c.Key,c.Value.CurrentVitality,c.Value.Mana)).ToArray(),LensNoteObserved,LensNoteTranslated,LensRockObserved,LensRockMoved,analyzedEnemies.Order(StringComparer.OrdinalIgnoreCase).ToArray(),FolieEncounters.Export(),Grotto.Export(),FernIntroComplete,FernRuneObserved,FernPlantObserved,FernRingOwner,HotelCrystalCollected,PalaceShards,forestGear.OrderBy(g=>g.Id).ToArray(),explorerKitOwners.Order(StringComparer.Ordinal).ToArray(),ExportMerchantSupplies(),Experience.Export(),AnnexEncounters.Export(),Quests.Export(),ExportTempleRooms(),LibraryBooksRead,RelicDefeated,LensRatHealed,RelicWarningSeen,3,walkingRecoveryDistance,endurance.SaveValue(MaxEnduranceFor("porteur")),endurance.Exhausted);

    internal static bool Valid(Snapshot? snapshot)
    {
        if(snapshot is null)return true; // legacy save
        if(snapshot.BalanceVersion is not (0 or 2 or 3)||!double.IsFinite(snapshot.WalkingRecoveryDistance)||snapshot.WalkingRecoveryDistance<0||snapshot.WalkingRecoveryDistance>=EncounterDistance.DefaultUnits||snapshot.Endurance is {} stamina&&(!double.IsFinite(stamina)||stamina<0))return false;
        if(!snapshot.ArtsIntroduced&&(snapshot.Experience?.Receipts??[]).Contains("find/"+SilentPrayerId,StringComparer.Ordinal))return false;
        if(!ValidSupplyChests(snapshot)||!ValidArtsQuest(snapshot)||!ValidExpeditionRewards(snapshot)||!ValidLibraryProgress(snapshot)||!ValidRelicProgress(snapshot)||!ValidTempleExploration(snapshot)||!QuestTracking.Valid(snapshot.Quests)||!JourneyExperience.Valid(snapshot.Experience)||snapshot.PalaceShards<0||snapshot.HotelCrystalCollected&&!snapshot.ArtsIntroduced||!ValidForestGear(snapshot)||!ValidMerchantSupplies(snapshot)||!ValidResourceCaps(snapshot))return false;
        var stats=Stats;
        var conversations=snapshot.CompanionConversations??[];
        var resources=snapshot.Companions;
        var known=snapshot.AnalyzedEnemyKeys??[];
        var pickups=snapshot.Pickups??[];
        int boots=(snapshot.ForestEquipment??[]).Count(g=>g.DefinitionKey==NoOoluthEquipment.LinedBoots);
        if(boots!=(pickups.Any(p=>p?.Site==HuskSite&&p.Consumed)?1:0))return false;
        bool ringFound=pickups.Any(p=>p?.Site==FernChestSite&&!p.Consumed);
        bool keySpent=pickups.Any(p=>p?.Site==FolieKeySite&&p.Consumed);
        if(ringFound!=keySpent||pickups.Any(p=>FernSites.Contains(p?.Site))&&!snapshot.FernIntroComplete||
            snapshot.FernRingOwner!=null&&(!ringFound||!IsPartyKey(snapshot.FernRingOwner)||resources==null))return false;
        return AnnexEncounterLedger.Valid(snapshot.AnnexEncounters)&&((snapshot.AnnexEncounters??[]).All(r=>r.Key!="annexe-faille-nord")||snapshot.FernIntroComplete)&&((!snapshot.FernRuneObserved&&!snapshot.FernPlantObserved)||snapshot.FernIntroComplete)&&(!snapshot.FernIntroComplete||snapshot.Grotto is {AftermathComplete:true}&&snapshot.ArtsIntroduced&&snapshot.LensRockMoved)&&GrottoProgress.Valid(snapshot.Grotto)&&(snapshot.Grotto==null||snapshot.ArtsIntroduced&&snapshot.LensRockMoved)&&FolieEncounterMeter.Valid(snapshot.FolieEncounter)&&(snapshot.FolieEncounter==null||snapshot.ArtsIntroduced&&snapshot.LensRockMoved)&&
            (known.Length==0||snapshot.ArtsIntroduced)&&known.All(k=>!string.IsNullOrWhiteSpace(k)&&k.Length<=180)&&known.Distinct(StringComparer.OrdinalIgnoreCase).Count()==known.Length&&
            (resources==null||resources.Length==CompanionLimits.Count&&resources.Where(r=>r!=null).Select(r=>r.Key).Distinct().Count()==resources.Length&&resources.All(r=>r!=null&&r.Key!=null&&CompanionLimits.TryGetValue(r.Key,out var limits)&&r.Vitality>=0&&r.Mana>=0))&&
            snapshot.Pickups!=null&&(!snapshot.Pickups.Any(p=>p?.Site==LensRedSite||LensHiddenSites.Contains(p?.Site))||snapshot.ArtsIntroduced)&&
            (!snapshot.LensNoteObserved&&!snapshot.LensNoteTranslated&&!snapshot.LensRockObserved&&!snapshot.LensRockMoved||snapshot.ArtsIntroduced)&&
            (!snapshot.LensNoteTranslated||snapshot.LensNoteObserved)&&(!snapshot.LensRockMoved||snapshot.LensRockObserved)&&conversations.All(NativeCompanionNotes.IsSource)&&conversations.Distinct(StringComparer.Ordinal).Count()==conversations.Length&&
            (!snapshot.CompanionsTutorialSeen||conversations.Contains(NativeCompanionNotes.HearthSource))&&
            (!snapshot.PriestessPending||snapshot.PriestessReceived)&&(!snapshot.PriestessReceived||snapshot.PriestessInscriptionRead)&&snapshot.Vitality>=0&&snapshot.Mana>=0&&
            snapshot.Pickups!=null&&snapshot.Pickups.Length<=PickupSiteLimit&&snapshot.Pickups.All(p=>p!=null&&IsSite(p.Site)&&p.ItemId!=Guid.Empty&&
                (!p.Consumed||CanConsume(p.Site)))&&
            AlexRewardSites.All(site=>snapshot.Pickups.Any(p=>p.Site==site)==snapshot.Pickups.Any(p=>p.Site==PencilSite&&p.Consumed))&&
            snapshot.Pickups.Select(p=>p.Site).Distinct(StringComparer.Ordinal).Count()==snapshot.Pickups.Length&&
            snapshot.Pickups.Select(p=>p.ItemId).Distinct().Count()==snapshot.Pickups.Length;
    }

    internal static NativePrologueInventory Restore(Snapshot? snapshot)
    {
        if(!Valid(snapshot))throw new InvalidDataException("Inventaire du prologue incompatible.");
        var inventory=new NativePrologueInventory();
        inventory.Experience=JourneyExperience.Restore(snapshot?.Experience);
        inventory.Quests=QuestTracking.Restore(snapshot?.Quests);
        inventory.templeRooms.UnionWith(snapshot?.TempleRooms??[]);
        inventory.LibraryBooksRead=snapshot?.LibraryBooks??-1;
        inventory.RelicDefeated=snapshot?.RelicDefeated??false;
        inventory.RelicWarningSeen=snapshot?.RelicWarningSeen??false;
        inventory.ArtsIntroduced=snapshot?.ArtsIntroduced??false;
        inventory.HotelCrystalCollected=snapshot?.HotelCrystalCollected??false;
        if(snapshot is {PalaceShards:>0})inventory.wallet.AwardCurrency(snapshot.PalaceShards);
        inventory.analyzedEnemies.UnionWith(snapshot?.AnalyzedEnemyKeys??[]);
        inventory.FolieEncounters.Restore(snapshot?.FolieEncounter);
        inventory.walkingRecoveryDistance=snapshot?.WalkingRecoveryDistance??0;
        inventory.AnnexEncounters.Restore(snapshot?.AnnexEncounters);
        inventory.Grotto.Restore(snapshot?.Grotto);
        inventory.FernIntroComplete=snapshot?.FernIntroComplete??false;
        inventory.FernRuneObserved=snapshot?.FernRuneObserved??false;
        inventory.FernPlantObserved=snapshot?.FernPlantObserved??false;
        inventory.FernRingOwner=snapshot?.FernRingOwner;
        inventory.forestGear.AddRange(snapshot?.ForestEquipment??[]);
        inventory.explorerKitOwners.UnionWith(snapshot?.ExplorerKitOwners??[]);
        foreach(var r in snapshot?.Companions??[])
        {
            var limit=inventory.EffectiveStatsFor(r.Key);
            var resources=MigrateResources(snapshot!,r.Key,r.Vitality,r.Mana,limit);
            inventory.companions[r.Key]=PlayerRuntimeState.Create(limit.MaxVitality,[],currentVitality:resources.HP,mana:resources.MP,maxMana:limit.Mana);
            if(resources.HP==0)inventory.companions[r.Key].SyncFromCombat(0,0,resources.MP,0);
        }
        inventory.TemplePresented=snapshot?.TemplePresented??false;
        inventory.LensNoteObserved=snapshot?.LensNoteObserved??false;
        inventory.LensNoteTranslated=snapshot?.LensNoteTranslated??false;
        inventory.LensRockObserved=snapshot?.LensRockObserved??false;
        inventory.LensRockMoved=snapshot?.LensRockMoved??false;
        inventory.LensRatHealed=snapshot?.LensRatHealed??false;
        inventory.companionConversations.UnionWith(snapshot?.CompanionConversations??[]);
        inventory.CompanionsTutorialSeen=snapshot?.CompanionsTutorialSeen??false;
        inventory.PriestessInscriptionRead=snapshot?.PriestessInscriptionRead??false;
        inventory.PriestessReceived=snapshot?.PriestessReceived??false;
        inventory.PriestessPending=snapshot?.PriestessPending??false;
        foreach(var record in snapshot?.Pickups??[])inventory.collected.Add(record.Site,CreatePickup(record));
        inventory.purchasedSupplies.AddRange((snapshot?.MerchantSupplies??[]).Select(CreateMerchantSupply));
        inventory.UpdateRingCaps();
        inventory.endurance.Restore(snapshot?.Endurance,snapshot?.EnduranceExhausted??false,inventory.MaxEnduranceFor("porteur"));
        if(snapshot!=null){var resources=MigrateResources(snapshot,"porteur",snapshot.Vitality,snapshot.Mana,inventory.EffectiveStatsFor("porteur"));inventory.player.SyncFromCombat(resources.HP,0,resources.MP,0);}
        return inventory;
    }

    static CompanionResource[] DefaultCompanions()=>CompanionLimits.Select(p=>new CompanionResource(p.Key,p.Value.Vitality,p.Value.Mana)).ToArray();
    internal static bool Equivalent(Snapshot? a,Snapshot? b)
    {
        if(a is null||b is null)return a is null&&b is null;
        if(a.BalanceVersion!=b.BalanceVersion)
        {
            if(!Valid(a)||!Valid(b))return false;
            if(a.BalanceVersion<3)a=Restore(a).Export();
            if(b.BalanceVersion<3)b=Restore(b).Export();
        }
        return EquivalentSameScale(a,b);
    }

    private static bool EquivalentSameScale(Snapshot a,Snapshot b)=>
        a.Endurance==b.Endurance&&a.EnduranceExhausted==b.EnduranceExhausted&&a.WalkingRecoveryDistance==b.WalkingRecoveryDistance&&a.LensRatHealed==b.LensRatHealed&&a.RelicWarningSeen==b.RelicWarningSeen&&a.RelicDefeated==b.RelicDefeated&&a.LibraryBooks==b.LibraryBooks&&(a.TempleRooms??[]).ToHashSet(StringComparer.Ordinal).SetEquals(b.TempleRooms??[])&&QuestTracking.Equivalent(a.Quests,b.Quests)&&JourneyExperience.Equivalent(a.Experience,b.Experience)&&AnnexEncounterLedger.Equivalent(a.AnnexEncounters,b.AnnexEncounters)&&
        (a.MerchantSupplies??[]).OrderBy(g=>g.ItemId).SequenceEqual((b.MerchantSupplies??[]).OrderBy(g=>g.ItemId))&&
        (a.ForestEquipment??[]).OrderBy(g=>g.Id).SequenceEqual((b.ForestEquipment??[]).OrderBy(g=>g.Id))&&(a.ExplorerKitOwners??[]).ToHashSet(StringComparer.Ordinal).SetEquals(b.ExplorerKitOwners??[])&&a.HotelCrystalCollected==b.HotelCrystalCollected&&a.PalaceShards==b.PalaceShards&&a.FernRingOwner==b.FernRingOwner&&a.FernRuneObserved==b.FernRuneObserved&&a.FernPlantObserved==b.FernPlantObserved&&a.FernIntroComplete==b.FernIntroComplete&&a.Grotto==b.Grotto&&a.FolieEncounter==b.FolieEncounter&&(a.AnalyzedEnemyKeys??[]).ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(b.AnalyzedEnemyKeys??[])&&a.LensNoteObserved==b.LensNoteObserved&&a.LensNoteTranslated==b.LensNoteTranslated&&a.LensRockObserved==b.LensRockObserved&&a.LensRockMoved==b.LensRockMoved&&a.TemplePresented==b.TemplePresented&&a.Vitality==b.Vitality&&a.Mana==b.Mana&&a.ArtsIntroduced==b.ArtsIntroduced&&a.PriestessInscriptionRead==b.PriestessInscriptionRead&&a.PriestessReceived==b.PriestessReceived&&a.PriestessPending==b.PriestessPending&&a.Pickups.SequenceEqual(b.Pickups)&&a.CompanionsTutorialSeen==b.CompanionsTutorialSeen&&
        (a.Companions??DefaultCompanions()).OrderBy(x=>x.Key,StringComparer.Ordinal).SequenceEqual((b.Companions??DefaultCompanions()).OrderBy(x=>x.Key,StringComparer.Ordinal))&&
        (a.CompanionConversations??[]).Order(StringComparer.Ordinal).SequenceEqual((b.CompanionConversations??[]).Order(StringComparer.Ordinal));
}
