using Leds.GameEngine.Domain.Common;

namespace Leds.GameEngine.Domain.Runs;

public sealed record SpatialPalaceChoiceReceipt(Guid RoomId, Guid RequestId, long ExpectedRunRevision,
    long ExpectedMovementRevision, int ExpectedGeometryRevision, string OfferId, string ChoiceId);

public sealed partial class Run
{
    private const string SpatialPalaceChoicePrefix = "spatial.palace.choice.v1:";

    public bool IsExactSpatialPalaceChoice(SpatialPalaceChoiceReceipt receipt) => _memoryFragments.Contains(ChoiceMarker(receipt));

    public bool HasSpatialPalaceChoiceRequest(Guid requestId) =>
        _memoryFragments.Any(value => value.StartsWith($"{SpatialPalaceChoicePrefix}{requestId:N}:", StringComparison.Ordinal));

    public void RecordSpatialPalaceChoice(SpatialPalaceChoiceReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        if (!CanUseSpatialPalace || receipt.RoomId != CurrentRoomId.Value || receipt.RequestId == Guid.Empty
            || receipt.ExpectedRunRevision != Revision || receipt.ExpectedMovementRevision < 0
            || receipt.ExpectedGeometryRevision < 1 || !IsSpatialPalaceChoiceKey(receipt.OfferId)
            || !IsSpatialPalaceChoiceKey(receipt.ChoiceId) || HasSpatialPalaceChoiceRequest(receipt.RequestId)
            || _memoryFragments.Any(value => value.StartsWith($"palace.choice.{receipt.OfferId}.", StringComparison.Ordinal)))
            throw new DomainException("Cette interaction du Palais n’est plus disponible.");

        _memoryFragments.Add($"palace.choice.{receipt.OfferId}.{receipt.ChoiceId}");
        _memoryFragments.Add(ChoiceMarker(receipt));
    }

    public static bool IsSpatialPalaceChoiceKey(string? key) => key is { Length: > 0 and <= 32 }
        && key.All(value => value is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or '-');

    private static string ChoiceMarker(SpatialPalaceChoiceReceipt receipt) => FormattableString.Invariant(
        $"{SpatialPalaceChoicePrefix}{receipt.RequestId:N}:{receipt.RoomId:N}:{receipt.ExpectedRunRevision}:{receipt.ExpectedMovementRevision}:{receipt.ExpectedGeometryRevision}:{receipt.OfferId}:{receipt.ChoiceId}");
}
