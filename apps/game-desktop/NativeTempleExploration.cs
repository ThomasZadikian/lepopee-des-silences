using Leds.Catalog.Domain.Items;

internal sealed partial class NativePrologueInventory
{
    internal const string TempleExplorationQuest="temple-exploration";
    // The Faille and its corridor are beyond the temple. The one-way passage
    // must not be required for a reward that depends on revisiting its annexes.
    internal static readonly string[] TempleRoomKeys=["temple","gallery","lentilles","folie","grotte",..TempleAnnexLinks.All.Select(l=>l.Key)];
    readonly HashSet<string> templeRooms=new(StringComparer.Ordinal);
    internal int TempleRoomsVisited=>templeRooms.Count;
    internal bool TempleExplorationComplete=>TempleRoomsVisited==TempleRoomKeys.Length;
    string[]? ExportTempleRooms()=>templeRooms.Count==0?null:templeRooms.Order(StringComparer.Ordinal).ToArray();
    internal bool VisitTempleRoom(string room)
    {
        if(FernIntroComplete||!TempleRoomKeys.Contains(room,StringComparer.Ordinal)||!templeRooms.Add(room))return false;
        if(TempleRoomsVisited==1){Quests.Discover(TempleExplorationQuest);Quests.FollowCounter(TempleExplorationQuest);}
        if(TempleExplorationComplete)
        {
            // Four freely equippable instances, reward-only and prior to the
            // No’Ooluth kit. XP is individually calculated and receipt guarded.
            if(!ArtsIntroduced)throw new InvalidOperationException("Le temple ne peut pas être intégralement découvert avant les Arts.");
            LastGains=Experience.DiscoverQuestPercentage(TempleExplorationQuest,10,Expedition);
            if(LastGains.Count!=Expedition.Length)throw new InvalidOperationException("Récompense du temple incohérente.");
            foreach(var _ in Expedition)forestGear.Add(new(Guid.NewGuid(),NoOoluthEquipment.SeasonedCape));
            LatestDiscovery=new("Explorer le temple",10,LastGains,TempleExplorationQuest);
        }
        return true;
    }
    static bool ValidTempleExploration(Snapshot snapshot)
    {
        var rooms=snapshot.TempleRooms??[];
        if(rooms.Distinct(StringComparer.Ordinal).Count()!=rooms.Length||rooms.Any(room=>!TempleRoomKeys.Contains(room,StringComparer.Ordinal)))return false;
        bool done=rooms.Length==TempleRoomKeys.Length;
        int capes=(snapshot.ForestEquipment??[]).Count(g=>g?.DefinitionKey==NoOoluthEquipment.SeasonedCape);
        bool receipt=(snapshot.Experience?.Receipts??[]).Contains("find/"+TempleExplorationQuest,StringComparer.Ordinal);
        return done==receipt&&capes==(done?4:0)&&(!done||snapshot.ArtsIntroduced);
    }
}
