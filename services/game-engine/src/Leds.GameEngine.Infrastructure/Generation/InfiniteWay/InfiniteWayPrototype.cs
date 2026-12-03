using Leds.GameEngine.Infrastructure.Generation.Randomness;

namespace Leds.GameEngine.Infrastructure.Generation.InfiniteWay;

public sealed record InfiniteWayResources(int Fragments = 0, int Indices = 0, int Marques = 0);
public sealed record InfiniteWayNode(string Id, int Level, string Label, string Kind);
public sealed record InfiniteWayEdge(string From, string To);
public sealed record InfiniteWayChoice(string Id, string Label, string Hint);
public sealed record InfiniteWayVisit(string NodeId, string Title, string Text, InfiniteWayResources Delta);
public sealed record InfiniteWaySnapshot(
    int Seed, string CurrentNodeId, bool IsComplete, InfiniteWayResources Resources,
    IReadOnlyList<InfiniteWayNode> Nodes, IReadOnlyList<InfiniteWayEdge> Edges,
    IReadOnlyList<InfiniteWayChoice> Choices, IReadOnlyList<InfiniteWayVisit> Visits);

/// <summary>Development-only, deterministic traversal. It does not create or modify a persisted Run.</summary>
public sealed class InfiniteWayPrototype(ISeededRandomFactory randomFactory)
{
    public const int MaxPathLength = 5;
    private const string Start = "start";
    private const string Finish = "finish";

    private sealed record Step(
        string Id, string Label, string Hint, string Title, string Text, InfiniteWayResources Delta);

    private static readonly Step[] Openings =
    [
        new("archive", "Archives", "Chercher des indices.", "Les Archives noyées",
            "Trois feuillets annotés sont encore lisibles. Quelqu’un a déjà payé pour une information fausse.", new(Indices: 3)),
        new("counter", "Comptoir", "Prendre des fragments.", "Le Comptoir désert",
            "Sous une soucoupe, trois fragments ont été laissés en paiement. Tu les prends.", new(Fragments: 3)),
        new("courier", "Coursier", "Accepter une dette pour apprendre quelque chose.", "La Commission",
            "Le coursier te confie un nom et retient le tien. Tu repars avec un indice et une marque.", new(Indices: 1, Marques: 1)),
        new("vault", "Coffre", "Beaucoup de fragments, mais pas discrètement.", "Le Coffre entrouvert",
            "Tu prends quatre fragments. En se refermant, le couvercle imprime deux traits noirs sur ta manche.", new(Fragments: 4, Marques: 2)),
        new("watch", "Guet", "Observer avant de prendre un risque.", "Le Poste de guet",
            "Tu repères le signe qui distingue les portes surveillées. Personne ne t’a vu.", new(Indices: 1)),
        new("market", "Quai", "Emporter un peu d’argent et une information.", "Le Quai des échanges",
            "Une passeuse te laisse un fragment et te décrit le signe de reconnaissance des courtiers.", new(Fragments: 1, Indices: 1)),
    ];

    private static readonly Step[] Shelters =
    [
        new("s1", "", "", "L’Alcôve", "Une cache contient un fragment abandonné par un voyageur.", new(Fragments: 1)),
        new("s2", "", "", "Le Carnet oublié", "Une annotation confirme où la prochaine rencontre doit avoir lieu.", new(Indices: 1)),
        new("s3", "", "", "La Fontaine basse", "L’eau efface une marque, si tu en portes une. Tu peux reprendre la route sans payer.", new(Marques: -1)),
        new("s4", "", "", "La Veille silencieuse", "Tu attends de distinguer les pas derrière la cloison. L’attente te livre un indice.", new(Indices: 1)),
    ];

    private static readonly Step[] Detours =
    [
        new("d1", "", "", "La Cassette à grelots", "Tu récupères deux fragments, mais le bruit avertit quelqu’un de ton passage.", new(Fragments: 2, Marques: 1)),
        new("d2", "", "", "La Lettre sous scellé", "La lettre contient deux indices. En brisant la cire, tu laisses une marque.", new(Indices: 2, Marques: 1)),
        new("d3", "", "", "La Poche cousue", "Tu découds une doublure : un fragment et un indice, en échange d’une trace de ton passage.", new(Fragments: 1, Indices: 1, Marques: 1)),
        new("d4", "", "", "Le Parieur", "Tu repars avec trois fragments. Le parieur note ton nom deux fois dans son registre.", new(Fragments: 3, Marques: 2)),
    ];

    private static readonly Step[] Junctions =
    [
        new("auction", "Courtier", "Tes indices ou tes fragments peuvent changer l’échange.", "Le Courtier",
            "Le courtier te laisse passer, mais tu n’as rien à négocier avec lui.", new()),
        new("witness", "Témoin", "Le témoin fait plus facilement confiance à qui n’a pas laissé de traces.", "Le Témoin",
            "Le témoin parle à voix basse. Il reconnaît les traces que tu as laissées et ne donne qu’un indice.", new(Indices: 1)),
        new("toll", "Péage", "Les fragments paient le passage ; sans eux, tu laisses une marque.", "Le Péage",
            "Tu n’as rien à déposer dans la coupe. Le péage te laisse passer en inscrivant une marque.", new(Marques: 1)),
    ];

    private static readonly Step[] Approaches =
    [
        new("observe", "Observer", "Prends un indice de plus, sans dépenser.", "Le Dernier Guet",
            "Tu observes en silence et remarques le détail que les autres avaient laissé passer.", new(Indices: 1)),
        new("pay", "Négocier", "Échange un fragment contre un passage plus discret si tu le peux.", "Le Passage discret",
            "Sans fragment, tu empruntes quand même le passage qu’on t’indique, mais il garde une trace de toi.", new(Marques: 1)),
    ];

    public InfiniteWaySnapshot? Replay(int seed, IReadOnlyList<string> path)
    {
        if (seed <= 0 || path.Count > MaxPathLength)
            return null;

        var (nodes, edges, steps) = Build(seed);

        var resources = new InfiniteWayResources();
        var cursor = Start;
        var visits = new List<InfiniteWayVisit>(path.Count);
        foreach (var id in path)
        {
            if (!edges.Any(edge => edge.From == cursor && edge.To == id))
                return null;

            var step = Resolve(steps[id], resources);
            var revised = new InfiniteWayResources(
                Math.Max(0, resources.Fragments + step.Delta.Fragments),
                Math.Max(0, resources.Indices + step.Delta.Indices),
                Math.Max(0, resources.Marques + step.Delta.Marques));
            visits.Add(new(id, step.Title, step.Text, new(
                revised.Fragments - resources.Fragments,
                revised.Indices - resources.Indices,
                revised.Marques - resources.Marques)));
            resources = revised;
            cursor = id;
        }

        var choices = edges.Where(edge => edge.From == cursor)
            .Select(edge => steps[edge.To])
            .Select(step => new InfiniteWayChoice(step.Id, step.Label, step.Hint)).ToArray();
        return new(seed, cursor, cursor == Finish, resources, nodes, edges, choices, visits);
    }

    private (List<InfiniteWayNode> Nodes, List<InfiniteWayEdge> Edges, Dictionary<string, Step> Steps) Build(int seed)
    {
        var nodes = new List<InfiniteWayNode> { new(Start, 0, "Départ", "start") };
        var edges = new List<InfiniteWayEdge>();
        var steps = new Dictionary<string, Step>(StringComparer.Ordinal);
        void Add(Step step, int level, string kind)
        {
            nodes.Add(new(step.Id, level, step.Label, kind));
            steps.Add(step.Id, step);
        }

        var random = randomFactory.CreateForRoom(
            seed.ToString(System.Globalization.CultureInfo.InvariantCulture), 2, "infinite-way-v1");
        foreach (var opening in Openings)
        {
            Add(opening, 1, "opening");
            edges.Add(new(Start, opening.Id));
        }

        for (var index = 0; index < Openings.Length; index++)
        {
            var id = Openings[index].Id;
            var shelter = Shelters[random.Next(Shelters.Length)] with
            {
                Id = id + "-1", Label = "S’abriter", Hint = "Un petit avantage possible, sans nouvelle marque.",
            };
            var detour = Detours[random.Next(Detours.Length)] with
            {
                Id = id + "-2", Label = "Faire un détour", Hint = "Un gain plus important, mais tu laisses une trace.",
            };
            Add(shelter, 2, "event");
            Add(detour, 2, "event");
            edges.Add(new(id, shelter.Id));
            edges.Add(new(id, detour.Id));
            Join(shelter.Id, index * 2);
            Join(detour.Id, index * 2 + 1);
        }

        void Join(string id, int offset)
        {
            edges.Add(new(id, Junctions[offset % Junctions.Length].Id));
            edges.Add(new(id, Junctions[(offset + 1) % Junctions.Length].Id));
        }

        foreach (var junction in Junctions)
        {
            Add(junction, 3, "junction");
            foreach (var approach in Approaches)
                edges.Add(new(junction.Id, approach.Id));
        }

        foreach (var approach in Approaches)
        {
            Add(approach, 4, "direction");
            edges.Add(new(approach.Id, Finish));
        }

        Add(new(Finish, "Franchir", "Tous les trajets franchissent ce dernier seuil.", "L’Arrivée", "", new()), 5, "finish");
        return (nodes, edges, steps);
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
