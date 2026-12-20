using Leds.GameEngine.Application.Events.ChooseEventOption;
using Leds.GameEngine.Application.Events.Dtos;
using Leds.GameEngine.Application.Events.ResolveNodeEvent;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Events;

/// <summary>The first-Hall encounter, its narrative and its run-local decision.</summary>
public static class HallCrackedTray
{
    public const string NodeKey = "event.hall.cracked-tray";
    private const string Title = "Le plateau fêlé";
    private const string Speaker = "La servante";

    private sealed record Answer(NodeEventChoiceDto Choice, string Reply, string Summary,
        string? RunMarker = null, IReadOnlyCollection<AppliedConsequenceEffect>? Effects = null,
        IReadOnlyCollection<NarrativeFragmentDto>? Dialogue = null)
    {
        public IReadOnlyCollection<NarrativeFragmentDto> Lines => Dialogue ?? [new(Speaker, Reply)];
    }

    // Keep an old in-flight request/saved result readable, with its original lack of rewards.
    private static readonly Answer LegacyAsk = new(
        new("ask", "Lui demander conseil", "Écouter la servante avant de repartir."),
        "Dans le Hall, les choses ne font pas toujours le bruit qu’on attend.",
        "La servante reprend son chemin avec son enveloppe.");

    private static readonly IReadOnlyDictionary<string, Answer> Answers = new Dictionary<string, Answer>(StringComparer.Ordinal)
    {
        ["help"] = new(new("help", "L’aider discrètement",
            $"{HallCrackedTrayEffects.HelpPalaceShards} Éclats du Palais au Palier · +{HallCrackedTrayEffects.HelpDamagePercent} % de dégâts dès maintenant."),
            "Merci. Et si l’on vous demande, ce n’était qu’une tasse.",
            $"Elle remet l’enveloppe à l’abri et se souviendra de ton aide. +{HallCrackedTrayEffects.HelpDamagePercent} % de dégâts pour cette traversée ; {HallCrackedTrayEffects.HelpPalaceShards} Éclats du Palais au passage du Hall vers le Palier.",
            HallCrackedTrayEffects.Help,
            [new("palace-shards-deferred", HallCrackedTrayEffects.HelpPalaceShards, "Éclats du Palais au passage du Hall vers le Palier"),
                new("run-damage-percent", HallCrackedTrayEffects.HelpDamagePercent, "Dégâts de l’équipe pour cette traversée"),
                new("servant-positive-memory", 1, "La servante se souviendra de ton aide")]),
        ["watch"] = new(new("watch", "La regarder sans rien dire",
            $"{HallCrackedTrayEffects.WatchPalaceShards} Éclats du Palais au Palier · Indice sur le Majordome (−{HallCrackedTrayEffects.WatchMajordomeReductionPercent} % de dégâts s’il est rencontré)."),
            "Le Majordome et ses satanées politesses. Et dire qu’il suffit de les lui rendre pour ne pas subir ses frappes entièrement.",
            $"Elle range l’enveloppe. {HallCrackedTrayEffects.WatchPalaceShards} Éclats du Palais au passage du Hall vers le Palier. Si tu rencontres le Majordome pendant cette traversée, ses dégâts sont réduits de {HallCrackedTrayEffects.WatchMajordomeReductionPercent} % pour ce prochain combat seulement.",
            HallCrackedTrayEffects.Watch,
            [new("palace-shards-deferred", HallCrackedTrayEffects.WatchPalaceShards, "Éclats du Palais au passage du Hall vers le Palier"),
                new("next-majordome-damage-reduction-percent", HallCrackedTrayEffects.WatchMajordomeReductionPercent, "Dégâts du prochain Majordome")]),
        ["report"] = new(new("report", "Prévenir le Majordome", "Signaler l’incident et l’existence de l’enveloppe."),
            "Je vois.",
            "La servante se souviendra de la dénonciation. Si tu rencontres le Majordome pendant cette traversée, l’une de ses escortes passera sa première action. Aucun Éclat du Palais.",
            HallCrackedTrayEffects.Report,
            [new("servant-negative-memory", 1, "La servante se souviendra de la dénonciation"),
                new("next-majordome-escort-skipped-actions", 1, "Première action passée par une escorte du prochain Majordome")],
            [new("Le Majordome", "Vous me remettrez cette enveloppe à la fin de votre service."),
                new("La servante", "Bien, monsieur.")]),
        ["pass"] = new(new("pass", "Ignorer la rencontre", "Ne pas intervenir."),
            "Bonne traversée.", "Tu laisses la servante à son service, l’enveloppe toujours fermée."),
    };

    public static bool IsNode(MapNode node) => node.EventType == NodeEventType.Memory
        && string.Equals(node.RewardProfile, NodeKey, StringComparison.Ordinal);

    public static NodeEventResolutionResult Describe(MapNode node) => DescribeChoice(node.ChosenEventOptionId);

    // The spatial source uses the authored encounter directly, not a proxy MapNode.
    public static NodeEventResolutionResult DescribeChoice(string? choiceId)
    {
        if (Find(choiceId) is { } answer)
            return NodeEventResolutionResult.Create(NodeEventResolutionKind.NarrativeFragmentRevealed,
                Title, answer.Summary, narrativeFragments: answer.Lines);

        return NodeEventResolutionResult.Create(NodeEventResolutionKind.NarrativeFragmentRevealed,
            Title, "Une servante s’immobilise, un plateau fêlé entre les mains. Une enveloppe scellée a glissé au sol.",
            requiresPlayerChoice: true, choices: Answers.Values.Select(a => a.Choice).ToArray(),
            narrativeFragments: [new NarrativeFragmentDto(Speaker, "Vous avez entendu le plateau. Vous n’avez pas vu l’enveloppe. D’accord ?")]);
    }

    public static CurrentEventChoiceResolutionResult Choose(string choiceId)
        => Find(choiceId) is { } answer
            ? CurrentEventChoiceResolutionResult.Create(choiceId, accepted: true, answer.Summary,
                answer.Lines, appliedEffects: answer.Effects)
            : CurrentEventChoiceResolutionResult.Create(choiceId, accepted: false,
                "Ce choix n’est pas proposé.", encounterCompleted: false);

    public static void RecordChoice(Run run, MapNode node)
    {
        // Called only after ChooseEventOption has validated and saved the node choice.
        if (run.Mode == RunMode.Normal && IsNode(node)
            && node.ChosenEventOptionId is { } choice && Find(choice)?.RunMarker is { } marker
            && !run.MemoryFragments.Contains(marker, StringComparer.Ordinal))
            run.AddMemoryFragment(marker);
    }

    private static Answer? Find(string? choiceId) => choiceId == "ask" ? LegacyAsk
        : choiceId is not null && Answers.TryGetValue(choiceId, out var answer) ? answer
        : null;
}
