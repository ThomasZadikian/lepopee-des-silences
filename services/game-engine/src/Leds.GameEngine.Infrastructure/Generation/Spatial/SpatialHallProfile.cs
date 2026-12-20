using System.Collections.ObjectModel;
using System.Text.Json;
using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.Infrastructure.Generation.Spatial;

/// <summary>The Hall mask installed with both the client and Game Engine. Runtime door masks
/// are not part of this first profile and do not alter its immutable base revision.</summary>
internal sealed record SpatialHallProfile(
    string Key, int GeometryRevision, double CellSize, double OriginX, double OriginZ,
    SpatialCell Entry, IReadOnlyDictionary<string, SpatialCell> Anchors, SpatialNavigationGrid Grid)
{
    public double WorldScale { get; init; } = 1;
    internal static SpatialHallProfile Load() => Load("InfiniteWay.HallSpatial.v1", "hall.spatial.1");

    internal static SpatialHallProfile Load(string resourceName, string expectedKey)
    {
        using var resource = typeof(SpatialHallProfile).Assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException("The spatial profile was not built into Game Engine.");
        using var document = JsonDocument.Parse(resource);
        var root = document.RootElement;
        if (root.GetProperty("schemaVersion").GetInt32() != 1)
            throw new InvalidDataException("Unsupported room spatial profile schema.");

        var key = root.GetProperty("key").GetString();
        var revision = root.GetProperty("geometryRevision").GetInt32();
        var size = root.GetProperty("cellSize").GetDouble();
        var origin = root.GetProperty("origin").EnumerateArray().Select(value => value.GetDouble()).ToArray();
        if (key is null || key != expectedKey || revision < 1 || size is <= 0 or > 10 || !double.IsFinite(size)
            || origin.Length != 2 || origin.Any(value => !double.IsFinite(value)))
            throw new InvalidDataException("Invalid room spatial geometry metadata.");

        var grid = ReadMask(root.GetProperty("width").GetInt32(), root.GetProperty("height").GetInt32(),
            root.GetProperty("rows"));
        var entry = ReadCell(root.GetProperty("entry"));
        var anchors = new Dictionary<string, SpatialCell>(StringComparer.Ordinal);
        foreach (var item in root.GetProperty("anchors").EnumerateObject())
        {
            if (!anchors.TryAdd(item.Name, ReadCell(item.Value)))
                throw new InvalidDataException("Duplicate room spatial anchor.");
        }

        if (!grid.IsWalkable(entry) || anchors.Count == 0 || anchors.Values.Any(anchor => !grid.IsWalkable(anchor)))
            throw new InvalidDataException("The room must start on its walkable surface and expose valid anchors.");
        var scale = root.GetProperty("worldScale").GetDouble();
        if (!double.IsFinite(scale) || scale is < .5 or > 3)
            throw new InvalidDataException("Invalid exploration scale.");
        return new(key, revision, size, origin[0], origin[1], entry,
            new ReadOnlyDictionary<string, SpatialCell>(anchors), grid) { WorldScale = scale };
    }

    private static SpatialNavigationGrid ReadMask(int width, int height, JsonElement rows)
    {
        if (width is < 1 or > SpatialNavigationGrid.MaximumDimension
            || height is < 1 or > SpatialNavigationGrid.MaximumDimension || rows.GetArrayLength() != height)
            throw new InvalidDataException("Invalid room spatial mask dimensions.");

        var blocked = new List<SpatialCell>();
        var row = 0;
        foreach (var line in rows.EnumerateArray())
        {
            var cells = line.GetString();
            if (cells is null || cells.Length != width)
                throw new InvalidDataException("Invalid room spatial mask row.");
            for (var column = 0; column < width; column++)
            {
                if (cells[column] == '#')
                    blocked.Add(new(column, row));
                else if (cells[column] != '.')
                    throw new InvalidDataException("Unexpected room spatial mask symbol.");
            }
            row++;
        }
        return new SpatialNavigationGrid(width, height, blocked);
    }

    private static SpatialCell ReadCell(JsonElement element)
    {
        if (element.GetArrayLength() != 2)
            throw new InvalidDataException("Invalid room spatial cell.");
        return new(element[0].GetInt32(), element[1].GetInt32());
    }
}
