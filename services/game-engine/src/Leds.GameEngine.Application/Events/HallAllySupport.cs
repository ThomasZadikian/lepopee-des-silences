using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Events;

/// <summary>A run rule offered at the Hall's entrance independently of authored dialogue content.</summary>
public static class HallAllySupport
{
    private const string NpcKey = "npc.majordome";
    private const string ChoiceKey = "run-action.request-hall-support";
    private const string MemoryFlag = "run-support.gardienne-du-seuil";
    public const string DisplayName = "Gardienne du seuil";

    public static bool IsRequestChoice(string choiceId) =>
        string.Equals(choiceId, ChoiceKey, StringComparison.OrdinalIgnoreCase);

    public static bool Granted(Run run) =>
        run.Mode == RunMode.Normal && run.GetNpcRelationship(NpcKey)?.HasFlag(MemoryFlag) == true;

    public static IEnumerable<CatalogNpcDialogueChoice> Choices(
        Run run, CatalogNpcDefinition npc, CatalogNpcDialogueNode node)
    {
        foreach (var choice in node.Choices)
        {
            yield return choice;
        }

        if (run.Mode != RunMode.Normal
            || !run.CurrentRoom.IsEntranceHall
            || !string.Equals(npc.Key, NpcKey, StringComparison.OrdinalIgnoreCase)
            || node.Key != npc.DialogueGraph?.EntryNodeKey
            || Granted(run))
            yield break;

        yield return new CatalogNpcDialogueChoice(
            ChoiceKey, "Demander l’aide de la Gardienne du seuil", [], [
                new CatalogDialogueConsequence("SetMemoryFlag", null, null, null, null, 0,
                    MemoryFlag, null, null, null, null, null),
                new CatalogDialogueConsequence("Narrative", null,
                    "La Gardienne du seuil répondra à ton appel pendant cette traversée.",
                    null, null, 0, null, null, null, null, null, null)
            ], null);
    }
}
