using Godot;
using Leds.Catalog.Domain.Items;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Progression;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;

public partial class GhostQuestProof : Node
{
    static void Check(bool good,string message){if(!good)throw new Exception(message);}
    public override void _Ready()=>CallDeferred(nameof(Begin));
    void Begin()=>Run(GetTree());
    static void VerifyRules()
    {
        var ghost=GhostEnemySkills.CreateGhost();var soldier=GhostEnemySkills.CreateSoldier();
        Check(new[]{ghost.MaxVitality,ghost.Mana,ghost.EffectiveAttackPower,ghost.EffectiveDefense,ghost.EffectiveMagicAttack,ghost.EffectiveMagicDefense,ghost.EffectiveSpeed,ghost.EffectiveFocus}
            .SequenceEqual(new[]{140,80,13,12,14,9,15,3})&&ghost.EnemyTalents?.Progression.Level==2&&ghost.Rarity=="Rare","Statistiques du Fantôme.");
        Check(new[]{soldier.MaxVitality,soldier.Mana,soldier.EffectiveAttackPower,soldier.EffectiveDefense,soldier.EffectiveMagicAttack,soldier.EffectiveMagicDefense,soldier.EffectiveSpeed,soldier.EffectiveFocus}
            .SequenceEqual(new[]{49,28,5,4,5,3,5,1})&&soldier.Skills.Count==0&&soldier.EnemyTalents==null,"35 % et aucun talent.");
        Check(new[]{ghost,soldier}.All(e=>ElementalCombatRules.Identity(e)==EmotionalType.Darkness&&ElementalCombatRules.Incoming(e,EmotionalType.Light).Multiplier>1),"Affinité Ténèbres.");
        var bag=new NativePrologueInventory();
        var run=PrologueFollyEncounter.StartWithEnemies("Alix",DateTimeOffset.UtcNow,bag,NativePrologueInventory.RelicBattleReceipt,[ghost]);
        var battle=run.RequireActiveTacticalCombat();
        var target=battle.Allies.First();
        var resolver=new CombatSkillEffectResolver();
        var clock=battle.StatusClockFor(target.Id.Value);
        resolver.Resolve(battle,ghost,GhostEnemySkills.TormentSkill(),[target]);
        var curse=target.StatusEffects.Single(e=>e.Key==GhostEnemySkills.Curse);
        Check(curse.Magnitude==7&&curse.IsMagnitudePercentOfMax&&curse.ExpiresAtTick-clock==5*CombatTime.TicksPerTurn&&curse.Stacks==1,"Malédiction 7 % des PV maximum sur 5 tours.");
        Check(target.EffectiveSpeed<target.BaseStatSnapshot.Speed,"Malédiction ralentit.");
        resolver.Resolve(battle,ghost,GhostEnemySkills.TormentSkill(),[target]);
        Check(target.StatusEffects.Count(e=>e.Key==GhostEnemySkills.Curse)==1&&target.StatusEffects.Single(e=>e.Key==GhostEnemySkills.Curse).Stacks==2,"Malédiction cumule ses dégâts, pas le ralentissement.");
        target.DebugSetVitals(target.MaxVitality,0);
        int expectedTick=target.PeekStatusPerTickAmount(target.StatusEffects.Single(e=>e.Key==GhostEnemySkills.Curse));
        Check(expectedTick>0&&expectedTick!=6,"Montant projeté calculé sur les PV maximum.");
        for(int i=1;i<=5;i++)
        {
            var ticks=target.TickStatusEffects(clock+i*CombatTime.TicksPerTurn);
            Check(ticks.Any(t=>t.EffectKey==GhostEnemySkills.Curse&&t.Amount==expectedTick)&&target.CurrentVitality==Math.Max(0,target.MaxVitality-expectedTick*i),"Tick de ténèbres calculé "+i);
        }
        Check(!target.StatusEffects.Any(e=>e.Key==GhostEnemySkills.Curse)&&target.EffectiveSpeed==target.BaseStatSnapshot.Speed,"Malédiction expire et la vitesse revient.");

        Check(battle.TrySummonGhostSoldier(ghost,soldier)&&battle.TrySummonGhostSoldier(ghost,GhostEnemySkills.CreateSoldier())&&!battle.TrySummonGhostSoldier(ghost,GhostEnemySkills.CreateSoldier()),"Deux invocations maximum simultanément.");
        Check(ExperienceRules.Introduction.Enemy(GhostEnemySkills.Ghost,2,"Rare")==75&&ExperienceRules.Introduction.Enemy(GhostEnemySkills.Soldier,1,"Common")==0,"Récompense fixe sans farm d’invocation.");
        GD.Print("EMPEROR_GHOST_RULES_OK");
    }
    async void Run(SceneTree tree)
    {
        try
        {
            VerifyRules();
            NativeProfile.Name="Alix";var bag=NativeProfile.Inventory=new NativePrologueInventory();
            bag.MarkTemplePresented();bag.IntroduceArtsFromStory();bag.ObserveLensRock();Check(bag.MoveLensRock(),"Accès sous-sol.");
            bag.FolieEncounters.MarkPresented();bag.ObserveLibraryBook();
            for(int i=1;i<=3;i++)Check(bag.ReadLibraryBook(i),"Livre requis.");
            var checkpoint=NativePrologueTravel.Destination("annexe-chambre-cachee",TempleAnnexLinks.Entrance,4,2);
            NativePrologueTravel.Pass(tree,checkpoint);
            await tree.ToSignal(tree,SceneTree.SignalName.SceneChanged);
            var room=(TempleAnnex)tree.CurrentScene!;room.VerifyRelicWalk();var battleFoot=room.AnnexBattleFoot;
            await tree.ToSignal(tree,SceneTree.SignalName.SceneChanged);
            var combat=(SideBattle)tree.CurrentScene!;combat.VerifyAnnexScreen();
            await tree.ToSignal(tree,SceneTree.SignalName.SceneChanged);
            await tree.ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            await tree.ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            var returned=(TempleAnnex)tree.CurrentScene!;
            var pending=NativeProfile.Inventory.Export();
            // The defeated-but-unclaimed snapshot must reopen the conversation
            // on a normal reload (including the old build's invisible dialog).
            var pendingSave=NativePrologueTravel.Destination("annexe-chambre-cachee",battleFoot,4,2);
            Check(NativePrologueSave.Valid(pendingSave)&&pending.RelicDefeated&&!NativeProfile.Inventory.RelicClaimed,"Checkpoint avant réplique sauvegardable.");
            await returned.VerifyRelicDialogue(battleFoot,verifyReward:false);
            NativePrologueTravel.ResumeEncounter(tree,pendingSave);
            await tree.ToSignal(tree,SceneTree.SignalName.SceneChanged);
            await tree.ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            await tree.ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            await ((TempleAnnex)tree.CurrentScene!).VerifyRelicDialogue(battleFoot);
            GD.Print("BATTLE_RETURN_POSITION_OK : aucune marche d’entrée, checkpoint post-victoire puis reprise de dialogue.");
            bag=NativePrologueInventory.Restore(NativeProfile.Inventory.Export());
            var item=bag.ForestGearItems.Single(g=>g.DefinitionKey==NoOoluthEquipment.EmperorTrinket);
            Check(!bag.EquipForest(item.Id,"mina")&&bag.EquipForest(item.Id,"porteur")&&bag.RelicClaimed,"Réservé au Porteur.");
            var next=PrologueFollyEncounter.Start("Alix",DateTimeOffset.UtcNow,bag).RequireActiveTacticalCombat();
            Check(next.HasEquipmentBehavior(next.Allies.First().Id.Value,GhostEnemySkills.TrinketBehavior),"Effet transmis au vrai combat.");
            var owner=next.Allies.First();
            Check(GhostEnemySkills.HasTrinket(next,owner,PorteurInnate.Skill())&&!GhostEnemySkills.HasTrinket(next,next.Allies.Skip(1).First(),PorteurInnate.Skill())&&
                !GhostEnemySkills.HasTrinket(next,owner,TacticalBasicAttack.Descriptor),"Seul Perce-nuit du Porteur est modifié.");

            GD.Print("EMPEROR_GHOST_QUEST_OK");tree.Quit();
        }
        catch(Exception ex){GD.PushError(ex.ToString());tree.Quit(1);}
    }
}
