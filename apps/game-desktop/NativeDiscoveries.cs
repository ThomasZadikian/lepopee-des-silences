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
        return entries;
    }
}
