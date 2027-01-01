using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Combats.Tactical;

/// <summary>Presentation only: choose a stable, renderer-independent cue for an already resolved action.</summary>
public static class TacticalActionVisual
{
    public const string Guard = "guard";
    public const string Leap = "leap";
    public const string Riposte = "riposte";
    public const string MinaBear = "mina-bear";
    private const string Fist = "fist";
    private const string Magic = "magic";
    private const string Generic = "generic";
    private const string VisualPrefix = "visual:";

    private static readonly IReadOnlyDictionary<string, string> FamilyCodes =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["fist"] = Fist, ["punch"] = Fist, ["poing"] = Fist, ["unarmed"] = Fist,
            ["claw"] = "claw", ["claws"] = "claw", ["griffe"] = "claw", ["griffes"] = "claw",
            ["sword"] = "sword", ["epee"] = "sword", ["sabre"] = "sword", ["lame"] = "sword",
            ["dagger"] = "dagger", ["daggers"] = "dagger", ["dague"] = "dagger", ["dagues"] = "dagger",
            ["spear"] = "spear", ["lance"] = "spear", ["halberd"] = "spear", ["hallebarde"] = "spear",
            ["greatsword"] = "greatsword", ["espadon"] = "greatsword", ["claymore"] = "greatsword",
            ["bow"] = "bow", ["arc"] = "bow",
            ["crossbow"] = "crossbow", ["arbalete"] = "crossbow",
            ["hammer"] = "hammer", ["marteau"] = "hammer", ["mace"] = "hammer", ["masse"] = "hammer",
            ["staff"] = "staff", ["baton"] = "staff",
            ["grimoire"] = "grimoire", ["spellbook"] = "grimoire",
            [Guard] = Guard, [Magic] = Magic, [Generic] = Generic
        };

    public static string ForSkill(CombatantSkill skill, string? mainWeaponKey = null, Combatant? actor = null)
    {
        // The basic strike descriptor is shared by all heroes. Mina’s actor identity,
        // not an old staff or weapon-family tag, selects Ourson’s contact strike.
        if (TacticalBasicAttack.IsAnyBasicKey(skill.Key) && actor?.Side == CombatantSide.Player &&
            string.Equals(actor.SourceDefinitionKey, "character.mina", StringComparison.OrdinalIgnoreCase))
            return MinaBear;
        if(skill.Key==PorteurFireTalents.Gerbes)return skill.Tags.Contains(PorteurFireTalents.Fire(4))?PorteurFireTalents.EclatVisual:PorteurFireTalents.GerbesVisual;
        if(PorteurWindTalents.Sweeping(skill))return skill.Tags.Contains(PorteurEarthTalents.Earth(2))?PorteurWindTalents.SweepingEarthVisual:PorteurWindTalents.SweepingFireVisual;
        if(skill.Key==PorteurWindTalents.Slash)return PorteurWindTalents.SlashVisual;
        if(skill.Key==PorteurWindTalents.Haste)return PorteurWindTalents.HasteVisual;
        if(skill.Key==PorteurWindTalents.Tailwind)return PorteurWindTalents.TailwindVisual;
        if(skill.Key==PorteurEarthTalents.Wall)return skill.Tags.Contains(PorteurEarthTalents.Earth(3))?PorteurEarthTalents.WallBlastVisual:PorteurEarthTalents.WallVisual;
        if(skill.Key==PorteurEarthTalents.Crust)return PorteurEarthTalents.CrustVisual;
        if(skill.Key==PorteurInnate.Key&&skill.Tags.Contains(PorteurEarthTalents.Earth(2)))return PorteurEarthTalents.PerceVisual;
        if(skill.Key==PorteurInnate.Key&&skill.Tags.Contains(PorteurFireTalents.Fire(2)))return "porteur-perce-defense";
        if(skill.Key==PorteurFireTalents.Veille)return "porteur-veille";
        if(skill.Key==SatyrTalents.ManaBreath)return skill.Tags.Contains(SatyrTalents.Fire(4))?"satyr-mana-flame":
            skill.Tags.Contains(SatyrTalents.Thunder(4))?"satyr-mana-thunder":skill.Tags.Contains(SatyrTalents.Ice(4))?"satyr-mana-ice":"magic";
        if(SatyrTalents.IsIceSkill(skill.Key))return skill.Key["skill.".Length..].Replace('.','-');
        if(skill.Key==HizumiLightTalents.Prayer)return "hizumi-prayer";
        if(skill.Key==HizumiWaterTalents.Shield)return "hizumi-water-shield";
        if(skill.Key==HizumiWaterTalents.Serenity)return "hizumi-serenity";
        if(skill.Key==HizumiWaterTalents.Wave)return "hizumi-wave";
        if(skill.Key==HizumiLightTalents.Halo)return HizumiLightTalents.Has(skill,5)?"hizumi-halo-dawn":"hizumi-halo";
        if(skill.Key==MinaDarkTalents.MarkSkill)return "mina-shadow-mark";
        if(skill.Key==MinaDarkTalents.VowsSkill)return "mina-dark-vows";
        if(skill.Key==MinaWindTalents.Whirlwind)return "mina-whirlwind";
        if(skill.Key==MinaCombatKit.StandProud&&skill.SkillType!="Heal"&&skill.Tags.Contains(MinaWindTalents.Wind(1)))return MinaBear;
        if(skill.Key is MinaEarthTalents.Rengorgement or MinaEarthTalents.Strike)return MinaBear;
        if(skill.Key==MinaEarthTalents.Golem)return "mina-earth-golem";
        // The attacking figure is the bear, not Mina. Preserve the dedicated heal cast.
        if (skill.Key == MinaCombatKit.Restoration || (skill.Key == MinaCombatKit.StandProud && skill.SkillType != "Heal"))
            return MinaBear;
        if (skill.Key is TacticalCombat.ButlerBow or TacticalCombat.ButlerFearBow) return "butler-bow";
        if (skill.Key == TacticalCombat.ButlerTea) return "butler-tea";
        if (skill.Key == TacticalCombat.CounterGuardRiposteKey)
            return Riposte;
        if (skill.Key == TacticalCombat.CounterGuardSkillKey ||
            skill.Key == "skill.basic.guard" ||
            skill.EffectType is "Guard" or "AddCurrentGuard" ||
            skill.SkillType == "Guard")
            return Guard;

        // Strike is an immutable slot key shared by every weapon. Its presentation must
        // come from the *acting member's* current run loadout, not the localized skill title
        // or a tag on the unarmed template.
        var basicStrike = TacticalBasicAttack.IsAnyBasicKey(skill.Key);
        if (basicStrike && !string.IsNullOrWhiteSpace(mainWeaponKey))
            return string.Equals(mainWeaponKey, "item.starter.porteur.weapon", StringComparison.OrdinalIgnoreCase)
                ? "sword" : FindFamily(mainWeaponKey, isWeapon: true) ?? Generic;

        foreach (var tag in skill.Tags)
        {
            if (AnnexEnemySkills.IsSkill(skill.Key)&&tag.StartsWith("visual:annex-",StringComparison.Ordinal))return tag[VisualPrefix.Length..];
            if (tag.StartsWith(VisualPrefix, StringComparison.OrdinalIgnoreCase)
                && FamilyCodes.TryGetValue(tag[VisualPrefix.Length..], out var explicitFamily))
                return explicitFamily;
        }

        if (basicStrike)
            return skill.Category == "Magic" ? Magic : Fist;

        // An arc of lightning is not an equipped bow. A magic skill can still explicitly
        // ask for a staff/grimoire gesture through its authored visual tag.
        return skill.Category == "Magic" ? Magic : FindFamily(skill.Key) ?? Generic;
    }

    /// <summary>Get the weapon of this combatant, not the first equipped weapon in the party.</summary>
    internal static string? MainWeaponKey(RunPlayerSnapshot? snapshot, TacticalCombat combat, Combatant actor)
    {
        var characters = snapshot?.Characters;
        if (characters is null)
            return null;

        var character = actor.CharacterInstanceId is { } memberId
            ? characters.FirstOrDefault(candidate => candidate.CharacterId == memberId)
            : combat.Protagonist?.Id == actor.Id ? characters.FirstOrDefault() : null;

        if (character is null)
            return null;

        var weapon = character.EquipmentLoadout
            .FirstOrDefault(item => string.Equals(item.Position, "MainWeapon", StringComparison.OrdinalIgnoreCase));
        if (weapon is not null || character.EquipmentLoadout.Count != 0)
            return weapon?.ItemDefinitionKey;

        // Some earlier snapshots supply equipped keys but not slot assignments.
        return character.EquippedItemKeys.FirstOrDefault(key =>
            key.StartsWith("weapon.", StringComparison.OrdinalIgnoreCase)
            || key.StartsWith("item.weapon.", StringComparison.OrdinalIgnoreCase)
            || string.Equals(key, "item.starter.porteur.weapon", StringComparison.OrdinalIgnoreCase));
    }

    private static string? FindFamily(string key, bool isWeapon = false)
    {
        // Key tokens are stable inputs but do not match substrings ("arcanique" is not a bow).
        foreach (var token in key.Split(['.', '-', '_'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (FamilyCodes.TryGetValue(token, out var family))
                return family;
            if (isWeapon && token.Equals("livre", StringComparison.OrdinalIgnoreCase))
                return "grimoire";
            if (isWeapon && (token.Equals("sceptre", StringComparison.OrdinalIgnoreCase)
                || token.Equals("scepter", StringComparison.OrdinalIgnoreCase)))
                return "sceptre";
        }
        return null;
    }
}
