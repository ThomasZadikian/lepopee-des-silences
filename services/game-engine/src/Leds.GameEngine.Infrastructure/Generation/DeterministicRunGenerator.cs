using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Markov;
using Leds.GameEngine.Application.RoomMaps;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Generation.Randomness;
using Leds.GameEngine.Infrastructure.Generation.InfiniteWay;
using Leds.GameEngine.Infrastructure.Generation.Rooms.Bosses;
using Leds.GameEngine.Infrastructure.Generation.Rooms.Reachability;
using Leds.GameEngine.Infrastructure.Generation.Rooms.States;
using Leds.GameEngine.Infrastructure.Generation.Rooms.Types;

namespace Leds.GameEngine.Infrastructure.Generation;

public sealed class DeterministicRunGenerator : IRunGenerator
{
    private readonly ISeededRandomFactory _randomFactory;
    private readonly ICatalogRoomTypeResolver _catalogRoomTypeResolver;
    private readonly IRoomReachabilitySelector _roomReachabilitySelector;
    private readonly IPalaceRoomStateResolver _palaceRoomStateResolver;
    private readonly IRunPsycheEvolver _psycheEvolver;
    private readonly ICatalogContentGateway _catalogContentGateway;
    private readonly IRoomTypeGenerationProfileProvider _eventProfiles;
    private readonly IRoomBossProfileResolver _graphBosses;

    public DeterministicRunGenerator(
        ISeededRandomFactory randomFactory,
        ICatalogRoomTypeResolver catalogRoomTypeResolver,
        IRoomReachabilitySelector roomReachabilitySelector,
        IPalaceRoomStateResolver palaceRoomStateResolver,
        IRunPsycheEvolver psycheEvolver,
        ICatalogContentGateway catalogContentGateway,
        IRoomTypeGenerationProfileProvider eventProfiles,
        IRoomBossProfileResolver graphBosses)
    {
        _randomFactory = randomFactory;
        _catalogRoomTypeResolver = catalogRoomTypeResolver;
        _roomReachabilitySelector = roomReachabilitySelector;
        _palaceRoomStateResolver = palaceRoomStateResolver;
        _psycheEvolver = psycheEvolver;
        _catalogContentGateway = catalogContentGateway;
        _eventProfiles = eventProfiles;
        _graphBosses = graphBosses;
    }

    public string GeneratorVersion => Room.InfiniteWayLayout;

    public string MarkovMatrixVersion => StaticRoomTypeMarkovMatrixProvider.SupportedVersion;

    public string GenerateSeed()
    {
        return $"seed-{Guid.NewGuid():N}";
    }

    public async Task<Room> GenerateInitialRoomAsync(
        string seed,
        CancellationToken cancellationToken = default)
    {
        return await GenerateInitialRoomForWorldAsync(seed, "palais", cancellationToken);
    }

    public async Task<Room> GenerateInitialRoomForWorldAsync(
        string seed,
        string worldKey,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(worldKey))
            throw new ArgumentException("World key is required.", nameof(worldKey));

        var worlds = await _catalogContentGateway.ListWorldDefinitionsAsync(cancellationToken);
        var world = worlds.FirstOrDefault(world => string.Equals(world.Key, worldKey, StringComparison.OrdinalIgnoreCase));
        var definitions = await _catalogContentGateway.ListRoomDefinitionsAsync(cancellationToken);
        var entry = world is null ? null : definitions.FirstOrDefault(definition =>
            string.Equals(definition.Key, world.EntryRoomKey, StringComparison.OrdinalIgnoreCase));

        if (entry is null)
            throw new InvalidOperationException($"Le Catalogue ne publie pas l’entrée du monde « {worldKey} ».");

        return await GenerateGraphRoomAsync(seed, 0, MapThemeToScaffold(entry.Theme), PalaceRoomState.Neutral,
            entry, cancellationToken);
    }

    public async Task<Room> GenerateNextRoomAsync(Run run, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(run);
        var depth = run.CurrentDepth + 1;
        var (type, themeKey, selected) = await ResolveNextRoomAsync(run, depth, cancellationToken);
        var definition = selected ?? await ResolveThemeDefinitionAsync(run, depth, themeKey, cancellationToken);
        return await GenerateGraphRoomAsync(run.Seed, depth, type, ResolveNextPalaceState(run, type, depth),
            definition, cancellationToken);
    }

    public async Task<Room> GenerateSpecificRoomAsync(
        Run run, CatalogRoomDefinition? destination, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(run);
        if (destination is null)
            return await GenerateNextRoomAsync(run, cancellationToken);

        var depth = run.CurrentDepth + 1;
        var type = MapThemeToScaffold(destination.Theme);
        return await GenerateGraphRoomAsync(run.Seed, depth, type, ResolveNextPalaceState(run, type, depth),
            destination, cancellationToken);
    }

    private async Task<CatalogRoomDefinition> ResolveThemeDefinitionAsync(
        Run run, int depth, string themeKey, CancellationToken cancellationToken)
    {
        var definitions = await _catalogContentGateway.ListRoomDefinitionsAsync(cancellationToken);
        return SelectRoomDefinition(definitions, themeKey, depth, run.Seed)
            ?? definitions.FirstOrDefault(definition => definition.Key == run.CurrentRoom.CatalogBinding?.Key)
            ?? throw new InvalidOperationException("Le Catalogue ne fournit aucune pièce pour Infinite Way.");
    }

    private PalaceRoomState ResolveNextPalaceState(Run run, RoomType roomType, int nextRoomDepth)
    {
        var matrixVersion = string.IsNullOrWhiteSpace(run.MarkovMatrixVersion)
            ? MarkovMatrixVersion
            : run.MarkovMatrixVersion;

        // Inconscient du Palais : distribution latente dérivée de l'historique de salles
        // (déterministe). Persiste (Advance), accumule (nudge) et biaise la génération.
        var psyche = _psycheEvolver.Evolve(run);

        return _palaceRoomStateResolver.ResolveNextState(
            new PalaceRoomStateResolutionContext(
                Seed: run.Seed,
                MatrixVersion: matrixVersion,
                PreviousRoomState: run.CurrentRoom.PalaceState,
                PreviousRoomType: run.CurrentRoom.RoomType,
                NextRoomType: roomType,
                NextRoomDepth: nextRoomDepth,
                ActiveLawKeys: run.ActivePalaceLaws
                    .Where(law => !law.IsConsumed)
                    .Select(law => law.Key)
                    .ToArray(),
                ActiveCurseKeys: run.ActiveCurse is { IsConsumed: false } activeCurse
                    ? [activeCurse.Key]
                    : [],
                ActiveClimate: ResolveActiveClimate(run),
                Psyche: psyche));
    }

    private async Task<Room> GenerateGraphRoomAsync(
        string seed, int depth, RoomType roomType, PalaceRoomState state,
        CatalogRoomDefinition definition, CancellationToken cancellationToken)
    {
        var stream = _randomFactory.CreateForRoom(seed, depth, Room.InfiniteWayLayout);
        var definitions = await _catalogContentGateway.ListRoomDefinitionsAsync(cancellationToken);
        var worlds = await _catalogContentGateway.ListWorldDefinitionsAsync(cancellationToken);
        var destinations = _roomReachabilitySelector.SelectEligibleRooms(definition, definitions, worlds, depth + 1)
            .OrderBy(destination => destination.Key, StringComparer.Ordinal)
            .Select(destination => (Destination: destination, Order: stream.Next())).OrderBy(x => x.Order)
            .Take(3).Select(x => x.Destination).ToArray();
        RoomBossProfile? boss = null;
        if (!string.Equals(definition.Key, Room.HallCatalogKey, StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(definition.BossDefinitionKey))
            boss = await _graphBosses
                .ResolveAsync(roomType, cancellationToken);
        var profile = _eventProfiles.GetProfile(roomType);
        var room = InfiniteWayRoomGraph.Create(depth, roomType, state, definition.Theme,
            definition.Key == "room.halldentree", boss, profile, stream, destinations,
            training: definition.WorldKey == "developer-island");
        AttachCatalogRoom(room, definition);
        return room;
    }

    public async Task<IReadOnlyList<UpcomingRoomPreview>> PreviewUpcomingRoomNamesAsync(
        Run run,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(run);

        var roomsRemainingInFloor = Run.FloorLengthInRooms - (run.CurrentRoomIndex % Run.FloorLengthInRooms) - 1;
        if (roomsRemainingInFloor <= 0)
        {
            return [];
        }

        var definitions = await _catalogContentGateway.ListRoomDefinitionsAsync(cancellationToken);
        var worlds = await _catalogContentGateway.ListWorldDefinitionsAsync(cancellationToken);
        var themeAffinities = await _catalogContentGateway.ListRoomThemeAffinitiesAsync(cancellationToken);

        var visitedKeys = run.Rooms
            .Select(r => r.CatalogBinding?.Key)
            .Where(key => key is not null)
            .Select(key => key!)
            .ToList();

        var currentDefinition = run.CurrentRoom.CatalogBinding is { } currentBinding
            ? definitions.FirstOrDefault(d => string.Equals(d.Key, currentBinding.Key, StringComparison.OrdinalIgnoreCase))
            : null;
        var currentRoomType = run.CurrentRoom.RoomType;

        var results = new List<UpcomingRoomPreview>(roomsRemainingInFloor);

        for (var i = 0; i < roomsRemainingInFloor; i++)
        {
            var depth = run.CurrentRoomIndex + 1 + i;

            var selected = currentDefinition is not null && !string.IsNullOrWhiteSpace(currentDefinition.WorldKey)
                ? _roomReachabilitySelector.SelectNextRoom(
                    currentDefinition, definitions, worlds, themeAffinities, depth, visitedKeys, run.Seed)
                : null;

            if (selected is null)
            {
                var themeKey = await _catalogRoomTypeResolver.ResolveNextRoomTypeKeyAsync(
                    run.Seed, depth, currentRoomType.ToString(), cancellationToken);

                selected = SelectRoomDefinition(definitions, themeKey, depth, run.Seed);
                currentRoomType = MapThemeToScaffold(themeKey);
            }

            if (selected is null)
            {
                // No catalog room matched — that room slot stays purely procedural, with
                // no name to reveal (mirrors AttachCatalogRoomAsync's no-op when unmatched).
                results.Add(new UpcomingRoomPreview(depth, Key: null, DisplayName: null));
                currentDefinition = null;
                continue;
            }

            results.Add(new UpcomingRoomPreview(depth, selected.Key, selected.DisplayName));
            visitedKeys.Add(selected.Key);
            currentDefinition = selected;
        }

        return results;
    }

    private async Task<(RoomType RoomType, string ThemeKey, CatalogRoomDefinition? PreResolvedDefinition)> ResolveNextRoomAsync(
        Run run, int nextRoomDepth, CancellationToken cancellationToken)
    {
        var currentBinding = run.CurrentRoom.CatalogBinding;
        if (currentBinding is not null)
        {
            // The three catalog reads are independent of one another — fetched
            // concurrently instead of one-after-another to keep per-room generation
            // latency down to a single round-trip instead of three.
            var definitionsTask = _catalogContentGateway.ListRoomDefinitionsAsync(cancellationToken);
            var worldsTask = _catalogContentGateway.ListWorldDefinitionsAsync(cancellationToken);
            var themeAffinitiesTask = _catalogContentGateway.ListRoomThemeAffinitiesAsync(cancellationToken);
            await Task.WhenAll(definitionsTask, worldsTask, themeAffinitiesTask);

            var definitions = definitionsTask.Result;
            var currentDefinition = definitions.FirstOrDefault(d =>
                string.Equals(d.Key, currentBinding.Key, StringComparison.OrdinalIgnoreCase));

            if (currentDefinition is not null && !string.IsNullOrWhiteSpace(currentDefinition.WorldKey))
            {
                var visitedKeys = run.Rooms
                    .Select(r => r.CatalogBinding?.Key)
                    .Where(key => key is not null)
                    .Select(key => key!)
                    .ToArray();

                var selected = _roomReachabilitySelector.SelectNextRoom(
                    currentDefinition, definitions, worldsTask.Result, themeAffinitiesTask.Result,
                    nextRoomDepth, visitedKeys, run.Seed);

                if (selected is not null)
                {
                    return (MapThemeToScaffold(selected.Theme), selected.Theme, selected);
                }
            }
        }

        return await ResolveThemeRoomAsync(run, nextRoomDepth, cancellationToken);
    }

    private async Task<(RoomType RoomType, string ThemeKey, CatalogRoomDefinition? PreResolvedDefinition)> ResolveThemeRoomAsync(
        Run run, int nextRoomDepth, CancellationToken cancellationToken)
    {
        var nextRoomTypeKey = await _catalogRoomTypeResolver.ResolveNextRoomTypeKeyAsync(
            run.Seed,
            nextRoomDepth,
            run.CurrentRoom.RoomType.ToString(),
            cancellationToken);

        return (MapThemeToScaffold(nextRoomTypeKey), nextRoomTypeKey, null);
    }

    private static RoomType MapThemeToScaffold(string themeKey)
        => Enum.TryParse<RoomType>(themeKey, ignoreCase: true, out var roomType)
            ? roomType
            : RoomType.Memory;

    private static void AttachCatalogRoom(Room room, CatalogRoomDefinition selected)
    {
        room.AttachCatalogBinding(new CatalogRoomBinding(
            selected.Key,
            selected.DisplayName,
            selected.NarrativeText,
            selected.EnemyPoolKey,
            selected.RewardPoolKey,
            selected.LawPoolKey,
            selected.CursePoolKey,
            selected.IsUnique));
    }

    private static CatalogRoomDefinition? SelectRoomDefinition(
        IReadOnlyCollection<CatalogRoomDefinition> definitions,
        string themeKey,
        int roomDepth,
        string seed)
    {

        var eligible = definitions
            .Where(d => string.Equals(d.Theme, themeKey, StringComparison.OrdinalIgnoreCase))
            .Where(d => roomDepth >= d.MinDepth && roomDepth <= d.MaxDepth)
            .OrderBy(d => d.Key, StringComparer.Ordinal)
            .ToArray();

        if (eligible.Length == 0)
        {
            return null;
        }

        var totalWeight = eligible.Sum(d => Math.Max(1, d.BaseWeight));
        var roll = DeterministicCombatRoll.UnitInterval($"{seed}|room-def|{roomDepth}|{themeKey}");
        var target = roll * totalWeight;

        var cumulative = 0.0;
        foreach (var definition in eligible)
        {
            cumulative += Math.Max(1, definition.BaseWeight);
            if (target < cumulative)
            {
                return definition;
            }
        }

        return eligible[^1];
    }

    private static string? ResolveActiveClimate(Run run)
    {
        var modifier = run.RunModifiers
            .Where(modifier =>
                modifier.Type == RunModifierType.RoomClimate &&
                !modifier.IsConsumed &&
                modifier.ExpiresAtRoomId == run.CurrentRoomId.Value)
            .OrderByDescending(modifier => modifier.CreatedAtUtc)
            .FirstOrDefault();

        return modifier?.Value switch
        {
            1 => "Grey",
            2 => "Rain",
            3 => "Heatwave",
            4 => "Hail",
            _ => null
        };
    }
}
