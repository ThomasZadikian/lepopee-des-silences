using Leds.GameEngine.Application.Progression;

internal static class SilentPrayerTexts
{
    internal const string Title="La prière silencieuse";
    internal const string Observe="C’est étrange… Je n’ai jamais vu une divinité représentée dans cette posture. Il y a également une inscription gravée au pied du socle.";
    internal const string Locked="Cette inscription est rédigée dans une langue ancienne. Il faudra revenir lorsque nous aurons trouvé un moyen de la déchiffrer.";
    internal const string Inscription="Ne viens pas à moi pour demander que le monde change. Assieds-toi, ferme les yeux et laisse tes pensées s’éteindre une à une. Lorsque tu n’auras plus rien à demander, lorsque tu n’attendras plus aucune réponse, peut-être entendras-tu enfin ce que le silence a à t’enseigner.";
    internal static readonly (string Key,string Name,string Text)[] Reactions=[
        ("mane","Hizumi","Au temple où j’ai grandi, nous apprenons à adresser nos prières aux divinités. Mais ici… il semblerait que l’on n’attende rien d’elles."),
        ("mina","Mina","Alors pourquoi prier ?"),
        ("mane","Hizumi","Peut-être pour apprendre à se connaître soi-même. C’est une conception de la prière qui m’est totalement étrangère."),
        ("thomas","Satyr","Il serait intéressant de savoir si cette croyance a disparu avant ou après l’apparition de l’Arbre. Malheureusement, cette inscription ne nous donne aucune indication.")
    ];
}

internal sealed partial class NativePrologueInventory
{
    internal const string SilentPrayerId="temple.silent-prayer";
    // The persistent exploration receipt is both the discovered-text flag and
    // the unique reward record. It needs no new quest or save format.
    internal bool SilentPrayerRead=>Experience.HasDiscovery(SilentPrayerId);
    internal bool TranslateSilentPrayer()=>!SilentPrayerRead&&!FernIntroComplete&&
        TryApplyContextualArt("thomas","read-ancient-text",()=>
        {
            // Fixed authored discovery: 1% at each ally's own current threshold.
            LastGains=Experience.DiscoverQuestPercentage(SilentPrayerId,1,Expedition);
            if(LastGains.Count!=Expedition.Length)throw new InvalidOperationException("Récompense de la prière incohérente.");
            LatestDiscovery=new(SilentPrayerTexts.Title,1,LastGains,SilentPrayerId);
            return true;
        });
}
