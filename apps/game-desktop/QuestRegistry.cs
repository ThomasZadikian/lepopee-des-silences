using Godot;

internal enum QuestState { InProgress, Waiting, Ready, Complete, Missed }
internal enum QuestKind { Main, Secondary, Expedition, Hunt, Mystery, Tertiary }

// Optional, authoritative count projected by the existing counter goal.
internal sealed record QuestProgress(int Current,int Target,string Description)
{
    internal string Text=>$"{Current}/{Target}";
}
internal sealed record QuestEntry(string Id,string Title,QuestKind Kind,QuestState State,
    string Context,string Objective,string[] Completed,string? Condition=null,string? Reward=null,
    Vector2? Destination=null,string? Place=null,string? DefinitionId=null,QuestProgress? Progress=null)
{
    internal bool Open=>State is QuestState.InProgress or QuestState.Waiting or QuestState.Ready;
    internal string Status=>State switch
    {
        QuestState.Waiting=>"En attente",QuestState.Ready=>"À rendre",QuestState.Complete=>"Terminée",
        QuestState.Missed=>"Clôturée",_=>"En cours"
    };
    internal string Category=>Kind switch
    {
        QuestKind.Main=>"Histoire principale",QuestKind.Expedition=>"Expéditions",
        QuestKind.Hunt=>"Chasses",QuestKind.Mystery=>"Mystères",QuestKind.Tertiary=>"Quêtes tertiaires",_=>"Quêtes secondaires"
    };
}

// Presentation-only, journey-scoped receipt queue. The projected states
// remain the authority: loading an existing journey establishes its baseline,
// subsequent first acceptance and completion generate exactly one notice.
internal sealed class QuestNoticeQueue(bool announceInitial=false)
{
    internal const double DisplayDuration=5.5;
    internal const int VisibleLimit=3;
    internal sealed record Notice(string Id,string Title,bool Completed,bool Acquisition=false,bool Information=false);
    internal void Acquire(string title)=>pending.Enqueue(new("",title,false,Acquisition:true));
    internal void Inform(string title)=>pending.Enqueue(new("",title,false,Information:true));
    internal readonly record struct VisibleNotice(Notice Notice,double Remaining);
    readonly HashSet<string> accepted=new(StringComparer.Ordinal);
    readonly HashSet<string> completed=new(StringComparer.Ordinal);
    readonly Queue<Notice> pending=new();
    bool initialized;
    readonly List<VisibleNotice> visibleNotices=[];
    // Oldest to newest; each card owns its lifetime independently.
    internal IReadOnlyList<VisibleNotice> VisibleNotices=>visibleNotices;
    internal int PendingCount=>pending.Count;

    internal void Observe(IReadOnlyList<QuestEntry> entries)
    {
        bool announce=initialized||announceInitial;
        // Handle closures before new chapters. Main and history entries use
        // the same definition identity, not the reused display ID "main".
        foreach(var entry in entries.Where(q=>q.State==QuestState.Complete))
        {
            string id=entry.DefinitionId??entry.Id;
            accepted.Add(id);
            if(completed.Add(id)&&initialized)pending.Enqueue(new(id,entry.Title,true));
        }
        foreach(var entry in entries.Where(q=>q.Open))
        {
            string id=entry.DefinitionId??entry.Id;
            if(accepted.Add(id)&&announce)pending.Enqueue(new(id,entry.Title,false));
        }
        initialized=true;
    }

    // Only spend time when cards are actually visible. The queue is FIFO
    // and never evicts a card to make room for a recent event. After any
    // unusually long frame, newly promoted cards still start at full duration.
    internal bool Tick(double delta,bool visible)
    {
        if(!visible)return false;
        bool changed=false;
        for(int i=visibleNotices.Count-1;i>=0;i--)
        {
            var card=visibleNotices[i];
            double remaining=card.Remaining-Math.Max(0,delta);
            if(remaining<=0){visibleNotices.RemoveAt(i);changed=true;}
            else visibleNotices[i]=card with {Remaining=remaining};
        }
        while(visibleNotices.Count<VisibleLimit&&pending.TryDequeue(out var next))
        {
            visibleNotices.Add(new(next,DisplayDuration));changed=true;
        }
        return changed;
    }
}

// The register is a presentation of existing authored progression, never a
// second authority for rewards, encounter resolution or access to a passage.
internal sealed class QuestTracking
{
    internal const string Main="main";
    // Seen is optional for saves made before unlimited automatic tracking.
    // Known remains the narrative discovery flag (not a HUD preference).
    internal sealed record Snapshot(string[] Followed,string Active,bool Collapsed,string[] Known,string[]? Seen=null);
    internal static readonly string[] Ids=CampaignQuestCatalog.TrackableIds;
    static readonly HashSet<string> allowed=Ids.Where(id=>id!=Main).ToHashSet(StringComparer.Ordinal);
    readonly List<string> followed=[];
    readonly HashSet<string> known=new(StringComparer.Ordinal);
    readonly HashSet<string> seen=new(StringComparer.Ordinal);
    internal string Active{get;private set;}=Main;
    internal bool Collapsed{get;private set;}
    internal int Revision{get;private set;}
    internal bool Knows(string id)=>known.Contains(id);
    internal bool Discover(string id)
    {
        if(!allowed.Contains(id))return false;
        bool discovered=known.Add(id);FollowCounter(id);return discovered;
    }
    internal bool IsFollowed(string id)=>id==Main||followed.Contains(id);
    // Auto-follow only the first time a quest is discovered/projected. A
    // manually unfollowed quest is remembered even across scene changes.
    internal void FollowCounter(string id)
    {
        if(!allowed.Contains(id)||!seen.Add(id))return;
        if(!followed.Contains(id))followed.Add(id);
        Revision++;
    }
    internal void Synchronize(IReadOnlyList<QuestEntry> entries)
    {
        foreach(var q in entries)
            if(q.Open)FollowCounter(q.Id);
    }

    internal QuestEntry[] Visible(IReadOnlyList<QuestEntry> entries)
    {
        string active=EffectiveActive(entries);
        // Three priority buckets with stable ordering, no repeated query of
        // EffectiveActive inside a per-row sorting key.
        List<QuestEntry> result=new(followed.Count+1);
        int mains=0,priority=0;
        foreach(var q in entries)
        {
            if(!q.Open||!IsFollowed(q.Id))continue;
            if(q.Kind==QuestKind.Main){result.Insert(mains++,q);priority++;}
            else if(q.Id==active)result.Insert(priority++,q);
            else result.Add(q);
        }
        return result.ToArray();
    }
    internal string EffectiveActive(IReadOnlyList<QuestEntry> entries)
    {
        if(IsFollowed(Active))
            foreach(var q in entries)
                if(q.Id==Active&&q.Open)return Active;
        return Main;
    }
    internal void Select(string id,IReadOnlyList<QuestEntry> entries)
    {
        if(!entries.Any(q=>q.Id==id&&q.Open))return;
        if(id!=Main&&!allowed.Contains(id))return;
        if(id!=Main)
        {
            seen.Add(id);
            if(!followed.Contains(id))followed.Add(id);
        }
        Active=id;Collapsed=false;Revision++;
    }
    internal void Unfollow(string id)
    {
        if(!allowed.Contains(id))return;
        seen.Add(id);followed.Remove(id);if(Active==id)Active=Main;Revision++;
    }
    internal void ToggleCollapsed(){Collapsed=!Collapsed;Revision++;}
    internal Snapshot? Export()=>followed.Count==0&&Active==Main&&!Collapsed&&known.Count==0&&seen.Count==0?null:
        new(followed.ToArray(),Active,Collapsed,known.Order(StringComparer.Ordinal).ToArray(),seen.Order(StringComparer.Ordinal).ToArray());
    // Retired IDs remain readable only to migrate existing saves.
    const string retired=NativePrologueInventory.TempleSecretsQuest;
    static bool ValidIds(string[]? ids)=>ids!=null&&ids.Length<=allowed.Count+1&&
        ids.Distinct(StringComparer.Ordinal).Count()==ids.Length&&ids.All(id=>id==retired||allowed.Contains(id));
    static Snapshot? RemoveRetired(Snapshot? s)
    {
        if(s==null)return null;
        if(!s.Followed.Contains(retired)&&!s.Known.Contains(retired)&&
            !(s.Seen?.Contains(retired)??false)&&s.Active!=retired)return s;
        var normalized=s with {
            Followed=s.Followed.Where(id=>id!=retired).ToArray(),
            Known=s.Known.Where(id=>id!=retired).ToArray(),
            Seen=s.Seen?.Where(id=>id!=retired).ToArray(),
            Active=s.Active==retired?Main:s.Active
        };
        return normalized.Followed.Length==0&&normalized.Active==Main&&!normalized.Collapsed&&
            normalized.Known.Length==0&&(normalized.Seen?.Length??0)==0?null:normalized;
    }
    internal static bool Valid(Snapshot? s)=>s==null||ValidIds(s.Followed)&&ValidIds(s.Known)&&
        (s.Seen==null||ValidIds(s.Seen)&&s.Followed.All(id=>s.Seen.Contains(id,StringComparer.Ordinal)))&&
        (s.Active==Main||s.Followed.Contains(s.Active,StringComparer.Ordinal));
    internal static QuestTracking Restore(Snapshot? s)
    {
        if(!Valid(s))throw new InvalidDataException("Suivi des quêtes invalide.");
        var result=new QuestTracking();s=RemoveRetired(s);if(s==null)return result;
        result.followed.AddRange(s.Followed);result.known.UnionWith(s.Known);
        // Old saves had a two-secondary cap; active/followed selections are
        // retained and open quests not yet represented are enrolled on read.
        result.seen.UnionWith(s.Seen??s.Followed);
        result.Active=s.Active;result.Collapsed=s.Collapsed;return result;
    }
    internal static bool Equivalent(Snapshot? a,Snapshot? b)
    {
        a=RemoveRetired(a);b=RemoveRetired(b);
        return a==null||b==null?a==null&&b==null:
            a.Active==b.Active&&a.Collapsed==b.Collapsed&&a.Followed.SequenceEqual(b.Followed)&&a.Known.SequenceEqual(b.Known)&&
            (a.Seen??a.Followed).ToHashSet(StringComparer.Ordinal).SetEquals(b.Seen??b.Followed);
    }

}

internal static class QuestRegistry
{
    static string[] TeamObjectives=>CampaignQuestCatalog.TeamObjectives;
    internal static string ExpeditionTitle=>CampaignQuestCatalog.Require(NativePrologueInventory.ExpeditionStoryQuest).Title;
    internal static string DepthsTitle=>CampaignQuestCatalog.Require(NativePrologueInventory.DepthsStoryQuest).Title;
    static QuestDefinition Definition(string id)=>CampaignQuestCatalog.Require(id);
    static QuestState State(bool done,bool missed=false,bool ready=false)=>CampaignQuestCatalog.State(done,missed,ready:ready);
    internal static string[] DepthsSteps(NativePrologueInventory bag)
    {
        List<string> steps=[];
        if(bag.Grotto.Presented)steps.Add("Atteindre la grotte");
        if(bag.Grotto.Resolved)steps.Add("Vaincre la salamandre géante");
        if(bag.Grotto.AftermathComplete)steps.Add("Ouvrir la porte");
        if(bag.FernIntroComplete)steps.Add("Découvrir la Faille des fougères");
        return steps.ToArray();
    }
    static bool TeamBriefed(NativePrologueInventory bag,int? phase=null)=>bag.CampTeamCompleted||bag.TemplePresented||bag.TempleRoomsVisited>0||bag.ArtsIntroduced||phase>=4;
    internal static List<QuestEntry> Prologue(string main,NativePrologueInventory bag,string location,int? campPhase=null)
    {
        bool briefed=TeamBriefed(bag,campPhase);
        var mainDefinition=Definition(briefed||location is not ("Camp des fouilles" or "La Clairière")
            ?bag.ExpeditionStoryReached?NativePrologueInventory.DepthsStoryQuest:NativePrologueInventory.ExpeditionStoryQuest
            :NativePrologueInventory.CampTeamQuest);
        bool preparing=mainDefinition.Id==NativePrologueInventory.CampTeamQuest;
        List<QuestEntry> result=[mainDefinition.Project(QuestState.InProgress,
            main,
            preparing?TeamObjectives.Take(Math.Clamp(campPhase??0,0,3)).ToArray():bag.ExpeditionStoryReached?DepthsSteps(bag):[],
            PlaceOverride:location,EntryId:QuestTracking.Main)];
        AppendPrologueHistory(result,bag,location,briefed);
        bag.Quests.Synchronize(result);
        return result;
    }
    internal static void AppendPrologueHistory(List<QuestEntry> list,NativePrologueInventory bag,string location,bool teamBriefed=false,bool depthsComplete=false)
    {
        bool irreversible=bag.FernIntroComplete||location=="No’Ooluth";
        if(teamBriefed||TeamBriefed(bag))
        {
            list.Add(Definition(NativePrologueInventory.CampTeamQuest).Project(QuestState.Complete,
                "L’équipe a reçu ses consignes.",TeamObjectives,EntryId:"camp-team-history"));
        }
        if(bag.ExpeditionStoryReached||location=="No’Ooluth")
            list.Add(Definition(NativePrologueInventory.ExpeditionStoryQuest).Project(QuestState.Complete,
                "La grotte des canaux a été atteinte.",["Rejoindre le temple","Explorer ses premières salles","Traverser les galeries obscures"],
                ShowReward:bag.ExpeditionStoryRewarded,EntryId:"prologue-history"));
        if(depthsComplete)
            list.Add(Definition(NativePrologueInventory.DepthsStoryQuest).Project(QuestState.Complete,
                "La forêt de No’Ooluth a été découverte et l’œil a enlevé Hizumi.",
                ["Explorer la grotte","Vaincre la salamandre géante","Traverser la Faille des fougères et le corridor","Découvrir No’Ooluth","Assister à l’enlèvement d’Hizumi"],
                ShowReward:bag.DepthsStoryRewarded,EntryId:"temple-depths-history"));
        if(CampaignQuestGoals.Temple.Project(bag,irreversible) is {} temple)list.Add(temple);
        if(CampaignQuestGoals.Library.Project(bag,irreversible) is {} library)list.Add(library);
        if(CampaignQuestGoals.Library.Satisfied(bag))
            list.Add(Definition(NativePrologueInventory.LibraryRelicQuest).Project(State(bag.RelicClaimed,irreversible),
                bag.RelicClaimed?"La breloque de l’empereur a été retrouvée.":bag.RelicDefeated?"Ramassez la breloque.":"Trouvez la mystérieuse breloque.",bag.RelicDefeated?["Vaincre le Fantôme des vieilles guerres"]:[]));
        if(bag.PriestessInscriptionRead)
            list.Add(Definition("temple-priestess").Project(State(bag.PriestessReceived,irreversible),
                bag.PriestessReceived?"La bénédiction a été reçue.":"Examinez la statue de la prêtresse.",
                bag.PriestessReceived?["Lire l’inscription","S’agenouiller devant la statue"]:["Lire l’inscription"],
                RewardText:bag.PriestessReceived?"Le prochain dégât subi par le Porteur est réduit de 50 %.":null));
        if(bag.HasAlexPencil||bag.AlexPencilReturned)
            list.Add(Definition("alex").Project(State(bag.AlexPencilReturned,irreversible,ready:true),
                bag.AlexPencilReturned?"Le crayon a été rendu à Basile.":irreversible?"Le retour au camp n’est plus possible.":"Montrez le crayon à Basile au camp.",
                bag.AlexPencilReturned?["Retrouver le crayon","Le remettre à Basile"]:["Retrouver le crayon"],ShowReward:bag.AlexPencilReturned));
        if(CampaignQuestGoals.Arts.Project(bag,irreversible) is {} arts)list.Add(arts);
        if(bag.Grotto.RunesObserved||bag.Grotto.RunesAnalyzed)
            list.Add(Definition("temple-runes").Project(State(bag.Grotto.RunesAnalyzed,irreversible),
                bag.Grotto.RunesAnalyzed?"Satyr a traduit les quatre signes.":irreversible?"Le retour à la grotte n’est plus possible.":"Déchiffrez les signes avec l’Art de Satyr.",
                bag.Grotto.RunesAnalyzed?["Observer les runes","Déchiffrer leur message"]:["Observer les runes"]));
        if(bag.Grotto.PlantTriggered)
            list.Add(Definition("temple-salamander").Project(State(bag.Grotto.AftermathComplete),
                bag.Grotto.AftermathComplete?"La porte de la grotte s’est ouverte.":"Survivez à la salamandre géante.",
                bag.Grotto.AftermathComplete?["Vaincre la salamandre","Observer l’étrange entité"]:[]));
    }
}
