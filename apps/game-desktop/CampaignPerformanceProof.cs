using Godot;

// Deterministic allocation comparison on identical data. This is not a GPU
// or framerate benchmark; it verifies a concrete managed-allocation reduction.
internal static class CampaignPerformanceProof
{
    internal static long Measure<T>(Func<T> action,int iterations=2000)
    {
        for(int i=0;i<32;i++)GC.KeepAlive(action());
        long before=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<iterations;i++)GC.KeepAlive(action());
        return GC.GetAllocatedBytesForCurrentThread()-before;
    }

    internal static void VerifyQuests()
    {
        var entries=CampaignQuestCatalog.All.Where(d=>d.Trackable)
            .Select(d=>d.Project(QuestState.InProgress,"Objectif",[])).Prepend(
                CampaignQuestCatalog.Require(CampaignQuestCatalog.Hizumi).Project(QuestState.InProgress,"Chercher",[],EntryId:QuestTracking.Main)).ToArray();
        var state=new QuestTracking();state.Synchronize(entries);state.Select("calf",entries);state.Select("pump",entries);
        string PreviousActive()=>entries.Any(q=>q.Id==state.Active&&q.Open&&state.IsFollowed(q.Id))?state.Active:QuestTracking.Main;
        QuestEntry[] Previous()=>entries.Where(q=>q.Open&&state.IsFollowed(q.Id))
            .OrderBy(q=>q.Kind==QuestKind.Main?0:q.Id==PreviousActive()?1:2).ToArray();
        var expected=Previous();
        if(!state.Visible(entries).SequenceEqual(expected))throw new InvalidOperationException("Ordre de suivi des quêtes modifié.");
        long before=Measure(Previous),after=Measure(()=>state.Visible(entries));
        if(after>=before)throw new InvalidOperationException("Aucune réduction des allocations du registre.");
        GD.Print($"CAMPAIGN_LOOKUP_ALLOCATIONS_OK : 2000 projections, {before} → {after} octets.");
        if(MapContentContract.PositiveSize(new(float.NaN,1))||MapContentContract.PositiveSize(Vector2.Zero)||
            MapContentContract.ValidLayer(-1,16)||MapContentContract.ValidLayer(16,16))
            throw new InvalidOperationException("Contrat cartographique invalide.");
        try{MapContentContract.RequireIds(["entry","entry"],"fixture");throw new Exception("Carte avec doublon acceptée.");}
        catch(InvalidDataException){}
        GD.Print("CAMPAIGN_MAP_CONTRACT_OK");
    }

    internal static void VerifyRegionLookup(NoOoluthTerrain terrain)
    {
        foreach(var region in terrain.Regions)
            if(!ReferenceEquals(region,terrain.FindBusinessRegion(region.RegionId)))
                throw new InvalidOperationException("Région indexée différente.");
        string id=terrain.Regions[0].RegionId;
        NoOoluthTerrain.Sector? Previous()=>terrain.Regions.ToArray().FirstOrDefault(r=>r.RegionId==id);
        long before=Measure(Previous),after=Measure(()=>terrain.FindBusinessRegion(id));
        if(after>=before||terrain.FindBusinessRegion("unknown")!=null)
            throw new InvalidOperationException("Recherche de région incorrecte ou allocation non réduite.");
        GD.Print($"NOOOLUTH_REGION_LOOKUP_OK : 2000 recherches, {before} → {after} octets.");
    }
}
