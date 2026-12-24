using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.Player.Domain.Players;

// The prologue's local checkpoint preserves actual item instances and player resources.
// Palace campaign rewards remain outside this small scripted path.
internal sealed class NativePrologueInventory
{
    internal const string TrinketKey="item.intro.camp-trinket";
    internal const string PencilKey="item.intro.alex-pencil", PencilSite="temple-crayon-alex", BlueSite="temple-pierre-bleue";
    internal static readonly string[] AlexRewardSites=["basile-reward-herb-1","basile-reward-herb-2","basile-reward-red"];
    internal bool TemplePresented {get;private set;}
    internal void MarkTemplePresented()=>TemplePresented=true;
    internal bool HasAlexPencil=>collected.TryGetValue(PencilSite,out var pencil)&&pencil.Quantity>0;
    internal bool AlexPencilReturned=>Collected(PencilSite)&&!HasAlexPencil;
    internal bool ReturnAlexPencil()
    {
        if(!HasAlexPencil||AlexRewardSites.Any(Collected))return false;
        // Construct the complete gift before committing its unique transaction.
        var rewards=AlexRewardSites.Select(site=>(site,item:CreatePickup(new(site,Guid.NewGuid(),DateTime.UtcNow)))).ToArray();
        collected[PencilSite].ConsumeOne();
        foreach(var gift in rewards)collected.Add(gift.site,gift.item);
        return true;
    }
    internal void MarkCombatItemsConsumed(IEnumerable<Guid> ids)
    {
        var consumed=ids.ToHashSet();
        foreach(var item in Items.Where(i=>i.IsUsableInCombat&&consumed.Contains(i.Id.Value)).ToArray())item.ConsumeOne();
    }
    internal static readonly string[] CrystalSites=["cristal-tente","cristal-sentier"];
    internal static readonly string[] HerbSites=["herbe-ouest","herbe-sud","herbe-est"];
    internal sealed record PickupRecord(string Site,Guid ItemId,DateTime CreatedAtUtc,bool Consumed=false);
    internal sealed record Snapshot(int Vitality,int Mana,PickupRecord[] Pickups,bool PriestessReceived=false,bool PriestessPending=false,bool PriestessInscriptionRead=false,bool ArtsIntroduced=false,string[]? CompanionConversations=null,bool CompanionsTutorialSeen=false,bool TemplePresented=false);
    readonly Dictionary<string,RunItem> collected=new(StringComparer.Ordinal);
    readonly PlayerRuntimeState player;
    readonly HashSet<string> companionConversations=new(StringComparer.Ordinal);
    internal bool CompanionsTutorialSeen {get;private set;}
    internal bool KnowsConversation(string key)=>companionConversations.Contains(key);
    internal bool RecordCompanionConversation(string key)=>NativeCompanionNotes.IsSource(key)&&companionConversations.Add(key);
    internal bool CompanionsTutorialPending=>KnowsConversation(NativeCompanionNotes.HearthSource)&&!CompanionsTutorialSeen;
    internal void MarkCompanionsTutorialSeen(){if(KnowsConversation(NativeCompanionNotes.HearthSource))CompanionsTutorialSeen=true;}
    internal bool ArtsIntroduced {get;private set;}
    // For the future approved introduction scene only; no current narrative calls this.
    internal void IntroduceArtsFromStory()=>ArtsIntroduced=true;
    internal bool PriestessInscriptionRead {get;private set;}
    internal void ObservePriestessInscription()=>PriestessInscriptionRead=true;
    internal bool PriestessReceived {get;private set;}
    internal bool PriestessPending {get;private set;}
    internal bool ReceivePriestessBlessing()
    {
        if(!PriestessInscriptionRead||PriestessReceived)return false;
        PriestessReceived=PriestessPending=true;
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
    static PlayerCharacterStatBlock Stats=>PlayerCharacterStatBlock.CreateDefaultPorteur();
    internal int Vitality=>player.CurrentVitality;
    internal int Mana=>player.Mana;
    internal int MaxVitality=>player.MaxVitality;
    internal IEnumerable<RunItem> Items=>collected.Values.Where(i=>i.Quantity>0);
    internal int Count(string key)=>Items.Where(i=>i.DefinitionKey==key).Sum(i=>i.Quantity);
    internal bool Collected(string site)=>collected.ContainsKey(site);
    internal static bool IsSite(string? site)=>CrystalSites.Contains(site)||HerbSites.Contains(site)||site is PencilSite or BlueSite||AlexRewardSites.Contains(site);
    static bool IsHerb(string site)=>HerbSites.Contains(site)||site==AlexRewardSites[0]||site==AlexRewardSites[1];
    static bool CanConsume(string site)=>IsHerb(site)||site is PencilSite or BlueSite||site==AlexRewardSites[2];

    internal NativePrologueInventory(int? vitality=null,int? mana=null)
    {
        var stats=Stats;
        player=PlayerRuntimeState.Create(stats.MaxVitality,[],currentVitality:vitality??stats.MaxVitality,
            mana:mana??stats.Mana,maxMana:stats.Mana);
    }

    static RunItem Definition(string site)=>IsHerb(site)?ClearingEncounter.CreateHerb():
        site==PencilSite?RunItem.Create(PencilKey,"Crayon","Un crayon de bois usé, oublié au milieu des fouilles.",RunItemType.Consumable,RunItemRarity.Common,1,RunItemEffectType.None,0,isUsableInCombat:false,isUsableOutsideCombat:false):
        site==BlueSite?EngravedStones.CreateBlue():site==AlexRewardSites[2]?EngravedStones.CreateRed():
        RunItem.Create(TrinketKey,"Babiole du camp","Un petit objet trouvé dans le camp.",RunItemType.Passive,
            RunItemRarity.Common,1,RunItemEffectType.None,0,isUsableInCombat:false,isUsableOutsideCombat:false);

    static RunItem CreatePickup(PickupRecord record)
    {
        var definition=Definition(record.Site);
        var item=RunItem.Rehydrate(new(record.ItemId),definition.DefinitionKey,definition.DisplayName,
            definition.Description,definition.Type,definition.Rarity,1,definition.EffectType,definition.EffectAmount,
            record.CreatedAtUtc,maxStack:definition.MaxStack,isUsableInCombat:definition.IsUsableInCombat,isUsableOutsideCombat:definition.IsUsableOutsideCombat,
            tacticalRange:definition.TacticalRange,origin:AlexRewardSites.Contains(record.Site)
                ?new RunItemOrigin(RunItemOriginKind.Gift,"Camp des fouilles","Maître d’œuvre Basile")
                :new RunItemOrigin(RunItemOriginKind.Exploration,record.Site is PencilSite or BlueSite?"Vestibule du temple":"Camp des fouilles"));
        if(record.Consumed)item.ConsumeOne();
        return item;
    }

    internal RunItem? Collect(string site)
    {
        if(!IsSite(site)||AlexRewardSites.Contains(site)||Collected(site))return null;
        var item=CreatePickup(new PickupRecord(site,Guid.NewGuid(),DateTime.UtcNow));
        collected.Add(site,item);return item;
    }

    internal bool CanUseHerb=>Vitality<MaxVitality&&Items.Any(i=>i.DefinitionKey==ClearingEncounter.HerbKey&&i.IsUsableOutsideCombat);
    internal int UseHerb()
    {
        if(!CanUseHerb)return 0;
        var item=Items.First(i=>i.DefinitionKey==ClearingEncounter.HerbKey&&i.IsUsableOutsideCombat);
        int before=Vitality;
        player.Heal(item.EffectAmount);item.ConsumeOne();
        return Vitality-before;
    }

    internal Snapshot Export()=>new(Vitality,Mana,collected.OrderBy(p=>p.Key,StringComparer.Ordinal)
        .Select(p=>new PickupRecord(p.Key,p.Value.Id.Value,p.Value.CreatedAtUtc,p.Value.Quantity==0)).ToArray(),PriestessReceived,PriestessPending,PriestessInscriptionRead,ArtsIntroduced,companionConversations.Order(StringComparer.Ordinal).ToArray(),CompanionsTutorialSeen,TemplePresented);

    internal static bool Valid(Snapshot? snapshot)
    {
        if(snapshot is null)return true; // legacy save
        var stats=Stats;
        var conversations=snapshot.CompanionConversations??[];
        return conversations.All(NativeCompanionNotes.IsSource)&&conversations.Distinct(StringComparer.Ordinal).Count()==conversations.Length&&
            (!snapshot.CompanionsTutorialSeen||conversations.Contains(NativeCompanionNotes.HearthSource))&&
            (!snapshot.PriestessPending||snapshot.PriestessReceived)&&(!snapshot.PriestessReceived||snapshot.PriestessInscriptionRead)&&snapshot.Vitality>0&&snapshot.Vitality<=stats.MaxVitality&&snapshot.Mana>=0&&snapshot.Mana<=stats.Mana&&
            snapshot.Pickups is {Length:<=10}&&snapshot.Pickups.All(p=>p!=null&&IsSite(p.Site)&&p.ItemId!=Guid.Empty&&
                (!p.Consumed||CanConsume(p.Site)))&&
            AlexRewardSites.All(site=>snapshot.Pickups.Any(p=>p.Site==site)==snapshot.Pickups.Any(p=>p.Site==PencilSite&&p.Consumed))&&
            snapshot.Pickups.Select(p=>p.Site).Distinct(StringComparer.Ordinal).Count()==snapshot.Pickups.Length&&
            snapshot.Pickups.Select(p=>p.ItemId).Distinct().Count()==snapshot.Pickups.Length;
    }

    internal static NativePrologueInventory Restore(Snapshot? snapshot)
    {
        if(!Valid(snapshot))throw new InvalidDataException("Inventaire du prologue incompatible.");
        var inventory=new NativePrologueInventory(snapshot?.Vitality,snapshot?.Mana);
        inventory.ArtsIntroduced=snapshot?.ArtsIntroduced??false;
        inventory.TemplePresented=snapshot?.TemplePresented??false;
        inventory.companionConversations.UnionWith(snapshot?.CompanionConversations??[]);
        inventory.CompanionsTutorialSeen=snapshot?.CompanionsTutorialSeen??false;
        inventory.PriestessInscriptionRead=snapshot?.PriestessInscriptionRead??false;
        inventory.PriestessReceived=snapshot?.PriestessReceived??false;
        inventory.PriestessPending=snapshot?.PriestessPending??false;
        foreach(var record in snapshot?.Pickups??[])inventory.collected.Add(record.Site,CreatePickup(record));
        return inventory;
    }

    internal static bool Equivalent(Snapshot? a,Snapshot? b)=>a is null||b is null?a is null&&b is null:
        a.TemplePresented==b.TemplePresented&&a.Vitality==b.Vitality&&a.Mana==b.Mana&&a.ArtsIntroduced==b.ArtsIntroduced&&a.PriestessInscriptionRead==b.PriestessInscriptionRead&&a.PriestessReceived==b.PriestessReceived&&a.PriestessPending==b.PriestessPending&&a.Pickups.SequenceEqual(b.Pickups)&&a.CompanionsTutorialSeen==b.CompanionsTutorialSeen&&
        (a.CompanionConversations??[]).Order(StringComparer.Ordinal).SequenceEqual((b.CompanionConversations??[]).Order(StringComparer.Ordinal));
}
