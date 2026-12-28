/// <summary>One non-random narrative battle. Like Folie, every item and
/// resource change is applied to a private checkpoint and committed on victory.</summary>
internal sealed class GrottoBattleTransaction
{
    readonly NativePrologueSave.Snapshot checkpoint;
    bool ended;
    internal NativePrologueInventory Inventory {get;}
    internal SideBattleSession Session {get;}
    GrottoBattleTransaction(NativePrologueSave.Snapshot checkpoint,NativePrologueInventory inventory)
    {
        this.checkpoint=checkpoint;Inventory=inventory;
        Session=SideBattleSession.StartScenario(PrologueFollyEncounter.StartSalamander(
            string.IsNullOrWhiteSpace(checkpoint.Name)?"Porteur":checkpoint.Name.Trim(),DateTimeOffset.UtcNow,inventory),inventory);
    }
    internal static GrottoBattleTransaction Begin(NativePrologueInventory live,NativePrologueSave.Snapshot checkpoint)
    {
        if(checkpoint.Scene!="grotte"||checkpoint.Bag is null||!NativePrologueSave.Valid(checkpoint)||
           !live.Grotto.Pending||!NativePrologueInventory.Equivalent(checkpoint.Bag,live.Export()))
            throw new InvalidOperationException("La rencontre de la salamandre doit provenir d’une sauvegarde en attente.");
        return new(checkpoint,NativePrologueInventory.Restore(checkpoint.Bag));
    }
    internal NativePrologueSave.Snapshot? Finish(string status)
    {
        if(ended||Session.View.Status!=status||status=="Active")throw new InvalidOperationException("Verdict de la salamandre invalide.");
        ended=true;if(status!="Completed")return null;
        if(!Inventory.Grotto.Complete())throw new InvalidOperationException("La victoire ne peut être validée qu’une fois.");
        Inventory.CommitExperience(Session,"grotto.salamander");
        var saved=checkpoint with{Bag=Inventory.Export()};
        if(!NativePrologueSave.Valid(saved))throw new InvalidOperationException("Reprise après la salamandre invalide.");
        return saved;
    }
    internal static void Verify()
    {
        var inventory=new NativePrologueInventory();
        inventory.IntroduceArtsFromStory();inventory.ObserveLensRock();inventory.MoveLensRock();inventory.Grotto.Present();
        inventory.Grotto.ObserveRunes();
        var before=inventory.Export();
        // Exhaust Satyr: observation is still possible, analysis is not, and
        // the encounter is not gated on a spell, language or prior ordering.
        inventory=NativePrologueInventory.Restore(before with{Companions=before.Companions!.Select(c=>c.Key=="thomas"?c with{Mana=0}:c).ToArray()});
        if(inventory.AnalyzeGrottoRunes()||inventory.Grotto.RunesAnalyzed||!inventory.Grotto.Begin()||inventory.Grotto.Begin())
            throw new Exception("La plante doit rester accessible avec 0 PM et ne se déclencher qu’une fois.");
        var state=inventory.Export();
        var checkpoint=new NativePrologueSave.Snapshot(NativePrologueSave.Version,"grotte","Alix",1280,770,false,4,
            CampArrival:2,Bag:state,TempleLayout:NativePrologueSave.GrottoLayout);
        NativePrologueTravel.VerifyCheckpoint(checkpoint);
        if(NativePrologueSave.Valid(checkpoint with{Scene="folie",TempleLayout=NativePrologueSave.FolieLayout}))
            throw new Exception("Un combat en attente ne doit pas migrer hors de la grotte.");
        var tx=Begin(inventory,checkpoint);
        var battle=tx.Session.Run.RequireActiveTacticalCombat();
        foreach(var ally in battle.Allies)ally.DebugSetVitals(1,0);
        for(int i=0;i<80&&tx.Session.View.Status=="Active";i++)
            tx.Session.Send(new("pass",tx.Session.View.ActiveCombatantId!.Value)).GetAwaiter().GetResult();
        if(tx.Session.View.Status!="Failed"||tx.Finish("Failed")!=null||
            !NativePrologueInventory.Equivalent(state,inventory.Export())||!NativePrologueInventory.Restore(checkpoint.Bag).Grotto.Pending)
            throw new Exception("La défaite doit préserver l’intention du combat, les PV/PM et les objets du checkpoint.");
        Godot.GD.Print("GROTTO_BATTLE_TRANSACTION_OK : 0 PM, déclenchement unique, défaite et reprise identique.");
    }
}
