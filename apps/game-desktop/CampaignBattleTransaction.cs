using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Combats.Tactical;

// Definition supplies only the authored encounter and its consequence. The
// infrastructure owns validation, a private checkpoint, combat creation and
// the single final verdict. No new combat rules or replacement battle scene.
internal sealed record CampaignEncounterDefinition(
    string Key,BattleStage Stage,Func<NativePrologueSave.Snapshot,string> Title,
    Func<NativePrologueSave.Snapshot,NativePrologueInventory,bool> Eligible,
    Func<NativePrologueSave.Snapshot,NativePrologueInventory,Run> Create,
    Func<NativePrologueSave.Snapshot,NativePrologueInventory,string> Receipt,
    Func<NativePrologueSave.Snapshot,NativePrologueInventory,SideBattleSession,NativePrologueSave.Snapshot> Victory,
    bool ResumeOnLoss=false,CampaignMusic.Track BattleTheme=CampaignMusic.Track.Combat);

internal static class CampaignEncounters
{
    static string Name(NativePrologueSave.Snapshot checkpoint)=>string.IsNullOrWhiteSpace(checkpoint.Name)?"Porteur":checkpoint.Name.Trim();
    internal static readonly CampaignEncounterDefinition Folie=new("folie",BattleStage.PrologueEncounter,_=>"Souterrains · La Folie",
        (save,bag)=>save.Scene=="folie"&&bag.ArtsIntroduced&&bag.FolieEncounters.Pending,
        (save,bag)=>PrologueFollyEncounter.Start(Name(save),DateTimeOffset.UtcNow,bag,bag.FolieEncounters.Formation,liveEncounter:true),
        (save,bag)=>"folie."+checked(bag.FolieEncounters.Completed+1),
        (save,bag,session)=>
        {
            bag.FolieEncounters.Complete();
            return save;
        });
    internal static readonly CampaignEncounterDefinition Annex=new("annex",BattleStage.AnnexEncounter,save=>NativePrologueTravel.RoomName(save.Scene),
        (save,bag)=>AnnexEncounterLedger.Eligible(save.Scene)&&bag.AnnexEncounters.EncounterPending(save.Scene),
        (save,bag)=>PrologueFollyEncounter.StartAnnex(Name(save),DateTimeOffset.UtcNow,bag,bag.AnnexEncounters.Read(save.Scene)!,liveEncounter:true),
        (save,bag)=>AnnexEncounterLedger.Receipt(bag.AnnexEncounters.Read(save.Scene)!),
        (save,bag,session)=>
        {
            bag.AnnexEncounters.Complete(save.Scene,AnnexEncounterLedger.PartyLevel(bag));
            return save;
        });
    internal static readonly CampaignEncounterDefinition Salamander=new("grotto.salamander",BattleStage.GrottoEncounter,_=>"Grotte · Salamandre géante",
        (save,bag)=>save.Scene=="grotte"&&bag.Grotto.Pending,
        (save,bag)=>PrologueFollyEncounter.StartSalamander(Name(save),DateTimeOffset.UtcNow,bag,liveEncounter:true),
        (_,_)=>"grotto.salamander",
        (save,bag,session)=>
        {
            if(!bag.Grotto.Complete())throw new InvalidOperationException("La victoire ne peut être validée qu’une fois.");
            return save;
        },BattleTheme:CampaignMusic.Track.MiniBossEmber);
    internal static readonly CampaignEncounterDefinition Ghost=new(NativePrologueInventory.RelicBattleReceipt,BattleStage.AnnexEncounter,
        _=>"Chambre retirée · Fantôme des vieilles guerres",
        (save,bag)=>save.Scene=="annexe-chambre-cachee"&&bag.RelicAvailable&&!bag.RelicDefeated,
        (save,bag)=>PrologueFollyEncounter.StartWithEnemies(save.Name??"Porteur",DateTimeOffset.UtcNow,bag,NativePrologueInventory.RelicBattleReceipt,[CampaignEnemyCatalog.Spawn(GhostEnemySkills.Ghost)],liveEncounter:true),
        (_,_)=>NativePrologueInventory.RelicBattleReceipt,
        (save,bag,session)=>{bag.MarkRelicVictory(session);return save;});
    internal static readonly CampaignEncounterDefinition Marsh=new(MarshHunter.Key,BattleStage.Marsh,_=>"Marécage · Guette-vase",
        (save,bag)=>save.Scene=="noooluth"&&NoOoluthProgress.Restore(save.NoOoluth) is {CityLabBriefed:true,HunterGone:false,RegionId:"marsh"},
        (save,bag)=>PrologueFollyEncounter.StartHunter(save.Name??"Porteur",DateTimeOffset.UtcNow,bag,liveEncounter:true),
        (_,_)=>MarshHunter.Key,
        (save,bag,session)=>
        {
            var progress=NoOoluthProgress.Restore(save.NoOoluth);
            progress.RememberMarsh(true);
            bag.GrantForestReward("marsh-plate");
            return save with{NoOoluth=progress.Export()};
        },ResumeOnLoss:true);
    internal static IReadOnlyList<CampaignEncounterDefinition> All {get;}=Array.AsReadOnly(new[]{Folie,Annex,Salamander,Ghost,Marsh});
}

internal sealed class CampaignBattleTransaction
{
    readonly NativePrologueSave.Snapshot checkpoint;
    readonly CampaignEncounterDefinition definition;
    readonly string receipt;
    bool ended;
    internal NativePrologueInventory Inventory{get;}
    internal SideBattleSession Session{get;}
    internal BattleStage Stage=>definition.Stage;
    internal CampaignMusic.Track BattleTheme=>definition.BattleTheme;
    internal string Title=>definition.Title(checkpoint);

    private CampaignBattleTransaction(NativePrologueSave.Snapshot save,NativePrologueInventory inventory,CampaignEncounterDefinition definition)
    {
        checkpoint=save;Inventory=inventory;this.definition=definition;
        receipt=definition.Receipt(save,inventory);
        if(inventory.Experience.Export()?.Receipts.Contains("win/"+receipt)==true)throw new InvalidOperationException("Rencontre déjà récompensée : "+receipt);
        Session=SideBattleSession.StartScenario(definition.Create(save,inventory),inventory,receipt);
    }

    internal static CampaignBattleTransaction Begin(NativePrologueInventory live,NativePrologueSave.Snapshot save,CampaignEncounterDefinition definition)
        =>Begin(save,definition,live);
    internal static CampaignBattleTransaction Begin(NativePrologueSave.Snapshot save,CampaignEncounterDefinition definition,NativePrologueInventory? live=null)
    {
        if(save.Bag==null||!NativePrologueSave.Valid(save)||live!=null&&!NativePrologueInventory.Equivalent(save.Bag,live.Export()))
            throw new InvalidOperationException("Rencontre sans checkpoint valide : "+definition.Key);
        var inventory=NativePrologueInventory.Restore(save.Bag);
        if(!definition.Eligible(save,inventory))throw new InvalidOperationException("Rencontre indisponible : "+definition.Key);
        return new(save,inventory,definition);
    }

    internal NativePrologueSave.Snapshot? Finish(string status)
    {
        if(ended||Session.View.Status!=status||status=="Active")throw new InvalidOperationException("Verdict de rencontre invalide : "+definition.Key);
        ended=true;
        if(status=="Escaped")
        {
            // Escape never pays XP and never marks a quest or boss as defeated.
            // Retain already spent HP/MP/items and return to the real world.
            if(definition==CampaignEncounters.Folie)Inventory.FolieEncounters.Escape();
            else if(definition==CampaignEncounters.Annex)Inventory.AnnexEncounters.Escape(checkpoint.Scene);
            else if(definition==CampaignEncounters.Salamander)Inventory.Grotto.Escape();
            var escaped=checkpoint with {Bag=Inventory.Export()};
            if(!NativePrologueSave.Valid(escaped))throw new InvalidOperationException("Checkpoint de fuite invalide.");
            return escaped;
        }
        if(status!="Completed")return definition.ResumeOnLoss?checkpoint:null;
        if(Inventory.CommitExperience(Session,receipt).Count==0)throw new InvalidOperationException("Récompense de victoire manquante : "+receipt);
        var completed=definition.Victory(checkpoint,Inventory,Session) with{Bag=Inventory.Export()};
        if(!NativePrologueSave.Valid(completed))throw new InvalidOperationException("Résultat de rencontre incompatible : "+definition.Key);
        return completed;
    }
}
