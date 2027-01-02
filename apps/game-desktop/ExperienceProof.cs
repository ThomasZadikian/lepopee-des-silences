using Godot;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Progression;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Runs.ChangeRunTalents;
using Leds.GameEngine.Domain.Combats.Tactical;
using System.Text.Json;
using Leds.GameEngine.Domain.Runs;

internal static class ExperienceProof
{
    static void Check(bool condition,string message)
    {
        if(!condition)throw new InvalidOperationException(message);
    }

    internal static void Verify()
    {
        NativeForestEquipmentProof.VerifyPrologue();
        CampaignContentProof.Verify();
        CampaignPerformanceProof.VerifyQuests();
        var rules=new ExperienceRules([1000,2000,3500],new Dictionary<string,int>{{"test",25}});
        string[] grades=["Common","Uncommon","Rare","Epic","Legendary","Chromatic"];
        decimal[] factors=[1,1.25m,1.75m,2.25m,2.75m,3.25m];
        for(int level=1;level<=7;level++)
        for(int i=0;i<grades.Length;i++)
            Check(rules.Enemy("test",level,grades[i])==Math.Round(25*(1+.15m*(level-1))*factors[i],MidpointRounding.AwayFromZero),
                "Rareté ou niveau incorrect.");
        Check(rules.Enemy("test",3,"Rare")==57&&rules.Enemy("test",7,"Legendary")==131&&
            rules.Victory(180,45)==234&&rules.Victory(180,-3)==180,"Arrondi ou plafond incorrect.");
        var bag=new NativePrologueInventory();
        var observationXp=new JourneyExperience();
        observationXp.Discover("premier-palier",DiscoveryKind.Quest,["mina"],1000);
        observationXp.Discover("second-palier",DiscoveryKind.Quest,["thomas"],3000);
        var observation=observationXp.Discover("observation-test",DiscoveryKind.Observation,["porteur","mina","thomas","mina"]);
        Check(observationXp.DiscoveryPercent(DiscoveryKind.Observation)==.5m&&ObservationMarker.FormatPercent(.5m)=="0,5"&&
            observation.Select(g=>g.Amount).SequenceEqual([5,10,18])&&
            observationXp.Discover("observation-test",DiscoveryKind.Observation,["porteur"]).Count==0,
            "Une observation verse 0,5 % du palier individuel une seule fois.");
        var xp=bag.Experience;
        xp.Discover("first",DiscoveryKind.Quest,["porteur"],985);
        xp.Discover("second",DiscoveryKind.Quest,["mina"],3000);
        xp.Discover("third",DiscoveryKind.Quest,["thomas"],1000);
        var secret=xp.Discover("lake.chest",DiscoveryKind.SeasonalSecret,["porteur","mina","thomas","mina"]);
        Check(secret.Select(x=>x.Amount).SequenceEqual([40,140,80])&&xp.Read("porteur").Remainder==25&&
            xp.Read("porteur").Available==1&&xp.Read("mina").Available==2&&xp.Read("mane").Total==0,
            "Partage, surplus ou personnage absent incorrect.");
        var before=bag.Export();
        var save=JsonSerializer.Deserialize<NativePrologueInventory.Snapshot>(JsonSerializer.Serialize(before))!;
        var restored=NativePrologueInventory.Restore(save);
        Check(NativePrologueInventory.Equivalent(before,restored.Export())&&
            restored.Experience.Discover("lake.chest",DiscoveryKind.SeasonalSecret,["mane","porteur"]).Count==0,
            "Secret attribué deux fois au retour de saison.");
        Check(NativePrologueInventory.Restore(save with { Experience=null }).Experience.Read("mina").Total==0,
            "Ancienne sauvegarde refusée.");
        var bad=save.Experience!.Heroes[0] with {Available=99};
        Check(!NativePrologueInventory.Valid(save with{Experience=save.Experience with {Heroes=[bad]}}),"Solde impossible accepté.");
        var tree=HeroTalentTrees.For("character.player.self")!;
        var selection=tree.Rings[0].First(t=>t.Requires.Count==0).Talent.Key;
        xp.SelectTalents("porteur",[selection],false);
        Check(xp.Read("porteur").Available==0&&xp.Read("porteur").Total==1025,"Coût du talent.");
        try{xp.SelectTalents("porteur",[],true);throw new Exception("Changement en combat.");}catch(ConflictException){}
        try{new JourneyExperience().SelectTalents("porteur",[selection],false);throw new Exception("Talent gratuit.");}catch(ConflictException){}
        var spent=NativePrologueInventory.Restore(bag.Export());
        Check(spent.Experience.Read("porteur").Talents.Single()==selection,"Talent perdu à la reprise.");
        spent.IntroduceArtsFromStory();
        var built=PrologueFollyEncounter.Start("Test",DateTimeOffset.UtcNow,spent);
        Check(built.PlayerSnapshot!.Characters.First().TalentKeys.SequenceEqual([selection])&&
            built.RequireActiveTacticalCombat().PorteurTalentProgression.Level==2,"Investissement absent du combat.");
        xp.SelectTalents("porteur",[],false);
        Check(xp.Read("porteur").Available==1,"Point non restitué.");
        var lone=new NativePrologueInventory();
        lone.Collect(NativePrologueInventory.CrystalSites[0],["porteur"]);
        Check(lone.Experience.Read("porteur").Total==10&&lone.Experience.Read("mina").Total==0,"Recrutement anticipé.");
        foreach(string key in new[]{"porteur","mane","thomas","mina"})
        {
            var full=new JourneyExperience();
            full.Discover("end",DiscoveryKind.Quest,[key],100000);
            var plan=full.PlanTalents(key);
            Check(plan.Level==1&&plan.Hero.Available==8,"Niveau attribué sans investissement.");
            while(plan.Hero.Available>0&&plan.Choices.Length>0)
            {
                var choice=plan.Choices.First();
                var next=full.PlanTalents(key,[..plan.Hero.Talents,choice.Talent.Key]);
                Check(next.Hero.Available==plan.Hero.Available-1&&next.Level==1+next.Hero.Talents.Length,
                    "Coût du final ou niveau de combat incorrect.");
                plan=next;
            }
            var talentTree=HeroTalentTrees.For(plan.Hero.Owner)!;
            Check(talentTree.Capstone==null&&talentTree.Heroic==null&&plan.Hero.Talents.Length==5&&plan.Level==6&&plan.Hero.Available==3
                &&full.Read(key).Talents.Length==0,"Parcours incomplet ou modifié avant validation.");
        }
        GD.Print("JOURNEY_XP_OK");
        VerifyTempleExploration();
        VerifyLibraryQuest();
        VerifySilentPrayer();
        VerifyCampAndTempleQuests();
        VerifyContributions();
    }

    static void VerifyTempleExploration()
    {
        var bag=new NativePrologueInventory();
        bag.IntroduceArtsFromStory();
        Check(!QuestRegistry.Prologue("Entrée",bag,"Camp").Any(q=>q.Id=="temple-exploration"),"Quête avant le temple.");
        var link=TempleAnnexLinks.Find("annexe-bibliotheque")!;
        var legacy=new NativePrologueSave.Snapshot(NativePrologueSave.Version,link.Key,"Alix",1200,1192,false,4,CampArrival:2,Bag:bag.Export(),TempleLayout:8);
        Check(NativePrologueSave.Valid(legacy)&&link.Layout==14&&link.RestoreFoot(legacy).X==992&&link.RestoreFoot(legacy).Y<1000,"Reprise de la bibliothèque avant son redimensionnement.");
        var rooms=NativePrologueInventory.TempleRoomKeys;
        Check(rooms.Length==11,"Nombre réel de salles du temple.");
        bag.VisitTempleRoom("temple");
        var temple=QuestRegistry.Prologue("Visiter",bag,"Vestibule").Single(q=>q.Id=="temple-exploration");
        Check(temple.Objective=="1/11"&&temple.Progress is {Current:1,Target:11,Description:""},"Compteur initial, projection structurée sans solution.");
        bag.VisitTempleRoom("temple");
        Check(bag.TempleRoomsVisited==1&&bag.ForestGearItems.Count==0,"Une même salle n’avance pas le compteur.");
        foreach(var room in rooms.Where(r=>r!="temple").SkipLast(1))bag.VisitTempleRoom(room);
        var saved=NativePrologueInventory.Restore(bag.Export());
        Check(saved.TempleRoomsVisited==10&&saved.ForestGearItems.Count==0,"Progression persistante avant la fin.");
        var last=rooms.Last();
        saved.VisitTempleRoom(last);
        Check(saved.TempleRoomsVisited==11&&saved.ForestGearItems.Count==4&&saved.Experience.Read("porteur").Total==100&&saved.Experience.Read("mane").Total==100&&saved.Experience.Read("thomas").Total==100&&saved.Experience.Read("mina").Total==100,"Récompenses de la quête.");
        Check(saved.ForestGearItems.Select(g=>g.Id).Distinct().Count()==4&&saved.ForestGearItems.All(g=>g.DefinitionKey==Leds.Catalog.Domain.Items.NoOoluthEquipment.SeasonedCape),"Quatre capes indépendantes.");
        var after=NativePrologueInventory.Restore(saved.Export());
        after.VisitTempleRoom(last);
        Check(NativePrologueInventory.Equivalent(saved.Export(),after.Export()),"Pas de récompense dupliquée.");
        Check(QuestRegistry.Prologue("Visiter",after,"Temple").Single(q=>q.Id=="temple-exploration").State==QuestState.Complete,"Résolution inscrite.");
        GD.Print("TEMPLE_EXPLORATION_QUEST_OK");
    }

    static void VerifySilentPrayer()
    {
        var bag=new NativePrologueInventory();
        var mana=bag.ManaFor("thomas");
        Check(!bag.TranslateSilentPrayer()&&!bag.SilentPrayerRead&&bag.ManaFor("thomas")==mana,
            "Une inscription inconnue ne donne ni expérience ni dépense.");
        Check(!NativeDiscoveries.Read(bag).Any(d=>d.Key==NativePrologueInventory.SilentPrayerId),
            "Texte non traduit visible dans le carnet.");
        bag.IntroduceArtsFromStory();
        // Diverging XP bars must pay 1% of their own thresholds.
        bag.Experience.Discover("prayer-test-level",DiscoveryKind.Quest,["mina"],1000);
        Check(bag.TranslateSilentPrayer()&&bag.ManaFor("thomas")==mana-10&&bag.SilentPrayerRead,
            "Analyse de la prière doit coûter 10 PM.");
        Check(bag.Experience.Read("porteur").Total==10&&bag.Experience.Read("thomas").Total==10&&
            bag.Experience.Read("mane").Total==10&&bag.Experience.Read("mina").Total==1020,
            "Chaque allié reçoit un pour cent de son propre palier.");
        Check(bag.LatestDiscovery is {Percent:1,Gains.Count:4}&&
            NativeDiscoveries.Read(bag).Single(d=>d.Key==NativePrologueInventory.SilentPrayerId).Clue==SilentPrayerTexts.Inscription,
            "Texte et gain exacts dans les découvertes.");
        Check(!QuestRegistry.Prologue("Test",bag,"Salle de prière des prêtresses").Any(q=>q.Id==NativePrologueInventory.SilentPrayerId),
            "La prière n'est pas une quête.");
        var saved=bag.Export();
        bag=NativePrologueInventory.Restore(saved);
        Check(bag.SilentPrayerRead&&!bag.TranslateSilentPrayer()&&NativePrologueInventory.Equivalent(saved,bag.Export()),
            "La lecture persiste, aucune seconde dépense ni récompense.");
        GD.Print("SILENT_PRAYER_RULES_OK");
    }

    static void VerifyLibraryQuest()
    {
        var bag=new NativePrologueInventory();
        Check(bag.LibraryBooksRead==-1&&!bag.ReadLibraryBook(1),"La quête ne précède pas le premier livre.");
        bag.ObserveLibraryBook();
        Check(bag.LibraryBooksRead==0&&!bag.ReadLibraryBook(1),"Retour nécessaire après introduction des Arts.");
        bag.IntroduceArtsFromStory();
        var mana=bag.ManaFor("thomas");
        Check(!bag.ReadLibraryBook(2)&&bag.ManaFor("thomas")==mana,"Ordre strict des livres.");
        Check(bag.ReadLibraryBook(1)&&bag.ManaFor("thomas")==mana-10&&!bag.ReadLibraryBook(1),"Une lecture coûte dix PM, une seule fois.");
        bag=NativePrologueInventory.Restore(bag.Export());
        Check(bag.ReadLibraryBook(2)&&bag.LibraryBooksRead==2&&bag.Count(TempleLibraryFinds.HemlockKey)==0,"Reprise après le premier volume.");
        var journal=QuestRegistry.Prologue("Test",bag,"Bibliothèque");
        Check(journal.Single(q=>q.Id==NativePrologueInventory.LibraryQuest).Progress is {Current:2,Target:3}&&
            !journal.Any(q=>q.Id=="temple-relic"),"Compteur des livres fidèle, ne pas révéler la breloque trop tôt.");
        Check(bag.ReadLibraryBook(3)&&bag.LibraryBooksRead==3&&bag.ManaFor("thomas")==mana-30,"Troisième lecture.");
        Check(bag.Count(TempleLibraryFinds.HemlockKey)==1&&bag.Experience.Read("porteur").Total==30&&bag.Experience.Read("mina").Total==30&&bag.Experience.Read("thomas").Total==30&&bag.Experience.Read("mane").Total==30,"Récompenses de la bibliothèque.");
        Check(QuestRegistry.Prologue("Test",bag,"Bibliothèque").Single(q=>q.Id=="temple-relic").State==QuestState.InProgress,"La breloque est débloquée.");
        var saved=bag.Export();
        bag=NativePrologueInventory.Restore(saved);
        Check(!bag.ReadLibraryBook(3)&&NativePrologueInventory.Equivalent(saved,bag.Export()),"Pas de duplication du gain ou de l’objet.");
        foreach(bool enemy in new[]{false,true})
        {
            var receiving=NativePrologueInventory.Restore(saved);
            var run=BattleCharsetReference.Start("Vérification",DateTimeOffset.UtcNow);
            var session=SideBattleSession.StartScenario(run,receiving);
            var battle=run.RequireActiveTacticalCombat();
            var actor=battle.Allies.First();
            var target=enemy?battle.Enemies.First():actor;
            var item=receiving.Items.Single(i=>i.DefinitionKey==TempleLibraryFinds.HemlockKey);
            var card=session.View.UsableBattleItems.Single(i=>i.ItemId==item.Id.Value);
            Check(card.LegalTargetIds!.ToHashSet().SetEquals(battle.Allies.Concat(battle.Enemies).Where(u=>!u.IsDefeated).Select(u=>u.Id.Value)),"Ciguë ciblable des deux côtés.");
            target.ApplyStatusEffect(AnnexEnemySkills.CanonicalPoison(battle.StatusClockFor(target.Id.Value)));
            session.Send(new("item",actor.Id.Value,target.Id.Value,Item:item.Id.Value)).GetAwaiter().GetResult();
            var poison=target.StatusEffects.Single(s=>s.Key==AnnexEnemySkills.Poison);
            Check(item.Quantity==0&&poison.Magnitude==7&&poison.Stacks==2&&poison.IsMagnitudePercentOfMax,"Poison canonique, cumulé et consommable dépensé.");
        }
        GD.Print("TEMPLE_LIBRARY_QUEST_OK");
    }

    static void VerifyCampAndTempleQuests()
    {
        var bag=new NativePrologueInventory();
        var camp=QuestRegistry.Prologue("Basile",bag,"Camp des fouilles",0);
        var clearing=QuestRegistry.Prologue("Retournez au camp",bag,"La Clairière",0);
        Check(clearing.Single(q=>q.Id==QuestTracking.Main).Title=="L’équipe d’expédition"&&
            clearing.Single(q=>q.Id==QuestTracking.Main).Objective=="Retournez au camp","La clairière utilise le registre commun et son véritable objectif.");
        Check(camp.Single(q=>q.Id==QuestTracking.Main).Title=="L’équipe d’expédition"&&!camp.Any(q=>q.Id=="temple-secrets"),"Objectif initial du camp.");
        Check(bag.CompleteCampTeam()&&!bag.CompleteCampTeam(),"Récompense du camp unique.");
        Check(bag.Count(ClearingEncounter.HerbKey)==2&&bag.Count(ExpeditionFinds.ManaHerbKey)==2&&bag.Experience.Read("porteur").Total==20&&bag.Experience.Read("mane").Total==20&&bag.Experience.Read("thomas").Total==20&&bag.Experience.Read("mina").Total==20,"Camp : récompenses et XP.");
        var quests=QuestRegistry.Prologue("Entrer",bag,"Camp des fouilles",4);
        Check(quests.Single(q=>q.Id==QuestTracking.Main).Title=="L’expédition du temple"&&quests.All(q=>q.Id!="temple-secrets")&&quests.Single(q=>q.Id=="camp-team-history").State==QuestState.Complete,"Après le camp : chapitre principal, sans doublon des secrets du temple.");
        bag=NativePrologueInventory.Restore(bag.Export());
        Check(!bag.CompleteCampTeam()&&!bag.CanUseManaHerb("thomas"),"Pas de gain répété ni soin à PM pleins.");
        bag.CompleteLensLesson();
        Check(bag.Experience.Read("mina").Total==50&&bag.Experience.Read("porteur").Total==50&&bag.CompleteLensLesson()==null,"Récompense de la leçon : 3 % une seule fois.");
        Check(QuestRegistry.Prologue("Explorer",bag,"Chambre des Arts").All(q=>q.Id!="temple-secrets"),"La quête redondante ne réapparaît pas dans l’historique.");
        Check(QuestRegistry.Prologue("Explorer",bag,"Chambre des Arts").Any(q=>q.Title=="Découvrir les Arts"&&q.State==QuestState.InProgress&&q.Objective.Contains("0/4")),"La quête pratique doit commencer après la leçon, sans compter la démonstration.");
        for(int i=0;i<8;i++)Check(bag.TryApplyContextualArt("thomas","read-ancient-text",()=>true),"Dépense de mana d’essai.");
        var before=bag.ManaFor("thomas");
        Check(bag.UseManaHerb("thomas")==75&&bag.ManaFor("thomas")==before+75&&bag.UseManaHerb("thomas")==5&&bag.Count(ExpeditionFinds.ManaHerbKey)==0,"Herbe de mana sur allié, plafonnement et consommation.");
        Check(NativePrologueInventory.Equivalent(bag.Export(),NativePrologueInventory.Restore(bag.Export()).Export()),"Récompenses et consommation persistantes.");
        // Field Art has an independent, shared cost; verify exact threshold,
        // insufficient resources, dead caster, full target and free lesson.
        var artBag=new NativePrologueInventory(400,200);
        int demoMana=artBag.ManaFor("mane");
        Check(artBag.DemonstrateSoothe("porteur")==100&&artBag.Vitality==500&&artBag.ManaFor("mane")==demoMana&&!artBag.CanSoothe("porteur"),"Démonstration gratuite.");
        artBag.IntroduceArtsFromStory();
        var artSnapshot=artBag.Export();
        NativePrologueInventory WithCaster(int mana,int hp)=>NativePrologueInventory.Restore(artSnapshot with
        {Companions=artSnapshot.Companions!.Select(c=>c.Key=="mane"?c with{Mana=mana,Vitality=hp}:c).ToArray()});
        var shortMana=WithCaster(34,1000);var exactMana=WithCaster(35,1000);var deadCaster=WithCaster(35,0);
        Check(!shortMana.CanSoothe("porteur")&&shortMana.Soothe("porteur")==0&&shortMana.ManaFor("mane")==34&&shortMana.Vitality==500&&
            !deadCaster.CanSoothe("porteur")&&deadCaster.Soothe("porteur")==0&&
            exactMana.CanSoothe("porteur")&&exactMana.Soothe("porteur")==100&&exactMana.Vitality==600&&exactMana.ManaFor("mane")==0,
            "Apaisement : seuil exact, aucun débit sur échec, pas de lanceur KO.");
        // Independent, arbitrary-order practical quest, distinct from automatic lesson.
        var practice=new NativePrologueInventory();
        Check(!practice.HealLensRat(),"Pas d’Apaisement avant la leçon.");
        practice.IntroduceArtsFromStory();
        int healerMana=practice.ManaFor("mane");
        Check(practice.HealLensRat()&&practice.ManaFor("mane")==healerMana-35&&!practice.HealLensRat()&&practice.ArtsDiscoveries.Length==1,
            "Apaisement ne compte qu’une fois et coûte exactement 35 PM.");
        practice=NativePrologueInventory.Restore(practice.Export());
        practice.ObserveLensRock();Check(practice.MoveLensRock(),"Télékinésie.");
        practice.ObserveLensNote();Check(practice.ReadLensNote(),"Analyse.");
        Check(practice.ArtsDiscoveries.Length==3&&!practice.ArtsQuestCompleted&&practice.Count(ClearingEncounter.HerbKey)==0,
            "Trois découvertes ne suffisent pas.");
        practice.Collect(NativePrologueInventory.LensHiddenRedSite);
        Check(practice.ArtsQuestCompleted&&practice.LastGains.Count==4&&practice.LastGains.All(g=>g.Amount==30)&&
            practice.Count(ClearingEncounter.HerbKey)==2,"Récompense à la quatrième découverte.");
        var final=practice.Export();
        Check(NativePrologueInventory.Valid(final)&&NativePrologueInventory.Equivalent(final,NativePrologueInventory.Restore(final).Export())&&
            !NativePrologueInventory.Valid(final with {LensRatHealed=false}),"Quête et récompenses persistantes, invariants.");
        practice.Collect(NativePrologueInventory.LensHiddenBlueSite);
        Check(practice.Count(ClearingEncounter.HerbKey)==2&&!practice.HealLensRat()&&
            QuestRegistry.Prologue("Explorer",practice,"Chambre des Arts").Single(q=>q.Id==NativePrologueInventory.ArtsQuest).State==QuestState.Complete,
            "Ni les caches supplémentaires ni un second soin ne dupliquent la récompense.");
        GD.Print("TEMPLE_ARTS_QUEST_RULES_OK");
        Check(NativePrologueInventory.IsSite("coffre-lentilles-mana"),"Le coffre de provisions doit avoir une récompense persistante propre.");
        var chests=new NativePrologueInventory();
        Check(chests.OpenSupplyChest("lentilles").Length==0,"Pas de coffre ouvert avant le sous-sol.");
        chests.IntroduceArtsFromStory();
        foreach(var chest in TempleChestLoot.All)
        {
            Check(chest.Rewards.All(r=>chests.Collect(r.Site)==null),"Un objet de coffre n’est pas une collecte libre.");
            var contents=chests.OpenSupplyChest(chest.Room);
            Check(contents.Length==chest.Rewards.Length&&chests.LastGains.Count==4&&chests.LastGains.All(g=>g.Amount==10)&&
                chests.SupplyChestOpened(chest.Room)&&chests.OpenSupplyChest(chest.Room).Length==0,"Un coffre et son XP ne se donnent qu’une fois.");
            var snap=chests.Export();
            Check(NativePrologueInventory.Valid(snap)&&NativePrologueInventory.Equivalent(snap,NativePrologueInventory.Restore(snap).Export())&&
                !NativePrologueInventory.Valid(snap with{Pickups=snap.Pickups.Where(p=>p.Site!=chest.Rewards[0].Site).ToArray()}),"Coffre ouvert persistant.");
            chests=NativePrologueInventory.Restore(snap);
        }
        Check(chests.Count(ClearingEncounter.HerbKey)==3&&chests.Count(ExpeditionFinds.ManaHerbKey)==2&&chests.Count(EngravedStones.BlueKey)==1,
            "Contenu exact des trois coffres.");
        GD.Print("TEMPLE_SUPPLY_CHESTS_RULES_OK");
        foreach(var site in NativePrologueInventory.FernMushroomSites)
            Check(chests.Collect(site)==null,"Pas de champignon avant la Faille.");
        chests.ObserveLensRock();chests.MoveLensRock();
        chests.Grotto.Present();chests.Grotto.Begin();chests.Grotto.Complete();chests.Grotto.FinishAftermath();
        Check(chests.CompleteFernIntro(),"Précondition de récolte.");
        var northXp=chests.Experience.Read("porteur").Total;
        foreach(var site in NativePrologueInventory.FernMushroomSites)
        {
            var picked=chests.Collect(site);
            Check(picked?.DefinitionKey==LuminescentMushroom.Key&&chests.Collect(site)==null,"Récolte unique.");
        }
        Check(chests.Count(LuminescentMushroom.Key)==3&&chests.Experience.Read("porteur").Total==northXp&&
            NativePrologueInventory.Equivalent(chests.Export(),NativePrologueInventory.Restore(chests.Export()).Export()),
            "Trois champignons individuels, sans XP additionnel, persistance.");
        GD.Print("FERN_MUSHROOM_PICKUP_RULES_OK");
        var story=new NativePrologueInventory();
        story.IntroduceArtsFromStory();story.ObserveLensRock();story.MoveLensRock();story.VisitTempleRoom("grotte");
        var stage=QuestRegistry.Prologue("Ouvrir la porte.",story,"Grotte de la Salamandre");
        Check(stage.Single(q=>q.Id==QuestTracking.Main).Title=="Les profondeurs du temple"&&stage.Any(q=>q.Title=="L’expédition du temple"&&q.State==QuestState.Complete),
            "La vraie arrivée dans la grotte doit clôturer le premier chapitre et commencer le second.");
        Check(!story.CompleteTempleExpedition(),"La conversation d’arrivée n’est pas encore validée.");
        // Distinct thresholds: each hero receives 6 % of their own cost,
        // not 60 fixed XP once their progression has advanced.
        story.Experience.Discover("story-test-level",DiscoveryKind.Quest,["mina"],1000);
        story.Grotto.Present();
        Check(story.CompleteTempleExpedition()&&story.LastGains.Count==4&&story.LastGains.Single(g=>g.Owner=="character.mina").Amount==120&&
            story.LastGains.Where(g=>g.Owner!="character.mina").All(g=>g.Amount==60)&&!story.CompleteTempleExpedition(),"Premier chapitre : 6 % individuels, une fois.");
        var noooluth=new NoOoluthProgress();
        Check(!story.CompleteTempleDepths(noooluth),"Pas de récompense avant l’enlèvement.");
        Check(noooluth.FinishOpening()&&story.CompleteTempleDepths(noooluth)&&story.LastGains.Count==4&&
            story.LastGains.Single(g=>g.Owner=="character.mane").Amount==60&&!story.CompleteTempleDepths(noooluth),"Second chapitre : 6 %, Hizumi comprise.");
        var storySave=story.Export();
        story=NativePrologueInventory.Restore(storySave);
        Check(NativePrologueInventory.Equivalent(storySave,story.Export())&&!story.CompleteTempleExpedition()&&!story.CompleteTempleDepths(noooluth),
            "Les récompenses principales ne se rejouent pas après reprise.");
        var history=new List<QuestEntry>();
        QuestRegistry.AppendPrologueHistory(history,story,"No’Ooluth",depthsComplete:true);
        Check(history.Count(q=>q.Kind==QuestKind.Main&&q.State==QuestState.Complete&&q.Reward==CampaignRewards.ExpeditionChapter.Description)==2,
            "Deux chapitres terminés dans le journal.");
        // Les nouvelles quêtes s'ajoutent aux suivis existants, sans éviction.
        var follow=new NativePrologueInventory();follow.VisitTempleRoom("temple");
        follow.Quests.FollowCounter(NativePrologueInventory.TempleSecretsQuest);
        Check(!follow.Quests.IsFollowed(NativePrologueInventory.TempleSecretsQuest),"Le doublon ne doit plus pouvoir être suivi.");
        follow.CompleteLensLesson();
        Check(follow.Quests.IsFollowed(NativePrologueInventory.TempleExplorationQuest)&&follow.Quests.IsFollowed(NativePrologueInventory.ArtsQuest)&&
            !follow.Quests.IsFollowed(NativePrologueInventory.TempleSecretsQuest),"La leçon conserve les autres quêtes et démarre la pratique.");
        // A legacy save may have selected the retired entry. Only that ID is removed;
        // the other quests, HUD preference and acquired XP are preserved.
        var prior=follow.Export();
        var retired=NativePrologueInventory.TempleSecretsQuest;
        var legacy=prior with {Quests=new([retired,NativePrologueInventory.ArtsQuest],retired,true,
            [retired,NativePrologueInventory.ArtsQuest],[retired,NativePrologueInventory.ArtsQuest])};
        var restored=NativePrologueInventory.Restore(legacy);
        var tracking=restored.Quests.Export()!;
        Check(tracking.Active==QuestTracking.Main&&tracking.Collapsed&&
            tracking.Followed.SequenceEqual([NativePrologueInventory.ArtsQuest])&&
            !tracking.Known.Contains(retired)&&!tracking.Seen!.Contains(retired)&&
            restored.TempleSecretsRewarded&&JourneyExperience.Equivalent(legacy.Experience,restored.Export().Experience)&&
            NativePrologueInventory.Equivalent(legacy,restored.Export()),"Migration du suivi et conservation du reçu historique.");
        var onlyLegacy=new QuestTracking.Snapshot([retired],retired,false,[retired]);
        Check(QuestTracking.Restore(onlyLegacy).Export()==null&&QuestTracking.Equivalent(onlyLegacy,null),
            "Une ancienne sauvegarde qui ne suivait que le doublon revient au chapitre principal.");
        restored.CompleteLensLesson();
        Check(JourneyExperience.Equivalent(legacy.Experience,restored.Export().Experience),"Le gain de la leçon n’est pas doublé après migration.");
        GD.Print("TEMPLE_MAIN_CHAPTERS_RULES_OK");
        GD.Print("CAMP_TEMPLE_QUEST_REWARDS_OK");
    }

    static void VerifyContributions()
    {
        var start=PrologueFollyEncounter.Preview().View;
        var team=start.Allies.Select(u=>u.Combatant).ToDictionary(c=>c.SourceDefinitionKey);
        Guid hero=team["character.player.self"].Id,priest=team["character.mane"].Id,
             sage=team["character.thomas"].Id,mina=team["character.mina"].Id;
        var enemy=start.Enemies.First().Combatant.Id;
        int attackBudget=(start.Enemies.Sum(e=>e.Combatant.CurrentVitality+e.Combatant.Guard)+3)/4;
        int careBudget=(start.Allies.Sum(e=>e.Combatant.MaxVitality)+15)/16;
        int shield=careBudget/3,healed=careBudget-shield;
        var end=start with {Status="Completed",Enemies=start.Enemies.Select(e=>e with{
            Combatant=e.Combatant with{CurrentVitality=0}}).ToArray()};
        var rewards=new JourneyExperience();
        var meter=new CombatExperience(start);
        TacticalCombatEventDto scan=new("Skill",sage,"Satyr",CombatArts.AnalyseSkill,"Analyse",enemy,[]);
        meter.Observe([new("Skill",hero,"Porteur",null,null,enemy,[new(enemy,attackBudget,false)]),
            new("Item",mina,"Mina",null,null,hero,[new(hero,0,false)]),scan,scan,
            new("Skill",priest,"Hizumi",null,null,hero,[new(hero,0,false,GuardGranted:shield)]),
            new("Skill",enemy,"Veilleur",null,null,hero,[new(hero,healed,false,GuardAbsorbed:shield)]),
            new("Skill",priest,"Hizumi",null,null,hero,[new(hero,-healed,false)])],end);
        foreach(var status in new[]{"Failed","Fled","Active"})
            Check(meter.Commit(rewards,"trial",end with{Status=status}).Count==0,"Récompense sans victoire.");
        var preview=meter.Preview(rewards,"trial",end);
        Check(rewards.Export()==null&&preview.Count==4&&preview.All(p=>p.BaseAmount==60&&p.NextCost==1000),
            "Aperçu de victoire invalide ou appliqué prématurément.");
        var gains=meter.Commit(rewards,"trial",end);
        Check(gains.Select(g=>g.Amount).SequenceEqual(preview.Select(g=>g.Amount))&&
            meter.Preview(rewards,"trial",end).Count==0,"Aperçu différent du gain enregistré.");
        Check(gains.Count==4&&rewards.Read("porteur").Total==78&&rewards.Read("mane").Total==78&&
            rewards.Read("thomas").Total==66&&rewards.Read("mina").Total==60&&
            meter.Commit(rewards,"trial",end).Count==0,"Attribution ou plafond incorrect.");
        var down=start with {Allies=start.Allies.Select(u=>u.Combatant.Id==mina?
            u with{Combatant=u.Combatant with{CurrentVitality=0}}:u).ToArray()};
        var ko=new CombatExperience(down);
        var outcome=end with {Allies=down.Allies.Select(u=>u.Combatant.Id==hero?
            u with{Combatant=u.Combatant with{CurrentVitality=0}}:u).ToArray()};
        ko.Observe([new("Skill",hero,"Porteur",null,null,enemy,[new(enemy,attackBudget,false)])],outcome);
        var final=ko.Commit(new JourneyExperience(),"test.ko",outcome);
        Check(final.Count==3&&!final.Any(g=>g.Owner=="character.mina")&&
            final.Single(g=>g.Owner=="character.player.self").Amount==78,"Éligibilité après K.O.");
        var ticks=new CombatExperience(start);
        ticks.Observe([new("Tick",enemy,"Veilleur",null,null,enemy,
            [new(enemy,attackBudget,false,PeriodicEffect:new("Feu",[mina]))])],end);
        Check(ticks.Commit(new JourneyExperience(),"test.periodic",end)
            .Single(g=>g.Owner=="character.mina").Amount==78,"Crédit de dégâts périodiques.");
        GD.Print("CONTRIBUTION_XP_OK");
    }
}

internal sealed partial class ExplorerNotebook
{
    internal static async void VerifyExperience(Control parent)
    {
        try
        {
            await VerifyMenuActions(parent);
            var bag=new NativePrologueInventory();
            bag.Experience.Discover("before",DiscoveryKind.Quest,["mane"],990);
            var open=NativeUi.ExplorationButton("Carnet",NativeUi.NotebookSlot);
            parent.AddChild(open);
            NativePrologueInventory? saved=null;
            var book=new ExplorerNotebook(open,()=>Party("Porteur",4,bag),
                ()=>saved=NativePrologueInventory.Restore(bag.Export()),inventory:()=>bag);
            parent.AddChild(book);
            async Task Frame()=>await parent.ToSignal(parent.GetTree(),SceneTree.SignalName.ProcessFrame);
            void Press(string prefix)=>book.content.FindChildren("*","Button",true,false).OfType<Button>()
                .First(b=>b.Name.ToString().StartsWith(prefix)&&!b.Disabled).EmitSignal(Button.SignalName.Pressed);
            bag.ObservePriestessInscription();
            await Frame();await Frame();
            if(!book.discovery.IsVisibleInTree()||book.pointOwner!="character.mane")throw new Exception("Notification absente.");
            open.EmitSignal(Button.SignalName.Pressed);
            await Frame();await Frame();
            if(book.page!=TalentsPage||book.selected!=1||book.discovery.Visible||book.skillList.Size.Y>710)
                throw new Exception($"Ouverture de la fiche du palier incorrecte ({book.page}, {book.selected}, {book.skillList.Size}).");
            Press("OpenTalents");Press("Choose-");
            if(bag.Experience.Read("mane").Available!=1||saved!=null)throw new Exception("Dépense sans confirmation.");
            Press("CommitTalents");
            if(saved?.Experience.Read("mane") is not {Available:0,Remainder:10,Talents.Length:1})
                throw new Exception("Choix de talent perdu à la reprise.");
            Press("OpenTalents");Press("ResetTalents");Press("CancelTalents");
            if(bag.Experience.Read("mane").Available!=0)throw new Exception("Annulation incorrecte.");
            Press("OpenTalents");Press("ResetTalents");Press("CommitTalents");
            if(saved.Experience.Read("mane").Available!=1)throw new Exception("Redistribution incorrecte.");
            saved.ObservePriestessInscription();
            if(saved.LatestDiscovery!=null||saved.Experience.Read("mane").Total!=1010)
                throw new Exception("Découverte répétée après rechargement.");
            // The authored third path remains present and clickable even with no
            // investment draft, but clicks never change selected talents or XP.
            Press("Choose-mane-gods-1");
            if(book.talentLockNotice?.FindChild("TalentLockMessage",true,false) is not Label firstNotice||
                firstNotice.Text!=HeroTalentTrees.HizumiGodsLockedMessage||book.draft!=null)
                throw new Exception("La Voie des dieux doit ouvrir la fenêtre hors investissement.");
            book.HandleHotkey(new InputEventKey{Pressed=true,Keycode=Key.Escape});
            if(book.TalentLockOpen||!book.IsOpen)throw new Exception("Échap doit fermer seulement la fenêtre scellée.");
            bag.Experience.Discover("gods-proof",DiscoveryKind.Quest,["mane"],100000);
            book.EditTalents([]);
            int initial=bag.Experience.Read("mane").Available;
            var savedBefore=saved;
            for(int rank=1;rank<=5;rank++)
            {
                var before=book.draft!.ToArray();
                Press("Choose-mane-gods-"+rank);
                if(book.talentLockNotice?.FindChild("TalentLockMessage",true,false) is not Label notice||
                   notice.Text!=HeroTalentTrees.HizumiGodsLockedMessage||
                   !book.draft!.SequenceEqual(before)||bag.Experience.Read("mane").Available!=initial||saved!=savedBefore)
                    throw new Exception("Un rang de Voie des dieux a modifié un choix ou le solde.");
                ((Button)book.talentLockNotice!.FindChild("CloseTalentLock",true,false)).EmitSignal(Button.SignalName.Pressed);
                if(book.TalentLockOpen)throw new Exception("La fermeture de la fenêtre scellée a échoué.");
                Press("Choose-mane-light-"+rank);
            }
            if(bag.Experience.PlanTalents("mane",book.draft).Hero.Talents.Count()!=5||bag.Experience.PlanTalents("mane",book.draft).Hero.Talents.Contains(ManeTalents.Final)||bag.Experience.Read("mane").Talents.Length!=0)
                throw new Exception("Les cinq talents classiques doivent rester accessibles sans final.");
            GD.Print("HIZUMI_GODS_LOCK_NATIVE_OK : cinq choix visibles, fenêtre et aucune dépense.");
            GD.Print("NOTEBOOK_XP_OK");parent.GetTree().Quit();
        }
        catch(Exception ex){GD.PushError(ex.ToString());parent.GetTree().Quit(1);}
    }
}
