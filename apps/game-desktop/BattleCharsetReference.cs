using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;

// Dedicated visual comparison with the archived four-versus-three Hall captures.
// Temporary developer encounter only; these controlled test numbers are not enemy
// sheets, progression, or a scenario connection. Commands use the real engine.
internal static class BattleCharsetReference
{
    internal const string Key="charset-reference-hall";
    internal const string Arts="lavis-arts", Talents="lavis-talents", Analysis="lavis-analyse", Earth="lavis-earth-proof", Wind="lavis-wind-proof", MinaEarth="lavis-mina-earth-proof", MinaWind="lavis-mina-wind-proof", MinaDark="lavis-mina-dark-proof", HizumiLight="lavis-hizumi-light-proof", HizumiWater="lavis-hizumi-water-proof";
    internal static Run Start(string name,DateTimeOffset now,string preset=Key)
    {
        bool lavis=preset is Arts or Talents or Analysis or Earth or Wind or MinaEarth or MinaWind or MinaDark or HizumiLight or HizumiWater;
        var player=Guid.NewGuid();
        var heroes=new (string Key,string Name,SideBattleRank Rank)[]
        {
            ("character.player.self",name,SideBattleRank.Front),
            ("character.mina","Mina Omoncul",SideBattleRank.Middle),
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
            CombatantSide.Player,"Protagonist",95,95,0,0,((preset is MinaWind or MinaDark)&&s.DefinitionKey=="character.mina"||(preset is HizumiLight or HizumiWater)&&s.DefinitionKey=="character.mane")?80:30,0,attackPower:12,defense:6,speed:((preset is MinaEarth or MinaWind or MinaDark)&&s.DefinitionKey=="character.mina"||(preset is HizumiLight or HizumiWater)&&s.DefinitionKey=="character.mane")?200:40-i,maxMana:((preset is MinaWind or MinaDark)&&s.DefinitionKey=="character.mina"||(preset is HizumiLight or HizumiWater)&&s.DefinitionKey=="character.mane")?80:30,
            skills:lavis ? s.DefinitionKey switch
            {
                "character.player.self"=>preset is Earth or MinaEarth?PorteurFireTalents.Skills(Enumerable.Range(1,5).Select(PorteurEarthTalents.Earth).ToArray()):preset==Wind?PorteurFireTalents.Skills(Enumerable.Range(1,5).Select(PorteurWindTalents.Wind).ToArray()):[PorteurInnate.Skill()],
                "character.mina"=>MinaCombatKit.Skills(preset==MinaEarth?Enumerable.Range(1,5).Select(MinaEarthTalents.Earth).ToArray():preset==MinaWind?Enumerable.Range(1,5).Select(MinaWindTalents.Wind).ToArray():preset==MinaDark?Enumerable.Range(1,5).Select(MinaDarkTalents.Dark).ToArray():[]),
                "character.thomas"=>SatyrTalents.Skills([]),
                "character.mane"=>ManeTalents.Skills(preset==HizumiWater?Enumerable.Range(1,5).Select(HizumiWaterTalents.Water).ToArray():preset==HizumiLight?Enumerable.Range(1,5).Select(HizumiLightTalents.Light).ToArray():[]),
                _=>throw new InvalidOperationException(s.DefinitionKey)
            } : null,
            characterInstanceId:s.CharacterId,sourceDefinitionKey:s.DefinitionKey),new SideBattlePosition(heroes[i].Rank,i))).ToArray();
        var enemyData=new (string Key,string Name,SideBattleRank Rank)[]
        {
            ("canon.enemy.porteur-plateau","Porteur de Plateau",SideBattleRank.Front),
            ("canon.enemy.sentinelle-seuil","Sentinelle",SideBattleRank.Middle),
            ("canon.enemy.majordome","Majordome",SideBattleRank.Back)
        };
        var enemies=enemyData.Select((e,i)=>(preset==Analysis && i==1
            ? Leds.GameEngine.Application.DevTools.DeveloperSentinelTraining.Create(5,"bastion","Rare")
            : Combatant.CreateEnemy(e.Key,e.Name,"Guard",preset is MinaWind or MinaDark or HizumiLight or HizumiWater?500:95,
            attackPower:9,defense:3,speed:15-i,mana:30,rarity:"Common"),new SideBattlePosition(e.Rank,i))).ToArray();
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
}
