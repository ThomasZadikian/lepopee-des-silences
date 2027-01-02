using Leds.GameEngine.Application.Progression;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.DevTools;
using Leds.GameEngine.Application.Players.Ports;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Runs;
using Leds.SharedBuildingBlocks.Time;

// In-process transport for the same application commands as combatApi.ts.
// Only disposable runs use this store. The view consumes snapshots, never mutable units.
internal sealed class SideBattleSession : IBattleSession, IClock, IRunRepository, IRewardOfferRepository
{
    internal static readonly string[] Presets = ["melee", "ranged", "magic", "area"];
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
    internal Run Run { get; }
    internal CombatExperience Experience {get;}
    public TacticalCombatRuntimeDto View { get; private set; }
    public IReadOnlyList<TacticalCombatEventDto> Opening { get; }
    readonly CombatSkillEffectResolver resolver = new();
    readonly TacticalEnemyTurnDriver enemies;
    readonly TrainingCombatResolution outcome = TrainingCombatResolution.Instance;

    internal static SideBattleSession Start(string preset,RunItem? herb=null)
    {
        if(preset is BattleCharsetReference.Key or BattleCharsetReference.Arts or BattleCharsetReference.Talents or BattleCharsetReference.Analysis or BattleCharsetReference.Earth or BattleCharsetReference.Wind or BattleCharsetReference.MinaEarth or BattleCharsetReference.MinaWind or BattleCharsetReference.MinaDark or BattleCharsetReference.HizumiLight or BattleCharsetReference.HizumiWater or BattleCharsetReference.Horizon)
            return new(BattleCharsetReference.Start(NativeProfile.DisplayName,DateTimeOffset.UtcNow,preset));
        if (preset == ClearingEncounter.Key)
        {
            var authored=ClearingEncounter.Start(NativeProfile.DisplayName,DateTimeOffset.UtcNow,herb,herb is null?null:NativeProfile.Inventory);
            return herb is not null ? StartScenario(authored,NativeProfile.Inventory) : new(authored);
        }
        var player = new PlayerRunSnapshotCharacter(Guid.NewGuid(), "character.player.self", NativeProfile.DisplayName,
            new(100, 12, 6, 0, 24, 0, 0, 8, 0), []);
        return new(DeveloperCombatTraining.Create(Guid.NewGuid(), player.DisplayName, player, preset, DateTimeOffset.UtcNow));
    }

    // Explicit entry for authored narrative encounters, before enemy opening
    // turns. The existing clearing precedes the priestess; later scenario
    // encounters use this same entry, whereas training bypasses it.
    internal static SideBattleSession StartScenario(Run run,NativePrologueInventory inventory,string? victoryReceipt=null)
    {
        if(!DeveloperCombatTraining.IsTraining(run))throw new ArgumentException("Session de scénario native attendue.");
        if(inventory.ArtsIntroduced)
        {
            run.IntroduceArtsFromStory();
            foreach(var key in inventory.KnownAnalyzedEnemyKeys)run.LearnAnalyzedEnemy(key);
        }
        inventory.TransferPriestessBlessing(run.RequireActiveTacticalCombat());
        var mirrored = new HashSet<Guid>();
        // The clearing's mandatory tutorial already transfers the exact collected
        // herb; later authored encounters receive the actual exploration inventory.
        if (run.Seed != ClearingEncounter.Key)
        {
            foreach (var item in inventory.Items.Where(item => item.CanConsumeInCombat))
            {
                if (!run.RunItems.Any(existing => existing.Id == item.Id))
                {
                    if (run.RunItems.Any(existing => existing.DefinitionKey == item.DefinitionKey && existing.EffectiveMaxStack > 1))
                        throw new InvalidOperationException("Un consommable de scénario ne doit pas être fusionné avec une pile déjà présente.");
                    run.AddRunItem(RunItem.Rehydrate(item.Id,item.DefinitionKey,item.DisplayName,item.Description,
                        item.Type,item.Rarity,item.Quantity,item.EffectType,item.EffectAmount,item.CreatedAtUtc,
                        maxStack:1,isUsableInCombat:item.IsUsableInCombat,isUsableOutsideCombat:item.IsUsableOutsideCombat,
                        tacticalRange:item.TacticalRange,tacticalAreaShape:item.TacticalAreaShape,
                        requiresLineOfSight:item.RequiresLineOfSight,origin:item.Origin));
                }
                mirrored.Add(item.Id.Value);
            }
        }
        return new(run){scenarioInventory=inventory,mirroredItems=mirrored,scenarioVictoryReceipt= victoryReceipt};
    }

    internal SideBattleSession(Run run)
    {
        if (!DeveloperCombatTraining.IsTraining(run)) throw new ArgumentException("Session de campagne persistante requise.");
        Run = run;
        var fight = run.RequireActiveTacticalCombat();
        enemies=BattleCommandRouter.CreateEnemyDriver(resolver,this,
            run.Seed==ClearingEncounter.Key?ClearingEncounter.ScriptedEnemyMove:null);
        Experience=new(TacticalCombatRuntimeDto.FromDomain(fight, CombatItemHelper.GetUsableBattleItems(run, fight), run));
        var opening = DeveloperCombatTraining.Opening(fight);
        var openingTicks=TacticalImpactRecorder.BuildTickEvents(fight);
        var first = enemies.PlayWhileEnemyHasInitiative(fight);
        Opening = opening == null ? [..openingTicks,..first.Events] : [opening,..openingTicks,..first.Events];
        CombatDamageRecorder.Record(fight, Opening);
        if (fight.Status != CombatStatus.Active) outcome.ApplyOutcomeAsync(run, fight, UtcNow).GetAwaiter().GetResult();
        View = TacticalCombatRuntimeDto.FromDomain(fight, CombatItemHelper.GetUsableBattleItems(run, fight), run);
        Experience.Observe(Opening,View);
    }

    internal record Order(string Key, Guid Actor, Guid? Target = null, string? Rank = null,
        Guid? Item = null, bool Confirm = false, string? Register = null);

    // A one-off scenario session mirrors acquired consumables by stable ID, without
    // changing the exploration bag until a validated item action has succeeded.
    private NativePrologueInventory? scenarioInventory;
    private string? scenarioVictoryReceipt;
    internal IReadOnlyList<ExperienceGain> PreviewVictory(BattleStage stage)
    {
        if(stage==BattleStage.Clearing)
            return Experience.Preview(new JourneyExperience(),"clearing.wolf",View);
        if(scenarioInventory==null)return [];
        var receipt=scenarioVictoryReceipt??(stage==BattleStage.AnnexEncounter?Run.Seed:stage==BattleStage.Marsh?MarshHunter.Key:stage==BattleStage.GrottoEncounter?"grotto.salamander":"folie."+(scenarioInventory.FolieEncounters.Completed+1));
        return Experience.Preview(scenarioInventory.Experience,receipt,View);
    }
    internal VictoryRecovery PreviewRecovery(BattleStage stage, CombatantRuntimeDto hero)
        => View.Status!="Completed"?default:
            (stage==BattleStage.Clearing
                ? (NativeProfile.NewPrologue?NativeProfile.Inventory:new NativePrologueInventory())
                : scenarioInventory)?.PreviewVictoryRecovery(hero)??default;
    private HashSet<Guid> mirroredItems = [];
    private bool inspectionComplete;
    internal void CompleteClearingInspection()
    {
        if(Run.Seed!=ClearingEncounter.Key||View.RoundNumber!=4||!View.Enemies.Single().CanInspect)
            throw new InvalidOperationException("La fiche n’est pas encore accessible.");
        inspectionComplete=true;
    }

    public async Task<TacticalCombatResponse> Send(Order o)
    {
        bool clearing=Run.Seed==ClearingEncounter.Key;
        if(clearing)
        {
            var required=ClearingEncounter.RequiredAction(View.RoundNumber);
            if(required!=null&&o.Key!=required||View.RoundNumber==4&&!inspectionComplete)
                throw new ConflictException("Suis l’étape du tutoriel avant de poursuivre.");
            if(required=="move" && o.Rank!="back")
                throw new ConflictException("Place le Porteur à l’Arrière.");
            if(required=="item" && (o.Target!=View.Allies.Single().Combatant.Id ||
                !View.UsableBattleItems.Any(i=>i.ItemId==o.Item&&i.DefinitionKey==ClearingEncounter.HerbKey)))
                throw new ConflictException("Utilise l’herbe médicinale sur le Porteur.");
        }
        var fightBefore=Run.RequireActiveTacticalCombat();
        var response=await BattleCommandRouter.Send(Run,o,this,this,this,resolver,enemies,outcome,CancellationToken.None);
        View = response.Combat;
        Experience.Observe(response.Events,View);
        if(scenarioInventory is {} inventory&&(inventory.ArtsIntroduced||Run.Seed.StartsWith("annexe-",StringComparison.Ordinal)))
        {
            inventory.SyncCombatResources(fightBefore,allowBeforeArts:Run.Seed.StartsWith("annexe-",StringComparison.Ordinal));
            foreach(var enemy in fightBefore.Enemies.Where(enemy=>Run.KnowsAnalyzedEnemy(enemy.SourceDefinitionKey)))
                inventory.RememberAnalyzedEnemy(enemy.SourceDefinitionKey);
        }
        if(scenarioInventory is not null && mirroredItems.Count>0)
        {
            var consumed=mirroredItems.Where(id=>!Run.RunItems.Any(item=>item.Id.Value==id&&item.Quantity>0)).ToArray();
            scenarioInventory.MarkCombatItemsConsumed(consumed);
            mirroredItems.ExceptWith(consumed);
        }
        if(clearing&&View.Status=="Active"&&View.RoundNumber==4&&!View.Enemies.Single().CanInspect)
        {
            var fight=Run.RequireActiveTacticalCombat();
            ThomasTalents.MarkAnalyzed(fight,fight.Allies.Single(),fight.Enemies.Single(),"Tutoriel");
            View=TacticalCombatRuntimeDto.FromDomain(fight,CombatItemHelper.GetUsableBattleItems(Run,fight),Run);
            response=response with{Combat=View,Run=Leds.GameEngine.Application.Runs.Dtos.RunDto.FromDomain(Run)};
        }
        return response;
    }

    public Task<Run?> GetByIdAsync(RunId id, CancellationToken ct) => Task.FromResult(id == Run.Id ? Run : null);
    public Task UpdateAsync(Run run, CancellationToken ct) => ReferenceEquals(run, Run) ? Task.CompletedTask : throw new InvalidOperationException();
    public Task<Run?> GetOpenByPlayerIdAsync(Guid id, CancellationToken ct) => Task.FromResult(id == Run.PlayerId ? Run : null);
    public Task<Run?> GetOpenByPlayerIdAsync(Guid id, RunMode mode, CancellationToken ct) => Task.FromResult(id == Run.PlayerId && mode == Run.Mode ? Run : null);
    public Task<bool> HasActiveOrSuspendedAsync(Guid id, CancellationToken ct) => Task.FromResult(id == Run.PlayerId && Run.ActiveCombatId.HasValue);
    public Task<bool> HasActiveOrSuspendedAsync(Guid id, RunMode mode, CancellationToken ct) => Task.FromResult(id == Run.PlayerId && mode == Run.Mode && Run.ActiveCombatId.HasValue);
    public Task<PalaceWardrobeSnapshot?> GetLastPalaceWardrobeAsync(Guid id, CancellationToken ct) => Task.FromResult<PalaceWardrobeSnapshot?>(null);
    public Task<RewardOffer?> GetByIdAsync(RewardOfferId id, CancellationToken ct) => Task.FromResult<RewardOffer?>(null);
    public Task AddAsync(Run run, CancellationToken ct) => throw new NotSupportedException();
    public Task UpdateWithRewardAsync(Run run, RewardOffer offer, CancellationToken ct) => throw new NotSupportedException();
    public Task AddAsync(RunId id, RewardOffer offer, CancellationToken ct) => throw new NotSupportedException();
    public Task UpdateAsync(RewardOffer offer, CancellationToken ct) => throw new NotSupportedException();
}
