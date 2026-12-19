using Leds.GameEngine.Application.Events.ChooseEventOption;
using Leds.GameEngine.Application.Events.Dtos;
using Leds.GameEngine.Application.Events.ResolveNodeEvent;
using Leds.GameEngine.Domain.Nodes;

namespace Leds.GameEngine.Application.Events;

/// <summary>A standalone first-Hall encounter with no effects outside its resolved node.</summary>
public static class HallCrackedTray
{
    public const string NodeKey = "event.hall.cracked-tray";
    private const string Title = "Le plateau fêlé";
    private const string Speaker = "La servante";

    private sealed record Answer(NodeEventChoiceDto Choice, string Reply);

    private static readonly IReadOnlyDictionary<string, Answer> Answers = new Dictionary<string, Answer>(StringComparer.Ordinal)
    {
        ["help"] = new(new("help", "L’aider à ramasser", "Sans lui demander à qui est le billet."), "Merci. Et si l’on vous demande, ce n’était qu’une tasse."),
        ["ask"] = new(new("ask", "Lui demander conseil", "Écouter la servante avant de repartir."), "Dans le Hall, les choses ne font pas toujours le bruit qu’on attend."),
        ["report"] = new(new("report", "Prévenir le Majordome", "Lui dire que tu comptes signaler l’incident."), "Je vois."),
        ["pass"] = new(new("pass", "Poursuivre", "Ne pas intervenir."), "Bonne traversée."),
    };

    public static bool IsNode(MapNode node) => node.EventType == NodeEventType.Memory
        && string.Equals(node.RewardProfile, NodeKey, StringComparison.Ordinal);

    public static NodeEventResolutionResult Describe(MapNode node)
    {
        if (node.ChosenEventOptionId is { } choice && Answers.TryGetValue(choice, out var answer))
            return NodeEventResolutionResult.Create(NodeEventResolutionKind.NarrativeFragmentRevealed,
                Title, answer.Reply, narrativeFragments: [new NarrativeFragmentDto(Speaker, answer.Reply)]);

        return NodeEventResolutionResult.Create(NodeEventResolutionKind.NarrativeFragmentRevealed,
            Title, "Une servante s’immobilise, un plateau fêlé entre les mains.",
            requiresPlayerChoice: true, choices: Answers.Values.Select(a => a.Choice).ToArray(),
            narrativeFragments: [new NarrativeFragmentDto(Speaker, "Vous avez entendu le plateau. Vous n’avez pas vu le billet. D’accord ?")]);
    }

    public static CurrentEventChoiceResolutionResult Choose(string choiceId)
        => Answers.TryGetValue(choiceId, out var answer)
            ? CurrentEventChoiceResolutionResult.Create(choiceId, accepted: true, answer.Reply,
                [new NarrativeFragmentDto(Speaker, answer.Reply)])
            : CurrentEventChoiceResolutionResult.Create(choiceId, accepted: false,
                "Ce choix n’est pas proposé.", encounterCompleted: false);
}
