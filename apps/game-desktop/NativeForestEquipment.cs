using Leds.Catalog.Domain.Items;
using Leds.Catalog.Domain.Npcs;
using Leds.Player.Domain.Players;

internal sealed partial class NativePrologueInventory
{
    internal sealed record ForestGear(Guid Id,string DefinitionKey,string? EquippedBy=null);
    readonly List<ForestGear> forestGear=[];
    readonly HashSet<string> explorerKitOwners=new(StringComparer.Ordinal);
    internal IReadOnlyList<ForestGear> ForestGearItems=>forestGear.AsReadOnly();
    internal bool ExplorerEquipmentIntroduced=>explorerKitOwners.Count>0||forestGear.Any(g=>NoOoluthEquipment.Find(g.DefinitionKey)?.PrologueStarter==false);
    internal bool PrologueEquipmentGranted=>forestGear.Any(g=>NoOoluthEquipment.Find(g.DefinitionKey)?.PrologueStarter==true);
    internal bool EquipmentAvailable=>PrologueEquipmentGranted||ExplorerEquipmentIntroduced;
    internal bool HasForestEquipment(string hero)=>forestGear.Any(g=>g.EquippedBy==hero)||FernRingOwner==hero;
    internal ForestGear? EquippedForest(string hero,ForestSlot slot)=>forestGear.SingleOrDefault(g=>g.EquippedBy==hero&&NoOoluthEquipment.Find(g.DefinitionKey)?.Slot==slot);
    internal ForestBonuses GearBonuses(string hero)=>Bonuses(forestGear,hero,FernRingOwner);
    static ForestBonuses Bonuses(IEnumerable<ForestGear> gear,string hero,string? legacyOwner)
    {
        var bonus=new ForestBonuses(Pv:RingBonus(hero,legacyOwner));
        foreach(var g in gear.Where(g=>g.EquippedBy==hero))
            if(NoOoluthEquipment.Find(g.DefinitionKey) is {} def)bonus+=def.Bonuses;
        return bonus;
    }
    static PlayerCharacterStatBlock BaseStatsFor(string hero)
    {
        if(hero=="porteur")return Stats;
        var c=CampaignStarterRoster.Create().Single(e=>e.Slug==hero).Stats;
        return PlayerCharacterStatBlock.Create(c.MaxVitality,c.AttackPower,c.Defense,c.StartingGuard,c.Speed,c.Initiative,
            c.Focus,c.Mana,c.Charge,c.MagicAttack,c.MagicDefense);
    }
    internal PlayerCharacterStatBlock EffectiveStatsFor(string hero)
        =>WithBonuses(hero,GearBonuses(hero));
    static PlayerCharacterStatBlock WithBonuses(string hero,ForestBonuses b)
    {
        var s=BaseStatsFor(hero);
        return PlayerCharacterStatBlock.Create(s.MaxVitality+b.Pv,s.AttackPower+b.Attack,s.Defense+b.Defense,
            s.StartingGuard+b.Guard,s.Speed+b.Speed,s.Initiative,s.Focus+b.Focus,s.Mana+b.Pm,s.Charge,
            s.MagicAttack+b.MagicAttack,s.MagicDefense+b.MagicDefense,s.Movement);
    }
    // Home equipment is independent of the later No'Ooluth narrative gift.
    // Grant four distinct sets once, silently: future recruits wear their own
    // pieces and existing equipped quest rewards are never displaced.
    internal bool GrantPrologueKit()
    {
        bool changed=false;
        if(!PrologueEquipmentGranted)
        {
            foreach(var hero in Expedition)
            foreach(var item in NoOoluthEquipment.PrologueKit())
                GrantProloguePiece(hero,item);
            changed=true;
        }
        // Legacy kits have their clothes but no weapon. Existing weapons stay
        // equipped and a starter weapon left in the bag still counts as owned.
        foreach(var hero in Expedition)
            if(NoOoluthEquipment.PrologueWeapon(hero) is {} weapon&&forestGear.All(g=>g.DefinitionKey!=weapon.Key))
            {
                GrantProloguePiece(hero,weapon);
                changed=true;
            }
        if(changed)UpdateRingCaps();
        return changed;
    }
    void GrantProloguePiece(string hero,ForestEquipmentDefinition item)
    {
        bool empty=EquippedForest(hero,item.Slot)==null&&(item.Slot!=ForestSlot.Ring||FernRingOwner!=hero);
        forestGear.Add(new(Guid.NewGuid(),item.Key,empty?hero:null));
    }
    // Called at the narrative freedom milestone, and idempotent on reload.
    // Later reunion grants only the still-missing hero's starter kit.
    internal bool GrantExplorerKit(IEnumerable<string> heroes,bool silent=false)
    {
        if(!ArtsIntroduced)return false;
        bool changed=false;
        foreach(var hero in heroes.Where(IsPartyKey).Distinct(StringComparer.Ordinal))
        {
            if(!explorerKitOwners.Add(hero))continue;
            foreach(var d in NoOoluthEquipment.ExplorerKit(hero))
            {
                bool empty=EquippedForest(hero,d.Slot)==null&&(d.Slot!=ForestSlot.Ring||FernRingOwner!=hero);
                forestGear.Add(new(Guid.NewGuid(),d.Key,empty?hero:null));
            }
            changed=true;
        }
        if(changed){UpdateRingCaps();if(!silent)NotifyItemsAcquired("Équipement d’explorateur");}
        return changed;
    }
    // Authored reward or future validated merchant transaction. No arbitrary
    // prices or free merchant purchase path is exposed to the player.
    internal ForestGear GrantForestReward(string definition)
    {
        if(!ExplorerEquipmentIntroduced||definition is NoOoluthEquipment.SeasonedCape or NoOoluthEquipment.EmperorTrinket||NoOoluthEquipment.Find(definition) is not {Starter:false,PrologueStarter:false})
            throw new InvalidOperationException("Récompense d’équipement non autorisée.");
        var gear=new ForestGear(Guid.NewGuid(),definition);forestGear.Add(gear);NotifyItemsAcquired(NoOoluthEquipment.Find(definition)!.Name+" ×1");return gear;
    }
    internal bool EquipForest(Guid id,string hero)
    {
        if(!IsPartyKey(hero))return false;
        int i=forestGear.FindIndex(g=>g.Id==id);
        if(i<0||NoOoluthEquipment.Find(forestGear[i].DefinitionKey) is not {} d||!d.Fits(hero)||(!ArtsIntroduced&&!d.PrologueStarter)||forestGear[i].EquippedBy==hero)return false;
        // An instance can only have one owner. Displaced gear remains owned.
        for(int j=0;j<forestGear.Count;j++)
            if(j!=i&&forestGear[j].EquippedBy==hero&&NoOoluthEquipment.Find(forestGear[j].DefinitionKey)?.Slot==d.Slot)
                forestGear[j]=forestGear[j] with{EquippedBy=null};
        if(d.Slot==ForestSlot.Ring&&FernRingOwner==hero)FernRingOwner=null;
        forestGear[i]=forestGear[i] with{EquippedBy=hero};UpdateRingCaps();return true;
    }
    internal bool UnequipForest(Guid id,string hero)
    {
        int i=forestGear.FindIndex(g=>g.Id==id&&g.EquippedBy==hero);
        if(i<0)return false;forestGear[i]=forestGear[i] with{EquippedBy=null};UpdateRingCaps();return true;
    }
    void RemoveForestRing(string hero)
    {
        int i=forestGear.FindIndex(g=>g.EquippedBy==hero&&NoOoluthEquipment.Find(g.DefinitionKey)?.Slot==ForestSlot.Ring);
        if(i>=0)forestGear[i]=forestGear[i] with{EquippedBy=null};
    }
    static bool ValidForestGear(Snapshot s)
    {
        var gear=s.ForestEquipment??[];var granted=s.ExplorerKitOwners??[];
        if(gear.Length==0)return granted.Length==0;
        if(granted.Length>4||gear.Length>2000||granted.Any(g=>!IsPartyKey(g))||
           granted.Distinct(StringComparer.Ordinal).Count()!=granted.Length)return false;
        if(gear.Any(g=>g==null||g.Id==Guid.Empty||NoOoluthEquipment.Find(g.DefinitionKey)==null||
           (g.EquippedBy!=null&&(!IsPartyKey(g.EquippedBy)||!NoOoluthEquipment.Find(g.DefinitionKey)!.Fits(g.EquippedBy)))))return false;
        if(!s.ArtsIntroduced&&(granted.Length!=0||gear.Any(g=>!NoOoluthEquipment.Find(g.DefinitionKey)!.PrologueStarter)))return false;
        var home=gear.Where(g=>NoOoluthEquipment.Find(g.DefinitionKey) is {PrologueStarter:true,Owner:null}).GroupBy(g=>g.DefinitionKey)
            .ToDictionary(g=>g.Key,g=>g.Count(),StringComparer.Ordinal);
        var weapons=gear.Where(g=>NoOoluthEquipment.Find(g.DefinitionKey) is {PrologueStarter:true,Slot:ForestSlot.MainWeapon})
            .GroupBy(g=>g.DefinitionKey).ToDictionary(g=>g.Key,g=>g.Count(),StringComparer.Ordinal);
        if(home.Count!=0&&(home.Count!=NoOoluthEquipment.PrologueKit().Count()||
            NoOoluthEquipment.PrologueKit().Any(d=>home.GetValueOrDefault(d.Key)!=Expedition.Length)))return false;
        // An older full kit has no weapons; current snapshots have exactly one per hero.
        if(weapons.Count!=0&&(home.Count==0||weapons.Count!=Expedition.Length||Expedition.Any(hero=>
            NoOoluthEquipment.PrologueWeapon(hero) is not {} weapon||weapons.GetValueOrDefault(weapon.Key)!=1)))return false;
        if(gear.Select(g=>g.Id).Distinct().Count()!=gear.Length||gear.Any(g=>(s.Pickups??[]).Any(p=>p?.ItemId==g.Id)))return false;
        if(gear.Where(g=>g.EquippedBy!=null).GroupBy(g=>(g.EquippedBy,NoOoluthEquipment.Find(g.DefinitionKey)!.Slot)).Any(g=>g.Count()>1))return false;
        if(s.FernRingOwner!=null&&gear.Any(g=>g.EquippedBy==s.FernRingOwner&&NoOoluthEquipment.Find(g.DefinitionKey)!.Slot==ForestSlot.Ring))return false;
        var required=granted.SelectMany(NoOoluthEquipment.ExplorerKit).GroupBy(d=>d.Key).ToDictionary(g=>g.Key,g=>g.Count(),StringComparer.Ordinal);
        var actual=gear.Where(g=>NoOoluthEquipment.Find(g.DefinitionKey)!.Starter).GroupBy(g=>g.DefinitionKey).ToDictionary(g=>g.Key,g=>g.Count(),StringComparer.Ordinal);
        return required.Count==actual.Count&&required.All(p=>actual.GetValueOrDefault(p.Key)==p.Value);
    }
    static bool ValidResourceCaps(Snapshot s)
    {
        bool Fits(string hero,int hp,int mp)
        {
            var b=Bonuses(s.ForestEquipment??[],hero,s.FernRingOwner);
            var stat=BaseStatsFor(hero);
            return hp>=0&&mp>=0&&hp<=stat.MaxVitality+b.Pv&&mp<=stat.Mana+b.Pm;
        }
        return Fits("porteur",s.Vitality,s.Mana)&&(s.Companions==null||
            s.Companions.All(c=>c!=null&&IsPartyKey(c.Key)&&c.Key!="porteur"&&Fits(c.Key,c.Vitality,c.Mana)));
    }
}
