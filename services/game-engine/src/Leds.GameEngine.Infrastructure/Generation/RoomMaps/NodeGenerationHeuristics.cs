using Leds.GameEngine.Application.RoomMaps;
using Leds.GameEngine.Domain.Nodes;

namespace Leds.GameEngine.Infrastructure.Generation.RoomMaps;

/// <summary>Common event weights and reward profiles for Infinite Way.</summary>
public static class NodeGenerationHeuristics
{
    public static NodeEventType PickWeightedNodeType(RoomTypeGenerationProfile profile, Random random)
    {
        var roll = random.Next(profile.TotalWeight);
        var cumulative = 0;

        foreach (var weight in profile.NodeTypeWeights)
        {
            cumulative += weight.Weight;
            if (roll < cumulative)
            {
                return weight.NodeType;
            }
        }

        return profile.NodeTypeWeights[0].NodeType;
    }

    public static string PickRewardProfile(
        NodeEventType type,
        RoomTypeGenerationProfile profile,
        Random random)
    {
        if (profile.RewardProfilesByNodeType.TryGetValue(type, out var options) && options.Count > 0)
        {
            return options.Count == 1 ? options[0] : options[random.Next(options.Count)];
        }

        return type switch
        {
            NodeEventType.Combat => "combat-common",
            NodeEventType.Rest => "rest-safe",
            NodeEventType.Item => "item-common",
            NodeEventType.Npc => "narrative",
            NodeEventType.Merchant => "merchant",
            NodeEventType.Law => "law",
            NodeEventType.Curse => "curse",
            _ => "standard"
        };
    }

}
