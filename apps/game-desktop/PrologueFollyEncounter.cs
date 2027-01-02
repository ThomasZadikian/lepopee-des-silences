using Godot;
using Leds.Catalog.Domain.Npcs;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.Player.Domain.Players;

/// <summary>Authored prologue encounter shared by real exploration and preview.
/// Preview uses an entirely separate inventory instead of the active saved game.</summary>
internal static class PrologueFollyEncounter
{
    internal const string Key="intro-veilleur-particule";
    internal static SideBattleSession Preview()
    {
        var inventory=new NativePrologueInventory();
        inventory.IntroduceArtsFromStory();
        return SideBattleSession.StartScenario(Start(NativeProfile.DisplayName,DateTimeOffset.UtcNow,inventory),inventory);
    }

    internal static Run Start(string name,DateTimeOffset now,NativePrologueInventory inventory,int formation=0,bool liveEncounter=false)
    {
        Combatant[] enemies=CampaignEncounterPopulation.Folie(formation).Select(key=>CampaignEnemyCatalog.Spawn(key)).ToArray();
        return StartWithEnemies(name,now,inventory,Key,enemies,liveEncounter:liveEncounter);
    }

    internal static Run StartHunter(string name,DateTimeOffset now,NativePrologueInventory inventory,bool liveEncounter=false)
        =>StartWithEnemies(name,now,inventory,MarshHunter.Key,[CampaignEnemyCatalog.Spawn(MarshHunter.Key)],liveEncounter:liveEncounter);

    internal static Run StartSalamander(string name,DateTimeOffset now,NativePrologueInventory inventory,bool liveEncounter=false)
        =>StartWithEnemies(name,now,inventory,"intro-salamandre",[CampaignEnemyCatalog.Spawn(PrologueEnemySkills.SalamanderKey)],liveEncounter:liveEncounter);

    internal static Run StartAnnex(string name,DateTimeOffset now,NativePrologueInventory inventory,AnnexEncounterLedger.Room encounter,bool liveEncounter=false)
        =>StartWithEnemies(name,now,inventory,AnnexEncounterLedger.Receipt(encounter),
            encounter.Enemies.Select(e=>CampaignEnemyCatalog.Find(e.Species)?.Variants==true?CampaignEnemyCatalog.Spawn(e.Species,e.Branch,e.Rarity):CampaignEnemyCatalog.Spawn(e.Species)).ToArray(),liveEncounter:liveEncounter);

    internal static Run StartWithEnemies(string name,DateTimeOffset now,NativePrologueInventory inventory,string seed,Combatant[] enemies,
        (string Owner,IReadOnlyCollection<string> Keys)? previewTalents=null,bool liveEncounter=false)
    {
        int? DraftPoints(string key)=>previewTalents is {} draft&&draft.Owner==(key=="porteur"?"character.player.self":"character."+key)?draft.Keys.Count:null;
        var p=inventory.EffectiveStatsFor("porteur",DraftPoints("porteur"));
        var heroes=new List<(string Key,string Name,string Register,RunCharacterStatSnapshot Stats)>
        {
            ("porteur",name,"Neutral",RunCharacterStatSnapshot.Create(p.MaxVitality,p.AttackPower,p.Defense,p.StartingGuard,p.Speed,p.Initiative,p.Focus,p.Mana,p.Charge,p.MagicAttack,p.MagicDefense,p.Movement))
        };
        foreach(var entry in CampaignStarterRoster.Create().OrderBy(e=>e.Slug=="mane"?2:e.Slug=="thomas"?1:0))
        {
            if(seed==MarshHunter.Key&&entry.Slug=="mane")continue;
            var c=inventory.EffectiveStatsFor(entry.Slug,DraftPoints(entry.Slug));
            heroes.Add((entry.Slug,entry.Slug switch {"mina"=>"Mina Omoncul","thomas"=>"Satyr Omoncul",_=>"Hizumi Mastore"},"Neutral",
                RunCharacterStatSnapshot.Create(c.MaxVitality,c.AttackPower,c.Defense,c.StartingGuard,c.Speed,c.Initiative,c.Focus,c.Mana,c.Charge,c.MagicAttack,c.MagicDefense)));
        }
        var snapshots=heroes.Select(h=>RunCharacterSnapshot.Create(Guid.NewGuid(),h.Key=="porteur"?"character.player.self":"character."+h.Key,h.Name,h.Stats,[],emotionalRegisterCode:h.Register)).ToArray();
        foreach(var member in snapshots)
            member.ReplaceTalentKeys(previewTalents is {} preview && member.DefinitionKey==preview.Owner
                ?preview.Keys:inventory.Experience.Read(member.DefinitionKey).Talents);
        var player=Guid.NewGuid();
        var matrix=ElementalCombatRules.Matrix;
        var site=MapNode.Create(NodeEventType.Combat,20,"training.no-loot",0,0,[]);
        var room=Room.Create(0,RoomType.Threshold,"Neutral",null,[site]);
        var run=Run.StartNew(player,seed,Room.InfiniteWayLayout,"intro",room,now,maxHp:inventory.MaxVitalityFor("porteur"),
            currentHp:Math.Max(1,inventory.VitalityFor("porteur")),attack:p.AttackPower,defense:p.Defense,speed:p.Speed,
            mana:inventory.ManaFor("porteur"),maxMana:p.Mana,emotionalAffinityMatrix:matrix,mode:RunMode.DeveloperCombatTraining);
        run.AttachPlayerSnapshot(RunPlayerSnapshot.Create(player,name,snapshots,now));
        run.SelectNode(site.Id.Value);
        var allies=snapshots.Select((s,i)=>
        {
            var v=heroes[i].Stats;
            var ally=Combatant.Create(CombatantId.New(),s.DefinitionKey,s.DisplayName,CombatantSide.Player,"Protagonist",
                v.MaxVitality,Math.Min(v.MaxVitality,inventory.VitalityFor(heroes[i].Key)),v.StartingGuard,v.StartingGuard,Math.Min(v.Mana,inventory.ManaFor(heroes[i].Key)),v.Charge,
                attackPower:v.AttackPower,defense:v.Defense,speed:v.Speed,focus:v.Focus,maxMana:v.Mana,magicAttack:v.MagicAttack,
                magicDefense:v.MagicDefense,movement:v.Movement,characterInstanceId:s.CharacterId,sourceDefinitionKey:s.DefinitionKey);
            if(heroes[i].Key=="porteur"&&inventory.EquippedForest("porteur",Leds.Catalog.Domain.Items.ForestSlot.Relic)?.DefinitionKey==Leds.Catalog.Domain.Items.NoOoluthEquipment.EmperorTrinket)
                ally.ApplyEquipmentBehavior(GhostEnemySkills.TrinketBehavior,Leds.Catalog.Domain.Items.NoOoluthEquipment.EmperorTrinket);
            int evasion=inventory.GearBonuses(heroes[i].Key).Evasion;
            if(evasion>0)ally.ApplyStatusEffect(CombatStatusEffect.Create(Combatant.EquipmentEvasionKey,"Esquive de l’équipement",StatusEffectKind.StatModifier,0,1,evasion,stat:CombatStat.Evasion,isPermanent:true));
            return ally;
        }).ToArray();
        if(liveEncounter)
            foreach(var enemy in enemies)enemy.ApplyCampaignEncounterVariance(Random.Shared.Next(-3,4));
        var roster=new CombatRoster(allies,enemies,
            HitCounterDoubleDamageEnabled:false,FirstHitCriticalEnabled:false,LowHpDamageAmplificationEnabled:false,
            DotDurationExtensionTicks:0,DuelDamageAsymmetryEnabled:false,DotMagnitudeBonus:0,HealingBlocked:false,
            FalaiseWindEnabled:false,PostDeathBasicAttackOnlyEnabled:false,TapisPropreEnabled:false,ThirdCupHealCorruptionEnabled:false,
            PresentationsEnabled:false,MiroirEnabled:false,ForgottenSkillKey:null,CampaignBalance:true,CampaignFleeAllowed:liveEncounter);
        run.StartTacticalCombat(new TacticalCombatFactory().CreateFromRoster(CombatId.New(),roster,room,site.Id,run,now.UtcDateTime));
        return run;
    }

    internal static void Verify()
    {
        var inventory=new NativePrologueInventory();
        var run=Start("Test Hisore",DateTimeOffset.UtcNow,inventory);
        var fight=run.RequireActiveTacticalCombat();
        var watcher=fight.Enemies.Single(e=>e.SourceKey==PrologueEnemySkills.WatcherKey);
        var particle=fight.Enemies.Single(e=>e.SourceKey==PrologueEnemySkills.ParticleKey);
        var hero=fight.Allies.First();
        var resolver=new CombatSkillEffectResolver();
        if(watcher.Skills.Count!=1||particle.Skills.Count!=1)throw new Exception("Le bestiaire du prologue doit conserver uniquement les innés.");
        var vanish=watcher.Skills.Single();
        resolver.Resolve(fight,watcher,vanish,[watcher]);
        if(!PrologueEnemySkills.IsDisappeared(watcher))throw new Exception("Disparition non appliquée.");
        int hp=watcher.CurrentVitality,guard=watcher.Guard;
        int clock=fight.StatusClockFor(watcher.Id.Value);
        watcher.ApplyStatusEffect(CombatStatusEffect.Create("test.prologue.dot","Test périodique",StatusEffectKind.DamageOverTime,
            clock,CombatTime.TicksPerTurn,magnitude:3,tickInterval:CombatTime.TicksPerTurn));
        watcher.TickStatusEffects(clock+CombatTime.TicksPerTurn);
        if(watcher.CurrentVitality>=hp||!PrologueEnemySkills.IsDisappeared(watcher))
            throw new Exception("Les dégâts périodiques ne consomment pas la Disparition.");
        int afterDot=watcher.CurrentVitality;
        resolver.Resolve(fight,hero,TacticalBasicAttack.Descriptor,[watcher]);
        if(watcher.CurrentVitality!=afterDot||watcher.Guard!=guard||PrologueEnemySkills.IsDisappeared(watcher))
            throw new Exception("La première attaque doit consommer Disparition sans dégât.");
        resolver.Resolve(fight,hero,TacticalBasicAttack.Descriptor,[watcher]);
        if(watcher.CurrentVitality>=afterDot)throw new Exception("Le Veilleur reste intangible après la première attaque.");
        GD.Print("DISAPPEAR_ONE_HIT_OK : périodiques, première attaque absorbée, retour de la cible.");
        var whisper=particle.Skills.Single();
        var targets=SideBattleTargeting.ResolveTargets(fight,particle,whisper,particle.Id.Value);
        if(targets.Count!=4||targets.Any(t=>t.Side!=CombatantSide.Player))throw new Exception("Chuchotement ne touche pas les quatre adversaires.");
        // Use the ordinary engine for all targets, including guard, misses and affinities.
        int before=targets.Sum(t=>t.CurrentVitality+t.Guard);
        resolver.Resolve(fight,particle,whisper,targets);
        int delta=before-targets.Sum(t=>t.CurrentVitality+t.Guard);
        if(delta<=0||delta>targets.Sum(t=>CampaignCombatBalance.Damage(whisper.BasePower,particle.EffectiveMagicAttack,t.EffectiveMagicDefense))*2)throw new Exception($"Chuchotement : dommages de zone incohérents ({delta}).");
        var giant=StartSalamander("Test Hisore",DateTimeOffset.UtcNow,inventory).RequireActiveTacticalCombat();
        var salamander=giant.Enemies.Single();
        if(salamander.DisplayName!="Salamandre géante"||salamander.MaxVitality!=1320||salamander.MaxMana!=513||salamander.Mana!=513||giant.RankOf(salamander)!=SideBattleRank.Middle||salamander.Rarity!="Uncommon"||
           salamander.EnemyTalents?.Progression.Level!=2||salamander.EffectiveAttackPower!=147||
           salamander.EffectiveDefense!=235||salamander.EffectiveMagicAttack!=205||salamander.EffectiveMagicDefense!=148||
           salamander.EffectiveSpeed!=145||salamander.EffectiveFocus!=3)
            throw new Exception("Caractéristiques définitives de la Salamandre géante absentes.");
        if(salamander.Skills.Single().ManaCost!=80||salamander.Skills.Single().BasePower!=9||salamander.Skills.Single().DisplayName!="Gerbe de flamme"||ElementalCombatRules.SkillElement(salamander.Skills.Single())!=EmotionalType.Fire||
           salamander.EnemyTalents.Entries.Count!=2||!salamander.EnemyTalents.Entries.Any(e=>e.Name=="Aura brûlante"))
            throw new Exception("Talents de la Salamandre géante absents.");
        foreach(var ally in giant.Allies)
        {
            var expected=ally.SourceDefinitionKey switch
            {
                "character.player.self"=>SideBattleRank.Front,"character.mane"=>SideBattleRank.Back,
                "character.mina" or "character.thomas"=>SideBattleRank.Middle,
                _=>throw new Exception("Héros de campagne inconnu.")
            };
            if(giant.RankOf(ally)!=expected)throw new Exception("Rang de départ du héros incorrect : "+ally.SourceDefinitionKey);
        }
        var session=SideBattleSession.StartScenario(StartSalamander("Test Hisore",DateTimeOffset.UtcNow,inventory),inventory);
        var actual=session.Run.RequireActiveTacticalCombat();
        var boss=actual.Enemies.Single();
        var flame=boss.Skills.Single();
        if(SideBattleTargeting.ResolveTargets(actual,boss,flame,boss.Id.Value).Count!=4)
            throw new Exception("La gerbe de flamme ne couvre pas les quatre rangs adverses.");
        int pulses=0,casts=0,actions=0;
        var seen=new List<Leds.GameEngine.Application.Combats.Dtos.TacticalCombatEventDto>(session.Opening);
        while(session.View.Status=="Active"&&pulses<2&&actions++<20)
        {
            var response=session.Send(new("pass",session.View.ActiveCombatantId!.Value)).GetAwaiter().GetResult();
            seen.AddRange(response.Events);
            pulses=seen.Count(e=>e.SkillKey==PrologueEnemySkills.BurningAura);
        }
        foreach(var pulse in seen.Where(e=>e.SkillKey==PrologueEnemySkills.BurningAura))
            if(!pulse.Automatic||pulse.ActorId!=boss.Id.Value||pulse.Impacts.Count!=4||
               pulse.Impacts.Any(i=>i.VitalityDelta+i.GuardAbsorbed!=CampaignCombatBalance.Damage(CampaignCombatBalance.AuraPower,boss.EffectiveMagicAttack,actual.Allies.Single(a=>a.Id.Value==i.CombatantId).EffectiveMagicDefense)||i.PeriodicEffect?.EffectKey!=PrologueEnemySkills.BurningAura))
                throw new Exception("L’aura doit être un effet léger distinct, automatique et global.");
        casts=seen.Count(e=>e.SkillKey==PrologueEnemySkills.FlameBreath&&e.Impacts.Count==4);
        if(pulses!=2||casts<1||seen.Count(e=>e.ActorId==boss.Id.Value&&e.Kind=="Turn")!=pulses)
            throw new Exception("Aura ou gerbe non exécutée durant deux tours ennemis réels.");
        Godot.GD.Print("GIANT_SALAMANDER_OK : niveau, rareté, 1 320 PV, 513 PM, Feu, quatre cibles, rangs de départ, aura passive à chaque tour.");
        Godot.GD.Print("PROLOGUE_ENEMIES_OK : deux innés, immunité directe sans immunité périodique, ciblage et dégâts de zone.");
    }
}
