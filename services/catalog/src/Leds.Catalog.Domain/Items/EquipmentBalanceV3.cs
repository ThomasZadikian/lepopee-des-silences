namespace Leds.Catalog.Domain.Items;

/// <summary>First authored acquisition-paliers. Core-stat budget is separated
/// from PV/PM, Focus, starting guard and evasion. Rarity is independent; no
/// automatic rarity multiplier until the progression design is approved.</summary>
public static class EquipmentBalanceV3
{
    public static int CoreBudget(ForestBonuses b)=>b.Attack+b.Defense+b.MagicAttack+b.MagicDefense+b.Speed;
    public static ForestEquipmentDefinition Calibrate(ForestEquipmentDefinition item)
    {
        var tier=item.PrologueStarter?ForestEquipmentTier.Prologue:
            item.Key is NoOoluthEquipment.EmperorTrinket or NoOoluthEquipment.SeasonedCape?ForestEquipmentTier.Temple:
            item.Starter?ForestEquipmentTier.JungleArrival:ForestEquipmentTier.JungleMarket;
        ForestBonuses bonus=item.Key switch
        {
            "prologue-torso"=>new(Pv:100,Defense:22,MagicDefense:8),
            "prologue-belt"=>new(Pm:15,MagicDefense:10,Defense:5),
            "prologue-legs"=>new(Defense:18,MagicDefense:6),
            "prologue-feet"=>new(Speed:12,Defense:5),
            "prologue-hand"=>new(Attack:10,MagicAttack:8),
            "prologue-ring"=>new(Pm:30,MagicAttack:8,MagicDefense:8),
            "prologue-weapon-porteur"=>new(Attack:12,MagicAttack:20),
            "prologue-weapon-mina"=>new(Attack:28,Speed:4),
            "prologue-weapon-thomas"=>new(MagicAttack:28,MagicDefense:4),
            "prologue-weapon-mane"=>new(MagicAttack:26,MagicDefense:6),
            "starter-porteur"=>new(Attack:16,MagicAttack:27),
            "starter-mina"=>new(Attack:36,Speed:7),
            "starter-thomas"=>new(MagicAttack:36,MagicDefense:7),
            "starter-mane"=>new(MagicAttack:34,MagicDefense:9),
            "starter-head"=>new(Pv:40,Defense:15,MagicDefense:7),
            "starter-neck"=>new(Pm:20,MagicDefense:12,Focus:1),
            "starter-cape"=>new(MagicDefense:22,Defense:6),
            "starter-wrist"=>new(Attack:16,Defense:6),
            "starter-hand"=>new(Attack:12,MagicAttack:15),
            "starter-legs"=>new(Defense:24,MagicDefense:8,Evasion:1),
            "starter-feet"=>new(Speed:18,Defense:8),
            "starter-ring"=>new(Pv:150,MagicDefense:10),
            "starter-relic"=>new(Pm:55,MagicAttack:10),
            "shop-porteur"=>new(Attack:21,MagicAttack:34),
            "shop-mina"=>new(Attack:46,Speed:9),
            "shop-thomas"=>new(MagicAttack:46,MagicDefense:9),
            "shop-mane"=>new(MagicAttack:43,MagicDefense:12),
            "shop-head"=>new(Pv:70,Defense:21,MagicDefense:9),
            "shop-neck"=>new(Pm:28,MagicDefense:18,Focus:2),
            "shop-cape"=>new(MagicDefense:30,Defense:8),
            "shop-wrist"=>new(Attack:23,Defense:9),
            "shop-hand"=>new(Attack:16,MagicAttack:21),
            "shop-legs"=>new(Defense:31,MagicDefense:11,Evasion:2),
            "shop-feet"=>new(Speed:25,Defense:11),
            "shop-ring"=>new(Pv:220,MagicDefense:14),
            "shop-relic"=>new(Pm:80,MagicAttack:14),
            "alt-foulee"=>new(Speed:26,Evasion:1),
            "alt-veilleur"=>new(MagicDefense:12,Defense:12,Focus:1,Guard:60),
            "alt-force"=>new(Attack:24,Focus:1),
            "alt-concentration"=>new(MagicAttack:24,Focus:1),
            "alt-protectrice"=>new(Defense:18,Pv:130),
            "alt-isolante"=>new(MagicDefense:22,Pm:40),
            "alt-survie"=>new(Defense:22,Pv:140),
            NoOoluthEquipment.EmperorTrinket=>new(), // unique skill behavior, not a generic stat stick
            NoOoluthEquipment.SeasonedCape=>new(Defense:8,MagicDefense:20,Pv:40),
            NoOoluthEquipment.LinedBoots=>new(Speed:23,Defense:8,Evasion:1),
            "marsh-plate"=>new(Defense:28,Guard:100),
            "alt-prisme"=>new(MagicAttack:12,Speed:12),
            _=>throw new InvalidOperationException("Missing equipment calibration: "+item.Key)
        };
        return item with {Bonuses=bonus,Tier=tier};
    }
}
