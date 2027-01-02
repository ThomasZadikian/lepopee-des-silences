using Godot;
using Leds.GameEngine.Domain.Combats.Tactical;

public partial class NoOoluth
{
    async Task VerifyHunter()
    {
        var before=NativeProfile.NoOoluth.Export();var origin=pose;
        CheckClimate(ApplyClimate(NoOoluthWeather.Climate.Calm),"Accalmie du Marécage");
        pose=GroundAt(Lookout);
        CheckClimate(terrain.Can(Foot)&&ObserveHunter()&&HunterPrompt,"Affût inaccessible");
        HunterInput(new InputEventKey{Keycode=Key.Escape,Pressed=true});
        CheckClimate(!HunterPrompt&&!NativeProfile.NoOoluth.HunterGone,"Combat imposé");
        CheckClimate(ObserveHunter(SnoutAt)&&HunterPrompt,"Clic sur les remous inaccessible depuis la berge");
        HunterInput(new InputEventKey{Keycode=Key.Escape,Pressed=true});
        TestWalk(Molt);
        CheckClimate(ObserveHunter()&&NativeProfile.NoOoluth.MoltRead,"Nid inaccessible sans combat");
        storyBarrierMessage!.Hide();TestWalk(Lookout);
        UpdateProgress(false);
        var checkpoint=NativePrologueTravel.DestinationNoOoluth(Foot,2) with{Name="Alix"};
        var analysis=CampaignBattleTransaction.Begin(checkpoint,CampaignEncounters.Marsh).Session;
        for(int i=0;i<10&&!analysis.View.Enemies.Single().CanInspect;i++)
        {
            var turn=analysis.View.Allies.Single(a=>a.Combatant.Id==analysis.View.ActiveCombatantId);
            var id=turn.Combatant.Id;
            if(turn.Combatant.SourceDefinitionKey=="character.thomas")
                await analysis.Send(new(CombatArts.AnalyseSkill,id,analysis.View.Enemies.Single().Combatant.Id));
            else await analysis.Send(new("pass",id));
        }
        var inspected=analysis.View.Enemies.Single();
        CheckClimate(inspected.CanInspect&&inspected.Combatant.EnemyTalents?.Talents.Single(t=>t.Kind.Equals("innate",StringComparison.OrdinalIgnoreCase)).Detail.Contains("gorge")==true,
            "Analyse du Guette-vase incomplète");
        CheckClimate(inspected.Combatant.NaturalEmotionalRegister=="water"&&
            inspected.Combatant.IncomingAffinities.Any(a=>a.IncomingRegister=="lightning"&&a.Outcome=="Weak"&&a.EffectiveMultiplier==1.5)&&
            inspected.Combatant.IncomingAffinities.Any(a=>a.IncomingRegister=="water"&&a.Outcome=="Resistant"&&a.EffectiveMultiplier==.75),
            "Affinités élémentaires du Guette-vase absentes de l’analyse");
        var dodge=CampaignBattleTransaction.Begin(checkpoint,CampaignEncounters.Marsh).Session;
        bool avoided=false;
        for(int i=0;i<32&&!avoided&&dodge.View.Status=="Active";i++)
        {
            var enemy=dodge.Run.RequireActiveTacticalCombat().Enemies.Single();
            var actor=dodge.View.Allies.Single(a=>a.Combatant.Id==dodge.View.ActiveCombatantId);
            var id=actor.Combatant.Id;
            var move=MarshHunter.Aim(enemy) is {} rank&&SideBattleRanks.WireName(rank)==actor.Rank
                ?actor.LegalMoveRanks?.FirstOrDefault(r=>r!=actor.Rank):null;
            var response=await dodge.Send(move==null?new("pass",id):new("move",id,Rank:move));
            avoided=response.Events.Any(e=>e.SkillKey=="skill.guette-vase.surgissement"&&e.Impacts.All(t=>t.CombatantId==enemy.Id.Value));
        }
        CheckClimate(avoided,"Le déplacement de rang n’évite pas le surgissement");
        var loss=CampaignBattleTransaction.Begin(checkpoint,CampaignEncounters.Marsh);
        var session=loss.Session;
        bool warned=false,exposed=false;
        int closedDefense=session.Run.RequireActiveTacticalCombat().Enemies.Single().EffectiveDefense;
        for(int i=0;i<180&&session.View.Status=="Active";i++)
        {
            var enemy=session.Run.RequireActiveTacticalCombat().Enemies.Single();
            warned|=MarshHunter.Aim(enemy)!=null;
            exposed|=enemy.StatusEffects.Any(e=>e.Key==MarshHunter.Open)&&enemy.EffectiveDefense==Math.Max(0,closedDefense-50);
            await session.Send(new("pass",session.View.ActiveCombatantId!.Value));
        }
        CheckClimate(warned&&exposed&&session.View.Status=="Failed"&&loss.Finish("Failed")==checkpoint,"Cycle de l’affût ou défaite");
        var fight=CampaignBattleTransaction.Begin(checkpoint,CampaignEncounters.Marsh);
        CheckClimate(fight.Session.View.Allies.Count==3,"Hizumi doit rester absente");
        var battle=BattleScreen.CreateHunter(fight);
        GetTree().Root.AddChild(battle);
        battle.VerifyHunterFlow();
        var verdict=await ToSignal(battle,SideBattle.SignalName.Finished);
        var saved=fight.Finish(verdict[0].AsString())??throw new InvalidOperationException("Reprise du Marécage manquante.");
        battle.QueueFree();
        var result=NoOoluthProgress.Restore(saved.NoOoluth);
        var bag=NativePrologueInventory.Restore(saved.Bag);
        CheckClimate(result.MoltRead&&result.HunterGone&&bag.ForestGearItems.Count(g=>g.DefinitionKey=="marsh-plate")==1&&
            bag.Experience.Export()?.Receipts.Contains("win/"+MarshHunter.Key)==true,"Reprise du nid ou gains du Marécage");
        bool blocked=false;
        try{_=CampaignBattleTransaction.Begin(saved,CampaignEncounters.Marsh);}catch(InvalidOperationException){blocked=true;}
        CheckClimate(blocked,"Rencontre déjà résolue");
        pose=origin;NativeProfile.NoOoluth=NoOoluthProgress.Restore(before);
        CheckClimate(ApplyClimate(NoOoluthWeather.Climate.Drought),"Reprise du test laboratoire");
        GD.Print("NOOOLUTH_HUNTER_OK");
    }
}
