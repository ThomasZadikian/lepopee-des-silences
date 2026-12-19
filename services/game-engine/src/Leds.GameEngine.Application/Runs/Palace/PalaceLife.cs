using System.Text.Json;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Runs;
using MediatR;

namespace Leds.GameEngine.Application.Runs.Palace;

public sealed record PalaceChoice(string Id, string Label);
public sealed record PalaceOffer(string Id, string Title, PalaceChoice[] Choices);
public sealed record PalaceView(int Version, string Theme, string Name, int Intensity, string Notice,
    string Activity, string? Nuance, PalaceOffer[] Offers, string[] History, string[] Traces, string? NextStep = null);
public sealed record PalaceDefinition(string Id, string Name, int Weight, string Notice, string Hall,
    string Palier, string Thread, string Accept, string Callback, string Anomaly, string Scene, string[]? Exchange = null, string[]? LandingExchange = null);

public static class PalaceLife
{
    private const string Prefix = "palace.v2.";
    private static readonly PalaceDefinition[] Entries = ReadEntries();

    private static PalaceDefinition[] ReadEntries()
    {
        using var stream = typeof(PalaceLife).Assembly.GetManifestResourceStream("Palace.v2.json")
            ?? throw new InvalidOperationException("Missing Palace.v2.json");
        var entries = JsonSerializer.Deserialize<PalaceDefinition[]>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        if (entries.Length != 9 || entries.Any(e => e.Weight <= 0 || e.Exchange is not { Length: 2 } ||
                e.LandingExchange is not { Length: 2 } || e.Exchange.SequenceEqual(e.LandingExchange)) ||
            entries.Select(e => e.Id).Distinct().Count() != entries.Length)
            throw new InvalidOperationException("Invalid palace catalogue");
        return entries;
    }

    private static int Roll(string seed, string channel, int limit)
    {
        uint value = 2166136261;
        foreach (var c in $"palace.v2/{channel}/{seed}")
            value = unchecked((value ^ c) * 16777619);
        return (int)(value % (uint)limit);
    }

    public static (string Id, int Intensity) Select(string seed)
    {
        var draw = Roll(seed, "theme", Entries.Sum(e => e.Weight));
        foreach (var e in Entries)
            if ((draw -= e.Weight) < 0) return (e.Id, 1 + Roll(seed, "light", 4));
        throw new InvalidOperationException();
    }

    public static void Initialize(Run run, IReadOnlyCollection<string>? memories = null)
    {
        if (run.Mode != RunMode.Normal || run.CurrentRoom.CatalogBinding?.Key is not ("room.halldentree" or "room.palier")
            || run.MemoryFragments.Any(f => f.StartsWith(Prefix, StringComparison.Ordinal))) return;
        var (id, level) = Select(run.Seed);
        run.AddMemoryFragment($"{Prefix}{id}.{level}");
        if (memories?.Contains($"memory.{id}.1") == true) run.AddMemoryFragment("palace.witness");
    }

    public static PalaceView? Project(Run run, RunPartySnapshotDto? party = null)
    {
        var marker = run.MemoryFragments.FirstOrDefault(f => f.StartsWith(Prefix, StringComparison.Ordinal));
        var room = run.CurrentRoom.CatalogBinding?.Key;
        if (run.Mode != RunMode.Normal || marker is null || room is not ("room.halldentree" or "room.palier")) return null;
        var parts = marker.Split('.');
        if (parts.Length != 4 || !int.TryParse(parts[3], out var level) || level is < 1 or > 4) return null;
        var e = Entries.SingleOrDefault(x => x.Id == parts[2]);
        if (e is null) return null;
        var members = (party ?? RunPartySnapshotDto.FromDomain(run.PlayerSnapshot, run.PlayerState, run.OwnedRunItems))?.Members
            .Where(m => !m.IsDefeated && m.CurrentVitality > 0).ToArray() ?? [];
        bool thomas = members.Any(m => m.DisplayName.Equals("Thomas", StringComparison.OrdinalIgnoreCase));
        return Compose(e, level, room, run.CurrentRoom.CurrentNodeDepth, run.IsAtSafePoint,
            thomas, members.Length >= 4, Roll(run.Seed, "anomaly", 100) < 25,
            run.MemoryFragments.Where(f => f.StartsWith("palace.choice.", StringComparison.Ordinal))
                .Select(f => f["palace.choice.".Length..]).ToArray(), run.MemoryFragments.Contains("palace.witness"),
            run.MemoryFragments.Contains("palace.rest.mina"), run.MemoryFragments.Contains("palace.rest.sealed"),
            run.MemoryFragments.Contains("palace.butler"));
    }

    public static PalaceView Compose(PalaceDefinition e, int level, string room, int step, bool free,
        bool thomas, bool fullParty, bool anomaly, string[] facts, bool witness = false, bool mina = false, bool sealedAtFire = false, bool butler = false)
    {
        bool hall = room == "room.halldentree";
        bool Did(string key) => facts.Contains(key);
        bool Done(string key) => facts.Any(f => f.StartsWith(key + ".", StringComparison.Ordinal));
        var offers = new List<PalaceOffer>();
        void Offer(string key, string title, params PalaceChoice[] options)
        {
            if (free && !Done(key)) offers.Add(new(key, title, options));
        }
        bool flowers = e.Id == "deuil", party = e.Id == "fete";
        var traces = new List<string>();
        bool opened = Did("start.open") || Did("fire.open");
        if (Did("seat.leave") || Did("late.leave")) traces.Add("lily");
        if (butler && hall) traces.Add("butler");
        if (Did("anomaly.see") && !Done("vision")) traces.Add("anomaly");
        if (Did("anomaly.see") && !Done("vision"))
            Offer("vision", e.Anomaly, new("finish", "Revenir au Palais"), new("skip", "Passer la scène"));
        var exchange = hall ? "hallTalk" : "landingTalk";
        if (step > 0 && (hall ? e.Exchange : e.LandingExchange) is { Length: 2 })
            Offer(exchange, "Deux voix à proximité", new("listen", "Écouter la conversation"), new("pass", "Continuer"));
        if (Did(exchange + ".listen")) traces.Add("greet");
        if (opened) traces.Add("opened");
        if (hall && flowers && mina)
            Offer("fire", "Auprès des braises · Mina et Mané", new("listen", "Écouter"), new("pass", "Les laisser seules"));
        if (hall && party && thomas && sealedAtFire && Did("start.accept"))
            Offer("fire", "Au feu, Thomas reconnaît son écriture.", new("open", "Ouvrir le pli"), new("keep", "Garder le sceau intact"));
        if (hall && party)
            Offer("buffet", "La serveuse tend son plateau.", new("taste", "Goûter le gâteau"), new("pass", "Remercier la serveuse"));
        if (hall && (!party || thomas))
        {
            if (party)
                Offer("start", e.Thread, new("accept", e.Accept), new("open", "Lire le pli"), new("decline", "Refuser"));
            else if (flowers)
                Offer("start", e.Thread, new("accept", e.Accept), new("ask", "Interroger le domestique"), new("decline", "Passer"));
            else Offer("start", e.Thread, new("accept", e.Accept), new("decline", "Décliner"));
        }
        if (hall && party)
            Offer("music", "Le violoniste attend", new("waltz", "Demander une valse"), new("march", "Demander une marche funèbre"));
        if (flowers && Did("start.accept") && hall && step >= 1)
            Offer("seat", "Un fauteuil reste vide", new("leave", "Déposer les lys"), new("keep", "Garder le bouquet"));
        if (!hall && (Did("start.accept") || Did("start.open")))
        {
            if (flowers && !Did("seat.leave") && !Did("late.leave"))
                Offer("late", "Le registre des condoléances", new PalaceChoice("leave", "Déposer les lys"));
            else Offer("end", party && opened ? "Le registre contient une copie du pli ouvert." : e.Callback,
                new PalaceChoice("read", "Lire le registre"));
        }
        if (witness && !hall && step >= 1)
            Offer("witness", "Le témoin", new("remember", "Reconnaître la voix"), new("pass", "Poursuivre"));
        if (step >= 2 && anomaly && (!flowers || fullParty) && (!party || (thomas && Did("start.accept") && !opened)))
            Offer("anomaly", "Une présence inhabituelle", new("see", "Observer"), new("pass", "Passer"));
        string Describe(string f) => f switch
        {
            "landingTalk.listen" => string.Join("  /  ", e.LandingExchange ?? []),
            "hallTalk.listen" => string.Join("  /  ", e.Exchange ?? []),
            "hallTalk.pass" or "landingTalk.pass" => "La conversation se poursuit à voix basse.",
            "vision.skip" or "vision.finish" => "Les silhouettes reprennent leur mouvement.",
            "fire.listen" => "Mina · Laisse-moi refaire le bandage. — Mané · D’accord. Mais reste encore un peu après.",
            "fire.open" => "Thomas · C’est mon écriture. Je n’ai jamais envoyé cette lettre.",
            "fire.keep" => "Thomas glisse le pli encore scellé dans sa poche.",
            "fire.pass" => "Les voix se perdent dans le crépitement du feu.",
            "buffet.taste" => "La serveuse sourit. Le gâteau a le goût des amandes grillées.",
            "buffet.pass" => "La serveuse incline son plateau.",
            "witness.remember" => $"Cette voix vous rappelle une autre traversée. {e.Notice}",
            "witness.pass" => "La voix se perd dans le couloir.",
            "start.accept" => e.Accept, "start.decline" => "Vous avez décliné.",
            "start.ask" => "Le domestique désigne le fauteuil vide.",
            "start.open" => "Thomas a ouvert le pli.", "seat.keep" => "Vous gardez les lys.",
            "seat.leave" => "Un lys reste sur le fauteuil.", "late.leave" => "Les lys reposent sur le registre.",
            "end.read" when party && opened => "Vous reconnaissez le pli ouvert.",
            "end.read" => e.Callback, "music.waltz" => "La valse reprend.",
            "music.march" => "Les invités s’immobilisent.", "anomaly.see" => $"{e.Anomaly} — {e.Scene}.",
            "anomaly.pass" => "Vous avez poursuivi votre chemin.", _ => ""
        };
        // A projected reminder, not a second quest state. The accepted choice survives a reload.
        var nextStep = e.Id == "bienveillant" && Did("start.accept") && !Did("end.read")
            ? hall ? "Ruban confié. Poursuis jusqu’au Palier, puis rouvre L’Écho du Palais."
                : "Le ruban a servi à la reliure. Choisis « Lire le registre » pour conclure."
            : null;
        return new(2, e.Id, e.Name, level, e.Notice, hall ? e.Hall : e.Palier,
            hall && Did("music.march") ? "Contrarié" : null, offers.Any(o => o.Id == "vision") ? offers.Where(o => o.Id == "vision").ToArray() : offers.ToArray(),
            facts.Select(Describe).Where(t => t.Length > 0).ToArray(), traces.ToArray(), nextStep);
    }
}

public sealed record PalaceDecision(Guid RoomId, long ExpectedRevision, Guid RequestId, string OfferId, string ChoiceId);
public sealed record ResolvePalace(Guid RunId, Guid PlayerId, PalaceDecision Decision) : IRequest<RunDto>;

public sealed record PalaceMemoryIntegrationEvent(Guid RunId, Guid PlayerId, string Theme);

public sealed class ResolvePalaceHandler(IRunRepository runs, IOutboxWriter outbox) : IRequestHandler<ResolvePalace, RunDto>
{
    public async Task<RunDto> Handle(ResolvePalace request, CancellationToken token)
    {
        var run = await runs.GetByIdAsync(new RunId(request.RunId), token);
        if (run is null || run.PlayerId != request.PlayerId) throw new NotFoundException("Run", request.RunId);
        var d = request.Decision;
        var key = $"palace.req.{d.RequestId:N}.";
        var receipt = $"{key}{d.RoomId:N}.{d.ExpectedRevision}.{d.OfferId}.{d.ChoiceId}";
        if (run.MemoryFragments.Contains(receipt)) return RunDto.FromDomain(run);
        if (d.RequestId == Guid.Empty || run.MemoryFragments.Any(f => f.StartsWith(key, StringComparison.Ordinal))
            || d.ExpectedRevision != run.Revision || d.RoomId != run.CurrentRoomId.Value ||
            PalaceLife.Project(run)?.Offers.Any(o => o.Id == d.OfferId && o.Choices.Any(c => c.Id == d.ChoiceId)) != true)
            throw new ConflictException("Cette interaction n’est plus disponible. Actualisez la partie.");
        run.AddMemoryFragment($"palace.choice.{d.OfferId}.{d.ChoiceId}");
        run.AddMemoryFragment(receipt);
        var result = PalaceLife.Project(run)!;
        run.AppendJournalEntry(result.History.Last());
        if (d is { OfferId: "end", ChoiceId: "read" } && !run.MemoryFragments.Contains("palace.witness"))
            await outbox.WriteAsync(new PalaceMemoryIntegrationEvent(run.Id.Value, run.PlayerId,
                result.Theme), token);
        await runs.UpdateAsync(run, token);
        return RunDto.FromDomain(run);
    }
}
