internal sealed class AnnexBattleTransaction
{
    readonly NativePrologueSave.Snapshot checkpoint;
    readonly string receipt;
    bool ended;
    internal NativePrologueInventory Inventory{get;}
    internal SideBattleSession Session{get;}
    internal AnnexBattleTransaction(NativePrologueInventory live,NativePrologueSave.Snapshot save)
    {
        if(!AnnexEncounterLedger.Eligible(save.Scene)||!NativePrologueSave.Valid(save)||save.Bag==null||
            !NativePrologueInventory.Equivalent(save.Bag,live.Export())||!live.AnnexEncounters.EncounterPending(save.Scene))
            throw new InvalidOperationException("Rencontre d’annexe sans checkpoint valide.");
        checkpoint=save;
        Inventory=NativePrologueInventory.Restore(save.Bag);
        var encounter=Inventory.AnnexEncounters.Read(save.Scene)!;
        receipt=AnnexEncounterLedger.Receipt(encounter);
        Session=SideBattleSession.StartScenario(PrologueFollyEncounter.StartAnnex(
            string.IsNullOrWhiteSpace(save.Name)?"Porteur":save.Name,DateTimeOffset.UtcNow,Inventory,encounter),Inventory);
    }
    internal NativePrologueSave.Snapshot? Finish(string status)
    {
        if(ended||Session.View.Status!=status||status=="Active")throw new InvalidOperationException("Verdict d’annexe invalide.");
        ended=true;
        if(status!="Completed")return null;
        Inventory.CommitExperience(Session,receipt);
        Inventory.AnnexEncounters.Complete(checkpoint.Scene,AnnexEncounterLedger.PartyLevel(Inventory));
        var complete=checkpoint with{Bag=Inventory.Export()};
        if(!NativePrologueSave.Valid(complete))throw new InvalidOperationException("Résultat d’annexe incompatible.");
        return complete;
    }
}
