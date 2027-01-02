using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats.Tactical;
using Order=SideBattleSession.Order;

public partial class SideBattle
{
    // Only the explicit, end-to-end verification flow drives a live game on
    // behalf of a test player. No stat overrides, item grants, or terminal
    // state mutations: every turn traverses the actual command handler.
    internal void VerifyHunterFlow()
    {
        if(stage!=BattleStage.Marsh)throw new InvalidOperationException();
        smoke=true;
        VerifyFolieFlowDeferred();
    }
    internal void VerifyAnnexScreen()
    {
        if(stage!=BattleStage.AnnexEncounter)throw new InvalidOperationException();
        VerifyAnnexGroundProps();
        smoke=true;
        VerifyFolieFlowDeferred();
    }
    private async void VerifyFolieFlowDeferred()
    {
        try
        {
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            if(battleTheme!=(stage==BattleStage.GrottoEncounter?CampaignMusic.Track.MiniBossEmber:CampaignMusic.Track.Combat))
                throw new Exception("Thème de rencontre mal routé vers le lecteur partagé.");
            if(stage==BattleStage.GrottoEncounter)GD.Print("GROTTO_BATTLE_MUSIC_ROUTE_OK : thème dédié transmis par la définition de rencontre.");
            bool temple=stage is BattleStage.AnnexEncounter or BattleStage.PrologueEncounter or BattleStage.GrottoEncounter;
            bool templePaintChecked=false;
            async Task Drain()
            {
                for(int animation=0;duration>0&&animation<200;animation++)
                {
                    if(temple&&!templePaintChecked&&phase=="action"&&cue?.SkillKey==PorteurInnate.Key&&cue.TargetId is Guid target)
                    {
                        if(!paint.TrackIds(target).Contains("perce-night-flight"))
                            throw new Exception("Perce-nuit du temple : projectile absent du moteur de peinture commun.");
                        AdvanceReplayTime(contactAt*.65f);
                        checkingDraw=true;QueueRedraw();
                        for(int i=0;i<4&&checkingDraw;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                        if(checkingDraw)throw new Exception("Perce-nuit du temple : tracé de départ incomplet.");
                        AdvanceReplayTime(contactAt-elapsed+.12f);
                        if(!hit)throw new Exception("Perce-nuit du temple : contact non résolu.");
                        checkingDraw=true;QueueRedraw();
                        for(int i=0;i<4&&checkingDraw;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                        if(checkingDraw)throw new Exception("Perce-nuit du temple : tracé d’impact incomplet.");
                        templePaintChecked=true;
                        GD.Print($"TEMPLE_EFFECT_REPLAY_OK {stage} : atlas et tracé au départ/contact dans l’arène réelle.");
                    }
                    Next();
                }
                if(duration>0||phase is not ("ready" or "verdict"))
                    throw new Exception($"Le replay de la Folie ne se termine pas : {phase}.");
            }
            await Drain();
            VerifyMonsterLiveAtlases();
            int commands=0;
            while(!Ended&&commands++<140)
            {
                var actor=view.Allies.Single(a=>a.Combatant.Id==view.ActiveCombatantId);
                var id=actor.Combatant.Id;
                var enemies=view.Enemies.Where(e=>e.Combatant.CurrentVitality>0&&
                    !e.Combatant.StatusEffects.Any(status=>status.Key==AnnexEnemySkills.Burrow))
                    .OrderBy(e=>e.Combatant.CurrentVitality).ToArray();
                var allies=view.Allies.Where(a=>a.Combatant.CurrentVitality>0).ToArray();
                var urgent=allies.Where(a=>a.Combatant.CurrentVitality<=a.Combatant.MaxVitality*.35f)
                    .OrderBy(a=>a.Combatant.CurrentVitality/(float)a.Combatant.MaxVitality).FirstOrDefault();
                Order? order=null;
                if(urgent!=null)
                {
                    var healer=actor.Combatant.Skills.FirstOrDefault(skill=>(skill.EffectType=="Heal"||skill.Key==HizumiLightTalents.Prayer)&&skill.UnavailableReason==null&&
                        skill.LegalTargetIds?.Contains(urgent.Combatant.Id)==true&&skill.RegisterChoices is not {Count:>0});
                    if(healer!=null)
                    {
                        order=new(healer.Key,id,urgent.Combatant.Id);
                    }
                    else if(view.UsableBattleItems.FirstOrDefault(item=>item.EffectType=="Heal"&&item.EffectAmount>=urgent.Combatant.MaxVitality*.08f&&item.UnavailableReason==null&&
                        item.LegalTargetIds?.Contains(urgent.Combatant.Id)==true) is {} healingItem)
                        order=new("item",id,urgent.Combatant.Id,Item:healingItem.ItemId);
                }
                if(order==null)
                {
                    // Prefer a lethal / strongest actual preview, with the
                    // group-damaging Particule as tie-breaker.
                    var actions=new List<(Order Order,int Power,int Hp,bool Particle)>();
                    foreach(var enemy in enemies)
                    {
                        var target=enemy.Combatant.Id;
                        bool particle=enemy.Combatant.SourceDefinitionKey==PrologueEnemySkills.ParticleKey;
                        if(actor.BasicAttack is {UnavailableReason:null} basic&&basic.LegalTargetIds.Contains(target))
                        {
                            int power=basic.TargetPreviews?.FirstOrDefault(p=>p.TargetId==target)?.Amount??basic.Damage;
                            actions.Add((new(TacticalBasicAttack.Key,id,target),power,enemy.Combatant.CurrentVitality,particle));
                        }
                        foreach(var skill in actor.Combatant.Skills.Where(s=>(s.EffectType=="Damage"||s.Key==HizumiLightTalents.Prayer)&&s.UnavailableReason==null&&
                            s.RegisterChoices is not {Count:>0}))
                        {
                            var preview=skill.TargetPreviews?.FirstOrDefault(p=>p.TargetId==target&&p.Kind=="Damage");
                            if(preview==null)continue;
                            var center=skill.LegalTargetIds?.Contains(target)==true?target:
                                skill.AffectedTargetsByCenter?.FirstOrDefault(entry=>entry.Value.Contains(target)).Key??Guid.Empty;
                            if(center==Guid.Empty||(preview.EffectiveManaCost??skill.EffectiveManaCost??skill.ManaCost)>actor.Combatant.Mana)continue;
                            actions.Add((new(skill.Key,id,center),preview.Amount,enemy.Combatant.CurrentVitality,particle));
                        }
                    }
                    if(actions.Count>0)
                        // This scenario must exercise the real Perce-nuit from the new formation;
                        // otherwise the stronger new rank setup may finish the fight before painting it.
                        order=actions.OrderByDescending(a=>temple&&!templePaintChecked&&a.Order.Key==PorteurInnate.Key)
                            .ThenByDescending(a=>a.Power>=a.Hp)
                            .ThenByDescending(a=>a.Particle).ThenByDescending(a=>a.Power).First().Order;
                    else if(actor.LegalMoveRanks?.Contains("front")==true)
                        order=new("move",id,Rank:"front");
                    else if(actor.LegalMoveRanks?.Contains("middle")==true&&actor.Rank=="back")
                        order=new("move",id,Rank:"middle");
                }
                order??=new("pass",id);
                var response=await session.Send(order);
                Enqueue(response.Events);Next();await Drain();
            }
            if(view.Status!="Completed"||phase!="verdict")
                throw new Exception($"Le parcours réel n’a pas remporté la rencontre : {view.Status}, {commands} commandes.");
            GD.Print($"{(stage==BattleStage.AnnexEncounter?"ANNEX_BATTLE_FLOW_VICTORY_OK":stage==BattleStage.Marsh?"MARSH_BATTLE_FLOW_VICTORY_OK":stage==BattleStage.GrottoEncounter?"GROTTO_BATTLE_FLOW_VICTORY_OK":"FOLIE_BATTLE_FLOW_VICTORY_OK")} : {commands} commandes réelles, transition de victoire.");
            if(!ShowingVictory||victory.Length!=(stage==BattleStage.Marsh?3:4)||victory.Any(v=>v.Gain.Amount<=0))
                throw new Exception("Écran de victoire incomplet.");
            foreach(float time in new[]{.38f,1.15f,2.5f})
            {
                elapsed=time;checkingDraw=true;QueueRedraw();
                for(int i=0;i<4&&checkingDraw;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                if(checkingDraw)throw new Exception("Tracé de victoire incomplet.");
            }
            _Input(new InputEventKey{Pressed=true,Keycode=Key.Tab});
            if(!gainDetails)throw new Exception("Détail des gains inaccessible.");
            checkingDraw=true;QueueRedraw();
            for(int i=0;i<4&&checkingDraw;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            if(checkingDraw)throw new Exception("Tracé du détail des gains incomplet.");
            buttons.Single(b=>b.Text.StartsWith("Tab")).EmitSignal(Button.SignalName.Pressed);
            if(gainDetails)throw new Exception("Retour au bilan inaccessible.");
            GD.Print("VICTORY_THREAD_OK");
            _Input(new InputEventKey{Pressed=true,Keycode=Key.Enter});
        }
        catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }
}
