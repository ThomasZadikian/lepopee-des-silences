using Godot;
using Leds.GameEngine.Domain.Runs;
using Leds.Catalog.Domain.Items;

// Contract proof for the authored campaign, not an extra gameplay path.
internal static class CampaignContentProof
{
    static void Check(bool ok,string message)
    {if(!ok)throw new InvalidOperationException(message);}

    internal static void Verify()
    {
        // Every current persisted pickup ID must resolve to exactly one definition.
        // Old save IDs and quest-only sites must retain their meaning.
        var expected=new Dictionary<string,string>(StringComparer.Ordinal)
        {
            ["cristal-tente"]=NativePrologueInventory.TrinketKey,["cristal-sentier"]=NativePrologueInventory.TrinketKey,
            ["herbe-ouest"]=ClearingEncounter.HerbKey,["herbe-sud"]=ClearingEncounter.HerbKey,["herbe-est"]=ClearingEncounter.HerbKey,
            ["temple-crayon-alex"]=NativePrologueInventory.PencilKey,["temple-pierre-bleue"]=EngravedStones.BlueKey,
            ["lentilles-pierre-rouge"]=EngravedStones.RedKey,["lentilles-cache-rouge"]=EngravedStones.RedKey,
            ["lentilles-cache-bleue"]=EngravedStones.BlueKey,["lentilles-cache-verte"]=EngravedStones.GreenKey,
            ["basile-reward-herb-1"]=ClearingEncounter.HerbKey,["basile-reward-herb-2"]=ClearingEncounter.HerbKey,
            ["basile-reward-red"]=EngravedStones.RedKey,["basile-team-herb-1"]=ClearingEncounter.HerbKey,
            ["basile-team-herb-2"]=ClearingEncounter.HerbKey,["basile-team-mana-1"]=ExpeditionFinds.ManaHerbKey,
            ["basile-team-mana-2"]=ExpeditionFinds.ManaHerbKey,["lentilles-arts-herb-1"]=ClearingEncounter.HerbKey,
            ["lentilles-arts-herb-2"]=ClearingEncounter.HerbKey,["bibliotheque-cigue"]=TempleLibraryFinds.HemlockKey,
            ["folie-herbe-1"]=ClearingEncounter.HerbKey,["folie-herbe-2"]=ClearingEncounter.HerbKey,
            ["folie-fragment"]=FolieFinds.FragmentKey,["folie-cle"]=FolieFinds.OldKey,
            ["faille-pierre-rouge-1"]=EngravedStones.RedKey,["faille-pierre-rouge-2"]=EngravedStones.RedKey,
            ["faille-coffre"]=FernFinds.OldRingKey,["hotel-pomme"]=HotelFinds.AppleKey,
            ["noooluth-first-roof"]=ClearingEncounter.HerbKey,["noooluth-lamplighter"]=ClearingEncounter.HerbKey,
            ["roots-maintenance"]=NativePrologueInventory.PinKey,["red-4-husk"]=NoOoluthEquipment.HuskKey,
            ["coffre-lentilles-herbe"]=ClearingEncounter.HerbKey,["coffre-lentilles-mana"]=ExpeditionFinds.ManaHerbKey,
            ["coffre-atelier-pierre"]=EngravedStones.BlueKey,["coffre-reserves-herbe-1"]=ClearingEncounter.HerbKey,
            ["coffre-reserves-herbe-2"]=ClearingEncounter.HerbKey,["coffre-reserves-mana"]=ExpeditionFinds.ManaHerbKey,
            ["faille-nord-champignon-1"]=LuminescentMushroom.Key,["faille-nord-champignon-2"]=LuminescentMushroom.Key,["faille-nord-champignon-3"]=LuminescentMushroom.Key
        };
        Check(CampaignPickupCatalog.All.Count==expected.Count,"Catalogue incomplet ou doublon.");
        foreach(var (site,key) in expected)
        {
            var definition=CampaignPickupCatalog.Find(site);
            Check(definition?.ItemKey==key&&NativePrologueInventory.IsSite(site),"Site ou objet changé : "+site);
            var first=CampaignItemCatalog.Create(key);var second=CampaignItemCatalog.Create(key);
            Check(first.DefinitionKey==key&&first.Id!=second.Id&&first.Quantity==1,"Instance non indépendante : "+site);
        }
        Check(!NativePrologueInventory.IsSite("unknown")&&CampaignPickupCatalog.Find("unknown")==null,"Site inconnu accepté.");
        try{CampaignItemCatalog.Create("unknown");throw new Exception("Objet inconnu remplacé silencieusement.");}
        catch(InvalidDataException){}
        var bag=new NativePrologueInventory();
        foreach(var site in expected.Keys.Where(k=>CampaignPickupCatalog.Find(k)!.GrantOnly))
            Check(bag.Collect(site)==null,"Récompense récupérable sans condition : "+site);
        var herb=CampaignItemCatalog.Create(ClearingEncounter.HerbKey);
        var shop=NoOoluthShopCatalog.SupplyDefinition(ClearingEncounter.HerbKey);
        Check(herb.EffectType==shop.EffectType&&herb.EffectAmount==shop.EffectAmount&&herb.DisplayName==shop.DisplayName,
            "Le marchand et les trouvailles ne partagent pas la définition.");
        GD.Print("CAMPAIGN_CONTENT_CATALOG_OK");
        var rewards=CampaignRewards.All.ToArray();
        Check(rewards.Select(r=>r.Id).Distinct().Count()==rewards.Length&&rewards.Length==12,"Reçus de récompense dupliqués.");
        var granted=rewards.SelectMany(r=>r.PickupSites).ToArray();
        Check(granted.Distinct().Count()==granted.Length&&CampaignPickupCatalog.All.Where(p=>p.GrantOnly)
            .Select(p=>p.Site).Except(granted).SequenceEqual([NativePrologueInventory.FernChestSite]),
            "Chaque site réservé appartient à une seule récompense, hors vieux coffre à clé.");
        Check(CampaignRewards.Team.Percent==2&&CampaignRewards.Team.PickupSites.Length==4&&
            CampaignRewards.Temple.Percent==10&&CampaignRewards.Temple.Gear.Single().Count==4&&
            CampaignRewards.Alex.FixedExperience==100&&CampaignRewards.ExpeditionChapter.Percent==6&&CampaignRewards.DepthsChapter.Percent==6,
            "Une récompense approuvée a changé.");
        Check(CampaignRewards.Team.Description.Contains("2 %")&&CampaignRewards.Team.Description.Contains("deux herbes médicinales")&&
            CampaignRewards.Temple.Description.Contains("quatre capes")&&CampaignRewards.Relic.Description.Contains("4 %"),
            "Journal et lots divergent.");
        GD.Print("CAMPAIGN_REWARD_CONTRACT_OK");
        var expectedFormations=new[]{0,0,1,1,2,2,3,3};
        int[] rolls=[0,39,40,64,65,89,90,99];
        Check(rolls.Select(v=>CampaignEncounterPopulation.DrawFolie((a,b)=>{Check(a==0&&b==100,"Distribution modifiée.");return v;}))
            .SequenceEqual(expectedFormations)&&CampaignEncounterPopulation.AnnexCount==4&&CampaignEncounterPopulation.Annex("annexe-faille-nord") is {Meter.MinimumSteps:12,Meter.MaximumSteps:18},"Distribution des rencontres modifiée.");
        foreach(var i in Enumerable.Range(0,CampaignEncounterPopulation.FormationCount))
            Check(CampaignEncounterPopulation.Folie(i).All(k=>Leds.GameEngine.Domain.Combats.Tactical.CampaignEnemyCatalog.Find(k)!=null),
                "Formation non résolue.");
        GD.Print("CAMPAIGN_ENCOUNTER_POPULATION_OK");
        Check(CampaignQuestCatalog.All.Count==24&&CampaignQuestCatalog.All.Select(q=>q.Id).Distinct().Count()==24,
            "Registre de quêtes incomplet ou ambigu.");
        string[] legacy=["main","temple-discover-arts","temple-exploration","temple-priestess","temple-library","temple-relic",
            "alex","temple-runes","temple-rock","temple-salamander","calf","shore","survey","grove","bell","station","sea","galleries","convoy","pump","studies","hunter"];
        Check(QuestTracking.Ids.ToHashSet(StringComparer.Ordinal).SetEquals(legacy)&&
            QuestTracking.Valid(new(["temple-rock"],"temple-rock",false,["temple-rock"]))&&
            QuestTracking.Valid(new(["temple-secrets"],"temple-secrets",false,["temple-secrets"])),
            "Un identifiant de suivi sauvegardé ne doit pas disparaître.");
        Check(CampaignQuestCatalog.State(true,missed:true,waiting:true,ready:true)==QuestState.Complete&&
            CampaignQuestCatalog.State(false,missed:true,waiting:true,ready:true)==QuestState.Missed&&
            CampaignQuestCatalog.State(false,waiting:true,ready:true)==QuestState.Waiting,"Priorité des états incohérente.");
        var questBag=new NativePrologueInventory();
        questBag.VisitTempleRoom("temple");
        Check(questBag.ObserveLibraryBook(),"Livre non observable.");
        var journal=QuestRegistry.Prologue("Explorer",questBag,"Vestibule");
        var exploration=journal.Single(q=>q.Id==NativePrologueInventory.TempleExplorationQuest);
        Check(exploration.Objective==$"1/{NativePrologueInventory.TempleRoomKeys.Length}"&&exploration.Destination==null&&
            exploration.Reward==CampaignRewards.Temple.Description,"Compteur ou récompense du temple incohérents.");
        Check(journal.Single(q=>q.Id==NativePrologueInventory.LibraryQuest).Condition=="L’Analyse de Satyr est nécessaire."&&
            journal.All(q=>q.Id!=NativePrologueInventory.ArtsQuest)&&journal.Count(q=>q.Id==QuestTracking.Main)==1,
            "Préconditions ou chapitre principal incorrects.");
        GD.Print("CAMPAIGN_QUEST_DEFINITIONS_OK");
        var cursor=new DialogueCursor<string>(line=>line,line=>line.Split('|'));
        Check(cursor.Start(["un|deux","trois"])&&cursor.Page=="un"&&!cursor.IsLastPage&&
            cursor.Advance()==DialogueCursor<string>.Move.Page&&cursor.Page=="deux"&&
            cursor.Advance()==DialogueCursor<string>.Move.Line&&cursor.Page=="trois"&&cursor.IsLastPage&&
            cursor.Advance()==DialogueCursor<string>.Move.Completed&&cursor.Advance()==DialogueCursor<string>.Move.Inactive,
            "Une séquence doit respecter chaque page puis terminer une seule fois.");
        cursor.Clear();Check(cursor.Lines.Length==0&&!cursor.Start([]),"Séquence vide ou reprise incorrecte.");
        var ring=InteractionApproach.NearestRing(Vector2.Zero,50,16,new(100,0),v=>v.X>1).ToArray();
        Check(ring.Length>0&&ring.All(v=>Math.Abs(v.Length()-50)<.001f&&v.X>1)&&ring[0].DistanceTo(new(50,0))<.001f,
            "Approche radiale ou ordre de proximité incorrect.");
        GD.Print("CAMPAIGN_INTERACTION_FLOW_OK");
    }
}
