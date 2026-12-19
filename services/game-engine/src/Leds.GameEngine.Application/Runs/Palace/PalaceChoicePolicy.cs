using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Runs.Palace;

internal static class PalaceChoicePolicy
{
    internal static bool IsOffered(PalaceView? view, string offerId, string choiceId) =>
        view?.Offers.Any(offer => offer.Id == offerId && offer.Choices.Any(choice => choice.Id == choiceId)) == true;

    internal static async Task<PalaceView> StageConfirmedAsync(Run run, string offerId, string choiceId,
        IOutboxWriter outbox, CancellationToken ct)
    {
        var view = PalaceLife.Project(run) ?? throw new InvalidOperationException("Accepted Palace choice lost its projection.");
        run.AppendJournalEntry(view.History.Last());
        if (offerId == "end" && choiceId == "read" && !run.MemoryFragments.Contains("palace.witness"))
            await outbox.WriteAsync(new PalaceMemoryIntegrationEvent(run.Id.Value, run.PlayerId, view.Theme), ct);
        return view;
    }
}
