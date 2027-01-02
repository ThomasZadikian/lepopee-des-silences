using Godot;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Runs;

public partial class AnnexBestiaryProof : Node
{
    static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
    public override void _Ready()=>CallDeferred(nameof(Begin));
    void Begin()=>Run(GetTree());
    static readonly string[] Species=[AnnexEnemySkills.Porcelain,AnnexEnemySkills.Mue,AnnexEnemySkills.Lithophage];
    static TacticalCombat Fight(params AnnexEncounterLedger.Enemy[] enemies)
    {
        var inv=new NativePrologueInventory();
        var room=new AnnexEncounterLedger.Room("annexe-bibliotheque",45,1350,0,enemies);
        return PrologueFollyEncounter.StartAnnex("Alix",DateTimeOffset.UtcNow,inv,room).RequireActiveTacticalCombat();
    }
    static AnnexEncounterLedger.Enemy Spec(string key,int branch=0)=>new(key,branch,"Common");
    static void VerifyRules()
    {
        var stats=new[]{new[]{750,300,105,85,195,122,93,3},new[]{950,350,110,110,120,120,140,2},new[]{1250,250,100,205,95,140,60,2}};
        for(int i=0;i<Species.Length;i++)
        {
            var c=CampaignEnemyCatalog.Spawn(Species[i]);
            Check(new[]{c.MaxVitality,c.Mana,c.EffectiveAttackPower,c.EffectiveDefense,c.EffectiveMagicAttack,c.EffectiveMagicDefense,c.EffectiveSpeed,c.EffectiveFocus}.SequenceEqual(stats[i]),"Profil de base "+Species[i]);
            for(int branch=1;branch<=3;branch++)
            {
                var variant=CampaignEnemyCatalog.Spawn(Species[i],branch);
                Check(variant.EnemyTalents?.Entries.Count==2&&variant.EnemyTalents.Progression.Level==2&&variant.EnemyTalents.BranchRank==1,"Branche exclusive "+Species[i]);
            }
        }
        var resolver=new CombatSkillEffectResolver();
        var fight=Fight(Spec(AnnexEnemySkills.Porcelain,2),Spec(AnnexEnemySkills.Mue));
        var porcelain=fight.Enemies.First(c=>c.SourceDefinitionKey==AnnexEnemySkills.Porcelain);
        var mue=fight.Enemies.First(c=>c.SourceDefinitionKey==AnnexEnemySkills.Mue);
        porcelain.ApplyEquipmentCombatModifiers(100,0,0,criticalChanceBonusPercent:-100);
        mue.DebugSetVitals(40,0);
        resolver.Resolve(fight,porcelain,porcelain.Skills.Single(),[mue]);
        Check(mue.CurrentVitality==40+(int)Math.Round(mue.MaxVitality*.15)&&mue.StatusEffects.Any(e=>e.Key==AnnexEnemySkills.PasteStatus&&e.Magnitude==20&&e.ExpiresAtTick-fight.StatusClockFor(mue.Id.Value)==2*CombatTime.TicksPerTurn),"Recollage / Colle pâteuse");
        var toxic=Fight(Spec(AnnexEnemySkills.Porcelain,3));var caster=toxic.Enemies.Single();var victim=toxic.Allies.First();
        var poisonSkill=caster.Skills.Single();
        Check(poisonSkill.EffectType=="Debuff"&&victim.StatusEffects.Count==0,"Colle toxique remplace le soin");
        resolver.Resolve(toxic,caster,poisonSkill,[victim]);
        var poison=victim.StatusEffects.Single(e=>e.Key==AnnexEnemySkills.Poison);
        Check(poison.IsMagnitudePercentOfMax&&poison.Magnitude==7&&poison.ExpiresAtTick-toxic.StatusClockFor(victim.Id.Value)==5*CombatTime.TicksPerTurn,"Poison canonique");
        var target=Combatant.CreateEnemy("test.annex.poison","Cible","Training",100);
        target.ApplyStatusEffect(AnnexEnemySkills.CanonicalPoison(0));
        for(int i=1;i<=5;i++){target.TickStatusEffects(i*CombatTime.TicksPerTurn);Check(target.CurrentVitality==100-7*i,"Tick poison "+i);}
        Check(!target.StatusEffects.Any(),"Poison expire après cinq tours");
        target.ApplyStatusEffect(AnnexEnemySkills.CanonicalSlow(5*CombatTime.TicksPerTurn));
        Check(target.EffectiveSpeed==7,"Ralentissement 30 %");
        target.TickStatusEffects(10*CombatTime.TicksPerTurn);Check(target.EffectiveSpeed==10,"Ralentissement expire");
        var threaded=Fight(Spec(AnnexEnemySkills.Mue,2));
        var spider=threaded.Enemies.Single();var first=threaded.Allies.First();
        var targets=SideBattleTargeting.ResolveTargets(threaded,spider,spider.Skills.Single(),first.Id.Value);
        Check(targets.Count==2&&targets.Contains(first),"Branche filamentaire limitée à deux");
        spider.ApplyEquipmentCombatModifiers(100,0,0,criticalChanceBonusPercent:-100);
        resolver.Resolve(threaded,spider,spider.Skills.Single(),targets);
        Check(targets.All(t=>t.StatusEffects.Any(e=>e.Key==AnnexEnemySkills.Slow&&e.Magnitude==-30)),"Filaments applique le ralentissement aux deux cibles");
        var claw=AnnexEnemySkills.Create(AnnexEnemySkills.Lithophage,2);
        for(int i=0;i<6;i++)claw.ApplyDamage(1,physical:i%2==0);
        Check(claw.StatusEffects.Single(e=>e.Key==AnnexEnemySkills.Claw).Magnitude==12,"Griffe cumul illimité, pas de défense");
        var stone=AnnexEnemySkills.Create(AnnexEnemySkills.Lithophage,1);
        for(int i=0;i<6;i++)stone.ApplyDamage(1,physical:true);
        stone.ApplyDamage(1,physical:false);
        Check(AnnexEnemySkills.StoneCount(stone)==7&&stone.StatusEffects.Single(e=>e.Key==AnnexEnemySkills.StonePhysical).Magnitude==12&&stone.StatusEffects.Single(e=>e.Key==AnnexEnemySkills.StoneMagic).Magnitude==2,"Armure de pierre par catégorie");
        Check(AnnexEnemySkills.StoneThrow(AnnexEnemySkills.StoneCount(stone)).BasePower==14,"Jet de pierre puissance dynamique");
        AnnexEnemySkills.SpendStones(stone);Check(AnnexEnemySkills.StoneCount(stone)==0,"Consommation des pierres");
        var launch=Fight(Spec(AnnexEnemySkills.Lithophage,1));var launcher=launch.Enemies.Single();
        launcher.ApplyDamage(1,physical:true);launcher.ApplyDamage(1,physical:false);
        launcher.ApplyEquipmentCombatModifiers(100,0,0,criticalChanceBonusPercent:-100);
        int targetBefore=launch.Allies.First().CurrentVitality+launch.Allies.First().Guard;
        resolver.Resolve(launch,launcher,launcher.Skills.Single(),[launch.Allies.First()]);
        Check(AnnexEnemySkills.StoneCount(launcher)==0&&launch.Allies.First().CurrentVitality+launch.Allies.First().Guard<targetBefore,"Jet de pierre exécuté et armure consommée");
        Check(AnnexEnemySkills.Filaments(1).Key==AnnexEnemySkills.Silk&&AnnexEnemySkills.Filaments(1).StatusEffects.Single().Magnitude==-30,"Fil de soie conserve le ralentissement canonique");
        var ledger=new AnnexEncounterLedger();
        Check(!ledger.Observe("annexe-atelier",9999,1)&&ledger.Export().Length==0,"Aucun ennemi en sous-sol");
        ledger.Observe("annexe-bibliotheque",1,1);
        var original=ledger.Export();var restored=new AnnexEncounterLedger();restored.Restore(original);
        Check(AnnexEncounterLedger.Equivalent(original,restored.Export()),"Formation et distance conservées");
        restored.Observe("annexe-quartiers",1,1);
        Check(restored.Read("annexe-bibliotheque")!.Distance==1&&restored.Read("annexe-quartiers")!.Distance==1,"Compteurs indépendants");
        var burrowFight=Fight(Spec(AnnexEnemySkills.Lithophage,3));var litho=burrowFight.Enemies.Single();var attacker=burrowFight.Allies.First();
        resolver.Resolve(burrowFight,litho,litho.Skills.Single(),[litho]);
        Check(AnnexEnemySkills.IsBurrowed(litho)&&AnnexEnemySkills.MustEmerge(litho),"Tunnel actif");
        int hp=litho.CurrentVitality;
        resolver.Resolve(burrowFight,attacker,TacticalBasicAttack.Descriptor,[litho]);
        litho.ApplyDamage(10);Check(litho.CurrentVitality==hp,"Tunnel intouchable");
        litho.TickStatusEffects(burrowFight.StatusClockFor(litho.Id.Value)+CombatTime.TicksPerTurn);
        Check(!AnnexEnemySkills.IsBurrowed(litho)&&AnnexEnemySkills.MustEmerge(litho),"Sortie au tour suivant");
        AnnexEnemySkills.LeaveTunnel(litho);Check(!AnnexEnemySkills.MustEmerge(litho),"Surgissement consommé une seule fois");
        // Exercise recoil and drain using the actual resolver, no hand-calculated fake damage.
        foreach(var (species,branch,skillKey) in new[]{(AnnexEnemySkills.Porcelain,1,AnnexEnemySkills.Shard),(AnnexEnemySkills.Mue,3,AnnexEnemySkills.Gold)})
        {
            var battle=Fight(Spec(species,branch));var enemy=battle.Enemies.Single();var hero=battle.Allies.First();
            enemy.DebugSetVitals(enemy.MaxVitality/2,0);enemy.ApplyEquipmentCombatModifiers(100,0,0,criticalChanceBonusPercent:-100);
            int before=hero.CurrentVitality+hero.Guard,actorHp=enemy.CurrentVitality;
            resolver.Resolve(battle,enemy,enemy.Skills.Single(s=>s.Key==skillKey),[hero]);
            int delta=before-hero.CurrentVitality-hero.Guard;
            Check(delta>0&&enemy.CurrentVitality==actorHp+(int)Math.Round(delta*(branch==1?-.5m:.75m),MidpointRounding.AwayFromZero),"Recul / vol de vie "+species);
        }
        var tunnelInv=new NativePrologueInventory();
        var tunnelSpec=new AnnexEncounterLedger.Room("annexe-culte",45,1350,0,[Spec(AnnexEnemySkills.Lithophage,3)]);
        var tunnelSession=SideBattleSession.StartScenario(PrologueFollyEncounter.StartAnnex("Alix",DateTimeOffset.UtcNow,tunnelInv,tunnelSpec),tunnelInv);
        var events=tunnelSession.Opening.ToList();
        for(int i=0;i<30&&tunnelSession.View.Status=="Active"&&!events.Any(e=>e.SkillKey==AnnexEnemySkills.Emerge);i++)
            events.AddRange(tunnelSession.Send(new("pass",tunnelSession.View.ActiveCombatantId!.Value)).GetAwaiter().GetResult().Events);
        int t=events.FindIndex(e=>e.SkillKey==AnnexEnemySkills.Tunnel),r=events.FindIndex(e=>e.SkillKey==AnnexEnemySkills.Emerge);
        Check(t>=0&&r>t&&events[r].Automatic&&events[r].TargetId.HasValue&&events.Skip(t+1).Take(r-t-1).Any(e=>e.Kind=="Turn"),
            "Tunnel doit émerger au vrai tour suivant dans le rejeu.");
        GD.Print("ANNEX_TUNNEL_REPLAY_OK");
        // Test actual pre-Arts checkpoint transaction and a loss: no reward,
        // resource loss or different rarity may leak from the provisional copy.
        var live=new NativePrologueInventory();
        live.AnnexEncounters.Restore([new("annexe-bibliotheque",45,45*AnnexEncounterLedger.UnitsPerStep,0,[Spec(AnnexEnemySkills.Porcelain,1)])]);
        var snapshot=new NativePrologueSave.Snapshot(NativePrologueSave.Version,"annexe-bibliotheque","Alix",1200,1192,false,4,
            CampArrival:2,Bag:live.Export(),TempleLayout:8);
        var tx=CampaignBattleTransaction.Begin(live,snapshot,CampaignEncounters.Annex);
        var loss=tx.Session;var losing=loss.Run.RequireActiveTacticalCombat();
        foreach(var ally in losing.Allies)ally.DebugSetVitals(1,0);
        foreach(var enemy in losing.Enemies)enemy.ApplyEquipmentCombatModifiers(100,0,0,criticalChanceBonusPercent:-100);
        for(int i=0;i<60&&loss.View.Status=="Active";i++)loss.Send(new("pass",loss.View.ActiveCombatantId!.Value)).GetAwaiter().GetResult();
        Check(loss.View.Status=="Failed"&&tx.Finish(loss.View.Status)==null&&NativePrologueInventory.Equivalent(snapshot.Bag!,live.Export())&&live.AnnexEncounters.EncounterPending(snapshot.Scene),
            "Défaite conserve le véritable checkpoint, sa formation et ses ressources.");
        GD.Print("ANNEX_BESTIARY_DEFEAT_OK");
        // The real native command router must consume just one of the three
        // harvested mushrooms, never expose the old key, and show Ébloui.
        var harvest=new NativePrologueInventory();harvest.IntroduceArtsFromStory();
        harvest.ObserveLensRock();harvest.MoveLensRock();harvest.Grotto.Present();harvest.Grotto.Begin();harvest.Grotto.Complete();harvest.Grotto.FinishAftermath();
        Check(harvest.CompleteFernIntro(),"Précondition de récolte.");
        foreach(var site in NativePrologueInventory.FernMushroomSites)Check(harvest.Collect(site)!=null,"Champignon.");
        harvest.Collect(NativePrologueInventory.FolieKeySite);harvest.Collect(NativePrologueInventory.HerbSites[0]);
        var encounter=new AnnexEncounterLedger.Room("annexe-faille-nord",12,360,0,[Spec(PrologueEnemySkills.ParticleKey)]);
        var use=SideBattleSession.StartScenario(PrologueFollyEncounter.StartAnnex("Alix",DateTimeOffset.UtcNow,harvest,encounter),harvest);
        var liveBerry=use.View.UsableBattleItems.First(i=>i.DefinitionKey==LuminescentMushroom.Key);
        Check(use.View.UsableBattleItems.Count(i=>i.DefinitionKey==LuminescentMushroom.Key)==3&&
            use.View.UsableBattleItems.Any(i=>i.DefinitionKey==ClearingEncounter.HerbKey)&&
            use.View.UsableBattleItems.All(i=>i.DefinitionKey!=FolieFinds.OldKey)&&liveBerry.TargetingType=="SingleEnemy","Filtre des objets de combat.");
        var enemyId=use.View.Enemies.Single().Combatant.Id;
        var response=use.Send(new("item",use.View.ActiveCombatantId!.Value,enemyId,Item:liveBerry.ItemId)).GetAwaiter().GetResult();
        var condition=use.View.Enemies.Single().Combatant.StatusEffects.Single(e=>e.Key==CampaignStatusCatalog.DazzledKey);
        Check(harvest.Count(LuminescentMushroom.Key)==2&&use.View.UsableBattleItems.All(i=>i.ItemId!=liveBerry.ItemId)&&
            condition.Magnitude==-15&&condition.DisplayName=="Ébloui"&&response.Events.Any(e=>e.Kind=="Item"&&e.SkillKey==LuminescentMushroom.Key),
            "Utilisation réelle d’un champignon et altération affichée.");
        Check(NativePrologueInventory.Restore(harvest.Export()).Count(LuminescentMushroom.Key)==2,"Consommation persistante.");
        GD.Print("FERN_MUSHROOM_BATTLE_OK");
        GD.Print("ANNEX_BESTIARY_RULES_OK : 3 profils, 9 branches, Poison, Ralentissement, états cumulables et proportions.");
    }
    static async void Run(SceneTree tree)
    {
        try
        {
            VerifyRules();
            foreach(var key in new[]{"annexe-bibliotheque","annexe-quartiers","annexe-culte","annexe-faille-nord"})
            {
                NativeProfile.Name="Alix";var inventory=new NativePrologueInventory();
                NativeProfile.Inventory=inventory;
                inventory.MarkTemplePresented();
                bool cave=key=="annexe-faille-nord";
                if(cave)
                {
                    inventory.IntroduceArtsFromStory();inventory.ObserveLensRock();inventory.MoveLensRock();
                    inventory.Grotto.Present();inventory.Grotto.Begin();inventory.Grotto.Complete();inventory.Grotto.FinishAftermath();
                    Check(inventory.CompleteFernIntro(),"Précondition de Faille.");
                }
                var ledger=inventory.AnnexEncounters;
                // Fix an imminent, valid common encounter for a deterministic
                // real route. Each room uses its natural primary species.
                string species=key switch{"annexe-bibliotheque"=>Species[0],"annexe-quartiers"=>Species[1],"annexe-faille-nord"=>PrologueEnemySkills.ParticleKey,_=>Species[2]};
                int threshold=CampaignEncounterPopulation.Annex(key)!.Meter.MinimumSteps;
                ledger.Restore([new(key,threshold,threshold*AnnexEncounterLedger.UnitsPerStep-1,0,[Spec(species)])]);
                var save=NativePrologueTravel.Destination(key,TempleAnnexLinks.Find(key)!.Entry,4,2);
                NativePrologueTravel.Pass(tree,save);
                await tree.ToSignal(tree,SceneTree.SignalName.SceneChanged);
                var room=(TempleAnnex)tree.CurrentScene!;
                var foot=room.VerifyEncounterWalk();
                await tree.ToSignal(tree,SceneTree.SignalName.SceneChanged);
                var battle=(SideBattle)tree.CurrentScene!;
                // Full native screen, combat commands and victory UI.
                battle.VerifyAnnexScreen();
                await tree.ToSignal(tree,SceneTree.SignalName.SceneChanged);
                Check(tree.CurrentScene is TempleAnnex returned&&returned.RoomId==key["annexe-".Length..],"Retour de combat à la même annexe");
                var recovered=NativeProfile.Inventory;
                Check(recovered.AnnexEncounters.Read(key) is {Completed:1,Distance:0}&&recovered.ArtsIntroduced==cave&&
                    recovered.Experience.Read("porteur").Total>0,"XP, compteur, Arts toujours verrouillés");
                Check(((TempleAnnex)tree.CurrentScene!).AnnexBattleFoot==foot,"Retour exact à l’appui du combat.");
                GD.Print("ANNEX_BESTIARY_REAL_WALK_OK : "+key);
            }
            GD.Print("ANNEX_BESTIARY_FLOW_OK : 4 rencontres réelles, victoire, XP, reprise et isolement des Arts.");
            tree.Quit();
        }
        catch(Exception ex){GD.PushError(ex.ToString());tree.Quit(1);}
    }
}
