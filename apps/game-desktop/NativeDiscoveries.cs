// Journal read model: entries come from actual, persisted narrative state.
internal static class NativeDiscoveries
{
    internal sealed record Entry(string Key,string Title,string Location,string ClueHeading,string Clue,
        string ObservedHeading,string ResultHeading,string? Result,string? Illustration)
    {
        internal bool Resolved=>Result is not null;
    }

    internal static IReadOnlyList<Entry> Read(NativePrologueInventory inventory)
    {
        var entries=new List<Entry>();
        if(inventory.PriestessInscriptionRead)
            entries.Add(new("temple.priestess","La prière de la prêtresse","Vestibule du temple",
                "INSCRIPTION DE LA STÈLE",TempleScene.PriestessInscription,"STÈLE LUE","BÉNÉDICTION REÇUE",
                inventory.PriestessReceived?TempleScene.PriestessReward:null,
                "res://assets/temple/atrium/relief.webp"));
        if(inventory.Collected(NativePrologueInventory.PencilSite))
            entries.Add(new("temple.alex-pencil","Le crayon oublié","Vestibule du temple",
                "OBJET TROUVÉ","Un crayon de bois usé, près du matériel de fouilles.","CRAYON RETROUVÉ","CRAYON RENDU",
                inventory.AlexPencilReturned?"Basile a reconnu le crayon de son ami Alex. Il nous a offert deux herbes médicinales et une pierre gravée rouge.":null,
                "res://assets/temple/atrium/crayon-alex.webp"));
        for(int i=0;i<inventory.LibraryBooksRead;i++)
            entries.Add(new("temple.library."+ (i+1),$"Le monde d’autrefois — Livre {i+1}","Bibliothèque du temple",
                "TÉMOIGNAGE TRADUIT",TempleLibraryTexts.Books[i],"DÉCHIFFRÉ","",null,
                i==1?"res://assets/temple/annexes/bibliotheque/estrim.webp":null));
        if(inventory.Experience.HasDiscovery(NativePrologueInventory.PaintingObservationId))
            entries.Add(new(NativePrologueInventory.PaintingObservationId,"Le tableau de la falaise","Galerie du temple",
                "OBSERVATION","Ce tableau semble représenter un temple assez ancien qui trône en haut d’une falaise.",
                "CONSIGNÉE","",null,"res://assets/temple/gallery/temple-falaise.webp"));
        if(inventory.SilentPrayerRead)
            entries.Add(new(NativePrologueInventory.SilentPrayerId,SilentPrayerTexts.Title,"Salle de prière des prêtresses",
                "INSCRIPTION DÉCHIFFRÉE",SilentPrayerTexts.Inscription,"DÉCHIFFRÉE","",null,null));
        if(inventory.LensNoteObserved||inventory.LensRockObserved)
            entries.Add(new("temple.lentilles-passage","Le passage scellé","Chambre des lentilles",
                inventory.LensNoteTranslated?"TRADUCTION DU PARCHEMIN":"INDICE",
                inventory.LensNoteTranslated?"Les fouilleurs ont entendu des murmures. Même Basile a refusé de descendre. Ils ont condamné l’issue avec un rocher.":
                    inventory.LensNoteObserved?"Une fiche a été laissée sur l’atelier ; elle est rédigée dans une langue inconnue.":"Un bloc de pierre obstrue l’escalier vers les souterrains.",
                inventory.LensNoteTranslated?"PARCHEMIN DÉCHIFFRÉ":"PASSAGE OBSERVÉ","PASSAGE DÉGAGÉ",
                inventory.LensRockMoved?"Mina a déplacé le rocher. L’escalier est de nouveau accessible.":null,
                "res://assets/temple/lentilles/parchemin-fouilles.webp"));
        if(inventory.Grotto.RunesObserved||inventory.Grotto.PlantTriggered)
            entries.Add(new("temple.grotte-salamandre","Les signes de la grotte","Grotte souterraine",
                inventory.Grotto.RunesAnalyzed?"INSCRIPTION DÉCHIFFRÉE":"INDICE",
                inventory.Grotto.RunesAnalyzed?"Le bleu ferme la voie, le rouge ouvre les yeux.":
                    inventory.Grotto.RunesObserved?"Quatre runes sont tracées sur la paroi.":"Une plante rougeoyante a libéré une salamandre.",
                inventory.Grotto.RunesAnalyzed?"RUNES COMPRISES":"INDICE REMARQUÉ","RENCONTRE SURMONTÉE",
                inventory.Grotto.AftermathComplete?"L’œil a transformé la salamandre. Après notre victoire, il s’est approché, puis a disparu. La porte s’est ouverte.":null,
                "res://assets/temple/grotte/vegetation-rouge.webp"));
        if(inventory.FernRuneObserved)
            entries.Add(new("temple.faille-gravure","La gravure sous les racines","Faille des fougères",
                "OBSERVATION DE SATYR","Certains symboles sont familiers à Satyr, mais leur association lui est inconnue.",
                "CONSIGNÉE","",null,null));
        if(inventory.FernPlantObserved)
            entries.Add(new("temple.faille-plante","Une plante familière","Faille des fougères",
                "OBSERVATION DE MINA","Mina a l’impression d’avoir déjà vu cette plante en rêve, sans comprendre pourquoi.",
                "CONSIGNÉE","",null,null));
        return entries;
    }
}
