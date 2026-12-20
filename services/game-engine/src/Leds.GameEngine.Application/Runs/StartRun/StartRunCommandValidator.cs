using FluentValidation;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Runs.StartRun;

public sealed class StartRunCommandValidator : AbstractValidator<StartRunCommand>
{
    public StartRunCommandValidator(SpatialRunStartup? spatial = null)
    {
        RuleFor(command => command.PlayerId)
            .NotEmpty()
            .WithMessage("Player id is required.");

        RuleFor(command => command.ExplorationMode)
            .IsInEnum()
            .Must((command, mode) => command.Mode != RunMode.Normal || mode == ExplorationMode.Spatial)
            .WithMessage("A Palace traversal requires spatial exploration.")
            .Must(mode => mode == ExplorationMode.LegacyNode || spatial?.Enabled == true)
            .WithMessage("Starting a spatial exploration run is disabled.")
            .Must((command, mode) => mode == ExplorationMode.LegacyNode || command.Mode == RunMode.Normal)
            .WithMessage("Spatial exploration cannot be enabled on an existing training mode.");

        RuleFor(command => command.CharacterId)
            .Must(characterId => !characterId.HasValue || characterId.Value != Guid.Empty)
            .WithMessage("Character id must not be empty when provided.");
    }
}
