using Leds.Catalog.Domain.Items;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Combats.Tactical;
using Godot;

internal static class NativeForestEquipmentProof
{
    internal static void VerifyPrologue()
    {
        static void Require(bool pass,string reason){if(!pass)throw new InvalidOperationException("Équipement initial : "+reason);}
        string[] heroes=["porteur","mina","thomas","mane"];
        ForestSlot[] slots=[ForestSlot.Torso,ForestSlot.Belt,ForestSlot.Legs,ForestSlot.Feet,ForestSlot.Hand,ForestSlot.Ring,ForestSlot.MainWeapon];
        var pack=new NativePrologueInventory();
        var before=heroes.ToDictionary(h=>h,h=>pack.EffectiveStatsFor(h));
        Require(pack.GrantPrologueKit()&&!pack.GrantPrologueKit()&&pack.ForestGearItems.Count==28&&pack.ForestGearItems.Select(g=>g.Id).Distinct().Count()==28,"28 instances distinctes, attribution unique.");
        Require(!pack.ArtsIntroduced&&!pack.ExplorerEquipmentIntroduced&&pack.EquipmentAvailable,"Le cadeau de la jungle et les Arts restent verrouillés.");
        foreach(var hero in heroes)
        {
            foreach(var slot in Enum.GetValues<ForestSlot>())
                Require((pack.EquippedForest(hero,slot)!=null)==slots.Contains(slot), "Sept emplacements seulement : "+hero+" "+slot);
            var weapon=NoOoluthEquipment.PrologueWeapon(hero)!;
            Require(pack.EquippedForest(hero,ForestSlot.MainWeapon)?.DefinitionKey==weapon.Key&&
                !pack.EquipForest(pack.EquippedForest(hero,ForestSlot.MainWeapon)!.Id,hero=="mina"?"porteur":"mina"),
                "Arme de départ personnelle : "+hero);
            var stat=pack.EffectiveStatsFor(hero);
            var original=before[hero];
            Require(stat.AttackPower==original.AttackPower+1+weapon.Bonuses.Attack&&stat.Defense==original.Defense+2&&stat.MagicAttack==original.MagicAttack+1+weapon.Bonuses.MagicAttack&&stat.MagicDefense==original.MagicDefense+1&&stat.Speed==original.Speed+1&&stat.MaxVitality==original.MaxVitality&&stat.Mana==original.Mana,"Bonus réellement appliqués : "+hero);
        }
        foreach(var d in NoOoluthEquipment.All.Where(d=>d.PrologueStarter))
            Require(d.Description!=null&&GD.Load<Texture2D>($"res://assets/noooluth-equipment/{d.IconKey}.png")!=null,"Descriptif ou icône manquante : "+d.Key);
        var snapshot=pack.Export();
        Require(NativePrologueInventory.Valid(snapshot)&&!NativePrologueInventory.Valid(snapshot with{ForestEquipment=snapshot.ForestEquipment!.Skip(1).ToArray()}),"Ancienne sauvegarde ou kit partiel.");
        var old=snapshot with{ForestEquipment=snapshot.ForestEquipment!
            .Where(item=>NoOoluthEquipment.Find(item.DefinitionKey)?.Slot!=ForestSlot.MainWeapon).ToArray()};
        Require(NativePrologueInventory.Valid(old)&&!NativePrologueInventory.Valid(old with
            {ForestEquipment=[..old.ForestEquipment!,pack.EquippedForest("mina",ForestSlot.MainWeapon)!]}),
            "Ancienne tenue acceptée, toutes les armes ou aucune.");
        var migrated=NativePrologueInventory.Restore(old);
        Require(migrated.GrantPrologueKit()&&!migrated.GrantPrologueKit()&&migrated.ForestGearItems.Count==28&&
            old.ForestEquipment!.All(item=>migrated.ForestGearItems.Contains(item)),
            "Migration unique, identifiants des vêtements conservés.");
        var loaded=NativePrologueInventory.Restore(snapshot);
        Require(NativePrologueInventory.Equivalent(snapshot,loaded.Export())&&!loaded.GrantPrologueKit(),"Reprise sans duplication.");
        var lantern=loaded.EquippedForest("porteur",ForestSlot.MainWeapon)!;
        Require(loaded.UnequipForest(lantern.Id,"porteur")&&!loaded.GrantPrologueKit()&&
            loaded.EquippedForest("porteur",ForestSlot.MainWeapon)==null&&loaded.EquipForest(lantern.Id,"porteur"),
            "Une arme rangée volontairement n’est pas donnée ni équipée de nouveau.");
        var glove=loaded.EquippedForest("porteur",ForestSlot.Hand)!;
        Require(loaded.UnequipForest(glove.Id,"porteur")&&loaded.EquipForest(glove.Id,"porteur"),"Équipement utilisable avant les Arts.");
        var run=ClearingEncounter.Start("Test",DateTimeOffset.UtcNow,ClearingEncounter.CreateHerb(),loaded);
        var combat=run.RequireActiveTacticalCombat().Allies.Single();
        var expected=loaded.EffectiveStatsFor("porteur");
        Require(combat.EffectiveAttackPower==expected.AttackPower&&combat.EffectiveDefense==expected.Defense&&combat.EffectiveMagicAttack==expected.MagicAttack&&combat.MaxVitality==expected.MaxVitality,"Duel et équipement initial incohérents.");
        loaded.IntroduceArtsFromStory();
        Require(loaded.GrantExplorerKit(["porteur"])&&loaded.ForestGearItems.Count==38&&loaded.EquippedForest("porteur",ForestSlot.Hand)?.Id==glove.Id&&
            loaded.EquippedForest("porteur",ForestSlot.MainWeapon)?.Id==lantern.Id,"Cadeau ultérieur indépendant, pièces portées préservées.");
        var expeditionWeapon=loaded.ForestGearItems.Single(g=>g.DefinitionKey=="starter-porteur");
        Require(loaded.EquipForest(expeditionWeapon.Id,"porteur"),"Arme de l’explorateur équipable.");
        var advanced=loaded.Export();
        var legacyAdvanced=advanced with{ForestEquipment=advanced.ForestEquipment!
            .Where(g=>NoOoluthEquipment.Find(g.DefinitionKey) is not {PrologueStarter:true,Slot:ForestSlot.MainWeapon}).ToArray()};
        var resumed=NativePrologueInventory.Restore(legacyAdvanced);
        Require(resumed.GrantPrologueKit()&&resumed.EquippedForest("porteur",ForestSlot.MainWeapon)?.Id==expeditionWeapon.Id&&
            resumed.ForestGearItems.Single(g=>g.DefinitionKey==lantern.DefinitionKey).EquippedBy==null,
            "Une arme déjà portée reste en place pendant la migration.");
        GD.Print("PROLOGUE_STARTER_GEAR_OK : six vêtements et une arme commune par héros, icônes, statistiques, duel, reprise et progression.");
    }

    internal static void Verify()
    {
        void Require(bool pass,string reason){if(!pass)throw new InvalidOperationException(reason);}
        var bag=new NativePrologueInventory();
        bag.IntroduceArtsFromStory();
        Require(bag.GrantExplorerKit(["porteur","mina","thomas"]),"Tenue initiale non accordée.");
        Require(bag.ForestGearItems.Count==30&&!bag.GrantExplorerKit(["porteur","mina","thomas"]),"Duplicata du cadeau.");
        Require(bag.ForestGearItems.All(g=>NoOoluthEquipment.Find(g.DefinitionKey)!=null)&&bag.PalaceShards==0,"Cadeau non gratuit.");
        var m=bag.EffectiveStatsFor("mina");
        Require(m.MaxVitality==925&&m.Mana==325&&m.AttackPower==Leds.Catalog.Domain.Npcs.CampaignStarterRoster.Create().Single(e=>e.Slug=="mina").Stats.AttackPower+3&&bag.GearBonuses("mina").Evasion==1,"Statistiques de Mina incohérentes.");
        var sword=bag.EquippedForest("porteur",ForestSlot.MainWeapon)!;
        Require(!bag.EquipForest(sword.Id,"mina"),"Arme étrangère autorisée.");
        var ring=bag.GrantForestReward("shop-ring");
        Require(bag.EquipForest(ring.Id,"porteur")&&bag.EffectiveStatsFor("porteur").MaxVitality==857,"Anneau acheté mal appliqué.");
        var before=bag.Export();
        var full=before with{Vitality=857,Mana=255};
        Require(NativePrologueInventory.Valid(full),"PV / PM d’équipement refusés.");
        var restored=NativePrologueInventory.Restore(full);
        Require(restored.Vitality==857&&restored.Mana==255&&restored.EffectiveStatsFor("porteur").MaxVitality==857,"Reprise de l’équipement.");
        var prediction=restored.CompareGear("porteur",ForestSlot.Ring,null);
        Require(prediction.LostHp==7&&prediction.LostMp==0&&restored.Vitality==857,"La projection doit annoncer la perte sans retirer de PV.");
        Require(restored.EquipForest(ring.Id,"mina")&&restored.Vitality==850&&restored.MaxVitalityFor("mina")==927,"Transfert sans soin / clamping.");
        var again=restored.Export();
        Require(!NativePrologueInventory.Valid(again with{ForestEquipment=[..again.ForestEquipment!,again.ForestEquipment![0]]}),"Identifiant dupliqué accepté.");
        var fight=PrologueFollyEncounter.Start("Test",DateTimeOffset.UtcNow,restored).RequireActiveTacticalCombat();
        foreach(var actor in fight.Allies)
        {
            var key=actor.SourceDefinitionKey=="character.player.self"?"porteur":actor.SourceDefinitionKey["character.".Length..];
            var stats=restored.EffectiveStatsFor(key);
            Require(actor.MaxVitality==stats.MaxVitality&&actor.MaxMana==stats.Mana&&actor.EffectiveAttackPower==stats.AttackPower&&
                actor.EffectiveMagicAttack==stats.MagicAttack&&actor.EffectiveDefense==stats.Defense&&actor.EffectiveEvasion==restored.GearBonuses(key).Evasion,
                "Fiche et combat divergent "+key);
        }
        // Preserve the rare prologue ring, old save resources and checkpoint.
        var legacy=NativePrologueInventory.Restore(NoOoluthSaveProof.CompletedFixture().Bag);
        Require(legacy.FernRingOwner=="mina"&&legacy.MaxVitalityFor("mina")==928,"Bague de prologue perdue.");
        legacy.GrantExplorerKit(["porteur","mina","thomas"]);
        Require(legacy.FernRingOwner=="mina"&&legacy.EquippedForest("mina",ForestSlot.Ring)==null&&legacy.MaxVitalityFor("mina")==928,
            "Le cadeau ne doit pas écraser la vieille bague.");
        var replacement=legacy.GrantForestReward("shop-ring");legacy.EquipForest(replacement.Id,"mina");
        Require(legacy.FernRingOwner==null&&legacy.MaxVitalityFor("mina")==927,"Deux bagues équipées simultanément.");
        var migration=NativePrologueInventory.Restore(legacy.Export());
        Require(migration.EquipFernRing("mina")&&migration.MaxVitalityFor("mina")==928&&migration.EquippedForest("mina",ForestSlot.Ring)==null,
            "Migration ou retour bague incorrect.");
        Require(NoOoluthEquipment.All.Count==48&&NoOoluthEquipment.All.All(d=>GD.Load<Texture2D>($"res://assets/noooluth-equipment/{d.IconKey}.png")!=null),"Icônes manquantes.");
        Require(NoOoluthEquipment.Stock(ForestShop.Weapons).Count()==4&&NoOoluthEquipment.Stock(ForestShop.Armor).Count()==6&&NoOoluthEquipment.Stock(ForestShop.Accessories).Count()==11,"Stocks incomplets.");
        GD.Print("NOOOLUTH_EQUIPMENT_OK : 48 définitions et leurs icônes, équipement, statistiques, restrictions, reprise et projection combat.");
    }
}
