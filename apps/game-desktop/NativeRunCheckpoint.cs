using System.Text.Json;
using System.Text.Json.Serialization;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Infrastructure.Persistence.Entities;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;

/// <summary>Versioned, offline representation of one traversal. Does not read the web account or database.</summary>
internal static class NativeRunCheckpoint
{
    const int CurrentVersion=1;
    const int MaxBytes=16*1024*1024;
    sealed record Envelope(int Version, RunEntity Run);
    static readonly JsonSerializerOptions Options=new(){
        MaxDepth=96,
        ReferenceHandler=ReferenceHandler.IgnoreCycles,
    };

    internal static byte[] Encode(Run run)
    {
        ArgumentNullException.ThrowIfNull(run);
        if(run.ActiveCombatId.HasValue && run.ActiveTacticalCombat is null)
            throw new InvalidOperationException("Ne pas enregistrer un combat non chargé.");
        var payload=JsonSerializer.SerializeToUtf8Bytes(new Envelope(CurrentVersion,RunPersistenceMapper.ToEntity(run)), Options);
        if(payload.Length>MaxBytes)throw new InvalidDataException("Sauvegarde trop volumineuse.");
        return payload;
    }

    internal static Run Decode(ReadOnlySpan<byte> payload)
    {
        if(payload.Length==0||payload.Length>MaxBytes)throw new InvalidDataException("Taille de sauvegarde invalide.");
        Envelope? envelope;
        try{envelope=JsonSerializer.Deserialize<Envelope>(payload, Options);}
        catch(JsonException error){throw new InvalidDataException("Sauvegarde illisible.",error);}
        if(envelope is not {Version:CurrentVersion,Run:not null})
            throw new InvalidDataException("Version de sauvegarde non prise en charge.");
        if(envelope.Run.ActiveCombatId.HasValue && envelope.Run.ActiveCombat?.Id!=envelope.Run.ActiveCombatId)
            throw new InvalidDataException("Combat de la traversée incomplet.");
        // Old playable campaign checkpoints used a neutral preview matrix. Upgrade
        // their rules without rewriting any combatant, inventory, XP or action IDs.
        if(envelope.Run.EmotionalAffinityMatrixVersion is "preview-clearing-neutral" or "preview-prologue-neutral"
            or "preview-reference-neutral" or "developer-combat-training-neutral-v1")
        {
            envelope.Run.EmotionalAffinityMatrixVersion=ElementalCombatRules.Version;
            envelope.Run.EmotionalAffinityMatrixJson=JsonSerializer.Serialize(ElementalCombatRules.Matrix.Rules);
        }
        return RunPersistenceMapper.ToDomain(envelope.Run);
    }

    internal static void Save(string file,Run run)
    {
        var bytes=Encode(run);
        var target=Path.GetFullPath(file);
        var dir=Path.GetDirectoryName(target)??throw new InvalidOperationException("Dossier de sauvegarde absent.");
        var staging=Path.Combine(dir,$".iw-{Guid.NewGuid():N}.tmp");
        try{
            using(var output=new FileStream(staging,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {output.Write(bytes);output.Flush(flushToDisk:true);}
            File.Move(staging,target,overwrite:true);
        }finally{
            if(File.Exists(staging))File.Delete(staging);
        }
    }

    internal static Run Read(string file)
    {
        using var source=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(source.Length<=0||source.Length>MaxBytes)throw new InvalidDataException("Taille de sauvegarde invalide.");
        var raw=new byte[source.Length];source.ReadExactly(raw);return Decode(raw);
    }
}
