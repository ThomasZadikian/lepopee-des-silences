using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Events.ChooseEventOption;
using Leds.GameEngine.Application.Events.Dtos;
using Leds.GameEngine.Application.Players.Ports;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Npcs;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Events.ChoiceResolvers;

/// <summary>
/// Resolves a player's choice in an NPC encounter against the NPC's authored dialogue
/// graph: applies the chosen choice's consequences (state-conditioned by the NPC's
/// fracture), evaluates transgressions, refreshes wound states, advances the graph,
/// and performs deterministic reward/curse rolls with real effect application.
/// Unique combat remains deferred to a dedicated wave.
/// </summary>
public sealed class NpcEventChoiceResolver : ICurrentEventChoiceResolver, INpcDialogueChoiceResolver
{
    private readonly ICatalogContentGateway _catalogContentGateway;
    private readonly IPlayerProfileGateway _playerProfileGateway;

    public NpcEventChoiceResolver(ICatalogContentGateway catalogContentGateway, IPlayerProfileGateway playerProfileGateway)
    {
        _catalogContentGateway = catalogContentGateway;
        _playerProfileGateway = playerProfileGateway;
    }

    public NodeEventType EventType => NodeEventType.Npc;

    public Task<CurrentEventChoiceResolutionResult> ResolveAsync(
        CurrentEventChoiceResolutionContext context,
        CancellationToken cancellationToken = default) =>
        ResolveNpcDialogueChoiceAsync(context.Run, context.Node, context.ChoiceId, cancellationToken);

    public async Task<CurrentEventChoiceResolutionResult> ResolveNpcDialogueChoiceAsync(
        Run run,
        MapNode? sourceNode,
        string choiceId,
        CancellationToken cancellationToken = default)
    {
        var npcKey = run.ActiveNpcKey;

        if (string.IsNullOrWhiteSpace(npcKey))
        {
            return Fade(choiceId);
        }

        var npcs = await _catalogContentGateway.ListNpcDefinitionsAsync(cancellationToken);
        var npc = npcs.FirstOrDefault(n => string.Equals(n.Key, npcKey, StringComparison.OrdinalIgnoreCase));

        if (npc?.DialogueGraph is null)
        {
            run.EndNpcEncounter();
            return Fade(choiceId);
        }

        var graph = npc.DialogueGraph;
        var relationship = run.GetNpcRelationship(npcKey) ?? run.BeginOrResumeNpcEncounter(npcKey);

        var currentNodeKey = relationship.CurrentDialogueNodeKey ?? graph.EntryNodeKey;
        if (!graph.Nodes.TryGetValue(currentNodeKey, out var node))
        {
            run.EndNpcEncounter();
            return Fade(choiceId);
        }

        var choice = HallAllySupport.Choices(run, npc, node).FirstOrDefault(c =>
            string.Equals(c.Key, choiceId, StringComparison.OrdinalIgnoreCase));

        if (choice is null)
        {
            return CurrentEventChoiceResolutionResult.Create(
                choiceId, accepted: false,
                $"Choice '{choiceId}' is not available right now.",
                encounterCompleted: false);
        }

        if (!RequirementsMet(choice.Requirements, relationship, run))
        {
            return CurrentEventChoiceResolutionResult.Create(
                choiceId, accepted: false,
                "This path is closed to you.",
                encounterCompleted: false);
        }

        var fragments = new List<NarrativeFragmentDto>();
        var effects = new List<AppliedConsequenceEffect>();
        // Old content can still contain fracture-conditioned variants. Keep the
        // neutral path and its ordinary rewards, not the old wound-specific outcomes.
        var applicable = choice.Consequences.Where(c => c.WhenWoundState is null
            || string.Equals(c.WhenWoundState, "Latent", StringComparison.OrdinalIgnoreCase)).ToArray();

        IReadOnlyCollection<CatalogRewardCursePool> pools =
            applicable.Any(c => c.Kind == "RewardOrCurseRoll")
                ? await _catalogContentGateway.ListRewardCursePoolsAsync(cancellationToken)
                : [];

        foreach (var consequence in applicable)
        {
            await ApplyConsequenceAsync(consequence, npc, run, sourceNode, relationship, pools, fragments, effects, cancellationToken);
        }

        relationship.AdvanceTo(choice.NextNodeKey);
        var encounterCompleted = string.IsNullOrWhiteSpace(choice.NextNodeKey);
        if (encounterCompleted)
        {
            run.EndNpcEncounter();
        }

        return CurrentEventChoiceResolutionResult.Create(
            choiceId, accepted: true,
            encounterCompleted ? "La rencontre se referme." : "La conversation se poursuit.",
            fragments, encounterCompleted, effects);
    }

    private async Task ApplyConsequenceAsync(
       CatalogDialogueConsequence consequence,
       CatalogNpcDefinition npc,
       Run run,
       MapNode? node,
       NpcRelationship relationship,
       IReadOnlyCollection<CatalogRewardCursePool> pools,
       List<NarrativeFragmentDto> fragments,
       List<AppliedConsequenceEffect> effects,
       CancellationToken cancellationToken)
    {
        switch (consequence.Kind)
        {
            case "Narrative":
                if (!string.IsNullOrWhiteSpace(consequence.NarrativeFragmentKey))
                {
                    fragments.Add(new NarrativeFragmentDto(npc.DisplayName, consequence.NarrativeFragmentKey));
                }
                break;

            case "SetMemoryFlag":
                if (!string.IsNullOrWhiteSpace(consequence.MemoryFlag))
                {
                    relationship.SetFlag(consequence.MemoryFlag);
                }
                break;

            case "RewardOrCurseRoll":
                fragments.Add(await RollRewardOrCurseAsync(consequence, npc, run, node, relationship, pools, effects, cancellationToken));
                break;

            case "TriggerUniqueCombat":
                fragments.Add(new NarrativeFragmentDto(npc.DisplayName, "L'air se tend — une confrontation s'ouvre."));
                break;

            case "GrantOffering":
                fragments.Add(await GrantOfferingAsync(consequence, npc, run, relationship, cancellationToken));
                break;

            case "PersistReputationMilestone":
                if (!string.IsNullOrWhiteSpace(consequence.MemoryFlag))
                {
                    relationship.SetFlag(consequence.MemoryFlag);
                    // Preserve authored in-run dialogue / quest flags only.
                }
                break;

            default:
                break;
        }
    }

    // ── Offres de progression et objets ────────────────────

    private async Task<NarrativeFragmentDto> GrantOfferingAsync(
        CatalogDialogueConsequence consequence,
        CatalogNpcDefinition npc,
        Run run,
        NpcRelationship relationship,
        CancellationToken cancellationToken)
    {
        var offering = npc.Offerings?.FirstOrDefault(o =>
            string.Equals(o.Key, consequence.OfferingKey, StringComparison.OrdinalIgnoreCase));

        if (offering is null || !RequirementsMet(offering.UnlockConditions, relationship, run))
        {
            return new NarrativeFragmentDto(npc.DisplayName, "Rien ne se produit.");
        }

        // Ignore retired stat-point rewards from unpublished historical content.
        if (string.Equals(offering.Kind, "StatPoint", StringComparison.OrdinalIgnoreCase))
        {
            return new NarrativeFragmentDto(
                npc.DisplayName,
                "Cette offrande de points de statistiques a été retirée.");
        }

        if (string.Equals(offering.Kind, "Skill", StringComparison.OrdinalIgnoreCase))
        {
            return new NarrativeFragmentDto(
                npc.DisplayName,
                "Cette offrande de sort a été retirée.");
        }

        if (string.Equals(offering.Kind, "ReputationBoost", StringComparison.OrdinalIgnoreCase))
        {
            return new NarrativeFragmentDto(npc.DisplayName, "Cette offrande de réputation a été retirée.");
        }

        if (offering.IsMajor)
        {
            var alreadyClaimed = await _playerProfileGateway.HasClaimedNpcOfferingAsync(
                run.PlayerId, npc.Key, offering.Key, cancellationToken);
            if (alreadyClaimed)
            {
                return new NarrativeFragmentDto(npc.DisplayName, "« Je t'ai déjà donné ce que j'avais à donner. »");
            }
        }

        var text = await ApplyOfferingAsync(offering, npc, run, cancellationToken);

        if (offering.IsMajor)
        {
            await _playerProfileGateway.ClaimNpcOfferingAsync(
                run.PlayerId, npc.Key, offering.Key, run.Id.Value, cancellationToken);
        }

        return new NarrativeFragmentDto(npc.DisplayName, text);
    }

    private async Task<string> ApplyOfferingAsync(
        CatalogNpcOffering offering, CatalogNpcDefinition npc, Run run, CancellationToken cancellationToken)
    {
        switch (offering.Kind)
        {
            case "Currency":
                var currencyAmount = offering.Amount > 0 ? offering.Amount : 1;

                await _playerProfileGateway.AwardCurrencyAsync(run.PlayerId, currencyAmount, cancellationToken);
                return $"+{currencyAmount} Éclats du Palais.";

            case "Companion":
                if (string.IsNullOrWhiteSpace(offering.TargetKey))
                {
                    return "Rien ne se produit.";
                }

                var kit = offering.CompanionKit
                    ?? throw new DomainException(
                        $"Companion offering '{offering.Key}' has no Catalog kit.");
                await _playerProfileGateway.RecruitCompanionAsync(
                    run.PlayerId, offering.TargetKey, npc.DisplayName,
                    maxVitality: kit.MaxVitality,
                    attackPower: kit.AttackPower,
                    defense: kit.Defense,
                    startingGuard: kit.StartingGuard,
                    speed: kit.Speed,
                    initiative: kit.Initiative,
                    focus: kit.Focus,
                    mana: kit.Mana,
                    charge: kit.Charge,
                    skillKeys: kit.SkillKeys,
                    cancellationToken,
                    magicAttack: kit.MagicAttack,
                    magicDefense: kit.MagicDefense);
                return $"{npc.DisplayName} se joint à vous, désormais — pour de bon.";

            case "Item":
                if (string.IsNullOrWhiteSpace(offering.TargetKey))
                {
                    return "Rien ne se produit.";
                }

                var itemResult = await _catalogContentGateway.GetItemDefinitionByKeyAsync(offering.TargetKey, cancellationToken);
                if (itemResult.IsFailure)
                {
                    return "Rien ne se produit.";
                }

                var itemDef = itemResult.Value;

                // Modèle Hadès : un objet permanent-eligible (arme, relique, tout ce qui
                // est fait pour être possédé pour de bon) rejoint directement le sac
                // permanent du joueur plutôt que d'entrer dans l'inventaire temporaire de
                // la run — même règle qu'à la sélection de récompense.
                if (itemDef.IsPermanentEligible)
                {
                    await _playerProfileGateway.AddPermanentItemsWithOriginAsync(
                        run.PlayerId, run.PlayerSnapshot!.Characters.First().CharacterId,
                        [itemDef.Key], run.Id.Value,
                        new RunItemOrigin(RunItemOriginKind.Gift, run.CurrentRoom.CatalogBinding?.DisplayName, npc.DisplayName),
                        cancellationToken);
                    return $"{npc.DisplayName} te tend {itemDef.DisplayName}.";
                }

                run.AddRunItem(CatalogRunItemMapper.Create(itemDef, quantity: Math.Max(1, offering.Amount)),
                    new RunItemOrigin(RunItemOriginKind.Gift, run.CurrentRoom.CatalogBinding?.DisplayName, npc.DisplayName));
                return $"{npc.DisplayName} te tend {itemDef.DisplayName}.";

            default:
                return "Rien ne se produit.";
        }
    }

    // ── Reward / curse roll (deterministic) + real application ───────────────

    private async Task<NarrativeFragmentDto> RollRewardOrCurseAsync(
    CatalogDialogueConsequence consequence,
    CatalogNpcDefinition npc,
    Run run,
    MapNode? node,
    NpcRelationship relationship,
    IReadOnlyCollection<CatalogRewardCursePool> pools,
    List<AppliedConsequenceEffect> effects,
    CancellationToken cancellationToken)
    {
        var poolKey = consequence.RewardCursePoolKey;
        var pool = poolKey is null
            ? null
            : pools.FirstOrDefault(p => string.Equals(p.Key, poolKey, StringComparison.OrdinalIgnoreCase));

        if (pool is null || pool.Entries.Count == 0)
        {
            return new NarrativeFragmentDto(npc.DisplayName, "Rien ne se produit.");
        }

        var eligible = pool.Entries.Where(e => IsAvailable(e, run, node)).ToArray();
        if (eligible.Length == 0)
        {
            return new NarrativeFragmentDto(npc.DisplayName, "Rien ne se produit.");
        }

        var seed = string.Join('|',
            run.Seed, "npc-reward-curse", relationship.NpcKey, poolKey,
            consequence.WhenWoundState ?? "any", relationship.TimesMet.ToString());
        var roll = DeterministicCombatRoll.UnitInterval(seed);
        var index = Math.Min(eligible.Length - 1, (int)(roll * eligible.Length));
        var entry = eligible[index];

        var effect = await ApplyRewardCurseEffectAsync(entry, run, cancellationToken);
        if (effect is null)
        {
            return new NarrativeFragmentDto(npc.DisplayName, "Rien ne se produit.");
        }

        effects.Add(effect);

        var text = effect.Kind switch
        {
            "heal" => $"Une chaleur t'apaise. +{effect.Amount} vitalité.",
            "damage" => $"Le poison te ronge. −{effect.Amount} vitalité.",
            "curse" => $"Une ombre s'installe — {effect.Label}.",
            "law" => $"Une Loi s'inscrit dans le Palais — {effect.Label}.",
            _ => "Quelque chose change en toi."
        };
        return new NarrativeFragmentDto(npc.DisplayName, text);
    }

    private async Task<AppliedConsequenceEffect?> ApplyRewardCurseEffectAsync(
    CatalogRewardCurseEntry entry,
    Run run,
    CancellationToken cancellationToken)
    {
        switch (entry.ResultKind)
        {
            case "Heal":
                if (entry.Amount <= 0) return null;
                run.ApplyHeal(entry.Amount);
                return new AppliedConsequenceEffect("heal", entry.Amount, "Vitalité");

            case "Damage":
                if (entry.Amount <= 0) return null;
                NpcConsequenceApplier.ApplyDamage(run, entry.Amount);
                return new AppliedConsequenceEffect("damage", entry.Amount, "Poison");

            case "GrantCurse":
                if (string.IsNullOrWhiteSpace(entry.TargetKey)) return null;
                var curseResult = await _catalogContentGateway.GetCurseDefinitionByKeyAsync(entry.TargetKey, cancellationToken);
                if (curseResult.IsFailure) return null;
                NpcConsequenceApplier.ApplyCurse(run, curseResult.Value);
                return new AppliedConsequenceEffect("curse", 0, curseResult.Value.DisplayName);

            case "GrantLaw":
                if (string.IsNullOrWhiteSpace(entry.TargetKey)) return null;
                var lawResult = await _catalogContentGateway.GetPalaceLawDefinitionByKeyAsync(entry.TargetKey, cancellationToken);
                if (lawResult.IsFailure) return null;
                NpcConsequenceApplier.ApplyLaw(run, lawResult.Value);
                return new AppliedConsequenceEffect("law", 0, lawResult.Value.Name);

            default:
                return null;
        }
    }

    private static bool IsAvailable(CatalogRewardCurseEntry entry, Run run, MapNode? node)
    {
        if (entry.Availability is null || entry.Availability.Count == 0)
        {
            return true;
        }

        var vitalityRatio = run.MaxHp > 0 ? (int)(100L * run.CurrentHp / run.MaxHp) : 0;

        foreach (var gate in entry.Availability)
        {
            var ok = gate.Kind switch
            {
                "MinVitalityRatioPercent" => vitalityRatio >= gate.Value,
                "MaxVitalityRatioPercent" => vitalityRatio <= gate.Value,
                "MinActiveLawCount" => run.ActivePalaceLaws.Count >= gate.Value,
                "MinNodeDepth" => (node?.Row ?? run.CurrentRoom.Depth) >= gate.Value,
                _ => true
            };

            if (!ok)
            {
                return false;
            }
        }

        return true;
    }

    // ── Fracture / requirements ──────────────────────────────────────────────

    private static bool RequirementsMet(
        IReadOnlyCollection<CatalogDialogueRequirement> requirements,
        NpcRelationship relationship,
        Run run)
    {
        foreach (var requirement in requirements)
        {
            switch (requirement.Kind)
            {
                case "FlagPresent":
                    if (requirement.FlagKey is null || !relationship.HasFlag(requirement.FlagKey)) return false;
                    break;
                case "FlagAbsent":
                    if (requirement.FlagKey is not null && relationship.HasFlag(requirement.FlagKey)) return false;
                    break;
                case "PlayerHasContainerItem":
                    if (!run.RunItems.Any(item => item.IsContainer))
                    {
                        return false;
                    }
                    break;
                case "PlayerStatsBalanced":
                    if (!IsPlayerStatsBalanced(run)) return false;
                    break;
                case "PlayerStatsUnbalanced":
                    if (IsPlayerStatsBalanced(run)) return false;
                    break;
                case "PlayerHasCompanion":
                    if (requirement.FlagKey is null || !HasCompanion(run, requirement.FlagKey)) return false;
                    break;
                case "PlayerLacksCompanion":
                    if (requirement.FlagKey is not null && HasCompanion(run, requirement.FlagKey)) return false;
                    break;
            }
        }

        return true;
    }

    // "Besoin d'optimisation" (l'Architecte) : au-delà de ~50% d'écart entre la stat
    // la plus forte et la plus faible (Attaque/Défense/Vitesse/Focus), la progression
    // du joueur est jugée trop inégale. Seuil authored, ajustable.
    private static bool IsPlayerStatsBalanced(Run run)
    {
        var stats = new[] { run.Attack, run.Defense, run.Speed, run.Focus };
        var max = stats.Max();
        var min = stats.Min();
        return max <= 0 || (max - min) / (double)max <= 0.5;
    }

    private static bool HasCompanion(Run run, string companionDefinitionKey)
        => run.PlayerSnapshot?.Characters.Any(c =>
            string.Equals(c.DefinitionKey, companionDefinitionKey, StringComparison.OrdinalIgnoreCase)) == true;

    private static CurrentEventChoiceResolutionResult Fade(string choiceId)
    {
        return CurrentEventChoiceResolutionResult.Create(
            choiceId, accepted: true,
            "La figure s'efface.",
            new[] { new NarrativeFragmentDto("Elise", "Certaines présences ne font que passer.") },
            encounterCompleted: true);
    }
}
