using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Combats.EncounterDrafts;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Domain.Runs;
using MediatR;

namespace Leds.GameEngine.Application.Runs;

public sealed record GetHallEncounterPreviews(Guid RunId, Guid RoomId, Guid PlayerId)
    : IRequest<HallEncounterPreviewsResponse>;

public sealed record HallEncounterPreviewsResponse(Guid RoomId, IReadOnlyCollection<HallEncounterPreview> Previews);

public sealed class GetHallEncounterPreviewsHandler(IRunRepository runs, IHallEncounterPreviewProvider previews)
    : IRequestHandler<GetHallEncounterPreviews, HallEncounterPreviewsResponse>
{
    public async Task<HallEncounterPreviewsResponse> Handle(GetHallEncounterPreviews request, CancellationToken cancellationToken)
    {
        var run = await runs.GetByIdAsync(new RunId(request.RunId), cancellationToken);
        if (run is null || run.PlayerId != request.PlayerId || run.CurrentRoom.Id.Value != request.RoomId)
            throw new NotFoundException("Hall", request.RoomId);
        return new(request.RoomId, await previews.GetPreviewsAsync(run, cancellationToken));
    }
}
