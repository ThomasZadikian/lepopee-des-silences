using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;

// A real authored battle works on a private copy of the pre-fight checkpoint.
// Only victory can consume the pending encounter and advance its meter.
internal sealed class FolieBattleTransaction
{
    readonly NativePrologueSave.Snapshot checkpoint;
    bool ended;
    internal NativePrologueInventory Inventory {get;}
    internal SideBattleSession Session {get;}

    FolieBattleTransaction(NativePrologueSave.Snapshot checkpoint,NativePrologueInventory inventory)
    {
        this.checkpoint=checkpoint;
        Inventory=inventory;
        Session=SideBattleSession.StartScenario(PrologueFollyEncounter.Start(
            string.IsNullOrWhiteSpace(checkpoint.Name)?"Porteur":checkpoint.Name.Trim(),DateTimeOffset.UtcNow,
            inventory,inventory.FolieEncounters.Formation),inventory);
    }

    internal static FolieBattleTransaction Begin(NativePrologueInventory live,NativePrologueSave.Snapshot checkpoint)
    {
        if(checkpoint.Scene!="folie"||checkpoint.Bag is null||!NativePrologueSave.Valid(checkpoint)||
           !live.ArtsIntroduced||!live.FolieEncounters.Pending||!NativePrologueInventory.Equivalent(checkpoint.Bag,live.Export()))
            throw new InvalidOperationException("La rencontre de la Folie doit provenir d’un passage valide et en attente.");
        var copy=NativePrologueInventory.Restore(checkpoint.Bag);
        return new(checkpoint,copy);
    }

    internal NativePrologueSave.Snapshot? Finish(string status)
    {
        if(ended)throw new InvalidOperationException("Cette rencontre a déjà été terminée.");
        if(Session.View.Status!=status||status=="Active")
            throw new InvalidOperationException("Le verdict de la rencontre n’est pas encore confirmé.");
        ended=true;
        if(status!="Completed")return null;
        Inventory.FolieEncounters.Complete();
        Inventory.CommitExperience(Session,"folie."+Inventory.FolieEncounters.Completed);
        var result=checkpoint with {Bag=Inventory.Export()};
        if(!NativePrologueSave.Valid(result))
            throw new InvalidOperationException("Le résultat de la rencontre ne peut pas être sauvegardé.");
        return result;
    }

    internal static void Verify()
    {
        var live=new NativePrologueInventory();
        live.IntroduceArtsFromStory();
        live.ObserveLensNote();live.ReadLensNote();live.ObserveLensRock();
        if(!live.MoveLensRock())throw new Exception("Le passage de la Folie doit être ouvert.");
        live.ObservePriestessInscription();live.ReceivePriestessBlessing();
        var herb=live.Collect(NativePrologueInventory.HerbSites[0])!;
        var fragment=live.Collect(NativePrologueInventory.FolieFragmentSite)!;
        var key=live.Collect(NativePrologueInventory.FolieKeySite)!;
        live.FolieEncounters.MarkPresented();
        live.FolieEncounters.ObserveMovement(9999);
        var initial=live.Export();
        // Keep a wounded yet living hero for a genuine item action.
        live=NativePrologueInventory.Restore(initial with {Vitality=initial.Vitality-20});
        initial=live.Export();
        var checkpoint=new NativePrologueSave.Snapshot(NativePrologueSave.Version,"folie","Alix",300,400,false,4,
            CampArrival:2,Bag:initial,TempleLayout:NativePrologueSave.FolieLayout);
        NativePrologueTravel.VerifyCheckpoint(checkpoint);
        // Every formation is the intended distinct instance roster, with the
        // four actual allies. Multiple Particules retain their stable species.
        foreach(var (formation,watchers,particles) in new[]{(0,1,1),(1,1,0),(2,0,2),(3,1,2)})
        {
            var run=PrologueFollyEncounter.Start("Alix",DateTimeOffset.UtcNow,live,formation);
            var formed=run.RequireActiveTacticalCombat();
            if(formed.Allies.Count!=4||formed.Enemies.Count(e=>e.SourceDefinitionKey==PrologueEnemySkills.WatcherKey)!=watchers||
               formed.Enemies.Count(e=>e.SourceDefinitionKey==PrologueEnemySkills.ParticleKey)!=particles||
               formed.Enemies.Select(e=>e.Id).Distinct().Count()!=watchers+particles||formed.CanFlee)
                throw new Exception($"Formation invalide {formation}.");
        }
        var tx=Begin(live,checkpoint);
        var native=tx.Session;
        var fight=native.Run.RequireActiveTacticalCombat();
        var hero=fight.Allies.Single(a=>a.SourceDefinitionKey=="character.player.self");
        var satyr=fight.Allies.Single(a=>a.SourceDefinitionKey=="character.thomas");
        if(!native.View.ArtsIntroduced||native.View.CanFlee||!live.PriestessPending||tx.Inventory.PriestessPending||
           native.View.UsableBattleItems.All(i=>i.ItemId!=herb.Id.Value)||hero.CurrentVitality>initial.Vitality)
            throw new Exception("Entrée de combat : ressources, bénédiction, inventaire réel ou verrou incorrect.");
        bool analyzed=false,consumed=false,fragmentUsed=false,blindMiss=false;
        var stableKey=PrologueEnemySkills.ParticleKey;
        for(int i=0;i<20&&native.View.Status=="Active"&&(!analyzed||!consumed||!fragmentUsed||!blindMiss);i++)
        {
            var active=native.View.Allies.Single(a=>a.Combatant.Id==native.View.ActiveCombatantId);
            var id=active.Combatant.Id;
            var particle=fight.Enemies.Single(e=>e.SourceDefinitionKey==stableKey);
            void Track(Leds.GameEngine.Application.Runs.TacticalCombat.TacticalCombatResponse result)
            {
                if(fragmentUsed&&result.LogEntries.Any(log=>log.ActorId==particle.Id.Value&&log.Type=="AttackMissed"&&log.Message.Contains("Aveuglement"))&&
                    result.Events.Any(evt=>evt.ActorId==particle.Id.Value&&evt.Impacts.Any(impact=>impact.Missed)&&
                        evt.Impacts.All(impact=>impact.VitalityDelta<=0&&impact.GuardAbsorbed==0)))
                    blindMiss=true;
            }
            if(!fragmentUsed&&native.View.UsableBattleItems.FirstOrDefault(e=>e.ItemId==fragment.Id.Value) is {} usable&&
                usable.UnavailableReason==null&&usable.LegalTargetIds?.Contains(particle.Id.Value)==true)
            {
                fragmentUsed=true;
                Track(native.Send(new("item",id,particle.Id.Value,Item:fragment.Id.Value)).GetAwaiter().GetResult());
            }
            else if(id==satyr.Id.Value&&!analyzed)
            {
                var target=fight.Enemies.Single(e=>e.SourceDefinitionKey==stableKey);
                Track(native.Send(new(CombatArts.AnalyseSkill,id,target.Id.Value)).GetAwaiter().GetResult());
                analyzed=true;
            }
            else if(!consumed&&native.View.UsableBattleItems.FirstOrDefault(e=>e.ItemId==herb.Id.Value) is {} item&&
                item.UnavailableReason==null&&item.LegalTargetIds?.Contains(hero.Id.Value)==true)
            {
                Track(native.Send(new("item",id,hero.Id.Value,Item:herb.Id.Value)).GetAwaiter().GetResult());
                consumed=true;
            }
            else Track(native.Send(new("pass",id)).GetAwaiter().GetResult());
        }
        if(!analyzed||!consumed||!fragmentUsed||!blindMiss||!tx.Inventory.KnownAnalyzedEnemyKeys.Contains(stableKey)||
           tx.Inventory.Items.Any(i=>(i.Id==herb.Id||i.Id==fragment.Id)&&i.Quantity>0)||tx.Inventory.Count(key.DefinitionKey)!=1||
           !NativePrologueInventory.Equivalent(initial,live.Export()))
            throw new Exception("L’analyse et l’objet doivent être provisionnels tant que le combat est actif.");
        // Finish using ordinary player commands. Deterministic low-health enemy
        // fixtures limit test time without bypassing the combat verdict pipeline.
        foreach(var enemy in fight.Enemies)enemy.DebugSetVitals(1,0);
        foreach(var ally in fight.Allies)ally.ApplyEquipmentCombatModifiers(100,0,0,criticalChanceBonusPercent:-100);
        for(int i=0;i<80&&native.View.Status=="Active";i++)
        {
            var active=native.View.Allies.Single(a=>a.Combatant.Id==native.View.ActiveCombatantId);
            var id=active.Combatant.Id;
            if(active.BasicAttack?.LegalTargetIds.FirstOrDefault() is Guid target&&target!=Guid.Empty)
                native.Send(new(TacticalBasicAttack.Key,id,target)).GetAwaiter().GetResult();
            else if(active.LegalMoveRanks?.Contains("front")==true)
                native.Send(new("move",id,Rank:"front")).GetAwaiter().GetResult();
            else native.Send(new("pass",id)).GetAwaiter().GetResult();
        }
        if(native.View.Status!="Completed")throw new Exception($"Le vrai combat doit se terminer par victoire : {native.View.Status}.");
        var final=tx.Finish(native.View.Status)??throw new Exception("La victoire ne peut être ignorée.");
        var resumed=NativePrologueInventory.Restore(final.Bag);
        if(final.X!=checkpoint.X||final.Y!=checkpoint.Y||final.Scene!="folie"||resumed.PriestessPending||
           resumed.FolieEncounters.Pending||resumed.FolieEncounters.Completed!=1||
           resumed.ManaFor("thomas")!=satyr.Mana||
           resumed.Items.Any(i=>(i.Id==herb.Id||i.Id==fragment.Id)&&i.Quantity>0)||resumed.Count(key.DefinitionKey)!=1||!resumed.KnownAnalyzedEnemyKeys.Contains(stableKey)||
           !NativePrologueInventory.Equivalent(initial,live.Export()))
            throw new Exception("La victoire doit sauvegarder l’origine, ressources, objet consommé, analyse et réarmement.");
        NativePrologueTravel.VerifyCheckpoint(final);
        try{tx.Finish("Completed");throw new Exception("Deuxième validation de victoire.");}
        catch(InvalidOperationException){}
        // Reload the exact pre-fight checkpoint and lose with live engine turns.
        var lost=Begin(live,checkpoint);
        var loss=lost.Session;var losingFight=loss.Run.RequireActiveTacticalCombat();
        foreach(var ally in losingFight.Allies)ally.DebugSetVitals(1,0);
        foreach(var enemy in losingFight.Enemies)enemy.ApplyEquipmentCombatModifiers(100,0,0,criticalChanceBonusPercent:-100);
        for(int i=0;i<60&&loss.View.Status=="Active";i++)
            loss.Send(new("pass",loss.View.ActiveCombatantId!.Value)).GetAwaiter().GetResult();
        if(loss.View.Status!="Failed"||lost.Finish(loss.View.Status)!=null||!NativePrologueInventory.Equivalent(initial,live.Export())||
           !NativePrologueInventory.Restore(checkpoint.Bag).FolieEncounters.Pending)
            throw new Exception("La défaite doit conserver exclusivement le checkpoint et sa rencontre en attente.");
        Godot.GD.Print("FOLIE_BATTLE_TRANSACTION_OK : 4 formations, victoire réelle, PV/PM, objet, analyse, bénédiction, reprise et défaite sans perte du checkpoint.");
    }
}
