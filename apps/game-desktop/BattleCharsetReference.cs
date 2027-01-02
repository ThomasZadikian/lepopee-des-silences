using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;

// Dedicated visual comparison with the four-versus-three campaign formation.
// Temporary developer encounter only; these controlled test numbers are not enemy
// sheets, progression, or a scenario connection. Commands use the real engine.
internal static class BattleCharsetReference
{
    internal const string Key="charset-reference-campaign", Horizon="lavis-horizon-proof";
    internal const string Arts="lavis-arts", Talents="lavis-talents", Analysis="lavis-analyse", Earth="lavis-earth-proof", Wind="lavis-wind-proof", MinaEarth="lavis-mina-earth-proof", MinaWind="lavis-mina-wind-proof", MinaDark="lavis-mina-dark-proof", HizumiLight="lavis-hizumi-light-proof", HizumiWater="lavis-hizumi-water-proof";
    internal static Run Start(string name,DateTimeOffset now,string preset=Key)
    {
        bool lavis=preset is Horizon or Arts or Talents or Analysis or Earth or Wind or MinaEarth or MinaWind or MinaDark or HizumiLight or HizumiWater;
        var player=Guid.NewGuid();
        var heroes=new (string Key,string Name,SideBattleRank Rank)[]
        {
            ("character.player.self",name,SideBattleRank.Front),
            ("character.mina","Mina Omoncul",preset==Horizon?SideBattleRank.Front:SideBattleRank.Middle),
            ("character.thomas","Satyr Omoncul",SideBattleRank.Middle),
            ("character.mane","Hizumi Mastore",SideBattleRank.Back)
        };
        var snapshots=heroes.Select((h,i)=>RunCharacterSnapshot.Create(Guid.NewGuid(),h.Key,h.Name,
            RunCharacterStatSnapshot.Create(95,12,6,0,40-i,0,0,30,0),[], emotionalRegisterCode:"Neutral")).ToArray();
        var matrix=ElementalCombatRules.Matrix;
        var site=MapNode.Create(NodeEventType.Combat,20,"training.no-loot",0,0,[]);
        var room=Room.Create(0,RoomType.Threshold,"Neutral",null,[site]);
        var run=Run.StartNew(player,preset,Room.InfiniteWayLayout,"training-no-markov",room,now,maxHp:95,currentHp:95,
            attack:12,defense:6,speed:40,mana:30,maxMana:30,emotionalAffinityMatrix:matrix,mode:RunMode.DeveloperCombatTraining);
        run.AttachPlayerSnapshot(RunPlayerSnapshot.Create(player,name,snapshots,now));
        run.SelectNode(site.Id.Value);
        var allies=snapshots.Select((s,i)=>(Combatant.Create(CombatantId.New(),s.DefinitionKey,s.DisplayName,
            CombatantSide.Player,"Protagonist",95,95,0,0,((preset is MinaWind or MinaDark)&&s.DefinitionKey=="character.mina"||(preset is HizumiLight or HizumiWater)&&s.DefinitionKey=="character.mane")?80:30,0,attackPower:12,defense:6,speed:(preset==Horizon&&s.DefinitionKey=="character.thomas")?220:((preset is MinaEarth or MinaWind or MinaDark)&&s.DefinitionKey=="character.mina"||(preset is HizumiLight or HizumiWater)&&s.DefinitionKey=="character.mane")?200:40-i,maxMana:((preset is MinaWind or MinaDark)&&s.DefinitionKey=="character.mina"||(preset is HizumiLight or HizumiWater)&&s.DefinitionKey=="character.mane")?80:30,
            skills:lavis ? s.DefinitionKey switch
            {
                "character.player.self"=>preset is Earth or MinaEarth?PorteurFireTalents.Skills(Enumerable.Range(1,5).Select(PorteurEarthTalents.Earth).ToArray()):preset==Wind?PorteurFireTalents.Skills(Enumerable.Range(1,5).Select(PorteurWindTalents.Wind).ToArray()):[PorteurInnate.Skill()],
                "character.mina"=>MinaCombatKit.Skills(preset==MinaEarth?Enumerable.Range(1,5).Select(MinaEarthTalents.Earth).ToArray():preset==MinaWind?Enumerable.Range(1,5).Select(MinaWindTalents.Wind).ToArray():preset==MinaDark?Enumerable.Range(1,5).Select(MinaDarkTalents.Dark).ToArray():[]),
                "character.thomas"=>SatyrTalents.Skills(preset==Horizon?Enumerable.Range(1,5).Select(SatyrTalents.Ice).Concat(new[]{SatyrTalents.Fire(1),SatyrTalents.Thunder(1)}).ToArray():[]),
                "character.mane"=>ManeTalents.Skills(preset==HizumiWater?Enumerable.Range(1,5).Select(HizumiWaterTalents.Water).ToArray():preset==HizumiLight?Enumerable.Range(1,5).Select(HizumiLightTalents.Light).ToArray():[]),
                _=>throw new InvalidOperationException(s.DefinitionKey)
            } : null,
            characterInstanceId:s.CharacterId,sourceDefinitionKey:s.DefinitionKey),new SideBattlePosition(heroes[i].Rank,i))).ToArray();
        var enemyData=new (string Key,string Name,SideBattleRank Rank)[]
        {
            ("developer.training.fist","Mannequin de frappe",SideBattleRank.Front),
            ("developer.enemy.training-warden","Mannequin de garde",SideBattleRank.Middle),
            ("developer.training.mage","Mannequin de magie",SideBattleRank.Back)
        };
        if(preset==Horizon)enemyData=[(PrologueEnemySkills.WatcherKey,"Veilleur",SideBattleRank.Front),(PrologueEnemySkills.ParticleKey,"Particule I",SideBattleRank.Middle),(PrologueEnemySkills.ParticleKey,"Particule II",SideBattleRank.Back)];
        var enemies=enemyData.Select((e,i)=>(preset==Analysis && i==1
            ? Combatant.CreateEnemy(e.Key,e.Name,"Guard",105,startingGuard:6,attackPower:9,defense:15,speed:7,magicDefense:60,mana:65,rarity:"Common",talentLoadout:AnalysisTalents(e.Rank))
            : preset==Horizon?HorizonEnemy(e.Key,e.Name,e.Rank,i)
            : Combatant.CreateEnemy(e.Key,e.Name,"Guard",preset is MinaWind or MinaDark or HizumiLight or HizumiWater?500:95,
            attackPower:9,defense:3,speed:15-i,mana:30,rarity:"Common",talentLoadout:preset==Analysis?AnalysisTalents(e.Rank):null),new SideBattlePosition(e.Rank,i))).ToArray();
        run.StartTacticalCombat(TacticalCombat.Create(CombatId.New(),run.Id,room.Id,site.Id,allies,enemies,now.UtcDateTime,
            canFlee:true,emotionalAffinityMatrix:matrix));
        if(lavis)
        {
            // Local to the disposable run. Never touch the campaign inventory or story flags.
            run.IntroduceArtsFromStory();
            var combat=run.RequireActiveTacticalCombat();
            var hero=combat.Allies.First();
            hero.DebugSetVitals(60,preset is Earth or Wind?30:0);
            if(preset is Earth or Wind)hero.ApplyEquipmentCombatModifiers(100,0,0);
            if(preset is HizumiLight or HizumiWater)
            {
                var hizumi=combat.Allies.Single(a=>a.SourceDefinitionKey=="character.mane");
                hizumi.ApplyStatusEffect(CombatStatusEffect.Create("test.light.accuracy","Précision de contrôle",StatusEffectKind.StatModifier,combat.StatusClockFor(hizumi.Id.Value),1,magnitude:100,stat:CombatStat.Accuracy,isPermanent:true));
                foreach(var ally in combat.Allies)ally.DebugSetVitals(60,0);
                hero.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Poison,combat.StatusClockFor(hero.Id.Value),combat.Enemies.First().Id.Value));
                hero.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Poison,combat.StatusClockFor(hero.Id.Value),combat.Enemies.First().Id.Value));
            }
            if(preset==MinaDark)
            {
                var mina=combat.Allies.Single(a=>a.SourceDefinitionKey=="character.mina");
                mina.ApplyStatusEffect(CombatStatusEffect.Create("test.dark.accuracy","Précision de contrôle",StatusEffectKind.StatModifier,combat.StatusClockFor(mina.Id.Value),1,magnitude:100,stat:CombatStat.Accuracy,isPermanent:true));
            }
            if(preset==MinaWind)
            {
                var mina=combat.Allies.Single(a=>a.SourceDefinitionKey=="character.mina");
                var foe=combat.Enemies.First();
                mina.DebugSetVitals(60,0);mina.SpendMana(20);
                mina.ApplyStatusEffect(CombatStatusEffect.Create("test.wind.accuracy","Précision de contrôle",StatusEffectKind.StatModifier,
                    combat.StatusClockFor(mina.Id.Value),1,magnitude:100,stat:CombatStat.Accuracy,isPermanent:true));
                foe.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Bleeding,combat.StatusClockFor(foe.Id.Value),mina.Id.Value));
                // Establish a real mixed-origin DoT in the disposable workshop only.
                foe.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Bleeding,combat.StatusClockFor(foe.Id.Value),hero.Id.Value));
            }
            if(preset==Horizon)
            {
                var satyr=combat.Allies.Single(a=>a.SourceDefinitionKey=="character.thomas");
                var mina=combat.Allies.Single(a=>a.SourceDefinitionKey=="character.mina");
                satyr.SpendMana(4);satyr.ApplyVitalityDamage(22);mina.ApplyVitalityDamage(46);
                void Apply(Combatant unit,SkillStatusEffectSpec spec,int stacks=1)
                {for(int j=0;j<stacks;j++)unit.ApplyStatusEffect(CampaignStatusCatalog.Create(spec,combat.StatusClockFor(unit.Id.Value)));}
                var w=combat.Enemies.ElementAt(0);var p=combat.Enemies.ElementAt(2);
                Apply(w,CampaignStatusCatalog.Burning,3);Apply(w,CampaignStatusCatalog.Poison,2);Apply(w,CampaignStatusCatalog.Curse,2);Apply(w,CampaignStatusCatalog.Bleeding,4);
                Apply(p,CampaignStatusCatalog.Slow);Apply(p,CampaignStatusCatalog.Weakness,3);Apply(p,CampaignStatusCatalog.Dazzled);Apply(p,CampaignStatusCatalog.Poison,2);
                Apply(p,CampaignStatusCatalog.Protection,2);Apply(p,CampaignStatusCatalog.Galvanized);Apply(p,CampaignStatusCatalog.Haste,2);Apply(p,CampaignStatusCatalog.Recovery,3);
                Apply(mina,CampaignStatusCatalog.Paralysis);Apply(mina,CampaignStatusCatalog.Poison,2);Apply(mina,CampaignStatusCatalog.Haste,2);Apply(mina,CampaignStatusCatalog.Recovery,3);
                foreach(var e in combat.Enemies)run.LearnAnalyzedEnemy(e.SourceDefinitionKey);
            }
            if(preset==Arts)
                hero.ApplyStatusEffect(CombatStatusEffect.Create("test.art.blind","Cécité",StatusEffectKind.Blind,
                    combat.StatusClockFor(hero.Id.Value),CombatTime.TicksPerTurn,sourceCombatantId:combat.Enemies.First().Id.Value));
        }
        // Test-only consumable exposes the actual SingleAlly targeting contract
        // in this isolated visual comparison (no effect on a campaign inventory).
        run.AddRunItem(RunItem.Create("test.reference.heal","Soin de contrôle","Objet temporaire de l’atelier",
            RunItemType.Consumable,RunItemRarity.Common,1,RunItemEffectType.Heal,10,isUsableInCombat:true));
        return run;
    }
    private static EnemyTalentLoadout AnalysisTalents(SideBattleRank rank)=>new(5,4,false,"Atelier de contrôle",rank,
        [new("Garde de contrôle","Fiche fictive de l’atelier, sans pouvoir scénaristique.","innate"),
         new("Résistance","Contrôle du descriptif et du changement d’onglet.","talent"),
         new("Observation","Contrôle de la présentation du talent.","talent"),
         new("Défense","Contrôle de la présentation du talent.","talent"),
         new("Vigilance","Contrôle de la présentation du talent.","talent")]);
    private static Combatant HorizonEnemy(string key,string name,SideBattleRank rank,int index)
    {
        // Six illustrative entries only in this disposable proof. No campaign catalogue mutations.
        var original=CampaignEnemyCatalog.Spawn(key);
        var entries=new EnemyTalentEntry[]{new(original.Skills.First().DisplayName,"Talent inné de la créature.","innate"),new("Regard funeste","Démonstration du registre de talents.","talent"),new("Maléfice","Altération de démonstration.","talent"),new("Souillure","Effet de démonstration.","talent"),new("Vigilance nocturne","Bonus passif de démonstration.","talent"),new("Faille du voile","Talent de démonstration.","talent")};
        var result=Combatant.CreateEnemy(key,name,"Guard",index==0?52:39,original.Skills,startingGuard:0,attackPower:11,defense:8,speed:14-index,focus:2,magicAttack:15,magicDefense:12,mana:38,sourceDefinitionKey:key,rarity:"Rare",talentLoadout:index==0?new EnemyTalentLoadout(5,5,false,"Preuve Horizon",rank,entries):original.EnemyTalents,authoredFinalStats:true);
        return result;
    }

}
