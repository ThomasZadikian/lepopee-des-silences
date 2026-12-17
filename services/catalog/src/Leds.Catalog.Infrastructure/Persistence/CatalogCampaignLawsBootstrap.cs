using System.Text.Json;
using Leds.Catalog.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Leds.Catalog.Infrastructure.Persistence;

/// <summary>Publishes the supported, non-retired Compendium laws for normal traversals.</summary>
public static class CatalogCampaignLawsBootstrap
{
    private const string Version = "campaign-laws-3";
    private const string Duration = "UntilRoomEnds";
    private static readonly string[] EarlierManagedVersions = ["campaign-laws-1", "campaign-laws-2", "compendium-1.0.0"];

    private sealed record Effect(string Type, decimal Value = 1, string? Condition = null);
    private sealed record Law(string Key, string Name, string Description, Effect[] Effects,
        string Rarity = "Commun", string Polarity = "DoubleTranchant", int? MinDepth = null,
        bool IsMajor = false, string? RoomKey = null, string? Excludes = null, string Domain = "Combat");

    private static readonly Law[] Laws =
    [
        new("law.duel", "Loi du Duel",
            "Les techniques de dégâts gagnent 20 % de puissance en monocible et en perdent 20 % si elles visent tout un camp. L’attaque de base est inchangée.",
            [new("EnableDuelDamageAsymmetry")]),
        new("law.curee", "Loi de la Curée",
            "Pour les deux camps : une technique inflige 15 % de dégâts supplémentaires à une cible qui est déjà sous 25 % de ses PV maximum. L’attaque de base est inchangée.",
            [new("EnableLowHpDamageAmplification")], "Peu commun", "Sévère"),
        new("law.ecriture", "Loi de l’Écriture",
            "Les effets temporaires de dégâts périodiques appliqués par les techniques durent deux tours de plus, dans les deux camps.",
            [new("EnableDotDurationExtension", 2)], "Peu commun"),
        new("law.sablier", "Loi du Sablier renversé",
            "À chaque round, les combattants les plus lents jouent en premier, dans les deux camps. La loi ne modifie pas leur Vitesse.",
            [new("EnableTurnOrderReverse")], Polarity: "Neutre"),
        new("law.file-indienne", "Loi de la File Indienne",
            "À chaque round, les deux camps jouent dans l’ordre alphabétique des noms. La Vitesse n’est pas modifiée et ne détermine pas l’ordre des tours.",
            [new("EnableTurnOrderLock")], "Rare", "Neutre"),
        new("law.devoration", "Loi de la Dévoration",
            "Chaque victoire rend au Porteur 5 % de ses PV maximum. Quitter cette salle sans y avoir résolu de combat lui coûte 3 % de ses PV maximum.",
            [new("EnableRoomTraversalHpDrain")], "Épique", "Sévère", MinDepth: 2),
        new("law.treizieme-coup", "Loi du Treizième Coup",
            "Dans chaque combat, les deux camps partagent un compteur de coups portés. Tous les treize coups, les dégâts de la technique à ce rang sont doublés. Une attaque de base compte mais ne reçoit pas ce bonus.",
            [new("EnableHitCounterDoubleDamage")], "Épique", MinDepth: 2),
        new("law.premiere-impression", "Loi de la Première Impression",
            "Le premier coup de technique qui touche dans chaque combat est critique, quel que soit son camp. L’attaque de base est inchangée.",
            [new("EnableFirstHitCritical")], "Rare"),
        new("law.destinee", "Loi de la Destinée",
            "En combat, tous gagnent 20 % d’attaque physique, de défense physique, de Vitesse et de Focus de base, puis perdent 15 points de Vitesse et 10 % de leurs PV maximum par tour.",
            [new("EnableCruelDestinyForEveryone")], "Légendaire", MinDepth: 3, IsMajor: true),
        new("law.pieds-essuyes", "Loi des Pieds Essuyés",
            "Chaque membre de l’équipe commence le combat avec 3 points de garde supplémentaires.",
            [new("AddStartingGuard", 3)], Polarity: "Clémente"),
        new("law.silence-du", "Loi du Silence Dû",
            "Les techniques coûtent 2 points de mana de plus. Les techniques physiques infligent 8 % de dégâts supplémentaires. L’attaque de base est inchangée.",
            [new("EnableSilenceDuActive")], "Peu commun", "Neutre"),
        new("law.tapis-propre", "Loi du Tapis Propre",
            "Au premier tour de chaque combattant, les attaques sont interdites. Il peut se déplacer, utiliser une technique non offensive ou passer son tour.",
            [new("EnableTapisPropreEnabled")], Polarity: "Neutre"),
        new("law.troisieme-tasse", "Loi de la Troisième Tasse",
            "Un soin direct en combat a 10 % de chances de ne rendre que la moitié du montant prévu et d’appliquer un poison de 3 dégâts par tour pendant 4 tours.",
            [new("EnableThirdCupHealCorruption")], "Rare", "Sévère", Excludes: "law.souvenir-doux"),
        new("law.poches-cousues", "Loi des Poches Cousues",
            "Les consommables sont interdits en combat. Hors combat, leur effet est augmenté de 25 %.",
            [new("EnableConsumablesRestrictedInCombat")], "Rare"),
        new("law.pas-leger", "Édit du Pas Léger",
            "La Vitesse de toute l’équipe augmente de 10 % en combat.",
            [new("ModifySpeed", 0.10m)], "Peu commun", "Clémente"),
        new("law.hote-genereux", "Édit de l’Hôte Généreux",
            "Chaque membre de l’équipe commence le combat avec 10 points de garde supplémentaires.",
            [new("AddStartingGuard", 10)], "Peu commun", "Clémente"),
        new("law.souvenir-doux", "Édit du Souvenir Doux",
            "Les soins prodigués par l’équipe en combat sont augmentés de 20 %.",
            [new("EnableAllyHealingBonus", 20)], "Peu commun", "Clémente", Excludes: "law.troisieme-tasse"),
        new("law.portes-ouvertes", "Édit des Portes Ouvertes",
            "Le Carnet révèle les noms des prochaines salles de l’étage, sans indiquer leur contenu.",
            [new("EnableUpcomingRoomNamesReveal")], "Peu commun", "Clémente", Domain: "Narrative"),
        new("law.eloge-funebre", "Loi de l’Éloge Funèbre",
            "Après un K.-O., le combattant qui prend la main ne peut utiliser qu’une attaque de base ou passer son tour.",
            [new("EnablePostDeathBasicAttackOnly")], "Peu commun", "Sévère"),
        new("law.miroir", "Loi du Miroir",
            "Dans chaque combat, l’ennemi vivant le plus rapide copie la première technique offensive compatible de l’équipe, s’il a une cible à portée. La copie reprend l’effet direct, sans les talents de classe ni l’attaque de base.",
            [new("EnableMiroir")], "Épique", "Sévère", MinDepth: 2),
        new("law.voile", "Loi du Voile", "Impose la Brume dans cette salle.",
            [new("ApplyRoomClimate", Condition: "brume")]),
        new("law.accords", "Loi des Accords", "Impose l’Orage dans cette salle.",
            [new("ApplyRoomClimate", Condition: "orage")], "Rare"),
        new("law.deuil-sec", "Loi du Deuil Sec", "Impose une Pluie de cendres dans cette salle.",
            [new("ApplyRoomClimate", Condition: "pluie de cendres")], "Peu commun", "Sévère"),
        new("law.maree-haute", "Loi de la Marée Haute", "Impose la Pluie violacée dans cette salle.",
            [new("ApplyRoomClimate", Condition: "pluie violacée")], "Peu commun", "Sévère"),
        new("law.repit", "Loi du Répit", "Impose l’Accalmie et suspend les effets des lois sévères de la traversée pendant cette salle.",
            [new("ApplyRoomClimate", Condition: "accalmie"), new("EnableSuspendSevereLaws")], "Rare", "Clémente"),
        new("law.visites-terminees", "Loi des Visites Terminées",
            "À l’Hôpital, les sorts de soin sont sans effet. Les soins par objets restent possibles.",
            [new("EnableHealingBlocked")], "Liée", "Sévère", RoomKey: "room.hopital"),
        new("law.falaise", "Loi de la Falaise",
            "À chaque prise de tour, le vent a 10 % de chances de choisir un combattant vivant au hasard et de le repousser d’un rang s’il n’est pas déjà à l’arrière.",
            [new("EnableFalaiseWind")], "Liée", "Sévère", RoomKey: "room.falaise"),
    ];

    // These rules are valid authoring records even before their known target rooms
    // are published. No other unknown room key can bypass integrity validation.
    internal static bool IsReservedRoomBinding(string key, string roomKey) =>
        Laws.Any(law => law.Key.Equals(key, StringComparison.OrdinalIgnoreCase)
            && string.Equals(law.RoomKey, roomKey, StringComparison.OrdinalIgnoreCase));

    public static async Task ApplyAsync(CatalogDbContext context, CancellationToken ct = default)
    {
        var keys = Laws.Select(law => law.Key).ToArray();
        var existing = await context.PalaceLawDefinitions.Where(law => keys.Contains(law.Key))
            .ToDictionaryAsync(law => law.Key, ct);
        var now = DateTime.UtcNow;
        foreach (var law in Laws)
        {
            if (existing.TryGetValue(law.Key, out var stored)
                && !EarlierManagedVersions.Contains(stored.Version, StringComparer.Ordinal))
            {
                continue;
            }

            // New versioned sets are separate from the historical sets. The old
            // sets may still be referenced by unrelated authored content.
            var effects = new EffectSetEntity
            {
                Id = Guid.NewGuid(), Key = $"{law.Key}.{Version}", DisplayName = law.Name,
                Version = Version, Status = "Active", CreatedAtUtc = now, UpdatedAtUtc = now,
                Effects = law.Effects.Select((effect, order) => new EffectDefinitionEntity
                {
                    Id = Guid.NewGuid(), EffectType = effect.Type, TargetScope = "Run",
                    Value = effect.Value, ValueMode = "Flat", Duration = Duration,
                    StackPolicy = "Additive", Condition = effect.Condition, Order = order,
                }).ToList(),
            };

            var entity = stored ?? new PalaceLawDefinitionEntity
            {
                Id = Guid.NewGuid(), Key = law.Key, Status = "Active", CreatedAtUtc = now,
            };
            entity.Name = law.Name;
            entity.DisplayName = law.Name;
            entity.Description = law.Description;
            entity.Version = Version;
            entity.Visibility = "Visible";
            entity.Scope = "Room";
            entity.Duration = Duration;
            entity.ImpactDomainsJson = JsonSerializer.Serialize(new[] { law.Domain });
            entity.Rarity = law.Rarity;
            entity.Polarity = law.Polarity;
            entity.MinDepth = law.MinDepth;
            entity.MaxDepth = null;
            entity.IsMajeure = law.IsMajor;
            entity.RoomKey = law.RoomKey;
            entity.IsCumulExempt = law.RoomKey is not null;
            entity.ExclusionKeysJson = law.Excludes is null ? "[]" : JsonSerializer.Serialize(new[] { law.Excludes });
            // A tracked law with a new, client-assigned effect-set ID does not imply
            // an INSERT. Register the whole new set before linking the existing law.
            context.EffectSets.Add(effects);
            entity.EffectSet = effects;
            entity.UpdatedAtUtc = now;
            if (stored is null) context.PalaceLawDefinitions.Add(entity);
        }

        await context.SaveChangesAsync(ct);
    }
}
