using MediatR;

namespace Leds.GameEngine.Application.Runs.TacticalCombat;

/// <summary>Fait agir le combattant actif sur une cible de sa formation ou du camp adverse.</summary>
public sealed record UseTacticalSkillCommand(
    Guid RunId,
    string SkillKey,
    Guid? TargetCombatantId,
    bool ConfirmVitalitySacrifice = false,
    Guid? ActorId = null,
    string? ChosenRegister = null)
    : IRequest<TacticalCombatResponse>;
