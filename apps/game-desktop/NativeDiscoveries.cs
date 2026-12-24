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
        return entries;
    }
}
