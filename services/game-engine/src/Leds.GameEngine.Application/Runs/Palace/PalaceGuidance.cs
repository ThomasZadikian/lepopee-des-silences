namespace Leds.GameEngine.Application.Runs.Palace;

/// <summary>Player-facing guidance derived from offered actions and ordered, persisted choices.</summary>
internal static class PalaceGuidance
{
    internal static string? ExplainOffer(string id, string theme, bool spatial = false) => id switch
    {
        "start" when theme == "deuil" && spatial => "Si tu acceptes, tu pourras déposer les lys après avoir entendu une conversation dans le Hall, ou au Palier.",
        "start" when theme == "deuil" => "Si tu acceptes, tu pourras déposer les lys après la première étape du Hall, ou au Palier.",
        "start" when theme == "fete" => "Tu peux garder le pli scellé jusqu’au Palier ou le lire maintenant. Le registre t’attend dans les deux cas.",
        "start" => "Si tu acceptes, ce récit facultatif se poursuit au Palier, dans L’Écho.",
        "seat" => "Tu peux déposer les lys ici ou les garder jusqu’au Palier. Dans les deux cas, tu pourras conclure au registre.",
        "late" => "Dépose les lys pour accéder ensuite à la lecture du registre.",
        "end" => "Lis le registre pour conclure ce récit et laisser un souvenir, s’il est nouveau.",
        "witness" => "Cette voix fait écho à une traversée passée. Rien ne t’oblige à t’arrêter.",
        "fire" when theme == "fete" => "Thomas peut ouvrir le pli ou garder le sceau intact. Le récit se termine au registre du Palier.",
        "fire" => "C’est un échange facultatif au coin du feu. Tu reprends ensuite la même traversée.",
        "music" => "Le choix change l’ambiance du Hall, pas le parcours.",
        "buffet" => "C’est un moment facultatif. Goûter ne rend ni PV ni mana.",
        "hallTalk" or "landingTalk" => "Tu peux écouter ou poursuivre. Cet échange n’ouvre pas de quête.",
        "anomaly" => "Observer ouvre une courte vision. Tu pourras la regarder ou la passer.",
        "vision" => "Choisis « Revenir au Palais » ou « Passer la scène » pour reprendre la traversée.",
        _ => null
    };

    internal static string? Next(string theme, bool hall, string[] facts, IReadOnlyList<PalaceOffer> offers, bool spatial = false)
    {
        bool Did(string key) => facts.Contains(key);
        bool Available(string id) => offers.Any(offer => offer.Id == id);
        if (Did("anomaly.see") && !Did("vision.finish") && !Did("vision.skip"))
            return ExplainOffer("vision", theme);

        if ((!Did("start.accept") && !Did("start.open")) || Did("end.read"))
            return null;

        var needsFlowers = theme == "deuil" && !Did("seat.leave") && !Did("late.leave");
        if (!hall)
        {
            if (needsFlowers)
                return "Choisis « Déposer les lys », puis « Lire le registre » dans L’Écho pour conclure.";
            if (theme == "bienveillant")
                return "Le ruban a servi à la reliure. Choisis « Lire le registre » pour conclure.";
            return "Choisis « Lire le registre » dans L’Écho pour conclure le récit.";
        }

        if (theme == "bienveillant")
            return "Ruban confié. Poursuis jusqu’au Palier, puis rouvre L’Écho du Palais.";
        if (needsFlowers && Available("seat"))
            return "Tu peux choisir « Déposer les lys » ici ou les garder jusqu’au Palier. Le registre conclut le récit.";
        if (needsFlowers && !Did("seat.keep"))
            return spatial
                ? "Écoute une conversation dans le Hall, puis rouvre L’Écho pour déposer les lys. Tu peux aussi les déposer au Palier."
                : "Après la première étape du Hall, rouvre L’Écho pour déposer les lys. Tu peux aussi les déposer au Palier.";
        if (needsFlowers)
            return "Poursuis jusqu’au Palier, puis rouvre L’Écho pour déposer les lys et lire le registre.";
        if (theme == "fete" && Available("fire"))
            return "Auprès des braises, choisis si Thomas ouvre le pli ou le garde scellé. Tu pourras lire le registre au Palier.";
        return "Poursuis jusqu’au Palier, puis rouvre L’Écho et choisis « Lire le registre ».";
    }

    internal static string? After(string? choice, bool knownMemory) => choice switch
    {
        "start.decline" => "Tu as décliné le récit. Rien à faire ensuite : reprends ton chemin.",
        "start.ask" => "L’échange est terminé. Tu peux reprendre ton chemin.",
        "hallTalk.listen" or "hallTalk.pass" or "landingTalk.listen" or "landingTalk.pass" =>
            "L’échange est terminé. Tu peux reprendre ton chemin.",
        "fire.listen" or "fire.pass" => "L’échange au feu est terminé. Tu peux reprendre ton chemin.",
        "buffet.taste" or "buffet.pass" => "Le buffet est terminé pour cette traversée. Tu peux reprendre ton chemin.",
        "music.waltz" or "music.march" => "L’ambiance du Hall se met à jour. Aucun détour n’est nécessaire.",
        "anomaly.pass" => "Tu as laissé passer l’anomalie. Poursuis ton chemin.",
        "vision.finish" or "vision.skip" => "La vision est close. Tu peux reprendre ton chemin.",
        "end.read" => knownMemory
            ? "Récit terminé. Le Palais connaît déjà ce souvenir ; tu peux reprendre ton chemin."
            : "Récit terminé. Ce souvenir pourra réapparaître dans une autre traversée du même état.",
        "witness.remember" or "witness.pass" => "L’échange avec le témoin est terminé. Tu peux reprendre ton chemin.",
        _ => null
    };
}
