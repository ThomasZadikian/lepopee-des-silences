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

    internal static Run Start(string name,DateTimeOffset now,NativePrologueInventory inventory,int formation=0)
    {
        var p=PlayerCharacterStatBlock.CreateDefaultPorteur();
        var heroes=new List<(string Key,string Name,string Register,RunCharacterStatSnapshot Stats)>
        {
            ("porteur",name,"Neutral",RunCharacterStatSnapshot.Create(p.MaxVitality,p.AttackPower,p.Defense,p.StartingGuard,p.Speed,p.Initiative,p.Focus,p.Mana,p.Charge,p.MagicAttack,p.MagicDefense,p.Movement))
        };
        foreach(var entry in HallStarterRoster.Create().OrderBy(e=>e.Slug=="mane"?2:e.Slug=="thomas"?1:0))
        {
            var c=entry.Stats;
            heroes.Add((entry.Slug,entry.Slug switch {"mina"=>"Mina Omoncul","thomas"=>"Satyr Omoncul",_=>"Hizumi Mastore"},entry.Register,
                RunCharacterStatSnapshot.Create(c.MaxVitality,c.AttackPower,c.Defense,c.StartingGuard,c.Speed,c.Initiative,c.Focus,c.Mana,c.Charge,c.MagicAttack,c.MagicDefense)));
        }
        var snapshots=heroes.Select(h=>RunCharacterSnapshot.Create(Guid.NewGuid(),h.Key=="porteur"?"character.player.self":"character."+h.Key,h.Name,h.Stats,[],emotionalRegisterCode:h.Register)).ToArray();
        var player=Guid.NewGuid();
        var matrix=EmotionalAffinityMatrixSnapshot.Create("preview-prologue-neutral",
            from attack in Enum.GetValues<EmotionalType>() from defense in Enum.GetValues<EmotionalType>()
            select new EmotionalAffinityRuleSnapshot(attack,defense,DamageEffectiveness.Neutral,1));
        var site=MapNode.Create(NodeEventType.Combat,20,"training.no-loot",0,0,[]);
        var room=Room.Create(0,RoomType.Threshold,"Neutral",null,[site]);
        var run=Run.StartNew(player,Key,Room.InfiniteWayLayout,"intro",room,now,maxHp:p.MaxVitality,
            currentHp:Math.Max(1,inventory.VitalityFor("porteur")),attack:p.AttackPower,defense:p.Defense,speed:p.Speed,
            mana:inventory.ManaFor("porteur"),maxMana:p.Mana,emotionalAffinityMatrix:matrix,mode:RunMode.DeveloperCombatTraining);
        run.AttachPlayerSnapshot(RunPlayerSnapshot.Create(player,name,snapshots,now));
        run.SelectNode(site.Id.Value);
        var allies=snapshots.Select((s,i)=>
        {
            var v=heroes[i].Stats;
            return Combatant.Create(CombatantId.New(),s.DefinitionKey,s.DisplayName,CombatantSide.Player,"Protagonist",
                v.MaxVitality,inventory.VitalityFor(heroes[i].Key),v.StartingGuard,v.StartingGuard,inventory.ManaFor(heroes[i].Key),v.Charge,
                attackPower:v.AttackPower,defense:v.Defense,speed:v.Speed,focus:v.Focus,maxMana:v.Mana,magicAttack:v.MagicAttack,
                magicDefense:v.MagicDefense,movement:v.Movement,characterInstanceId:s.CharacterId,sourceDefinitionKey:s.DefinitionKey);
        }).ToArray();
        Combatant[] enemies=formation switch
        {
            0=>[PrologueEnemySkills.Watcher(),PrologueEnemySkills.Particle()],
            1=>[PrologueEnemySkills.Watcher()],
            2=>[PrologueEnemySkills.Particle(),PrologueEnemySkills.Particle()],
            3=>[PrologueEnemySkills.Watcher(),PrologueEnemySkills.Particle(),PrologueEnemySkills.Particle()],
            _=>throw new ArgumentOutOfRangeException(nameof(formation),"Formation de la Folie inconnue.")
        };
        var roster=new CombatRoster(allies,enemies,
            HitCounterDoubleDamageEnabled:false,FirstHitCriticalEnabled:false,LowHpDamageAmplificationEnabled:false,
            DotDurationExtensionTicks:0,DuelDamageAsymmetryEnabled:false,DotMagnitudeBonus:0,HealingBlocked:false,
            FalaiseWindEnabled:false,PostDeathBasicAttackOnlyEnabled:false,TapisPropreEnabled:false,ThirdCupHealCorruptionEnabled:false,
            PresentationsEnabled:false,MiroirEnabled:false,ForgottenSkillKey:null);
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
        resolver.Resolve(fight,hero,TacticalBasicAttack.Descriptor,[watcher]);
        resolver.Resolve(fight,hero,PorteurInnate.Skill(),[watcher]);
        if(watcher.CurrentVitality!=hp||watcher.Guard!=guard)throw new Exception("Disparition n’annule pas les dégâts directs.");
        int clock=fight.StatusClockFor(watcher.Id.Value);
        watcher.ApplyStatusEffect(CombatStatusEffect.Create("test.prologue.dot","Test périodique",StatusEffectKind.DamageOverTime,
            clock,CombatTime.TicksPerTurn,magnitude:3,tickInterval:CombatTime.TicksPerTurn));
        watcher.TickStatusEffects(clock+CombatTime.TicksPerTurn);
        if(watcher.CurrentVitality>=hp||PrologueEnemySkills.IsDisappeared(watcher))
            throw new Exception("Les dégâts périodiques et la durée de Disparition doivent rester effectifs.");
        int afterDot=watcher.CurrentVitality;
        resolver.Resolve(fight,hero,TacticalBasicAttack.Descriptor,[watcher]);
        if(watcher.CurrentVitality>=afterDot)throw new Exception("Le Veilleur reste intangible après Disparition.");
        var whisper=particle.Skills.Single();
        var targets=SideBattleTargeting.ResolveTargets(fight,particle,whisper,particle.Id.Value);
        if(targets.Count!=4||targets.Any(t=>t.Side!=CombatantSide.Player))throw new Exception("Chuchotement ne touche pas les quatre adversaires.");
        // Use the ordinary engine for all targets, including guard, misses and affinities.
        int before=targets.Sum(t=>t.CurrentVitality+t.Guard);
        resolver.Resolve(fight,particle,whisper,targets);
        int delta=before-targets.Sum(t=>t.CurrentVitality+t.Guard);
        if(delta<=0||delta>50)throw new Exception($"Chuchotement : dommages de zone incohérents ({delta}).");
        Godot.GD.Print("PROLOGUE_ENEMIES_OK : deux innés, immunité directe sans immunité périodique, ciblage et dégâts de zone.");
    }
}
