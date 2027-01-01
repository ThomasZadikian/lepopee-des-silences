using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;

namespace Leds.GameEngine.Application.Combats.Dtos;

/// <summary>Presentation only: describes one live effect, not the combatant's net stats.</summary>
internal sealed record CombatStatusPresentation(
    IReadOnlyList<CombatStatusModifierDto>? Modifiers = null, string? Detail = null, string? Polarity = null)
{
    internal static CombatStatusPresentation FromSnapshot(NonVitalityStatusSnapshot effect)
    {
        const string buff = "Buff", debuff = "Debuff";
        var value = (decimal)effect.Magnitude * effect.Stacks;
        var regular = effect.Kind == StatusEffectKind.StatModifier && effect.Stat != CombatStat.None
            ? DescribeStat(effect, value) : new CombatStatusPresentation();

        return effect.Key switch
        {
            HizumiWaterTalents.FocusKey=>new([Percent("Recharge restante par tour",-35)],"En plus du décompte normal, pendant trois tours de Hizumi.",buff),
            HizumiWaterTalents.WardKey=>new(Detail:$"{effect.Magnitude} points de garde apportés par Hizumi, consommés après la garde ordinaire.",Polarity:buff),
            MinaDarkTalents.VowsKey=>new([Percent("Dégâts infligés",25)],$"PV sacrifiés : {effect.Magnitude}.",buff),
            MinaDarkTalents.MarkKey=>new(Detail:$"PV mémorisés : {effect.Magnitude}. À l’expiration, 125 % répartis entre les ennemis vivants.",Polarity:debuff),
            SatyrTalents.FrostArmorStatus => new(CompoundModifiers(effect.Key,effect.Magnitude,effect.Stacks),"Consomme 1 % des PM maximum à chaque tour.",buff),
            CampaignStatusCatalog.WeakenedKey=>new(CompoundModifiers(effect.Key,effect.Magnitude,effect.Stacks),Polarity:debuff),
            CampaignStatusCatalog.GalvanizedKey=>new(CompoundModifiers(effect.Key,effect.Magnitude,effect.Stacks),"Renouvelle la durée sans cumuler le bonus.",buff),
            SatyrTalents.SuspendedIce => new(Detail:"La stalactite tombe au prochain tour de son lanceur.",Polarity:debuff),
            SatyrTalents.ColossusStatus => new([Percent("Dégâts subis",-15*effect.Stacks)],$"{effect.Stacks}/5 charges. Dégâts stockés : {(int)Math.Round(effect.Magnitude*.5m,MidpointRounding.AwayFromZero)}. L’explosion se déclenche uniquement lorsque la dernière charge est brisée.",buff),
            SatyrTalents.ColossusTaunt => new(Detail:"Attire les attaques ennemies ciblées pendant deux tours.",Polarity:buff),
            SatyrTalents.Friction => new([Percent("Dégâts de la prochaine attaque de Foudre", value)],
                "Chaque attaque adverse qui touche Satyr ajoute 2 %. Toute la charge est consommée par sa prochaine attaque de type Foudre.",buff),
            SatyrTalents.LightningMark => new(Detail:"La prochaine Foudre qui touche cette cible consume la marque et déclenche Éclair (puissance 4, Foudre).",Polarity:debuff),
            CampaignStatusCatalog.ParalysisKey => new(Detail:"Empêche le prochain tour de la cible.",Polarity:debuff),
            CombatArts.VeilStatus => new([Percent("Dégâts subis", -effect.Magnitude)],
                "Réduit tous les dégâts subis pendant trois tours du bénéficiaire.", buff),
            "prologue.veilleur.disparition" => new(Detail:
                "Absorbe la prochaine attaque directe qui le touche, puis réapparaît ; les dégâts périodiques restent possibles.", Polarity: buff),
            TacticalCombat.FrenzyKey => new(
                [Percent("Dégâts infligés par les techniques", effect.Magnitude), Percent("Dégâts subis", 12.5m)],
                "Contre-garde annule le coup physique intercepté et double sa riposte immédiate. Un sort intercepté est encaissé. L’Attaque de base n’est pas renforcée.",
                "Mixed"),
            Combatant.PriestessBlessingKey => new(
                [Percent("Dégâts du premier coup subi",-50)],
                "Consommée lors du premier dégât positif, y compris absorbé par la garde. Un coût en PV n’est pas un coup.", buff),
            Combatant.LastBastionStatusKey => new(
                [Percent("PV maximum", Combatant.LastBastionDefensePercent),
                 Percent("Défense physique de base", Combatant.LastBastionDefensePercent),
                 Percent("Défense magique de base", Combatant.LastBastionDefensePercent),
                 Percent("Dégâts subis", -Combatant.LastBastionDamageReductionPercent)],
                Polarity: buff),
            TacticalCombat.FlurryEffectKey => new(
                [Percent("Vitesse de base", value), Percent("Dégâts infligés par les techniques", value)],
                "L’Attaque de base n’est pas renforcée.", buff),
            TacticalCombat.HeroicAnchorEffect => new(Detail: "Dernier rempart a déjà bloqué son premier déplacement forcé.", Polarity: buff),
            TacticalCombat.LastOathArmedEffectKey => new(Detail: TacticalCombat.LastOathDescription, Polarity: buff),
            TacticalCombat.CounterGuardResolveEffectKey => new(
                [Percent("Dégâts du prochain impact direct réussi", value)],
                "Consommé sur le premier impact qui inflige des dégâts, même absorbés par la garde. Attaque de base et ripostes incluses.", buff),
            TacticalCombat.CounterGuardElanEffectKey => new(
                [Percent("Vitesse de base", value), Percent("Dégâts subis", -5)], Polarity: buff),
            TacticalCombat.CollectiveRearProtectionKey => regular with
                { Detail = "Ne se cumule pas avec la Protection arrière liée au rang." },
            ManeTalents.LoveGuard => new(
                [Percent("Dégâts subis", -effect.Magnitude), Percent("Dégâts infligés", 10)], Polarity: buff),
            ManeTalents.VengeanceArmed => new(Detail: ManeTalents.VengeanceDescription, Polarity: buff),
            ManeTalents.Soothing => new([Percent("Prochain dégât périodique subi", -effect.Magnitude)], Polarity: buff),
            MinaCombatKit.DiamondImmobile => regular with
                { Detail = "Empêche le changement volontaire de rang. Les autres actions restent possibles.", Polarity = debuff },
            MinaCombatKit.DiamondDrift => new(Detail: "Avance ou recule d’un rang au début de son tour.", Polarity: debuff),
            ThomasTalents.AlertDebuff => new([Percent("Dégâts directs infligés", -effect.Magnitude)], Polarity: debuff),
            ThomasTalents.Analyzed => new(
                Modifiers: ThomasTalents.GrantsSharedWeakness(effect.Magnitude) ? [new("Dégâts directs subis des alliés", 5, "Percent")] : null,
                Detail: "La fiche est accessible pour ce combat.", Polarity: debuff),
            ThomasTalents.AllyProtection => new(
                Modifiers: [new("Dégâts directs neutres et super efficaces subis", -15, "Percent")], Polarity: buff),
            ThomasTalents.LinkEffect => new(Detail: "L’autre unité liée peut porter une attaque de soutien.", Polarity: buff),
            ThomasTalents.Altered or ThomasTalents.AlteredNeutral => new(
                Detail: ElementalCombatRules.IsActive((EmotionalType)effect.Magnitude) && effect.Magnitude!=0
                    ? $"Faiblesse temporaire : {Register((EmotionalType)effect.Magnitude)}. Techniques de type neutre."
                    : $"Affinité changée : {Register((EmotionalType)effect.Magnitude)}."
                    + (effect.Key == ThomasTalents.AlteredNeutral ? " Techniques de type neutre." : ""), Polarity: debuff),
            MinaCombatKit.WorldStop when effect.Kind == StatusEffectKind.Stun =>
                new(Detail: "Passe son prochain tour.", Polarity: debuff),
            MinaCombatKit.WorldStop => new(Detail: "Rémanence peut cibler tous les rangs.", Polarity: buff),
            MinaCombatKit.GoldGuard => new([Percent("Dégâts renvoyés", 10)],
                "Annule la prochaine attaque directe ou la part de Mina dans la prochaine attaque de zone.", buff),
            MinaCombatKit.MiniatureMark => new([Percent("Dégâts infligés à Mina", -25)],
                "Se déclenche à la première attaque contre Mina. L’attaquant subit aussi son Attaque physique en dégâts.",
                debuff),
            MinaCombatKit.WorldWeakness or MinaCombatKit.WorldExposure or MinaCombatKit.DiamondExposure
                or TacticalCombat.WatcherMark or TacticalCombat.WatcherSentence or TacticalCombat.WatcherMarkedBySight =>
                new([Percent("Dégâts subis", effect.Magnitude)], Polarity: debuff),
            TacticalCombat.WatcherSacrifice => new([Percent("Dégâts subis", effect.Magnitude)],
                "Si le Veilleur est mis K.-O. sous cet effet, ses alliés subissent 15 % de dégâts en moins jusqu’à la fin du combat.", debuff),
            TacticalCombat.WatcherGrace => new([Percent("Dégâts subis", -effect.Magnitude)], Polarity: buff),
            "hall.butler.inspired" => new([Percent("Dégâts infligés", effect.Magnitude)], Polarity: buff),
            "hall.butler.loss" or "hall.butler.tea-exposure" =>
                new([Percent("Dégâts subis", effect.Magnitude)], Polarity: debuff),
            TacticalCombat.WatcherFury or TacticalCombat.TrainingBossRally =>
                new([Percent("Dégâts infligés par les techniques", effect.Magnitude)], Polarity: buff),
            TacticalCombat.WatcherProtected => new(Detail:
                "Le Veilleur encaisse 25 % des dégâts après la garde, ou 50 % si sa Vigie est au rang 5 et que Veille éternelle est active.", Polarity: buff),
            TacticalCombat.WatcherMirror => new([Percent("Dégâts renvoyés", effect.Magnitude)],
                "Consommé au premier impact. Le renvoi passe à 15 % si l’attaquant est sous Regard clairvoyant et que Clairvoyance est au rang 5.", buff),
            TacticalCombat.TrainingBossAura => new(
                [.. new[] { "Attaque physique", "Défense physique", "Attaque magique", "Défense magique",
                    "Vitesse", "Mouvement", "Focus" }.Select(label => Percent($"{label} de base", effect.Magnitude))],
                Polarity: buff),
            TacticalCombat.TrainingBossTerror => new([Percent("Dégâts subis", effect.Magnitude)], Polarity: debuff),
            TacticalCombat.TrainingBossWeakness => new([Percent("Dégâts subis", effect.Magnitude)],
                "Ne peut pas agir tant que l’effet est actif.", debuff),
            TacticalCombat.PlateauAngleKey => new([Percent("Dégâts de Service rapide", effect.Magnitude)],
                "Bonus contre une cible au Milieu ou à l’Arrière. Consommé au prochain Service rapide.", buff),
            "hall.sentinel.sommation.pressure" => new([Percent("Dégâts infligés", -10)], Polarity: debuff),
            "hall.sentinel.verdict.discount" => new(Detail: "Le prochain Sceau du Seuil coûte 6 mana au lieu de 12.", Polarity: buff),
            _ => effect.Kind switch
            {
                StatusEffectKind.Stun => new(Detail: "Ne peut pas agir tant que le statut est actif.", Polarity: debuff),
                StatusEffectKind.Silence => new(Detail: "Les tours sont passés tant que le silence est actif.", Polarity: debuff),
                StatusEffectKind.Blind => new(Detail: CombatBlindness.Detail, Polarity: debuff),
                StatusEffectKind.GuardOverTime => new(Detail: $"+{effect.PerTickAmount} garde à chaque déclenchement.", Polarity: buff),
                StatusEffectKind.SkillGrant => new(Detail: "Donne accès aux techniques empruntées jusqu’à l’expiration.", Polarity: buff),
                StatusEffectKind.AffinityModifier => DescribeAffinity(effect),
                _ => regular,
            },
        };
    }

    internal static IReadOnlyList<CombatStatusModifierDto> CompoundModifiers(string key,int magnitude,int stacks)=>
        CampaignStatusCatalog.BaseStatModifiers(key,magnitude,stacks).Select(m=>Percent(key==SatyrTalents.FrostArmorStatus?BaseStatLabel(m.Stat).Replace(" de base",""):BaseStatLabel(m.Stat),m.Percent)).ToArray();
    private static CombatStatusModifierDto Percent(string label, decimal value) => new(label, value, "Percent");

    private static CombatStatusPresentation DescribeStat(NonVitalityStatusSnapshot effect, decimal value)
    {
        if (value == 0) return new();
        var (label, unit, lowerIsBetter, reverseSign) = effect.Stat switch
        {
            CombatStat.Evasion => ("Esquive", "PercentagePoints", false, false),
            CombatStat.Accuracy => ("Précision", "PercentagePoints", false, false),
            CombatStat.CriticalChanceBonus => ("Chances de critique", "PercentagePoints", false, false),
            CombatStat.MagicDamageBonus => ("Dégâts magiques infligés", "Percent", false, false),
            CombatStat.PhysicalDamageBonus => ("Dégâts physiques infligés", "Percent", false, false),
            CombatStat.FireDamageBonus => ("Dégâts de feu infligés", "Percent", false, false),
            CombatStat.DotDamageBonus => ("Dégâts sur la durée infligés", "Percent", false, false),
            CombatStat.HealingBonus => ("Soins prodigués", "Percent", false, false),
            CombatStat.PhysicalDamageTakenPercent => ("Dégâts physiques subis", "Percent", true, false),
            CombatStat.MagicDamageReduction => ("Dégâts magiques subis", "Percent", true, true),
            CombatStat.IncomingDamageReductionPercent => ("Dégâts subis", "Percent", true, true),
            CombatStat.SkillCostReductionPercent => ("Coût en mana et en charge", "Percent", true, false),
            CombatStat.FlatManaCostBonus => ("Coût en mana", "Flat", true, false),
            _ => (BaseStatLabel(effect.Stat), effect.IsMagnitudePercentOfBaseStat ? "Percent" : "Flat", false, false),
        };
        if (label.Length == 0) return new();
        if (reverseSign) value = -value;
        return new([new(label, value, unit)], Polarity: (lowerIsBetter ? value < 0 : value > 0) ? "Buff" : "Debuff");
    }

    private static string BaseStatLabel(CombatStat stat) => stat switch
    {
        CombatStat.AttackPower => "Attaque physique de base",
        CombatStat.Defense => "Défense physique de base",
        CombatStat.Speed => "Vitesse de base",
        CombatStat.Movement => "Mouvement de base",
        CombatStat.Focus => "Focus",
        CombatStat.MagicAttack => "Attaque magique de base",
        CombatStat.MagicDefense => "Défense magique de base",
        _ => "",
    };

    private static CombatStatusPresentation DescribeAffinity(NonVitalityStatusSnapshot effect)
    {
        var register = effect.EmotionalType switch
        {
            EmotionalType.Deni => "Déni",
            EmotionalType.Melancolie => "Mélancolie",
            EmotionalType.Memoire => "Mémoire",
            EmotionalType.Neutral => "Neutre",
            EmotionalType.Fire => "Feu",
            EmotionalType.Water => "Eau",
            EmotionalType.Ice => "Glace",
            EmotionalType.Lightning => "Foudre",
            EmotionalType.Earth => "Terre",
            EmotionalType.Wind => "Vent",
            EmotionalType.Light => "Lumière",
            EmotionalType.Darkness => "Ténèbres",
            { } known => known.ToString(),
            _ => "registre concerné",
        };
        var outcome=effect.EmotionalType is { } type && ElementalCombatRules.IsActive(type) && effect.AffinityOutcome is { } authored
            ? ElementalCombatRules.WithoutImmunity(authored) : effect.AffinityOutcome;
        return outcome switch
        {
            DamageEffectiveness.Immune => new(Detail: $"Immunité aux attaques de registre {register}.", Polarity: "Buff"),
            DamageEffectiveness.Resistant => new(Detail: $"Résistance aux attaques de registre {register}.", Polarity: "Buff"),
            DamageEffectiveness.Weak => new(Detail: $"Faiblesse aux attaques de registre {register}.", Polarity: "Debuff"),
            _ => effect.Magnitude == 0 ? new(Detail: $"Modifie l’affinité au registre {register}.")
                : new([Percent($"Dégâts subis · {register}", effect.Magnitude)], Polarity: effect.Magnitude > 0 ? "Debuff" : "Buff"),
        };
    }

    private static string Register(EmotionalType type) => type switch
    {
        EmotionalType.Neutral => "Neutre",
            EmotionalType.Fire => "Feu",
            EmotionalType.Water => "Eau",
            EmotionalType.Ice => "Glace",
            EmotionalType.Lightning => "Foudre",
            EmotionalType.Earth => "Terre",
            EmotionalType.Wind => "Vent",
            EmotionalType.Light => "Lumière",
            EmotionalType.Darkness => "Ténèbres",
        EmotionalType.Deni => "Déni",
        EmotionalType.Melancolie => "Mélancolie",
        EmotionalType.Memoire => "Mémoire",
        _ => type.ToString()
    };

}
