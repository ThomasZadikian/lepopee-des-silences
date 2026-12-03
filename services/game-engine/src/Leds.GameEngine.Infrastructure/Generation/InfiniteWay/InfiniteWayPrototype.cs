using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Leds.GameEngine.Application.Events.Dtos;
using Leds.GameEngine.Application.Events.ResolveNodeEvent;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Generation.Randomness;

namespace Leds.GameEngine.Infrastructure.Generation.InfiniteWay;

public sealed record InfiniteWayResources(int Fragments = 0, int Indices = 0, int Marques = 0);
public sealed record InfiniteWayNode(string Id, int Level, string Label, string Kind, string? EventType = null);
public sealed record InfiniteWayEdge(string From, string To);
public sealed record InfiniteWayChoice(string Id, string Label, string Hint);
public sealed record InfiniteWayEvent(string EventType, string Title, string Description, string? Fragment);
public sealed record InfiniteWayPendingEvent(string NodeId, IReadOnlyCollection<NodeEventChoiceDto> Choices);
public sealed record InfiniteWayVisit(
    string NodeId, string Title, string Text, InfiniteWayResources Delta,
    string PathToken, InfiniteWayEvent Event);
public sealed record InfiniteWaySnapshot(
    int Seed, string CurrentNodeId, bool IsComplete, InfiniteWayResources Resources,
    IReadOnlyList<InfiniteWayNode> Nodes, IReadOnlyList<InfiniteWayEdge> Edges,
    IReadOnlyList<InfiniteWayChoice> Choices, IReadOnlyList<InfiniteWayVisit> Visits,
    InfiniteWayPendingEvent? PendingEvent = null);

/// <summary>Development-only, deterministic traversal. It does not create or modify a persisted Run.</summary>
public sealed class InfiniteWayPrototype(
    ISeededRandomFactory randomFactory, INodeEventResolverDispatcher eventDispatcher, EmotionalAffinityMatrixSnapshot matrix)
{
    public const int MaxPathLength = 7;
    private const string Version = "infinite-way-v2";
    // Only identifies the disposable domain context used by the shared resolver. No repository is used.
    private static readonly Guid PrototypePlayer = Guid.Parse("96bf84c9-ff32-4e8f-a476-d560abfce3a2");
    private const string Start = "start";
    private const string Finish = "finish";

    private sealed record Step(
        string Id, string Label, string Hint, string Title, string Text, InfiniteWayResources Delta, NodeEventType EventType = NodeEventType.Memory);

    private static readonly Step[] Openings =
    [
        new("archive", "Archives", "Chercher des indices.", "Les Archives noyées",
            "Trois feuillets annotés sont encore lisibles. Quelqu’un a déjà payé pour une information fausse.", new(Indices: 3)),
        new("counter", "Comptoir", "Prendre des fragments.", "Le Comptoir désert",
            "Sous une soucoupe, trois fragments ont été laissés en paiement. Tu les prends.", new(Fragments: 3), NodeEventType.Item),
        new("courier", "Coursier", "Accepter une dette pour apprendre quelque chose.", "La Commission",
            "Le coursier te confie un nom et retient le tien. Tu repars avec un indice et une marque.", new(Indices: 1, Marques: 1), NodeEventType.Npc),
        new("vault", "Coffre", "Beaucoup de fragments, mais pas discrètement.", "Le Coffre entrouvert",
            "Tu prends quatre fragments. En se refermant, le couvercle imprime deux traits noirs sur ta manche.", new(Fragments: 4, Marques: 2), NodeEventType.Item),
        new("watch", "Guet", "Observer avant de prendre un risque.", "Le Poste de guet",
            "Tu repères le signe qui distingue les portes surveillées. Personne ne t’a vu.", new(Indices: 1)),
        new("market", "Quai", "Emporter un peu d’argent et une information.", "Le Quai des échanges",
            "Une passeuse te laisse un fragment et te décrit le signe de reconnaissance des courtiers.", new(Fragments: 1, Indices: 1), NodeEventType.Merchant),
    ];

    private static readonly Step[] Shelters =
    [
        new("s1", "", "", "L’Alcôve", "Une cache contient un fragment abandonné par un voyageur.", new(Fragments: 1), NodeEventType.Item),
        new("s2", "", "", "Le Carnet oublié", "Une annotation confirme où la prochaine rencontre doit avoir lieu.", new(Indices: 1)),
        new("s3", "", "", "La Fontaine basse", "L’eau efface une marque, si tu en portes une. Tu peux reprendre la route sans payer.", new(Marques: -1), NodeEventType.Rest),
        new("s4", "", "", "La Veille silencieuse", "Tu attends de distinguer les pas derrière la cloison. L’attente te livre un indice.", new(Indices: 1)),
    ];

    private static readonly Step[] Detours =
    [
        new("d1", "", "", "La Cassette à grelots", "Tu récupères deux fragments, mais le bruit avertit quelqu’un de ton passage.", new(Fragments: 2, Marques: 1), NodeEventType.Item),
        new("d2", "", "", "La Lettre sous scellé", "La lettre contient deux indices. En brisant la cire, tu laisses une marque.", new(Indices: 2, Marques: 1)),
        new("d3", "", "", "La Poche cousue", "Tu découds une doublure : un fragment et un indice, en échange d’une trace de ton passage.", new(Fragments: 1, Indices: 1, Marques: 1), NodeEventType.Item),
        new("d4", "", "", "Le Parieur", "Tu repars avec trois fragments. Le parieur note ton nom deux fois dans son registre.", new(Fragments: 3, Marques: 2), NodeEventType.Curse),
    ];

    private static readonly Step[] Junctions =
    [
        new("auction", "Courtier", "Tes indices ou tes fragments peuvent changer l’échange.", "Le Courtier",
            "Le courtier te laisse passer, mais tu n’as rien à négocier avec lui.", new(), NodeEventType.Merchant),
        new("witness", "Témoin", "Le témoin fait plus facilement confiance à qui n’a pas laissé de traces.", "Le Témoin",
            "Le témoin parle à voix basse. Il reconnaît les traces que tu as laissées et ne donne qu’un indice.", new(Indices: 1)),
        new("toll", "Péage", "Les fragments paient le passage ; sans eux, tu laisses une marque.", "Le Péage",
            "Tu n’as rien à déposer dans la coupe. Le péage te laisse passer en inscrivant une marque.", new(Marques: 1), NodeEventType.Merchant),
        new("cistern", "Citerne", "Effacer une trace.", "La Citerne des ombres",
            "Ton reflet reste à la surface un instant de trop. Quand tu te relèves, une marque a disparu.", new(Marques: -1), NodeEventType.Rest),
        new("bell", "Cloche", "Répondre à une voix inconnue.", "La Personne sous la cloche",
            "Une parole transmise de voyageur en voyageur arrive enfin jusqu’à toi.", new(Indices: 1), NodeEventType.Npc),
        new("niche", "Niche", "Fouiller les débris.", "La Niche à deux fonds",
            "Une pierre tourne dans son logement. Derrière elle, deux fragments attendent.", new(Fragments: 2), NodeEventType.Item),
    ];

    private static readonly Step[] Approaches =
    [
        new("observe", "Observer", "Prends un indice de plus, sans dépenser.", "Le Dernier Guet",
            "Tu observes en silence et remarques le détail que les autres avaient laissé passer.", new(Indices: 1)),
        new("pay", "Négocier", "Échange un fragment contre un passage plus discret si tu le peux.", "Le Passage discret",
            "Sans fragment, tu empruntes quand même le passage qu’on t’indique, mais il garde une trace de toi.", new(Marques: 1), NodeEventType.Merchant),
    ];

    private static readonly Step[] Galleries =
    [
        new("bridge", "Pont", "Lire les traces sur le pont.", "Le Pont des traces",
            "Il y a deux empreintes différentes sur cette pierre. Une seule se dirige vers l’arrivée.", new(Indices: 1)),
        new("oath", "Serment", "Accepter ou refuser une dette.", "Le Serment suspendu",
            "On t’offre des fragments si tu consens à porter une autre marque.", new(Fragments: 3, Marques: 1), NodeEventType.Curse),
        new("rain", "Pluie", "Laisser la pluie effacer une trace.", "La Galerie de pluie",
            "Tu attends sous l’averse avant de repartir. L’eau emporte une de tes marques.", new(Marques: -1), NodeEventType.Rest),
        new("mask", "Masque", "Écouter quelqu’un, ou continuer.", "La Voix au masque",
            "Le masque n’a pas bougé ; la voix t’a pourtant confié un indice.", new(Indices: 1), NodeEventType.Npc),
        new("vaulting", "Voûte", "Chercher des fragments.", "La Voûte renversée",
            "Deux fragments tiennent dans une fissure, à portée de main.", new(Fragments: 2), NodeEventType.Item),
        new("mirror", "Miroir", "Regarder ce qui précède ton reflet.", "Le Miroir sans visage",
            "Le miroir ne te rend pas ton visage, mais le dernier regard de quelqu’un passé avant toi.", new(Indices: 1)),
        new("dealer", "Commis", "Troquer un fragment si tu en as un.", "Le Commis du passage",
            "Le commis te montre tout de même la direction, même si tu n’as rien à échanger.", new(), NodeEventType.Merchant),
        new("ink", "Encre", "Récupérer un fragment en laissant une trace.", "Les Marches d’encre",
            "Tu arraches un fragment à la rampe. L’encre ne quitte plus ta paume.", new(Fragments: 1, Marques: 1), NodeEventType.Item),
        new("rest", "Banc", "Se reposer sans autre coût.", "Le Banc de l’entre-deux",
            "Assis un instant, tu sens une marque se détacher de ta peau.", new(Marques: -1), NodeEventType.Rest),
    ];

    private static readonly Step[] Thresholds =
    [
        new("lantern", "Lanterne", "Voir le signe au-dessus de la sortie.", "La Lanterne étroite",
            "La lumière montre un signe invisible depuis l’autre côté du seuil.", new(Indices: 1)),
        new("veil", "Voile", "Laisser une marque derrière le voile.", "Le Voile des portes",
            "Un morceau de tissu retient la dernière poussière de ton passage.", new(Marques: -1), NodeEventType.Rest),
        new("sill", "Appui", "Ramasser un fragment avant le dernier choix.", "L’Appui de fenêtre",
            "Un fragment glisse le long du rebord et vient heurter ta main.", new(Fragments: 1), NodeEventType.Item),
        new("water", "Vasque", "Se retirer un instant.", "La Vasque noire",
            "L’eau demeure noire. Tu attends assez longtemps pour ne plus y voir ton reflet.", new(Marques: -1), NodeEventType.Rest),
    ];

    public InfiniteWaySnapshot? Replay(int seed, IReadOnlyList<string> path)
    {
        if (seed <= 0 || path.Count > MaxPathLength)
            return null;

        var (nodes, edges, steps) = Build(seed, randomFactory);
        var resources = new InfiniteWayResources();
        var cursor = Start;
        var visits = new List<InfiniteWayVisit>(path.Count);
        InfiniteWayPendingEvent? pending = null;
        for (var index = 0; index < path.Count; index++)
        {
            var token = path[index];
            var parts = token.Split('~');
            var id = parts[0];
            if (parts.Length > 2 || !edges.Any(edge => edge.From == cursor && edge.To == id))
                return null;

            var step = Resolve(steps[id], resources);
            var outcome = ResolvePalaceEvent(seed, step);
            var choiceId = parts.Length == 2 ? parts[1] : null;
            if (choiceId is not null && (!outcome.RequiresPlayerChoice ||
                !outcome.Choices.Any(choice => choice.ChoiceId == choiceId)))
                return null;

            if (outcome.RequiresPlayerChoice && choiceId is null)
            {
                if (index != path.Count - 1)
                    return null;
                pending = new(id, outcome.Choices);
                step = step with { Text = outcome.Description, Delta = new() };
            }
            else if (choiceId is not null)
            {
                step = ApplyPrototypeChoice(step, choiceId);
            }

            var revised = new InfiniteWayResources(
                Math.Max(0, resources.Fragments + step.Delta.Fragments),
                Math.Max(0, resources.Indices + step.Delta.Indices),
                Math.Max(0, resources.Marques + step.Delta.Marques));
            visits.Add(new(id, step.Title, step.Text, new(
                revised.Fragments - resources.Fragments,
                revised.Indices - resources.Indices,
                revised.Marques - resources.Marques), token,
                new(steps[id].EventType.ToString(), outcome.Title, outcome.Description,
                    outcome.NarrativeFragments.FirstOrDefault()?.Text)));
            resources = revised;
            cursor = id;
        }

        InfiniteWayChoice[] choices = pending is not null ? [] : edges.Where(edge => edge.From == cursor)
            .Select(edge => steps[edge.To])
            .Select(step => new InfiniteWayChoice(step.Id, step.Label, step.Hint)).ToArray();
        return new(seed, cursor, cursor == Finish, resources, nodes, edges, choices, visits, pending);
    }

    private NodeEventResolutionResult ResolvePalaceEvent(int seed, Step step)
    {
        // The same domain resolver used by map nodes. Stable IDs preserve even the Memory fragment key.
        var identity = SHA256.HashData(Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture,
            $"{Version}:{seed}:{step.Id}")));
        var node = MapNode.Rehydrate(new NodeId(new Guid(identity.AsSpan(0, 16))),
            step.EventType, 1, 1, 0, "standard", [], false, NodeState.Available, null);
        var room = Room.Create(0, RoomType.Threshold, "Threshold", null, [node], 4, 4, 0, 1, 2, Version, "2");
        var run = Run.StartNew(PrototypePlayer, seed.ToString(CultureInfo.InvariantCulture),
            Version, Version, room, DateTimeOffset.UnixEpoch, emotionalAffinityMatrix: matrix);
        return eventDispatcher.Resolve(new(run, room, node));
    }

    private static Step ApplyPrototypeChoice(Step step, string choiceId) => choiceId switch
    {
        "leave" => step with { Text = "Tu t’éloignes sans rien promettre. Le chemin reste ouvert.", Delta = new() },
        "reject-curse" => step with { Text = "Tu refuses la dette. Le Palais te laisse passer sans rien te donner.", Delta = new() },
        _ => step,
    };

    private static (List<InfiniteWayNode> Nodes, List<InfiniteWayEdge> Edges, Dictionary<string, Step> Steps)
        Build(int seed, ISeededRandomFactory stream)
    {
        var nodes = new List<InfiniteWayNode> { new(Start, 0, "Départ", "start") };
        var edges = new List<InfiniteWayEdge>();
        var steps = new Dictionary<string, Step>(StringComparer.Ordinal);
        void Add(Step step, int level, string kind)
        {
            nodes.Add(new(step.Id, level, step.Label, kind, step.EventType.ToString()));
            steps.Add(step.Id, step);
        }

        var random = stream.CreateForRoom(seed.ToString(CultureInfo.InvariantCulture), 2, Version);
        for (var index = 0; index < Openings.Length; index++)
        {
            var opening = Openings[index];
            Add(opening, 1, "opening");
            edges.Add(new(Start, opening.Id));
            var shelter = Shelters[random.Next(Shelters.Length)] with
            {
                Id = opening.Id + "-1", Label = "S’abriter", Hint = "Un petit avantage possible, sans nouvelle marque.",
            };
            var detour = Detours[random.Next(Detours.Length)] with
            {
                Id = opening.Id + "-2", Label = "Faire un détour", Hint = "Un gain plus important, mais tu peux laisser une trace.",
            };
            var echo = new Step(opening.Id + "-3", "Suivre un écho", "Écouter une voix, ou poursuivre sans elle.",
                "L’Écho sans nom", "La voix te laisse un indice, sans te demander ton nom.", new(Indices: 1), NodeEventType.Npc);
            var next = new[] { shelter, detour, echo };
            for (var j = 0; j < next.Length; j++)
            {
                Add(next[j], 2, "event");
                edges.Add(new(opening.Id, next[j].Id));
                var offset = (index * 2 + j) % (Junctions.Length - 1);
                var first = j == 0 ? 0 : (index + j) % Junctions.Length;
                var second = offset + 1;
                if (second == first) second = (second + 1) % Junctions.Length;
                edges.Add(new(next[j].Id, Junctions[first].Id));
                edges.Add(new(next[j].Id, Junctions[second].Id));
            }
        }

        AddLayer(Junctions, Galleries, 3, "junction", 3);
        AddLayer(Galleries, Thresholds, 4, "event", 2);
        AddLayer(Thresholds, Approaches, 5, "junction", 2);
        foreach (var approach in Approaches)
        {
            Add(approach, 6, "direction");
            edges.Add(new(approach.Id, Finish));
        }

        Add(new(Finish, "Franchir", "Tous les trajets franchissent ce dernier seuil.", "L’Arrivée", "", new()), 7, "finish");
        return (nodes, edges, steps);

        void AddLayer(Step[] layer, Step[] successors, int level, string kind, int fanOut)
        {
            for (var index = 0; index < layer.Length; index++)
            {
                Add(layer[index], level, kind);
                for (var j = 0; j < fanOut; j++)
                {
                    var offset = successors.Length == 2 ? 0 : index * 2;
                    edges.Add(new(layer[index].Id, successors[(offset + j) % successors.Length].Id));
                }
            }
        }
    }

    private static Step Resolve(Step step, InfiniteWayResources r) => step.Id switch
    {
        "auction" when r.Indices >= 2 => step with
        {
            Text = "Tu reconnais la fausse provenance. Pour te faire taire, le courtier ajoute deux fragments à ta bourse.",
            Delta = new(Fragments: 2),
        },
        "auction" when r.Fragments >= 2 => step with
        {
            Text = "Tu peux payer les deux fragments demandés. Le courtier te vend un renseignement assez précis pour compter comme deux indices.",
            Delta = new(Fragments: -2, Indices: 2),
        },
        "witness" when r.Marques == 0 => step with
        {
            Text = "Le témoin ne trouve aucune marque sur toi. Il te confie sa version entière, et pas seulement ce qu’on dit au marché.",
            Delta = new(Indices: 2),
        },
        "toll" when r.Fragments > 0 => step with
        {
            Text = "Tu poses un fragment dans la coupe. Tu passes sans laisser de nouvelle marque.",
            Delta = new(Fragments: -1),
        },
        "dealer" when r.Fragments > 0 => step with
        {
            Text = "Le commis accepte un fragment et te glisse deux indices avant de te laisser passer.",
            Delta = new(Fragments: -1, Indices: 2),
        },
        "pay" when r.Fragments > 0 => step with
        {
            Text = "Un fragment paie le détour discret. Si tu portais une marque, la passeuse la fait disparaître.",
            Delta = new(Fragments: -1, Marques: -1),
        },
        Finish when r.Marques >= 2 => step with
        {
            Text = "Tu franchis le seuil. Derrière toi, quelqu’un reconnaît les marques de ton passage et referme la grille à voix haute.",
        },
        Finish when r.Indices >= 3 => step with
        {
            Text = "Tu franchis le seuil en sachant enfin pourquoi les routes se rejoignent : quelqu’un avait prévu que tu arrives par l’autre côté.",
        },
        Finish => step with
        {
            Text = "Tu franchis le seuil sans cérémonie. Tu n’as pas tout compris, mais le passage est à toi.",
        },
        _ => step,
    };
}
