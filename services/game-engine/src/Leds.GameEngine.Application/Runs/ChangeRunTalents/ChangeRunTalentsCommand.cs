using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Runs;
using MediatR;

namespace Leds.GameEngine.Application.Runs.ChangeRunTalents;

public sealed record ChangeRunTalentsCommand(
    Guid RunId, Guid CharacterId, IReadOnlyCollection<string>? TalentKeys, Guid PlayerId)
    : IRequest<ChangeRunTalentsResponse>;

public sealed record ChangeRunTalentsResponse(RunDto Run);

public sealed class ChangeRunTalentsCommandHandler(IRunRepository repository)
    : IRequestHandler<ChangeRunTalentsCommand, ChangeRunTalentsResponse>
{
    public async Task<ChangeRunTalentsResponse> Handle(ChangeRunTalentsCommand command, CancellationToken ct)
    {
        var run = await repository.GetByIdAsync(new RunId(command.RunId), ct);
        if (run is null || run.PlayerId != command.PlayerId)
            throw new NotFoundException("Run", command.RunId);

        if (run.ExplorationMode == ExplorationMode.Spatial && (run.HasPendingRewardOffer || run.GetSpatialMerchantIntent() is not null))
            throw new ConflictException("Termine la récompense ou l’échange en cours avant de modifier le groupe.");

        if (run.Status != RunStatus.Active || run.HasActiveCombat)
            throw new ConflictException("Les talents se changent uniquement entre les combats, dans une traversée active.");

        var member = run.PlayerSnapshot?.Characters.SingleOrDefault(character => character.CharacterId == command.CharacterId)
            ?? throw new NotFoundException("Run character", command.CharacterId);
        var tree = HeroTalentTrees.For(member.DefinitionKey)
            ?? throw new ConflictException("Ce personnage n’a pas encore d’arbre de talents.");
        var keys = tree.ValidateSelection(command.TalentKeys);

        if (!member.TalentKeys.SequenceEqual(keys, StringComparer.Ordinal))
        {
            member.ReplaceTalentKeys(keys);
            await repository.UpdateAsync(run, ct);
        }
        return new(RunDto.FromDomain(run));
    }
}
