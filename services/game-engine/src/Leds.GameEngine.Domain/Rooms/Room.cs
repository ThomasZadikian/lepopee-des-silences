using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Protocol;

namespace Leds.GameEngine.Domain.Rooms;

public sealed class Room
{
    public const string InfiniteWayLayout = "infinite-way-v1";

    private readonly List<MapNode> _nodes;
    private readonly List<LocalRuleState> _localRuleStates;

    private NodeId? _currentNodeId;

    private Room(
        RoomId id,
        int depth,
        RoomType roomType,
        string theme,
        RoomBossProfile? bossProfile,
        RoomState state,
        IEnumerable<MapNode> nodes,
        IEnumerable<LocalRuleState>? localRuleStates = null)
    {
        Id = id;
        Depth = depth;
        RoomType = roomType;
        Theme = theme;
        BossProfile = bossProfile;
        State = state;
        CurrentNodeDepth = 0;
        _nodes = nodes.ToList();
        MaxNodeDepth = _nodes.Count > 0 ? _nodes.Max(n => n.Row) : 0;
        _localRuleStates = localRuleStates?.ToList() ?? new List<LocalRuleState>();
    }


    public RoomId Id { get; }

    public int Depth { get; }

    public RoomType RoomType { get; }


    public string Theme { get; }

    /// <summary>
    /// Optional authored encounter for this room. A room is an exploration space first; a boss
    /// is present only when its content definition explicitly declares one.
    /// </summary>
    public RoomBossProfile? BossProfile { get; }

    public int CurrentNodeDepth { get; private set; }

    public int MaxNodeDepth { get; }

    public int TotalNodeCount => _nodes.Count;

    /// <summary>
    /// Nodes excluding Exit — the count the "6 to 30" room-size invariant
    /// (<see cref="Runs.Run.StartNew"/>) actually means: doorways are structural, appended
    /// after content generation via <see cref="AttachExitNodes"/>, and shouldn't be able to
    /// push an already-full room over the ceiling.
    /// </summary>
    public int ContentNodeCount => _nodes.Count(n => n.EventType != NodeEventType.Exit);

    public RoomState State { get; private set; }

    public IReadOnlyCollection<MapNode> Nodes => _nodes.AsReadOnly();

    /// <summary>
    /// This room instance's run-scoped progress against whichever <see cref="LocalRule"/>s a
    /// generator attached (see <see cref="AddLocalRuleState"/>) — empty for every room until a
    /// generator actually populates one (no room does yet). Deliberately holds only the state,
    /// never the authored <see cref="LocalRule"/> itself: the rule's condition/consequences are
    /// Catalog content, resolved by the Application layer when it evaluates a trigger, exactly
    /// like <see cref="Npcs.NpcRelationship"/> vs its Catalog dialogue graph.
    /// </summary>
    public IReadOnlyCollection<LocalRuleState> LocalRuleStates => _localRuleStates.AsReadOnly();

    public NodeId? CurrentNodeId => _currentNodeId;

    // Stored on the Exit node through the existing persisted event-choice field. Only a
    // completed tactical battle writes this marker; resolving/rewinding the graph cannot earn it.
    private const string HallExitGuardVictory = "hall-exit-guard-victory";
    public bool HallExitGuardDefeated => _nodes.Any(IsDefeatedHallGuardExit);

    internal static bool IsDefeatedHallGuardExit(MapNode node) =>
        node.EventType == NodeEventType.Exit && node.ChosenEventOptionId == HallExitGuardVictory;

    internal void RecordHallExitGuardVictory()
    {
        if (CurrentResolvedNode is not { EventType: NodeEventType.Exit } exit)
            throw new DomainException("Le combat de Him’Lit doit être résolu sur la porte.");
        exit.ChooseEventOption(HallExitGuardVictory);
    }

    private const string HallDuelOutroPrefix = "hall-duel-outro:";
    internal bool HallDuelWasConcluded => HallExitGuardDefeated
        || _nodes.Any(node => IsHallMainExit(node)
            && node.ChosenEventOptionId?.StartsWith(HallDuelOutroPrefix, StringComparison.Ordinal) == true);

    private static string HallDuelOutroChoice(CombatId combatId) =>
        $"{HallDuelOutroPrefix}{combatId.Value:N}";

    internal bool HasAcknowledgedHallDuelOutro(NodeId exitNodeId, CombatId combatId)
        => _nodes.Any(node => node.Id == exitNodeId && node.EventType == NodeEventType.Exit
            && node.ChosenEventOptionId == HallDuelOutroChoice(combatId));

    internal void RecordHallDuelOutro(CombatId combatId)
    {
        if (CurrentResolvedNode is not { EventType: NodeEventType.Exit } exit)
            throw new DomainException("La scène de Him’Lit doit se conclure au seuil de la porte.");

        // Do not write the guard-victory marker for a duel the party lost.
        exit.ChooseEventOption(HallDuelOutroChoice(combatId));
    }

    public const string HallCatalogKey = "room.halldentree";
    public const string PalierCatalogKey = "room.palier";
    public bool IsPalier => CatalogBinding?.Key == PalierCatalogKey;
    public bool IsEntranceHall => CatalogBinding?.Key == HallCatalogKey;

    // Exit slots are persisted in the existing Lane column. Legacy Hall saves
    // have only the main exit and remain eligible for the old Palier redirect.
    public const int HallMainExitLane = 5;
    public const int HallBasementExitLane = 1;
    public const int HallTurtleExitLane = 7;
    public const int HallEmotionsExitLane = 9;

    public bool IsHallSideExit(MapNode node) => IsEntranceHall && node.EventType == NodeEventType.Exit
        && node.Lane is HallBasementExitLane or HallTurtleExitLane or HallEmotionsExitLane;

    public bool IsHallMainExit(MapNode node) => IsEntranceHall && node.EventType == NodeEventType.Exit
        && !IsHallSideExit(node);
    public bool HallSconcesExtinguished { get; private set; }

    public bool EntranceMerchantTraded { get; private set; }

    public bool HallExitRestUsed { get; private set; }

    // Existing prototype saves keep their first site's collected/unlocked state.
    public HallTreasureState LegacyTreasureState { get; private set; }

    private readonly Dictionary<Guid, HallTreasureState> _treasureStates = [];
    public IReadOnlyDictionary<Guid, HallTreasureState> TreasureStates =>
        new System.Collections.ObjectModel.ReadOnlyDictionary<Guid, HallTreasureState>(_treasureStates);

    private MapNode[]? _hallTreasureSites;
    private NodeId? _legacyTreasureSiteId;

    /// <summary>
    /// Persists the 2–5 optional treasure sites of a generated Palace room.
    /// This is deliberately not called when rehydrating a saved room.
    /// </summary>
    public void SeedCampaignTreasureSites()
    {
        if (_treasureStates.Count != 0 || State != RoomState.Active
            || _currentNodeId is not null || _nodes.Any(node => node.State != NodeState.Available)) return;

        if (IsEntranceHall)
        {
            // Keep the Hall's existing deterministic placement and old-save rules.
            foreach (var site in HallTreasureSites())
                _treasureStates.Add(site.Id.Value, HallTreasureState.WaitingForVictory);
            return;
        }

        // Prefer normal combats. A room with fewer than five battles can still
        // provide optional treasure beside a resolved non-combat event.
        var candidates = _nodes.Where(node => !node.IsBoss && node.EventType != NodeEventType.Exit
            && node.EventType is not (NodeEventType.RoomBoss or NodeEventType.FinalBoss));
        var seed = Id.Value.ToByteArray();
        foreach (var site in candidates.OrderByDescending(node => node.EventType == NodeEventType.Combat)
                     .ThenBy(node => TreasurePlacementOrder(seed, node.Id), StringComparer.Ordinal)
                     .Take(2 + (seed[4] & 3)))
            _treasureStates.Add(site.Id.Value, HallTreasureState.WaitingForVictory);
    }

    /// <summary>Optional treasure sites are attached to existing graph nodes.</summary>
    internal IReadOnlyList<MapNode> HallTreasureSites()
    {
        if (_hallTreasureSites is not null) return _hallTreasureSites;
        if (!IsEntranceHall)
        {
            if (_treasureStates.Count == 0) return [];
            var seedForRoom = Id.Value.ToByteArray();
            return _hallTreasureSites = _nodes.Where(node => _treasureStates.ContainsKey(node.Id.Value))
                .OrderByDescending(node => node.EventType == NodeEventType.Combat)
                .ThenBy(node => TreasurePlacementOrder(seedForRoom, node.Id), StringComparer.Ordinal).ToArray();
        }

        var candidates = _nodes.Where(node => node.EventType == NodeEventType.Combat && node.Row is >= 1 and <= 3)
            .OrderBy(node => node.Row).ThenBy(node => node.Lane).ThenBy(node => node.Id.Value).ToArray();
        if (candidates.Length == 0) return _hallTreasureSites = [];

        var seed = Id.Value.ToByteArray();
        int count = 2 + (seed[4] & 3);
        if (LegacyTreasureState != HallTreasureState.WaitingForVictory)
        {
            var index = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(seed);
            _legacyTreasureSiteId = candidates[index % (uint)candidates.Length].Id;
        }

        // Hash-based ordering is stable under framework upgrades, enumeration order and reloads.
        _hallTreasureSites = candidates.OrderByDescending(node => node.Id == _legacyTreasureSiteId)
            .ThenBy(node => TreasurePlacementOrder(seed, node.Id), StringComparer.Ordinal)
            .Take(count).ToArray();
        return _hallTreasureSites;
    }

    private static string TreasurePlacementOrder(byte[] seed, NodeId nodeId) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData([..seed, ..nodeId.Value.ToByteArray()]));

    internal HallTreasureState HallTreasureStateOf(NodeId nodeId) =>
        _treasureStates.TryGetValue(nodeId.Value, out var state) ? state
        : nodeId == _legacyTreasureSiteId ? LegacyTreasureState : HallTreasureState.WaitingForVictory;

    internal void UnlockTreasureAtCurrentNode()
    {
        if (CurrentNodeId is { } current && HallTreasureSites().Any(site => site.Id == current)
            && HallTreasureStateOf(current) == HallTreasureState.WaitingForVictory)
            _treasureStates[current.Value] = HallTreasureState.Available;
    }

    internal void RecordHallTreasureClaim(NodeId nodeId) => _treasureStates[nodeId.Value] = HallTreasureState.Claimed;

    internal void RecordHallExitRest() => HallExitRestUsed = true;

    internal void RecordEntranceMerchantTrade() => EntranceMerchantTraded = true;

    public void SetHallSconces(bool extinguished)
    {
        if (!IsEntranceHall)
            throw new DomainException("Cette pièce ne possède pas les appliques du Hall.");
        HallSconcesExtinguished = extinguished;
    }

    public CatalogRoomBinding? CatalogBinding { get; private set; }

    public void AttachCatalogBinding(CatalogRoomBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        CatalogBinding = binding;
    }

    public IReadOnlyCollection<MapNode> AvailableNodes => State == RoomState.Active
        ? _nodes.Where(n => (n.State == NodeState.Available && IsReachable(n))
            || (n.Id == _currentNodeId && n.State == NodeState.Resolved && IsDefeatedHallGuardExit(n))).ToArray()
        : [];

    private bool IsReachable(MapNode node) =>
        (_currentNodeId is { } previous ? node.ParentNodeIds.Contains(previous) : node.ParentNodeIds.Count == 0);

    /// <summary>The single node currently in <see cref="NodeState.Selected"/>, if any.</summary>
    public MapNode? CurrentSelectedNode => CurrentInteractionNode(NodeState.Selected);

    /// <summary>Counterpart of <see cref="CurrentSelectedNode"/> for <see cref="NodeState.Resolved"/>.</summary>
    public MapNode? CurrentResolvedNode => CurrentInteractionNode(NodeState.Resolved);

    /// <summary>
    /// Lookup by the tracked <see cref="_currentNodeId"/> instead of scanning all nodes by
    /// state — a resolved node never reverts, so more than one node can be Resolved at once;
    /// only the one we most recently selected/resolved is "current".
    /// </summary>
    private MapNode? CurrentInteractionNode(NodeState expectedState)
    {
        if (_currentNodeId is not { } nodeId)
        {
            return null;
        }

        var node = _nodes.SingleOrDefault(n => n.Id == nodeId);
        return node?.State == expectedState ? node : null;
    }

    /// <summary>Movement and interaction sites belong to the spatial session.</summary>
    public static Room CreateSpatial(int depth, RoomType type, string theme)
    {
        if (depth < 0 || string.IsNullOrWhiteSpace(theme))
            throw new DomainException("Invalid spatial room.");
        return new Room(RoomId.New(), depth, type, theme.Trim(), null, RoomState.Active, []);
    }

    public static Room Create(
        int depth,
        RoomType roomType,
        string theme,
        RoomBossProfile? bossProfile,
        IEnumerable<MapNode> nodes)
    {
        if (depth < 0)
            throw new DomainException("Room depth cannot be negative.");
        if (string.IsNullOrWhiteSpace(theme))
            throw new DomainException("Room theme is required.");

        var nodeList = nodes?.ToList()
            ?? throw new DomainException("Room nodes are required.");

        if (nodeList.Count < 1)
        {
            throw new DomainException("A room must contain at least 1 node.");
        }

        var bossNodes = nodeList.Where(n => n.IsBoss).ToArray();

        if (bossNodes.Length > 1)
        {
            throw new DomainException("A room cannot contain more than one boss node.");
        }

        if ((bossNodes.Length == 1) != (bossProfile is not null))
        {
            throw new DomainException("A boss profile and a boss node must be declared together.");
        }

        if (nodeList.Any(n => n.State != NodeState.Available))
        {
            throw new DomainException("Every node must start as available.");
        }

        if (nodeList.Select(n => (n.Lane, n.Row)).Distinct().Count() != nodeList.Count)
            throw new DomainException("Two nodes cannot share a graph position.");

        return new Room(RoomId.New(), depth, roomType, theme.Trim(), bossProfile,
            RoomState.Active, nodeList);
    }

    public MapNode GetNode(NodeId nodeId)
    {
        return _nodes.FirstOrDefault(n => n.Id == nodeId)
            ?? throw new DomainException("Node does not belong to this room.");
    }

    public void AddLocalRuleState(LocalRuleState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        if (_localRuleStates.Any(s => s.LocalRuleKey == state.LocalRuleKey))
        {
            throw new DomainException($"Local rule '{state.LocalRuleKey}' is already tracked in this room.");
        }

        _localRuleStates.Add(state);
    }

    /// <summary>Lookup by key for the Application layer to fetch-then-evaluate against the
    /// matching Catalog <see cref="LocalRule"/> — null if this room never tracked that rule.</summary>
    public LocalRuleState? GetLocalRuleState(string localRuleKey) =>
        _localRuleStates.FirstOrDefault(s => s.LocalRuleKey == localRuleKey);

    /// <summary>Selects a reachable node on the current path.</summary>
    public void SelectNode(NodeId nodeId)
    {
        if (State is not RoomState.Active)
        {
            throw new DomainException("Room is not waiting for a node selection.");
        }

        var node = GetNode(nodeId);

        if (node.State != NodeState.Available || !IsReachable(node))
            throw new DomainException("Ce nœud n’est pas relié à ton chemin.");

        CurrentNodeDepth = node.Row;
        node.Select();
        _currentNodeId = nodeId;
        State = RoomState.NodeSelected;
    }

    public void ResolveSelectedNodeEvent()
    {
        if (State != RoomState.NodeSelected)
        {
            throw new DomainException("Room must have a selected node before resolving an event.");
        }

        var selectedNode = CurrentSelectedNode
            ?? throw new DomainException("No node has been selected in this room.");

        selectedNode.Resolve();
        // A non-combat site opens with its event. Combat sites still require
        // an actual victory, not merely a resolved node (e.g. after fleeing).
        if (!MapNode.IsCombatFlavored(selectedNode.EventType) && selectedNode.EventType != NodeEventType.Exit)
            UnlockTreasureAtCurrentNode();

        // The boss no longer locks the room shut once defeated (see Run.ConfirmRoomExit) —
        // resolving it is just another resolved node, same as any other. RoomState.Completed
        // is never produced anymore (kept [Obsolete] on the enum for Rehydrate compatibility
        // with any row still persisted at that value).
        State = RoomState.NodeResolved;
    }

    /// <summary>Closes the resolved event and exposes the next graph branches.</summary>
    public void ReturnToExploration()
    {
        if (State != RoomState.NodeResolved)
        {
            throw new DomainException("Current node event must be resolved before progressing.");
        }

        State = RoomState.Active;
    }

    public void ResetProgress()
    {
        if (State is RoomState.Active or RoomState.NodeSelected
            or RoomState.NodeResolved or RoomState.BossReached)
        {
            foreach (var node in _nodes)
            {
                node.ResetAvailability(preserveEventChoice: IsDefeatedHallGuardExit(node));
            }

            _currentNodeId = null;
            CurrentNodeDepth = 0;
            State = RoomState.Active;
            return;
        }

        throw new DomainException("Room is closed and cannot be reset.");
    }

    public static Room Rehydrate(
        RoomId id,
        int depth,
        RoomType roomType,
        string theme,
        RoomBossProfile? bossProfile,
        RoomState state,
        int currentNodeDepth,
        IEnumerable<MapNode> nodes,
        NodeId? currentNodeId,
        IEnumerable<LocalRuleState>? localRuleStates = null,
        bool hallSconcesExtinguished = false,
        bool entranceMerchantTraded = false,
        bool hallExitRestUsed = false,
        HallTreasureState legacyTreasureState = HallTreasureState.WaitingForVictory,
        IReadOnlyDictionary<Guid, HallTreasureState>? treasureStates = null)
    {
        var room = new Room(id, depth, roomType, theme, bossProfile, state, nodes, localRuleStates);
        room.CurrentNodeDepth = currentNodeDepth;
        room._currentNodeId = currentNodeId;
        room.HallSconcesExtinguished = hallSconcesExtinguished;
        room.EntranceMerchantTraded = entranceMerchantTraded;
        room.HallExitRestUsed = hallExitRestUsed;
        room.LegacyTreasureState = legacyTreasureState;
        if (treasureStates is not null)
        {
            foreach (var (nodeId, treasureState) in treasureStates)
                room._treasureStates.Add(nodeId, treasureState);
        }
        return room;
    }
}
