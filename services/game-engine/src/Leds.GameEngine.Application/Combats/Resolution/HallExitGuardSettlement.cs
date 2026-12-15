using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Combats.Resolution;

internal static class HallExitGuardSettlement
{
    internal static async Task SaveTacticalOutcomeAsync(
        this IRunRepository runs, IRewardOfferRepository rewards, Run run, RewardOffer? offer, CancellationToken ct)
    {
        if (offer is not null && run.HasHallExitGuard && run.CurrentRoom.HallExitGuardDefeated
            && run.CurrentRoom.CurrentResolvedNode?.EventType == Domain.Nodes.NodeEventType.Exit)
        {
            // Do not leave a defeated guard with a dangling reward ID if the process stops
            // between writes. Victory, reward and currency outbox commit together.
            await runs.UpdateWithRewardAsync(run, offer, ct);
            return;
        }

        await runs.UpdateAsync(run, ct);
        if (offer is not null)
            await rewards.AddAsync(run.Id, offer, ct);
    }
}
