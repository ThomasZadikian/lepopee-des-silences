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
    internal static SpatialHallProfile Load()
    {
        using var resource = typeof(SpatialHallProfile).Assembly.GetManifestResourceStream("InfiniteWay.HallSpatial.v1")
            ?? throw new InvalidOperationException("The Hall spatial profile was not built into Game Engine.");
        using var document = JsonDocument.Parse(resource);
        var root = document.RootElement;
        if (root.GetProperty("schemaVersion").GetInt32() != 1)
            throw new InvalidDataException("Unsupported Hall spatial profile schema.");

        var key = root.GetProperty("key").GetString();
        var revision = root.GetProperty("geometryRevision").GetInt32();
        var size = root.GetProperty("cellSize").GetDouble();
        var origin = root.GetProperty("origin").EnumerateArray().Select(value => value.GetDouble()).ToArray();
        if (string.IsNullOrWhiteSpace(key) || revision < 1 || size is <= 0 or > 10 || !double.IsFinite(size)
            || origin.Length != 2 || origin.Any(value => !double.IsFinite(value)))
            throw new InvalidDataException("Invalid Hall spatial geometry metadata.");

        var grid = ReadMask(root.GetProperty("width").GetInt32(), root.GetProperty("height").GetInt32(),
            root.GetProperty("rows"));
        var entry = ReadCell(root.GetProperty("entry"));
        var anchors = new Dictionary<string, SpatialCell>(StringComparer.Ordinal);
        foreach (var item in root.GetProperty("anchors").EnumerateObject())
        {
            if (!anchors.TryAdd(item.Name, ReadCell(item.Value)))
                throw new InvalidDataException("Duplicate Hall spatial anchor.");
        }

        if (!grid.IsWalkable(entry) || anchors.Count == 0 || anchors.Values.Any(anchor => !grid.IsWalkable(anchor)))
            throw new InvalidDataException("The Hall must start on its walkable surface and expose valid anchors.");
        return new(key, revision, size, origin[0], origin[1], entry,
            new ReadOnlyDictionary<string, SpatialCell>(anchors), grid);
    }

    private static SpatialNavigationGrid ReadMask(int width, int height, JsonElement rows)
    {
        if (width is < 1 or > SpatialNavigationGrid.MaximumDimension
            || height is < 1 or > SpatialNavigationGrid.MaximumDimension || rows.GetArrayLength() != height)
            throw new InvalidDataException("Invalid Hall spatial mask dimensions.");

        var blocked = new List<SpatialCell>();
        var row = 0;
        foreach (var line in rows.EnumerateArray())
        {
            var cells = line.GetString();
            if (cells is null || cells.Length != width)
                throw new InvalidDataException("Invalid Hall spatial mask row.");
            for (var column = 0; column < width; column++)
            {
                if (cells[column] == '#')
                    blocked.Add(new(column, row));
                else if (cells[column] != '.')
                    throw new InvalidDataException("Unexpected Hall spatial mask symbol.");
            }
            row++;
        }
        return new SpatialNavigationGrid(width, height, blocked);
    }

    private static SpatialCell ReadCell(JsonElement element)
    {
        if (element.GetArrayLength() != 2)
            throw new InvalidDataException("Invalid Hall spatial cell.");
        return new(element[0].GetInt32(), element[1].GetInt32());
    }
}
