using Leds.GameEngine.Application.Markov;
using Leds.GameEngine.Domain.Markov;
using Leds.GameEngine.Domain.Rooms;

namespace Leds.GameEngine.Infrastructure.Generation.Rooms.Types;

public sealed class MarkovRoomTypeResolver : IRoomTypeResolver
{
    private const string Scope = "room-type-generation";

    // Source state substitute used to keep the Markov chain valid when leaving a
    // boss room (Final is rule-based and is not part of the transition matrix).
    private const RoomType PostBossSourceType = RoomType.Antechamber;

    private readonly IRoomTypeMarkovMatrixProvider _matrixProvider;
    private readonly MarkovTransitionResolver _transitionResolver;
    private readonly IMarkovTransitionTraceSink _traceSink;

    public MarkovRoomTypeResolver(
        IRoomTypeMarkovMatrixProvider matrixProvider,
        MarkovTransitionResolver transitionResolver,
        IMarkovTransitionTraceSink traceSink)
    {
        _matrixProvider = matrixProvider;
        _transitionResolver = transitionResolver;
        _traceSink = traceSink;
    }

    public RoomType ResolveNextRoomType(
        string seed,
        int nextRoomDepth,
        RoomType currentRoomType,
        string matrixVersion)
    {
        if (string.IsNullOrWhiteSpace(seed))
        {
            throw new ArgumentException("Seed is required.", nameof(seed));
        }

        if (string.IsNullOrWhiteSpace(matrixVersion))
        {
            throw new ArgumentException("Matrix version is required.", nameof(matrixVersion));
        }

        if (nextRoomDepth < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(nextRoomDepth),
                "Next room depth must be non-negative.");
        }

        // Depth 0 is always the Threshold (run entrance).
        if (nextRoomDepth == 0)
        {
            return RoomType.Threshold;
        }

        // Normal room: resolve via Markov. When leaving an authored boss room, substitute a
        // valid matrix source state (Final is not part of the matrix).
        var sourceType = currentRoomType == RoomType.Final ? PostBossSourceType : currentRoomType;

        var matrix = _matrixProvider.GetMatrix(matrixVersion);

        var currentState = MarkovState.Create(sourceType.ToString());
        var resolution = _transitionResolver.ResolveWithTrace(matrix, currentState, seed, Scope, nextRoomDepth);
        _traceSink.Record(resolution.Trace);
        return ParseRoomType(resolution.NextState);
    }

    private static RoomType ParseRoomType(MarkovState state)
    {
        if (!Enum.TryParse<RoomType>(state.Value, ignoreCase: true, out var roomType))
        {
            throw new InvalidOperationException(
                $"Markov state '{state.Value}' cannot be mapped to a room type.");
        }

        if (roomType == RoomType.Final)
        {
            throw new InvalidOperationException(
                "Final room type cannot be selected by the room type Markov matrix.");
        }

        return roomType;
    }
}
