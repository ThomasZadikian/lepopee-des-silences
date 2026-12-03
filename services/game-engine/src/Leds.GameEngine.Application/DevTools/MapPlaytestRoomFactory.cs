using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;

namespace Leds.GameEngine.Application.DevTools;

public sealed record MapPlaytestPoint(int X, int Y);

public sealed record MapPlaytestCell(
    int X, int Y, int Elevation, bool Blocked, bool Door,
    string? Surface = null, string? Decor = null, bool Encounter = false);

public sealed record MapPlaytestDraft(
    string? Name, string? Theme, int Width, int Height,
    MapPlaytestPoint? Start, MapPlaytestPoint? Exit, IReadOnlyList<MapPlaytestCell?>? Cells);

public static class MapPlaytestRoomFactory
{
    private static readonly HashSet<string> Surfaces = new(StringComparer.Ordinal)
    {
        "plank", "parchment", "moss", "fracture", "ripple", "marble", "pulse",
        "carpet", "flagstone", "clinic", "crystal"
    };

    // Static renderer props only: no encounter markers or Hall-exclusive artwork.
    private static readonly HashSet<string> Decors = new(StringComparer.Ordinal)
    {
        "beam", "arch", "threshold", "trunk", "spire", "obeliskProp", "column", "cairn",
        "statue", "urn", "banner", "bench", "candelabra", "basin", "chest", "rack", "debris", "stairwell",
        "rugRunner", "coatrack", "noticeboard", "archwayLamp", "doorstop",
        "bedstead", "mirror", "cushionPile", "nightstandCandle", "windowDrape", "lettersScattered",
        "shackles", "crackedFloor", "clawMarks", "huddleOfBones", "voidLantern", "rustedBars",
        "throne", "brazierStand", "tapestryWall", "goldenIngot", "fallenColumnDrum", "royalRug",
        "anvil", "chainHook", "ashPile", "brandingIron", "moltenPool", "scorchedTrunk",
        "iceShard", "burialUrn", "ropeAndPiton", "glowMoss", "rockfallPile", "frozenBanner",
        "cot", "medicineCabinet", "bandageRoll", "surgicalTray", "IVStand", "driedFlowers",
        "hedgeRow", "sundial", "floweringVine", "wellhead", "sunburstLantern", "birdbath",
        "chandelier", "salonTable", "armchair", "silverware", "glassware", "teaService"
    };

    public static Room Build(MapPlaytestDraft draft)
    {
        var name = ValidateName(draft.Name);
        var roomType = ResolveTheme(draft.Theme);
        var layout = ReadLayout(draft);
        var start = draft.Start ?? throw new DomainException("Place un départ.");
        var exit = draft.Exit ?? throw new DomainException("Place une sortie.");
        ValidateAnchors(layout, start, exit);

        // Room.Create also applies the production RoomGrid.FindPath check from the start to
        // both nodes. A blocking encounter may be the only passage to the exit: it is resolvable.
        var room = Room.Create(0, roomType, PalaceRoomState.Neutral, roomType.ToString(), null,
            CreateNodes(exit, layout.Encounter), draft.Width, draft.Height, 0,
            start.X, start.Y, "developer.map-playtest", "v1",
            layout.Elevations, layout.Obstacles, layout.Floors, layout.Doors, layout.SurfaceOverrides, layout.DecorPlacements);
        room.AttachCatalogBinding(new CatalogRoomBinding("developer.map-playtest", name,
            null, null, null, null, null, false));
        return room;
    }

    private static string ValidateName(string? rawName)
    {
        var name = rawName?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 60)
            throw new DomainException("Le nom de la carte doit contenir de 1 à 60 caractères.");

        return name;
    }

    private static RoomType ResolveTheme(string? rawTheme)
    {
        var theme = rawTheme ?? nameof(RoomType.Threshold);
        if (!Enum.GetNames<RoomType>().Contains(theme, StringComparer.Ordinal))
            throw new DomainException("Thème de carte non pris en charge.");

        return Enum.Parse<RoomType>(theme);
    }

    private static MapLayout ReadLayout(MapPlaytestDraft draft)
    {
        if (draft.Width is < 4 or > 26 || draft.Height is < 4 or > 26)
            throw new DomainException("Chaque dimension de la carte doit être comprise entre 4 et 26.");

        var capacity = draft.Width * draft.Height;
        if (draft.Cells is not { Count: > 0 } cells || cells.Count > capacity)
            throw new DomainException("La carte doit contenir des cases de sol uniques.");

        var layout = new MapLayout(draft.Width, draft.Height);
        foreach (var cell in cells)
            layout.AddCell(cell);

        return layout;
    }

    private static void ValidateAnchors(MapLayout layout, MapPlaytestPoint start, MapPlaytestPoint exit)
    {
        var encounter = layout.Encounter;
        if (!layout.IsWalkable(start) || !layout.IsWalkable(exit)
            || (encounter is not null && !layout.IsWalkable(encounter)))
            throw new DomainException("Le départ, la sortie et la rencontre doivent être sur des cases franchissables.");
        if (start == exit || encounter == start || encounter == exit)
            throw new DomainException("Le départ, la sortie et la rencontre doivent être sur des cases distinctes.");
    }

    private static List<MapNode> CreateNodes(MapPlaytestPoint exit, MapPlaytestPoint? encounter)
    {
        var nodes = new List<MapNode>
        {
            MapNode.Create(NodeEventType.Exit, 0, "standard", exit.Y, exit.X, [],
                exitDestinationDisplayName: "Fin du test")
        };
        if (encounter is not null)
        {
            nodes.Add(MapNode.Create(NodeEventType.Combat, 15, "standard", encounter.Y, encounter.X, [],
                combatRiskTier: RiskTier.Tendu, dangerTell: DangerTell.Tracks, contactBehavior: ContactBehavior.Blocking));
        }

        return nodes;
    }

    private sealed class MapLayout
    {
        private readonly int _width;
        private readonly int _height;

        public MapLayout(int width, int height)
        {
            _width = width;
            _height = height;
            Floors = new bool[width * height];
            Elevations = new int[width * height];
        }

        public bool[] Floors { get; }
        public int[] Elevations { get; }
        public HashSet<(int X, int Y)> Obstacles { get; } = [];
        public HashSet<(int X, int Y)> Doors { get; } = [];
        public Dictionary<(int X, int Y), string> SurfaceOverrides { get; } = [];
        public Dictionary<(int X, int Y), string> DecorPlacements { get; } = [];
        public MapPlaytestPoint? Encounter { get; private set; }

        public bool IsWalkable(MapPlaytestPoint point) => InBounds(point.X, point.Y)
            && Floors[Index(point.X, point.Y)] && !Obstacles.Contains((point.X, point.Y));

        public void AddCell(MapPlaytestCell? cell)
        {
            if (cell is null || !InBounds(cell.X, cell.Y))
                throw new DomainException("Une case se trouve en dehors de la carte.");
            if (cell.Elevation is < 0 or > RoomGrid.MaxElevation)
                throw new DomainException("La hauteur d’une case doit être comprise entre 0 et 3.");
            if (cell.Blocked && cell.Door)
                throw new DomainException("Une porte ne peut pas bloquer sa case.");

            var key = (cell.X, cell.Y);
            var index = Index(cell.X, cell.Y);
            if (Floors[index])
                throw new DomainException("Une même case ne peut pas être déclarée deux fois.");

            Floors[index] = true;
            Elevations[index] = cell.Elevation;
            if (cell.Blocked) Obstacles.Add(key);
            if (cell.Door) Doors.Add(key);
            AddVisuals(cell, key);

            if (cell.Encounter)
                PlaceEncounter(key);
        }

        private void AddVisuals(MapPlaytestCell cell, (int X, int Y) key)
        {
            if (cell.Surface is { } surface)
            {
                if (!MapPlaytestRoomFactory.Surfaces.Contains(surface))
                    throw new DomainException("Revêtement de sol non pris en charge.");
                SurfaceOverrides.Add(key, surface);
            }

            if (cell.Decor is { } decor)
            {
                if (!MapPlaytestRoomFactory.Decors.Contains(decor))
                    throw new DomainException("Décor de carte non pris en charge.");
                DecorPlacements.Add(key, decor);
            }
        }

        private void PlaceEncounter((int X, int Y) position)
        {
            if (Encounter is not null)
                throw new DomainException("L’Atelier accepte une seule rencontre par carte.");

            Encounter = new MapPlaytestPoint(position.X, position.Y);
        }

        private bool InBounds(int x, int y) => x >= 0 && x < _width && y >= 0 && y < _height;

        private int Index(int x, int y) => y * _width + x;
    }
}
