using Leds.Catalog.Domain.Items;
using Leds.GameEngine.Domain.Runs;
using Leds.Player.Domain.Players;

internal sealed partial class NativePrologueInventory
{
    internal sealed record Wearable(ForestEquipmentDefinition Definition,Guid? Id,string? Owner)
    {
        internal string Key=>Definition.Key;
        internal ForestSlot Slot=>Definition.Slot;
    }
    // A view of the legacy ring, never a new saved item or merchant definition.
    static readonly ForestEquipmentDefinition LegacyRing=new(FernFinds.OldRingKey,
        CampaignItemCatalog.Create(FernFinds.OldRingKey).DisplayName,ForestSlot.Ring,new(Pv:FernFinds.OldRingVitalityBonus),false,Tier:ForestEquipmentTier.Temple);
    internal IEnumerable<Wearable> Wardrobe()
    {
        foreach(var g in forestGear)yield return new(NoOoluthEquipment.Find(g.DefinitionKey)!,g.Id,g.EquippedBy);
        if(HasOldRing)yield return new(LegacyRing,null,FernRingOwner);
    }
    internal Wearable? Worn(string hero,ForestSlot slot)=>Wardrobe().FirstOrDefault(w=>w.Owner==hero&&w.Slot==slot);

    internal bool ChangeGear(Wearable piece,string hero)
    {
        // Recheck identity and owner after a confirmation window.
        if(!Wardrobe().Contains(piece)||!piece.Definition.Fits(hero))return false;
        if(piece.Id is not {} id)return piece.Owner==hero?UnequipFernRing(hero):EquipFernRing(hero);
        return piece.Owner==hero?UnequipForest(id,hero):EquipForest(id,hero);
    }

    internal sealed record StatChange(string Name,int Before,int After);
    internal sealed record Fitting(string? Replaces,StatChange[] Changes,int LostHp,int LostMp,string? Special)
    {
        internal bool Clips=>LostHp>0||LostMp>0;
    }

    internal Fitting CompareGear(string hero,ForestSlot slot,ForestEquipmentDefinition? candidate)
    {
        if(!IsPartyKey(hero)||candidate!=null&&(candidate.Slot!=slot||!candidate.Fits(hero)))
            throw new ArgumentException("Pièce ou personnage incompatible.");
        var previous=Worn(hero,slot)?.Definition;
        var keep=forestGear.Where(g=>g.EquippedBy!=hero||NoOoluthEquipment.Find(g.DefinitionKey)?.Slot!=slot);
        var bonus=Bonuses(keep,hero,slot==ForestSlot.Ring?null:FernRingOwner)+(candidate?.Bonuses??default);
        var now=EffectiveStatsFor(hero);
        var next=WithBonuses(hero,bonus);
        var delta=new List<StatChange>();
        void Add(string name,int a,int b){if(a!=b)delta.Add(new(name,a,b));}
        Add("PV maximum",now.MaxVitality,next.MaxVitality);
        Add("PM maximum",now.Mana,next.Mana);
        Add("Attaque",now.AttackPower,next.AttackPower);
        Add("Défense",now.Defense,next.Defense);
        Add("Attaque magique",now.MagicAttack,next.MagicAttack);
        Add("Défense magique",now.MagicDefense,next.MagicDefense);
        Add("Vitesse",now.Speed,next.Speed);
        Add("Focus",now.Focus,next.Focus);
        Add("Garde",now.StartingGuard,next.StartingGuard);
        Add("Esquive",GearBonuses(hero).Evasion,bonus.Evasion);
        Add("Endurance",MaxEnduranceFor(hero),Math.Max(1,ExplorationEndurance.BaseCapacity+bonus.Endurance));
        var special=previous?.Key==NoOoluthEquipment.EmperorTrinket&&candidate?.Key!=previous.Key
            ?"Effet perdu · "+previous.EffectLabel:null;
        return new(previous?.Name,delta.ToArray(),Math.Max(0,VitalityFor(hero)-next.MaxVitality),
            Math.Max(0,ManaFor(hero)-next.Mana),special);
    }
}
