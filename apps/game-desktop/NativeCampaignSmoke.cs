using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.Player.Domain.Players;

using Godot;
using System.Reflection;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Contracts;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Players.Ports;
using Leds.SharedBuildingBlocks.Results;

public partial class NativeCampaignSmoke : Godot.Node
{
    // Fixtures only. A real campaign owner supplies its versioned local Catalog/Profile ports.
    public class PortFixture : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? m,object?[]? args) => m?.Name switch
        {
            "GetEnemyLootTableByKeyAsync" => Task.FromResult<CatalogEnemyLootTable?>(new("fixture.table","fixture.native.campaign","Fixture","Fixture","1",[new("fixture.herb",100)])),
            "GetEnemyDefinitionByKeyAsync" => Task.FromResult<CatalogEnemyDefinition?>(null),
            "GetItemDefinitionByKeyAsync" => Task.FromResult(Result<CatalogItemDefinitionSnapshot>.Success(
                new("fixture.herb","1","Herbe de contrôle","Objet temporaire de test",null,"consumable","", "Common",
                    "Consumable","Run","Stackable",10,true,true,EffectValue:10,EffectRunType:"Heal"))),
            _=>throw new NotSupportedException(m?.Name)
        };
    }
    public override async void _Ready()
    {
        var dir=Path.Combine(Path.GetTempPath(),"iw-campaign-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var file=Path.Combine(dir,"run.json");
        try
        {
            var catalog=DispatchProxy.Create<ICatalogContentGateway,PortFixture>();
            var profiles=DispatchProxy.Create<IPlayerProfileGateway,PortFixture>();
            var initial=Fixture("Porteur de contrôle",DateTimeOffset.UtcNow);
            var session=NativeCampaignSession.Create(file,initial,catalog,profiles,[]);
            var resumed=NativeCampaignSession.Resume(file,catalog,profiles);
            if(resumed.View.Id!=session.View.Id || resumed.View.ActiveCombatantId!=session.View.ActiveCombatantId || resumed.Opening.Count!=0)
                throw new Exception("Le combat actif doit reprendre sans ouverture.");
            if(resumed.Run.EmotionalAffinityMatrix.Version!=ElementalCombatRules.Version
                ||resumed.View.Allies.Single().Combatant.IncomingAffinities.Count!=9
                ||resumed.View.Allies.Single().Combatant.Skills.Single(s=>s.Key==PorteurInnate.Key).EmotionalRegister!="fire")
                throw new Exception("Migration élémentaire de l’ancienne sauvegarde non appliquée.");
            GD.Print("ELEMENTAL_SAVE_MIGRATION_OK");
            var actor=resumed.View.Allies.Single();
            if(actor.Combatant.Skills.All(s=>s.Key!=PorteurInnate.Key)||resumed.View.CounterGuard!=null)
                throw new Exception("Le talent inné de campagne doit survivre à la reprise.");
            var guardRequest=Guid.NewGuid();
            var guardOrder=new SideBattleSession.Order(TacticalBasicGuard.Key,actor.Combatant.Id);
            var guarded=await resumed.SendAsync(guardRequest,guardOrder);
            var mid=NativeCampaignSession.Resume(file,catalog,profiles);
            if(mid.View.RoundNumber!=guarded.Combat.RoundNumber || mid.View.ActiveCombatantId!=guarded.Combat.ActiveCombatantId
                || mid.Opening.Count!=0 || mid.View.Status!="Active")
                throw new Exception("Le tour actif ne reprend pas au bon état.");
            try{await session.SendAsync(Guid.NewGuid(),guardOrder);throw new Exception("Session périmée acceptée.");}
            catch(ConflictException){}
            var guardReplay=await mid.SendAsync(guardRequest,guardOrder);
            if(guardReplay.Combat.RoundNumber!=guarded.Combat.RoundNumber)
                throw new Exception("La garde a été rejouée.");
            actor=mid.View.Allies.Single();
            var target=actor.BasicAttack!.LegalTargetIds.Single();
            var request=Guid.NewGuid();
            var order=new SideBattleSession.Order(TacticalBasicAttack.Key,actor.Combatant.Id,target);
            var result=await mid.SendAsync(request,order);
            var terminal=NativeCampaignSession.Resume(file,catalog,profiles);
            var reward=terminal.PendingReward ?? throw new Exception("Offre de butin perdue.");
            if(result.Combat.Status!="Completed" || terminal.Run.ActiveCombatId!=null || reward.Choices.Count!=1 || !reward.Choices.Single().PayloadKey.Contains("fixture.herb"))
                throw new Exception("La résolution réelle du butin n’est pas appliquée.");
            var count=terminal.PendingEvents.Count;
            var award=terminal.PendingEvents.Single(x=>x.Type=="CombatVictoryPalaceShardsIntegrationEvent");
            if(count!=1 || award.Payload.GetProperty("Amount").GetInt32()!=reward.PalaceShardsAwarded
                || award.Payload.GetProperty("CombatId").GetGuid()!=result.Combat.Id)
                throw new Exception("Le crédit doit être mis en attente une seule fois avec le bon identifiant.");

            var replay=await terminal.SendAsync(request,order);
            if(replay.Combat.Id!=result.Combat.Id || terminal.PendingReward!.Id!=reward.Id || terminal.PendingEvents.Count!=count)
                throw new Exception("La victoire ne doit pas être rejouée.");
            try{await terminal.SendAsync(request,order with{Key="pass"});throw new Exception("Réemploi incohérent accepté.");}
            catch(ConflictException){}
            GD.Print("SIDE_BATTLE_RETRY_OK : reprise de la vraie session de campagne, requêtes idempotentes, identité non réutilisable.");
            try{await terminal.SelectRewardAsync(Guid.NewGuid(),Guid.NewGuid());throw new Exception("Choix étranger accepté.");}
            catch(ConflictException){}
            var rewardRequest=Guid.NewGuid();
            var choice=reward.Choices.Single().Id;
            var claim=await terminal.SelectRewardAsync(rewardRequest,choice);
            var saved=NativeCampaignSession.Resume(file,catalog,profiles);
            if(saved.PendingReward!=null || !saved.Run.RunItems.Any(i=>i.DefinitionKey=="fixture.herb"))
                throw new Exception("Le butin choisi doit être sauvegardé.");
            var replayClaim=await saved.SelectRewardAsync(rewardRequest,choice);
            if(replayClaim.RewardOffer.Id!=claim.RewardOffer.Id || saved.Run.RunItems.Count(i=>i.DefinitionKey=="fixture.herb")!=1 || saved.PendingEvents.Count!=1)
                throw new Exception("Le butin choisi a été attribué deux fois.");
            try{await saved.BeginNextEncounterAsync(Fixture("Autre profil",DateTimeOffset.UtcNow),[]);throw new Exception("Traversée étrangère acceptée.");}
            catch(ConflictException){}
            // Exercise the real SideBattle verdict/reward UI in an isolated second slot.
            var uiFile=Path.Combine(dir,"ui.json");
            var uiSession=NativeCampaignSession.Create(uiFile,Fixture("Porteur de contrôle",DateTimeOffset.UtcNow,PrologueEnemySkills.WatcherKey),catalog,profiles,[]);
            var uiActor=uiSession.View.Allies.Single();
            await uiSession.SendAsync(Guid.NewGuid(),new(TacticalBasicAttack.Key,uiActor.Combatant.Id,uiActor.BasicAttack!.LegalTargetIds.Single()));
            var ui=BattleScreen.CreateForSession(NativeCampaignSession.Resume(uiFile,catalog,profiles),
                BattleStage.PrologueEncounter,"Contrôle du combat");
            if(ui.SceneFilePath!=BattleScreen.ScenePath)throw new Exception("La campagne doit utiliser la scène unique.");
            AddChild(ui);await ui.VerifyCampaignRewardUi();
            var persistedUi=NativeCampaignSession.Resume(uiFile,catalog,profiles);
            if(persistedUi.PendingReward!=null||persistedUi.Run.RunItems.Count(i=>i.DefinitionKey=="fixture.herb")!=1)
                throw new Exception("Le choix du butin par l'interface ne correspond pas à la sauvegarde.");
            ui.QueueFree();
            GD.Print("NATIVE_CAMPAIGN_SMOKE_OK : reprise active, victoire, offre, sélection et répétition idempotente");
            GetTree().Quit();
        }
        catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
        finally{Directory.Delete(dir,true);}
    }
    private static Run Fixture(string name, DateTimeOffset now,string enemyKey="fixture.native.campaign")
    {
        var stats = PlayerCharacterStatBlock.CreateDefaultPorteur();
        var player = Guid.NewGuid();
        var member = RunCharacterSnapshot.Create(Guid.NewGuid(), "character.player.self", name,
            RunCharacterStatSnapshot.Create(stats.MaxVitality, stats.AttackPower, stats.Defense,
                stats.StartingGuard, stats.Speed, stats.Initiative, stats.Focus, stats.Mana, stats.Charge,
                stats.MagicAttack, stats.MagicDefense, stats.Movement), [], emotionalRegisterCode: "Neutral");
        var neutral = EmotionalAffinityMatrixSnapshot.Create("preview-clearing-neutral",
            from attack in ElementalCombatRules.LegacyTypes.ToArray()
            from defense in ElementalCombatRules.LegacyTypes.ToArray()
            select new EmotionalAffinityRuleSnapshot(attack, defense, DamageEffectiveness.Neutral, 1));
        // Internal encounter identifier for a disposable run, never an exploration route.
        var encounter = MapNode.Create(NodeEventType.Combat, 20, "fixture.native.loot", 0, 0, []);
        var room = Room.Create(0, RoomType.Threshold, "Neutral", null, [encounter]);
        var run = Run.StartNew(player, "native-campaign-smoke", Room.InfiniteWayLayout, "intro", room, now,
            maxHp: stats.MaxVitality, currentHp: stats.MaxVitality, attack: stats.AttackPower,
            defense: stats.Defense, speed: stats.Speed, mana: stats.Mana, maxMana: stats.Mana,
            emotionalAffinityMatrix: neutral, mode: RunMode.Normal);
        run.AttachPlayerSnapshot(RunPlayerSnapshot.Create(player, name, [member], now));
        run.SelectNode(encounter.Id.Value);
        var hero = Combatant.Create(CombatantId.New(), member.DefinitionKey, name, CombatantSide.Player,
            "Protagonist", stats.MaxVitality, stats.MaxVitality, stats.StartingGuard, stats.StartingGuard,
            stats.Mana, stats.Charge, attackPower: stats.AttackPower, defense: stats.Defense,
            speed: stats.Speed, focus: stats.Focus, maxMana: stats.Mana, magicAttack: stats.MagicAttack,
            magicDefense: stats.MagicDefense, movement: stats.Movement,
            characterInstanceId: member.CharacterId, sourceDefinitionKey: member.DefinitionKey);
        var bite = CombatantSkill.Create("skill.fixture.hit", "Frappe de contrôle", "Damage", "SingleEnemy", "Damage",
            0, 0, 10, tags: ["melee", "visual:claw"], category: "Physical", tacticalRange: 1,
            emotionalRegister: "Neutral");
        var target = Combatant.CreateEnemy(enemyKey, "Cible de contrôle", "Guard", maxVitality: 1,
            skills: [bite], attackPower: 9, defense: 1, speed: 1, mana: 8);
        var roster = new CombatRoster([hero], [target],
            HitCounterDoubleDamageEnabled: false, FirstHitCriticalEnabled: false,
            LowHpDamageAmplificationEnabled: false, DotDurationExtensionTicks: 0,
            DuelDamageAsymmetryEnabled: false, DotMagnitudeBonus: 0, HealingBlocked: false,
            FalaiseWindEnabled: false, PostDeathBasicAttackOnlyEnabled: false, TapisPropreEnabled: false,
            ThirdCupHealCorruptionEnabled: false, PresentationsEnabled: false, MiroirEnabled: false,
            ForgottenSkillKey: null);
        run.StartTacticalCombat(new TacticalCombatFactory().CreateFromRoster(
            CombatId.New(), roster, room, encounter.Id, run, now.UtcDateTime));
        return run;
    }
}
