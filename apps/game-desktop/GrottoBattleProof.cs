/// <summary>One non-random narrative battle. Like Folie, every item and
/// resource change is applied to a private checkpoint and committed on victory.</summary>
internal static class GrottoBattleProof
{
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
        var escape=CampaignBattleTransaction.Begin(inventory,checkpoint,CampaignEncounters.Salamander);
        for(int i=0;i<8&&escape.Session.View.Status=="Active"&&!escape.Session.View.CanFlee;i++)
            escape.Session.Send(new("pass",escape.Session.View.ActiveCombatantId!.Value)).GetAwaiter().GetResult();
        if(!escape.Session.View.CanFlee)throw new Exception("Le rang arrière doit autoriser la fuite de la Salamandre.");
        escape.Session.Send(new("flee",escape.Session.View.ActiveCombatantId!.Value)).GetAwaiter().GetResult();
        var escaped=escape.Finish("Escaped")??throw new Exception("La fuite doit reprendre la grotte.");
        var copy=NativePrologueInventory.Restore(escaped.Bag);
        if(!copy.Grotto.Presented||copy.Grotto.PlantTriggered||copy.Grotto.Resolved||copy.Experience.Export()?.Receipts.Contains("win/grotto.salamander")==true||!copy.Grotto.Begin())
            throw new Exception("La fuite doit permettre de retenter le boss sans valider la victoire.");
        Godot.GD.Print("GROTTO_ESCAPE_RETRY_OK");
        var tx=CampaignBattleTransaction.Begin(inventory,checkpoint,CampaignEncounters.Salamander);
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
