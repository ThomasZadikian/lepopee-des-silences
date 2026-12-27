using System.Text.Json;
using System.Text.Json.Serialization;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Players.Ports;
using Leds.GameEngine.Application.Rewards.Dtos;
using Leds.GameEngine.Application.Rewards.Loot;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Rewards.RewardOfferFactory;
using Leds.GameEngine.Application.Rewards.SelectReward;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Persistence.Entities;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.SharedBuildingBlocks.Time;
using Microsoft.Extensions.Logging.Abstractions;
using Order = SideBattleSession.Order;

// One traversal file is the transaction boundary. Never used for a developer training fixture,
// never reads Player's live account, and never grants currency outside its transaction.
internal sealed class NativeCampaignSession : IBattleSession
{
    internal sealed record PendingIntegration(string Type, JsonElement Payload);
    private sealed record Receipt(Guid Id, Order? Order, Guid? Choice, TacticalCombatResponse? Battle, SelectRewardResponse? Reward);
    private sealed record Envelope(int Version, byte[] Payload, RewardOfferEntity[] Offers,
        PendingIntegration[] Outbox, long Revision, Guid[] Requests, Receipt? Receipt);
    private static readonly JsonSerializerOptions Json = new() { MaxDepth=96, ReferenceHandler=ReferenceHandler.IgnoreCycles };
    private const int Version=1, MaxBytes=32*1024*1024;
    private readonly string path;
    private readonly ICatalogContentGateway catalog;
    private readonly IPlayerProfileGateway profiles;
    private readonly SemaphoreSlim gate=new(1,1);
    private Envelope state;
    internal Run Run => NativeRunCheckpoint.Decode(state.Payload);
    public TacticalCombatRuntimeDto View {get; private set;}
    public IReadOnlyList<TacticalCombatEventDto> Opening {get;}
    internal IReadOnlyList<PendingIntegration> PendingEvents => state.Outbox;
    internal RewardOfferDto? PendingReward => Run.PendingRewardOfferId is { } id
        ? RewardOfferDto.FromDomain(RunPersistenceMapper.ToRewardOfferDomain(state.Offers.Single(o=>o.Id==id.Value))) : null;

    private NativeCampaignSession(string file, ICatalogContentGateway catalog, IPlayerProfileGateway profiles, Envelope state,
        IReadOnlyList<TacticalCombatEventDto> opening)
    {
        path=Path.GetFullPath(file); this.catalog=catalog; this.profiles=profiles; this.state=state; Opening=opening;
        var run=Run;
        View=state.Receipt?.Battle?.Combat ?? TacticalCombatRuntimeDto.FromDomain(run.RequireActiveTacticalCombat(),
            CombatItemHelper.GetUsableBattleItems(run,run.RequireActiveTacticalCombat()),run);
    }

    // The map passes its already-started authoritative encounter and opening events.
    // It may not replace an existing traversal in this slot.
    internal static NativeCampaignSession Create(string file, Run run, ICatalogContentGateway catalog,
        IPlayerProfileGateway profiles, IReadOnlyList<TacticalCombatEventDto> opening)
    {
        if(run.Mode!=RunMode.Normal || run.ActiveTacticalCombat is null || run.HasPendingRewardOffer)
            throw new ArgumentException("Un combat de campagne actif est requis.");
        var state=new Envelope(Version,NativeRunCheckpoint.Encode(run),[],[],0,[],null);
        var target=Path.GetFullPath(file);
        using var locked=Lock(target);
        if(File.Exists(target))throw new IOException("Une traversée existe déjà.");
        Write(target,state);
        return new(target,catalog,profiles,state,opening);
    }

    internal static NativeCampaignSession Resume(string file, ICatalogContentGateway catalog, IPlayerProfileGateway profiles)
        => new(file,catalog,profiles,Read(file),[]);

    // When exploration eventually starts the next real encounter, preserve the
    // prior offers, request IDs and unprocessed Player events in the same slot.
    // The map obtains its mutable run using Run and performs its own domain commands.
    internal async Task<NativeCampaignSession> BeginNextEncounterAsync(Run progressed,
        IReadOnlyList<TacticalCombatEventDto> opening, CancellationToken ct=default)
    {
        await gate.WaitAsync(ct);
        try
        {
            using var locked=Lock(path);
            var prior=Read(path);
            var previous=NativeRunCheckpoint.Decode(prior.Payload);
            if(prior.Revision!=state.Revision || previous.ActiveCombatId.HasValue || previous.HasPendingRewardOffer ||
                progressed.Id!=previous.Id || progressed.PlayerId!=previous.PlayerId ||
                progressed.Mode!=RunMode.Normal || progressed.ActiveTacticalCombat is null || progressed.HasPendingRewardOffer)
                throw new ConflictException("La traversée n’est pas prête pour un nouvel affrontement.");
            var next=prior with { Payload=NativeRunCheckpoint.Encode(progressed), Revision=checked(prior.Revision+1), Receipt=null };
            Write(path,next);
            return new(path,catalog,profiles,next,opening);
        }
        finally{gate.Release();}
    }

    public Task<TacticalCombatResponse> Send(Order command) => SendAsync(Guid.NewGuid(),command);

    // Explicit request IDs allow the scene owner to retry a lost response after process restart.
    // Reusing an ID with a different order or an older already-applied request is rejected.
    internal async Task<TacticalCombatResponse> SendAsync(Guid request, Order order, CancellationToken ct=default)
    {
        if(request==Guid.Empty)throw new ArgumentException("Identifiant de commande requis.");
        await gate.WaitAsync(ct);
        try
        {
            using var locked=Lock(path);
            var prior=Read(path);
            if(prior.Receipt is { } r && r.Id==request)
            {
                if(r.Order!=order || r.Battle is null)throw new ConflictException("Identifiant déjà utilisé.");
                state=prior; View=r.Battle.Combat; return r.Battle;
            }
            EnsureFresh(prior,request);
            var tx=new Transaction(prior);
            var resolver=new CombatSkillEffectResolver();
            var enemies=BattleCommandRouter.CreateEnemyDriver(resolver,tx);
            var outcome=new CombatResolutionService(new RewardOfferFactory(new CombatRiskProfileResolver(),catalog,
                new EnemyLootRewardBuilder(catalog)),new GroundLootBuilder(catalog),tx,NullLogger<CombatResolutionService>.Instance,catalog);
            var response=await BattleCommandRouter.Send(tx.Run,order,tx,tx,tx,resolver,enemies,outcome,ct);
            Commit(prior,tx,new Receipt(request,order,null,response,null)); View=response.Combat;
            return response;
        }
        finally{gate.Release();}
    }

    // Offer selection is the existing command handler, with the same bag limits and
    // permanent-item rules. Non-combat/merchant offers are not part of this transport.
    internal async Task<SelectRewardResponse> SelectRewardAsync(Guid request, Guid choice, CancellationToken ct=default)
    {
        if(request==Guid.Empty)throw new ArgumentException("Identifiant de commande requis.");
        await gate.WaitAsync(ct);
        try
        {
            using var locked=Lock(path);
            var prior=Read(path);
            if(prior.Receipt is { } r && r.Id==request)
            {
                if(r.Choice!=choice || r.Reward is null)throw new ConflictException("Identifiant déjà utilisé.");
                state=prior; return r.Reward;
            }
            EnsureFresh(prior,request);
            var tx=new Transaction(prior);
            var id=tx.Run.PendingRewardOfferId ?? throw new ConflictException("Aucune récompense en attente.");
            var offer=await tx.GetByIdAsync(id,ct) ?? throw new ConflictException("Récompense absente.");
            if(offer.Source is not (RewardSource.Combat or RewardSource.Elite or RewardSource.Rare or RewardSource.RoomBoss)
                || offer.Choices.SingleOrDefault(c=>c.Id.Value==choice) is not {PalaceShardCost:0})
                throw new ConflictException("Récompense de campagne hors combat.");
            var result=await new SelectRewardCommandHandler(tx,tx,catalog,profiles,tx)
                .Handle(new(tx.Run.Id.Value,choice,tx.Run.PlayerId),ct);
            Commit(prior,tx,new Receipt(request,null,choice,null,result));
            return result;
        }
        finally{gate.Release();}
    }

    private void EnsureFresh(Envelope prior,Guid request)
    {
        if(prior.Requests.Contains(request) || prior.Revision!=state.Revision)
            throw new ConflictException("Traversée actualisée. Veuillez recharger.");
    }
    private void Commit(Envelope prior,Transaction tx,Receipt receipt)
    {
        // Keep the battle snapshot after claiming loot, for reopening the verdict without
        // replaying an action. The chosen reward response itself is retried by receipt.
        var next=new Envelope(Version,NativeRunCheckpoint.Encode(tx.Run),tx.Offers.Values.Select(o=>Entity(o,tx.Run)).ToArray(),
            [..tx.Events], checked(prior.Revision+1), [..prior.Requests,receipt.Id],
            receipt.Reward is not null ? receipt with { Battle=prior.Receipt?.Battle } : receipt);
        Write(path,next); state=next;
    }
    private static RewardOfferEntity Entity(RewardOffer offer,Run run)
    {
        var e=RunPersistenceMapper.ToRewardOfferEntity(offer,run.Id.Value);
        foreach(var option in e.Options)option.IsSelected=option.Id==offer.SelectedChoiceId?.Value;
        return e;
    }
    private static FileStream Lock(string file) => new(Path.GetFullPath(file)+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
    private static Envelope Read(string file)
    {
        using var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(stream.Length is <=0 or >MaxBytes)throw new InvalidDataException("Sauvegarde invalide.");
        var e=JsonSerializer.Deserialize<Envelope>(stream,Json);
        if(e is not {Version:Version} || e.Offers is null || e.Outbox is null || e.Requests is null)
            throw new InvalidDataException("Version de campagne invalide.");
        var run=NativeRunCheckpoint.Decode(e.Payload);
        if(run.Mode!=RunMode.Normal || (run.PendingRewardOfferId is { } id &&
            !e.Offers.Any(o=>o.RunId==run.Id.Value && o.Id==id.Value && o.State==nameof(RewardOfferState.Pending))))
            throw new InvalidDataException("Récompense ou traversée incohérente.");
        if(e.Offers.Any(o=>o.RunId!=run.Id.Value))throw new InvalidDataException("Récompense étrangère.");
        return e;
    }
    private static void Write(string file,Envelope e)
    {
        var bytes=JsonSerializer.SerializeToUtf8Bytes(e,Json);
        if(bytes.Length>MaxBytes)throw new InvalidDataException("Sauvegarde trop volumineuse.");
        var target=Path.GetFullPath(file);
        var tmp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {output.Write(bytes);output.Flush(true);}
            File.Move(tmp,target,true);
        }
        finally{if(File.Exists(tmp))File.Delete(tmp);}
    }

    // All handlers write to this private copy. No partially mutated state escapes on error.
    private sealed class Transaction : IRunRepository, IRewardOfferRepository, IOutboxWriter, IClock
    {
        public Run Run {get;}
        public Dictionary<Guid,RewardOffer> Offers {get;}
        public List<PendingIntegration> Events {get;}
        public DateTimeOffset UtcNow=>DateTimeOffset.UtcNow;
        public Transaction(Envelope e)
        {
            Run=NativeRunCheckpoint.Decode(e.Payload);
            Offers=e.Offers.ToDictionary(o=>o.Id,RunPersistenceMapper.ToRewardOfferDomain);
            Events=[..e.Outbox];
        }
        public Task WriteAsync<T>(T evt,CancellationToken ct)
        {ct.ThrowIfCancellationRequested();Events.Add(new(typeof(T).Name,JsonSerializer.SerializeToElement(evt,Json)));return Task.CompletedTask;}
        public Task<Run?> GetByIdAsync(RunId id,CancellationToken ct)=>Task.FromResult(id==Run.Id?Run:null);
        public Task<Run?> GetOpenByPlayerIdAsync(Guid id,CancellationToken ct)=>Task.FromResult(id==Run.PlayerId?Run:null);
        public Task<Run?> GetOpenByPlayerIdAsync(Guid id,RunMode mode,CancellationToken ct)=>Task.FromResult(id==Run.PlayerId&&mode==Run.Mode?Run:null);
        public Task<bool> HasActiveOrSuspendedAsync(Guid id,CancellationToken ct)=>Task.FromResult(id==Run.PlayerId&&Run.ActiveCombatId.HasValue);
        public Task<bool> HasActiveOrSuspendedAsync(Guid id,RunMode mode,CancellationToken ct)=>Task.FromResult(id==Run.PlayerId&&mode==Run.Mode&&Run.ActiveCombatId.HasValue);
        public Task<PalaceWardrobeSnapshot?> GetLastPalaceWardrobeAsync(Guid id,CancellationToken ct)=>throw new NotSupportedException();
        public Task AddAsync(Run run,CancellationToken ct)=>throw new NotSupportedException();
        public Task UpdateAsync(Run run,CancellationToken ct)=>ReferenceEquals(run,Run)?Task.CompletedTask:throw new InvalidOperationException();
        public Task UpdateWithRewardAsync(Run run,RewardOffer offer,CancellationToken ct)=>ReferenceEquals(run,Run)?AddAsync(run.Id,offer,ct):throw new InvalidOperationException();
        public Task AddAsync(RunId id,RewardOffer offer,CancellationToken ct)
        {if(id!=Run.Id)throw new InvalidOperationException(); Offers.Add(offer.Id.Value,offer);return Task.CompletedTask;}
        public Task<RewardOffer?> GetByIdAsync(RewardOfferId id,CancellationToken ct)=>Task.FromResult(Offers.GetValueOrDefault(id.Value));
        public Task UpdateAsync(RewardOffer offer,CancellationToken ct)=>Offers.TryGetValue(offer.Id.Value,out var known)&&ReferenceEquals(offer,known)?Task.CompletedTask:throw new InvalidOperationException();
    }
}
