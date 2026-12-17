using Leds.GameEngine.Application.Events.ResolveNodeEvent;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Events.Resolvers;

public sealed class RestNodeEventResolver : INodeEventResolver
{
    public NodeEventType EventType => NodeEventType.Rest;

    public NodeEventResolutionResult Resolve(NodeEventResolutionContext context) =>
        NodeEventResolutionResult.Create(
            NodeEventResolutionKind.RestResolved,
            "Une halte au coin du feu",
            $"Chaque allié debout récupère jusqu’à {Run.RestRecoveryPercent} % de ses PV et de son mana maximum. Le repos ne ranime pas les alliés K.O.");
}
