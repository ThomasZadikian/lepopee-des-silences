using System.Text.Json;

internal static class NativePrologueSave
{
    internal sealed record Snapshot(int Version, string Scene, string? Name, float X, float Y,
        bool Follow, int Phase, bool Observed = false, bool Open = false, bool Completed = false);
    internal const int Version = 1;
    const int MaxBytes = 8192;
    internal static string Path => Godot.ProjectSettings.GlobalizePath("user://prologue-v1.json");

    internal static bool Valid(Snapshot? snapshot) =>
        snapshot is { Version: Version, Name.Length: <= 30, Phase: >= 0 and <= 4 }
        && float.IsFinite(snapshot.X) && float.IsFinite(snapshot.Y)
        && (snapshot.Scene switch
        {
            "camp" => !snapshot.Observed && !snapshot.Open && !snapshot.Completed,
            "temple" => snapshot.Phase == 4 && (!snapshot.Open || snapshot.Observed)
                && (!snapshot.Completed || snapshot.Open),
            _ => false
        });

    internal static Snapshot? Read(string? path = null)
    {
        try
        {
            using var stream = File.OpenRead(path ?? Path);
            if (stream.Length is <= 0 or > MaxBytes) return null;
            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            var snapshot = JsonSerializer.Deserialize<Snapshot>(bytes);
            return Valid(snapshot) ? snapshot : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        { return null; }
    }

    internal static bool Write(Snapshot snapshot, string? path = null)
    {
        if (!Valid(snapshot)) return false;
        path ??= Path;
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, snapshot);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, path, overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    internal static bool IsVerification => Godot.OS.GetCmdlineUserArgs().Any(arg =>
        arg.EndsWith("-smoke", StringComparison.Ordinal) || arg is "--smoke" or "--capture" or "--temple-capture");

    internal static void Smoke()
    {
        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"infinite-way-save-{Guid.NewGuid():N}.json");
        try
        {
            var camp = new Snapshot(Version, "camp", "Thomas", 12, 34, true, 3);
            var temple = camp with { Scene = "temple", Phase = 4, Observed = true, Open = true };
            if (Read(path) is not null || !Write(camp, path) || Read(path) != camp
                || Write(temple with { Observed = false }, path) || Read(path) != camp
                || !Write(temple, path) || Read(path) != temple)
                throw new InvalidOperationException("Cycle de sauvegarde du prologue incorrect.");
            File.WriteAllText(path, "{\"Version\":99}");
            if (Read(path) is not null) throw new InvalidOperationException("Version de sauvegarde inconnue acceptée.");
            Godot.GD.Print("PROLOGUE_SAVE_OK");
        }
        finally { File.Delete(path); }
    }
}
