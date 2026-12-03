using System.Globalization;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Events.Dtos;
using Leds.GameEngine.Infrastructure.Generation.Randomness;
using Leds.GameEngine.Infrastructure.Generation.RoomMaps.Hall;

namespace Leds.GameEngine.Infrastructure.Generation.InfiniteWay;

public sealed record InfiniteWayHallSnapshot(
    int Seed, string CurrentNodeId, bool IsComplete,
    int Vitality, int Clues, int Fragments, bool SoiledCarpet,
    IReadOnlyList<InfiniteWayNode> Nodes, IReadOnlyList<InfiniteWayEdge> Edges,
    IReadOnlyList<InfiniteWayChoice> Choices, IReadOnlyList<InfiniteWayVisit> Visits,
    InfiniteWayPendingEvent? PendingEvent);

/// <summary>One replayable Hall, separated from account state and persisted runs.</summary>
public sealed class InfiniteWayHall(
    ISeededRandomFactory random,
    CatalogNpcDialogueGraph butler,
    IReadOnlyCollection<CatalogRewardCursePool> rewardPools)
{
    public const int MaxPathLength = 3;
    private const int StartVitality = 85;
    private const string Start = "hall-entree";
    private const string Exit = "hall-sortie";
    private const string Tea = "the";
    private const string Butler = "majordome";
    private const string Carpet = "tapis";
    private const string Lounge = "salon";
    private const string Ledger = "registre";
    private const string Guard = "veilleur";

    private sealed record Place(string Id, int Level, string Name, string EventType, string Hint);

    private static readonly Place[] Places =
    [
        new(Start, 0, "Entrée", "Seuil", ""),
        new(Butler, 1, "Majordome", "Rencontre", "Écouter la règle du Hall avant d’avancer."),
        new(Carpet, 1, "Tapis", "Règle", "Couper par le tapis sans essuyer tes pieds."),
        new(Lounge, 1, "Salon", "Objet", "Longer les murs et fouiller une malle."),
        new(Tea, 2, "Service du thé", "Repos", "Accepter ou refuser la tasse du Majordome."),
        new(Ledger, 2, "Registre", "Mémoire", "Lire ce que le Hall a noté sur ses visiteurs."),
        new(Guard, 2, "Veilleur", "Rencontre", "Passer sous le regard de la personne qui surveille le tapis."),
        new(Exit, 3, "Sortie commune", "Seuil", "Quitter le Hall avec les conséquences du trajet."),
    ];

    private static readonly InfiniteWayEdge[] Links =
    [
        new(Start, Butler), new(Start, Carpet), new(Start, Lounge),
        new(Butler, Tea), new(Butler, Ledger),
        new(Carpet, Tea), new(Carpet, Guard),
        new(Lounge, Ledger), new(Lounge, Guard),
        new(Tea, Exit), new(Ledger, Exit), new(Guard, Exit),
    ];

    public InfiniteWayHallSnapshot? Replay(int seed, IReadOnlyList<string> path)
    {
        if (seed <= 0 || path.Count > MaxPathLength || !butler.Nodes.TryGetValue(butler.EntryNodeKey, out var entry))
            return null;

        var cursor = Start;
        var visits = new List<InfiniteWayVisit>(path.Count);
        InfiniteWayPendingEvent? pending = null;
        var vitality = StartVitality;
        var clues = 0;
        var fragments = 0;
        var soiled = false;
        for (var index = 0; index < path.Count; index++)
        {
            var parts = path[index].Split('~');
            var next = parts[0];
            if (parts.Length > 2 || !Links.Any(edge => edge.From == cursor && edge.To == next))
                return null;

            var response = parts.Length == 2 ? parts[1] : null;
            if (response is not null && (next != Tea || response is not ("boire" or "partir")
                || !entry.Choices.Any(choice => choice.Key == response)))
                return null;

            var place = Places.Single(p => p.Id == next);
            var priorClues = clues;
            var priorFragments = fragments;
            var priorSoiled = soiled;
            string description;
            switch (next)
            {
                case Butler:
                    clues++;
                    description = Welcome(entry);
                    break;
                case Carpet:
                    soiled = true;
                    description = entry.Choices.SingleOrDefault(choice => choice.Key == "salir")?.Consequences
                        .FirstOrDefault(consequence => consequence.Kind == "Narrative")?.NarrativeFragmentKey
                        ?? HallEntreeProtocol.TapisRule.WarningMessage;
                    break;
                case Lounge:
                    fragments++;
                    description = "Dans une malle du salon, un fragment est coincé sous la doublure. Tu le prends sans passer sur le tapis.";
                    break;
                case Tea when response is null:
                    if (index != path.Count - 1)
                        return null;
                    var options = entry.Choices.Where(choice => choice.Key is "boire" or "partir")
                        .Select(choice => new NodeEventChoiceDto(choice.Key, choice.Label,
                            choice.Key == "boire" ? "Accepter ce que donne la tasse." : "Ne rien boire."))
                        .ToArray();
                    if (options.Length != 2)
                        return null;
                    pending = new(Tea, options);
                    description = soiled ? string.Join(" ", entry.RupturedLines ?? entry.Lines) : string.Join(" ", entry.Lines);
                    break;
                case Tea when response == "partir":
                    description = "Tu laisses la tasse. Le Majordome ne t’arrête pas. Tu repars avec la même vitalité.";
                    break;
                case Tea:
                    var amount = TeaAmount(seed, soiled);
                    if (amount is null)
                        return null;
                    vitality = soiled ? Math.Max(0, vitality - amount.Value) : Math.Min(100, vitality + amount.Value);
                    description = soiled
                        ? $"L’eau a un goût amer. Le poison te coûte {amount.Value} points de vitalité."
                        : $"La chaleur t’apaise. Tu récupères {vitality - StartVitality} points de vitalité.";
                    break;
                case Ledger:
                    clues += cursor == Butler ? 2 : 1;
                    description = cursor == Butler
                        ? "En repensant à l’avertissement du Majordome, tu reconnais les annotations du registre : le Hall note qui respecte son seuil."
                        : "Dans le registre, des noms ont été rayés à la même page. Tu notes ce détail avant de refermer le livre.";
                    break;
                case Guard:
                    description = soiled
                        ? "Le Veilleur regarde tes semelles. Il se décale, mais te suit des yeux jusqu’à la sortie."
                        : "Le Veilleur s’écarte. Il n’a relevé aucune trace sur le tapis.";
                    break;
                default:
                    description = soiled
                        ? "La porte te laisse passer. Derrière toi, le Majordome regarde encore la trace sur son tapis."
                        : clues > 0
                            ? "Tu franchis le seuil en sachant ce que le Hall attend de ses visiteurs."
                            : "Tu franchis le seuil en emportant ce que tu as trouvé dans le salon.";
                    break;
            }

            var delta = new InfiniteWayResources(fragments - priorFragments, clues - priorClues, soiled && !priorSoiled ? 1 : 0);
            visits.Add(new(next, place.Name, description, delta, path[index],
                new(place.EventType, place.Name, place.Hint, null)));
            cursor = next;
        }

        InfiniteWayChoice[] choices = pending is not null ? [] : Links.Where(edge => edge.From == cursor)
            .Select(edge => Places.Single(place => place.Id == edge.To))
            .Select(place => new InfiniteWayChoice(place.Id, place.Name, place.Hint)).ToArray();
        return new(seed, cursor, cursor == Exit, vitality, clues, fragments, soiled,
            Places.Select(place => new InfiniteWayNode(place.Id, place.Level, place.Name,
                place.Level is 0 or 3 ? "threshold" : "event", place.EventType)).ToArray(),
            Links, choices, visits, pending);
    }

    private string Welcome(CatalogNpcDialogueNode entry)
    {
        var question = entry.Choices.SingleOrDefault(choice => choice.Key == "questionner");
        var confidence = question?.NextNodeKey is { } key && butler.Nodes.TryGetValue(key, out var node)
            ? node.Lines : [];
        return string.Join(" ", entry.Lines.Concat(confidence));
    }

    private int? TeaAmount(int seed, bool soiled)
    {
        var poolKey = soiled ? "pool.majordome.eau-poison-degats" : "pool.majordome.eau-benigne";
        var kind = soiled ? "Damage" : "Heal";
        var values = rewardPools.FirstOrDefault(pool => pool.Key == poolKey)?.Entries
            .Where(item => item.ResultKind == kind && item.Availability.Count == 0 && item.Amount > 0)
            .Select(item => item.Amount).Order().ToArray() ?? [];
        return values.Length == 0 ? null
            : values[random.CreateForRoom(seed.ToString(CultureInfo.InvariantCulture), 2, "infinite-way-hall-v1").Next(values.Length)];
    }
}
