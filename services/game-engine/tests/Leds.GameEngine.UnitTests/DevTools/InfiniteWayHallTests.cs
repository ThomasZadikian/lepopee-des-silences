using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Infrastructure.Generation.InfiniteWay;
using Leds.GameEngine.Infrastructure.Generation.Randomness;
using Xunit;

namespace Leds.GameEngine.UnitTests.DevTools;

public sealed class InfiniteWayHallTests
{
    private static readonly CatalogNpcDialogueNode Entry = new("seuil", "Le Majordome",
        ["Bienvenue."],
        [
            new("questionner", "L’interroger sur le tapis", [], [], null),
            new("salir", "Ne pas essuyer ses pieds", [], [], null),
            new("boire", "Boire l’eau", [], [], null),
            new("partir", "S’éloigner", [], [], null),
        ], RupturedLines: ["Le tapis n’oublie pas."]);
    private static readonly CatalogNpcDialogueGraph Dialogue = new("test", "1", "seuil",
        new Dictionary<string, CatalogNpcDialogueNode> { ["seuil"] = Entry });
    private static readonly CatalogRewardCursePool[] Pools =
    [
        new("pool.majordome.eau-benigne", "Bienveillante", "", "1", [new("Reward", "Heal", null, 15, [])]),
        new("pool.majordome.eau-poison-degats", "Poison", "", "1", [new("Curse", "Damage", null, 14, [])]),
    ];
    private readonly InfiniteWayHall _hall = new(new SeededRandomFactory(), Dialogue, Pools);

    [Fact]
    public void TheHallHasEightNodesAndEveryOpeningConnectsToTwoEvents()
    {
        var entry = Replay();
        Assert.Equal(8, entry.Nodes.Count);
        Assert.Equal(3, entry.Choices.Count);
        Assert.All(entry.Choices, choice => Assert.Equal(2, Replay(choice.Id).Choices.Count));
        Assert.All(entry.Choices.SelectMany(first => Replay(first.Id).Choices.Select(second => (first.Id, Second: second.Id))),
            route =>
            {
                var response = route.Second == "the" ? "the~partir" : route.Second;
                var end = Replay(route.Id, response, "hall-sortie");
                Assert.True(end.IsComplete);
                Assert.Equal(2, end.Visits.Count(visit => visit.NodeId != "hall-sortie"));
            });
    }

    [Fact]
    public void TheSameTeaUsesTheSharedCatalogPoolsAccordingToTheCarpetState()
    {
        var ordinary = Replay("majordome", "the~boire");
        var poisoned = Replay("tapis", "the~boire");
        Assert.Equal(100, ordinary.Vitality);
        Assert.Equal(71, poisoned.Vitality);
        Assert.Equal(ordinary.CurrentNodeId, poisoned.CurrentNodeId);
        Assert.NotEqual(ordinary.Visits.Last().Text, poisoned.Visits.Last().Text);
    }

    [Fact]
    public void TheTeaAsksForAnAnswerAndRejectsAnInvalidResponseOrALateralMove()
    {
        var tea = Replay("tapis", "the");
        Assert.Empty(tea.Choices);
        Assert.Contains("Le tapis n’oublie pas.", tea.Visits.Last().Text);
        Assert.Equal(2, tea.PendingEvent!.Choices.Count);
        Assert.Null(_hall.Replay(13, ["tapis", "the", "hall-sortie"]));
        Assert.Null(_hall.Replay(13, ["tapis", "registre"]));
        Assert.Null(_hall.Replay(13, ["tapis", "the~don"]));
        Assert.Equal(85, Replay("tapis", "the~partir").Vitality);
    }

    private InfiniteWayHallSnapshot Replay(params string[] path) => _hall.Replay(13, path)!;
}
