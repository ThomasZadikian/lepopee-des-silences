namespace Leds.Catalog.Domain.Items;

/// <summary>Fixed, authored equipment for No'Ooluth. Rarity and fit are
/// intrinsic to the item; neither rolls nor complete-set multipliers exist.</summary>
public enum ForestSlot { MainWeapon,Head,Neck,Cape,Wrist,Hand,Legs,Feet,Ring,Relic,Torso,Belt }
public enum ForestShop { Weapons,Armor,Accessories,Consumables }
/// <summary>Acquisition stage is independent of rarity and the wearer’s level.</summary>
public enum ForestEquipmentTier { Prologue,Temple,JungleArrival,JungleMarket }
public readonly record struct ForestBonuses(int Pv=0,int Pm=0,int Attack=0,int Defense=0,int MagicAttack=0,
    int MagicDefense=0,int Speed=0,int Focus=0,int Guard=0,int Evasion=0,int Endurance=0)
{
    public static ForestBonuses operator +(ForestBonuses a,ForestBonuses b)=>new(
        a.Pv+b.Pv,a.Pm+b.Pm,a.Attack+b.Attack,a.Defense+b.Defense,a.MagicAttack+b.MagicAttack,
        a.MagicDefense+b.MagicDefense,a.Speed+b.Speed,a.Focus+b.Focus,a.Guard+b.Guard,a.Evasion+b.Evasion,a.Endurance+b.Endurance);
    public string Label=>string.Join(" · ",new (int Value,string Name)[]{
        (Pv,"PV"),(Pm,"PM"),(Attack,"att. phys."),(Defense,"déf. phys."),(MagicAttack,"att. mag."),
        (MagicDefense,"déf. mag."),(Speed,"vitesse"),(Focus,"focus"),(Guard,"garde"),(Evasion,"esquive"),(Endurance,"endurance")
    }.Where(x=>x.Value!=0).Select(x=>$"{x.Value:+#;-#} {x.Name}"));
}
public sealed record ForestEquipmentDefinition(string Key,string Name,ForestSlot Slot,ForestBonuses Bonuses,
    bool Starter,string? Owner=null,string Rarity="Common",bool PrologueStarter=false,string? Lore=null,ForestEquipmentTier Tier=ForestEquipmentTier.Prologue)
{
    public bool EncounterOnly=>Key is "marsh-plate" or NoOoluthEquipment.LinedBoots or NoOoluthEquipment.SeasonedCape or NoOoluthEquipment.EmperorTrinket;
    public string IconKey=>PrologueStarter&&Slot==ForestSlot.MainWeapon&&Owner!=null?"starter-"+Owner:Key switch{"marsh-plate"=>"shop-wrist",NoOoluthEquipment.LinedBoots=>"shop-feet",NoOoluthEquipment.SeasonedCape=>"shop-cape",_=>Key};
    public string EffectLabel=>Key==NoOoluthEquipment.EmperorTrinket?"Perce-nuit : +5 % dégâts, −10 % soins":Bonuses.Label;
    public string? Description=>Lore??(Key==NoOoluthEquipment.EmperorTrinket?"Une simple breloque en acier, vieillie par le temps.":null);
    public bool Fits(string hero)=>Owner==null||Owner==hero;
    public ForestShop Merchant=>Slot==ForestSlot.MainWeapon?ForestShop.Weapons:
        Slot is ForestSlot.Neck or ForestSlot.Ring or ForestSlot.Relic?ForestShop.Accessories:ForestShop.Armor;
}
public static class NoOoluthEquipment
{
    public const string EmperorTrinket="emperor-trinket";
    public const string SeasonedCape="temple-seasoned-cape";
    public const string LinedBoots="grove-lined-boots";
    public const string HuskKey="grove-husk";
    public const string HuskName="Enveloppe intacte";
    public const string HuskDescription="Membrane rare du Bosquet écarlate. Arthur saurait la coudre sans déchirer ses nervures.";
    static ForestEquipmentDefinition S(string key,string name,ForestSlot slot,ForestBonuses bonus,string? owner=null)
        =>new("starter-"+key,name,slot,bonus,true,owner);
    static ForestEquipmentDefinition P(string key,string name,ForestSlot slot,ForestBonuses bonus,string? owner=null)
        =>new("shop-"+key,name,slot,bonus,false,owner);
    static ForestEquipmentDefinition Alt(string key,string name,ForestSlot slot,ForestBonuses bonus)
        =>new("alt-"+key,name,slot,bonus,false);
    static ForestEquipmentDefinition Base(string key,string name,ForestSlot slot,ForestBonuses bonus,string lore)
        =>new("prologue-"+key,name,slot,bonus,false,PrologueStarter:true,Lore:lore);
    static ForestEquipmentDefinition BasicWeapon(string hero,string name,ForestBonuses bonus,string lore)
        =>new("prologue-weapon-"+hero,name,ForestSlot.MainWeapon,bonus,false,hero,PrologueStarter:true,Lore:lore);
    // Previous authored bonuses are retained only for save migration.
    static readonly IReadOnlyList<ForestEquipmentDefinition> LegacyAll=Array.AsReadOnly(new[]
    {
        Base("torso","Gilet de fouilles",ForestSlot.Torso,new(Defense:1),"Un gilet de toile épaisse, renforcé de cuir aux endroits les plus exposés."),
        Base("belt","Ceinture de cuir",ForestSlot.Belt,new(MagicDefense:1),"Une lanière souple à boucle de fer qui maintient les outils de voyage à portée de main."),
        Base("legs","Pantalon de toile",ForestSlot.Legs,new(Defense:1),"Un pantalon résistant aux accrocs et aux pierres des chemins."),
        Base("feet","Bottes de marche",ForestSlot.Feet,new(Speed:1),"Des bottes de cuir souple, faites pour les longues heures de marche."),
        Base("hand","Gants de travail",ForestSlot.Hand,new(Attack:1),"Des gants de cuir usé qui assurent une prise ferme sans gêner les gestes."),
        Base("ring","Anneau de fer",ForestSlot.Ring,new(MagicAttack:1),"Un anneau sans ornement, transmis aux voyageurs avant leur première expédition."),
        BasicWeapon("porteur","Lanterne de voyage",new(Attack:1),"Une lanterne de fer, déjà patinée par les premières expéditions du Porteur."),
        BasicWeapon("mina","Bracelet de tissu pour Ourson",new(Attack:1),"Une bande de tissu nouée autour de la patte d’Ourson."),
        BasicWeapon("thomas","Livre de poche",new(MagicAttack:1),"Un petit livre de terrain aux pages couvertes de notes."),
        BasicWeapon("mane","Sceptre de bois brut",new(MagicAttack:1),"Un sceptre taillé dans un bois léger, sans ornement."),
        S("porteur","Lanterne de l’explorateur",ForestSlot.MainWeapon,new(Attack:2),"porteur"),
        S("mina","Anneau de toile pour Ourson",ForestSlot.MainWeapon,new(Attack:2),"mina"),
        S("thomas","Livre de l’explorateur",ForestSlot.MainWeapon,new(Attack:2),"thomas"),
        S("mane","Sceptre de l’exploratrice",ForestSlot.MainWeapon,new(MagicAttack:2),"mane"),
        S("head","Capuche de toile",ForestSlot.Head,new(Defense:1)),
        S("neck","Pendentif de piste",ForestSlot.Neck,new(Focus:1)),
        S("cape","Cape de voyage",ForestSlot.Cape,new(MagicDefense:1)),
        S("wrist","Liens de cuir",ForestSlot.Wrist,new(Attack:1)),
        S("hand","Gants de marche",ForestSlot.Hand,new(MagicAttack:1)),
        S("legs","Jambières souples",ForestSlot.Legs,new(Evasion:1)),
        S("feet","Bottes de traverse",ForestSlot.Feet,new(Speed:1)),
        S("ring","Anneau de voyage",ForestSlot.Ring,new(Pv:5)),
        S("relic","Médaille de piste",ForestSlot.Relic,new(Pm:5)),
        P("porteur","Lanterne des crêtes",ForestSlot.MainWeapon,new(Attack:3),"porteur"),
        P("mina","Anneau de bronze pour Ourson",ForestSlot.MainWeapon,new(Attack:3),"mina"),
        P("thomas","Livre de terrain relié",ForestSlot.MainWeapon,new(Attack:3),"thomas"),
        P("mane","Sceptre de bois poli",ForestSlot.MainWeapon,new(MagicAttack:3),"mane"),
        P("head","Capuchon renforcé",ForestSlot.Head,new(Defense:2)),
        P("neck","Collier de veille",ForestSlot.Neck,new(Focus:2)),
        P("cape","Cape des crêtes",ForestSlot.Cape,new(MagicDefense:2)),
        P("wrist","Brassards cerclés",ForestSlot.Wrist,new(Attack:2)),
        P("hand","Gants de l’artisan",ForestSlot.Hand,new(MagicAttack:2)),
        P("legs","Jambières de pisteur",ForestSlot.Legs,new(Evasion:2)),
        P("feet","Bottes des racines",ForestSlot.Feet,new(Speed:2)),
        P("ring","Anneau d’endurance",ForestSlot.Ring,new(Pv:7)),
        P("relic","Médaillon des réserves",ForestSlot.Relic,new(Pm:8)),
        Alt("foulee","Collier de foulée",ForestSlot.Neck,new(Speed:1,Evasion:1)),
        Alt("veilleur","Collier du veilleur",ForestSlot.Neck,new(Focus:1,Guard:1)),
        Alt("force","Bague de force",ForestSlot.Ring,new(Attack:1,Focus:1)),
        Alt("concentration","Bague de concentration",ForestSlot.Ring,new(MagicAttack:1,Focus:1)),
        Alt("protectrice","Bague protectrice",ForestSlot.Ring,new(Defense:1,Pv:3)),
        Alt("isolante","Broche isolante",ForestSlot.Relic,new(MagicDefense:1,Pm:4)),
        Alt("survie","Médaillon de survie",ForestSlot.Relic,new(Defense:1,Pv:4)),
        new ForestEquipmentDefinition(EmperorTrinket,"Breloque de l’empereur",ForestSlot.Relic,new(),false,"porteur","Uncommon"),
        new ForestEquipmentDefinition(SeasonedCape,"Cape d’explorateur aguerri",ForestSlot.Cape,new(MagicDefense:3),false),
        new ForestEquipmentDefinition(LinedBoots,"Bottes doublées du Bosquet",ForestSlot.Feet,new(Speed:1,Evasion:1),false),
        new ForestEquipmentDefinition("marsh-plate","Plaque souple",ForestSlot.Wrist,new(Defense:1,Guard:2),false),
        Alt("prisme","Prisme de lecture",ForestSlot.Relic,new(MagicAttack:1,Speed:1))
    });
    public static IReadOnlyList<ForestEquipmentDefinition> All {get;}=Array.AsReadOnly(LegacyAll.Select(EquipmentBalanceV3.Calibrate).ToArray());
    static readonly IReadOnlyDictionary<string,ForestEquipmentDefinition> LegacyByKey=LegacyAll.ToDictionary(d=>d.Key,StringComparer.Ordinal);
    public static ForestBonuses LegacyBonuses(string key)=>LegacyByKey.GetValueOrDefault(key)?.Bonuses??default;
    static readonly IReadOnlyDictionary<string,ForestEquipmentDefinition> ByKey=All.ToDictionary(d=>d.Key,StringComparer.Ordinal);
    public static ForestEquipmentDefinition? Find(string? key)=>key==null?null:ByKey.GetValueOrDefault(key);
    public static IEnumerable<ForestEquipmentDefinition> PrologueKit()=>All.Where(d=>d.PrologueStarter&&d.Owner==null);
    public static ForestEquipmentDefinition? PrologueWeapon(string hero)=>Find("prologue-weapon-"+hero);
    public static IEnumerable<ForestEquipmentDefinition> ExplorerKit(string hero)=>All.Where(d=>d.Starter&&d.Fits(hero));
    public static IEnumerable<ForestEquipmentDefinition> Stock(ForestShop shop)=>All.Where(d=>!d.Starter&&!d.PrologueStarter&&!d.EncounterOnly&&d.Merchant==shop);
}
