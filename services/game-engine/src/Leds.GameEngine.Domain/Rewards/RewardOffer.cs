using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Common;

namespace Leds.GameEngine.Domain.Rewards;

public sealed class RewardOffer
{
    private readonly List<RewardChoice> _choices;

    private RewardOffer(
        RewardOfferId id,
        RewardSource source,
        IReadOnlyCollection<RewardChoice> choices,
        RewardOfferState state,
        CombatRiskProfile? combatScaling = null,
        RewardChoiceId? selectedChoiceId = null,
        IReadOnlyCollection<DefeatedEnemySummary>? defeatedEnemies = null,
        IReadOnlyCollection<BonusLootEntry>? bonusLoot = null, int palaceShardsAwarded = 0)
    {
        Id = id;
        Source = source;
        _choices = choices.ToList();
        State = state;
        CombatScaling = combatScaling;
        SelectedChoiceId = selectedChoiceId;
        DefeatedEnemies = defeatedEnemies ?? [];
        BonusLoot = bonusLoot?.ToArray() ?? [];
        PalaceShardsAwarded = palaceShardsAwarded;
    }

    public RewardOfferId Id { get; }

    public RewardSource Source { get; }

    public IReadOnlyCollection<RewardChoice> Choices => _choices.AsReadOnly();

    public RewardOfferState State { get; private set; }

    public RewardChoiceId? SelectedChoiceId { get; private set; }

    /// <summary>
    /// Populated for combat encounters (Combat, Rare, Elite, RoomBoss, FinalBoss).
    /// Null for non-combat node rewards (Item, Rest, Npc, Law, Merchant, Curse).
    /// </summary>
    public CombatRiskProfile? CombatScaling { get; }

    /// <summary>
    /// Flavor + full loot-table summary for each enemy defeated in the combat this
    /// offer came from. Empty for non-combat reward offers (Item, Law, Npc, Rest,
    /// Merchant) and for combat offers whose enemies had no catalog content to resolve.
    /// </summary>
    public IReadOnlyCollection<DefeatedEnemySummary> DefeatedEnemies { get; }

    /// <summary>System grants already applied at victory, never selectable reward choices.</summary>
    public IReadOnlyCollection<BonusLootEntry> BonusLoot { get; private set; }

    public void RecordBonusLoot(IReadOnlyCollection<BonusLootEntry> bonusLoot)
    {
        if (!IsPending || BonusLoot.Count != 0)
            throw new DomainException("Bonus loot must be recorded once on a pending reward offer.");
        BonusLoot = bonusLoot.ToArray();
    }

    /// <summary>Victory currency sent to the Player account, independent of bag items.</summary>
    public int PalaceShardsAwarded { get; private set; }

    public void RecordPalaceShardAward(int amount)
    {
        if (!IsPending || PalaceShardsAwarded != 0 || amount <= 0)
            throw new DomainException("A positive Palace-shard award can only be recorded once.");
        PalaceShardsAwarded = amount;
    }

    public bool IsPending => State == RewardOfferState.Pending;

    public static RewardOffer Rehydrate(
        RewardOfferId id,
        RewardSource source,
        IReadOnlyCollection<RewardChoice> choices,
        RewardOfferState state,
        RewardChoiceId? selectedChoiceId = null,
        IReadOnlyCollection<DefeatedEnemySummary>? defeatedEnemies = null,
        IReadOnlyCollection<BonusLootEntry>? bonusLoot = null, int palaceShardsAwarded = 0)
    {
        return new RewardOffer(id, source, choices, state, combatScaling: null, selectedChoiceId, defeatedEnemies, bonusLoot, palaceShardsAwarded);
    }

    public static RewardOffer Create(
        RewardSource source,
        IReadOnlyCollection<RewardChoice> choices,
        CombatRiskProfile? combatScaling = null,
        IReadOnlyCollection<DefeatedEnemySummary>? defeatedEnemies = null)
    {
        var choiceList = choices?.ToList()
            ?? throw new DomainException("Reward choices are required.");

        if (choiceList.Count == 0)
        {
            throw new DomainException("Reward offer must have at least one choice.");
        }

        if (choiceList.Select(choice => choice.Id).Distinct().Count() != choiceList.Count)
        {
            throw new DomainException("Reward choice ids must be unique.");
        }

        return new RewardOffer(
            RewardOfferId.New(),
            source,
            choiceList,
            RewardOfferState.Pending,
            combatScaling,
            selectedChoiceId: null,
            defeatedEnemies);
    }

    /// <summary>
    /// "Loi de la Chandelle" (law.chandelle) — replaces this offer's choices in place
    /// (a reroll), preserving its identity (Id/Source) so the Run's PendingRewardOfferId
    /// stays valid. Same invariants as <see cref="Create"/>.
    /// </summary>
    public void ReplaceChoices(IReadOnlyCollection<RewardChoice> choices)
    {
        if (State != RewardOfferState.Pending)
        {
            throw new DomainException("Only a pending reward offer can be rerolled.");
        }

        var choiceList = choices?.ToList()
            ?? throw new DomainException("Reward choices are required.");

        if (choiceList.Count == 0)
        {
            throw new DomainException("Reward offer must have at least one choice.");
        }

        if (choiceList.Select(choice => choice.Id).Distinct().Count() != choiceList.Count)
        {
            throw new DomainException("Reward choice ids must be unique.");
        }

        _choices.Clear();
        _choices.AddRange(choiceList);
    }

    public void SelectChoice(RewardChoiceId choiceId)
    {
        if (State != RewardOfferState.Pending)
        {
            throw new DomainException("Only a pending reward offer can be selected.");
        }

        if (!_choices.Any(choice => choice.Id == choiceId))
        {
            throw new DomainException("Reward choice was not found in the offer.");
        }

        SelectedChoiceId = choiceId;
        State = RewardOfferState.Selected;
    }
}