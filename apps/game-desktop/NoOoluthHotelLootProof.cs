using Godot;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Application.Common.Exceptions;

internal static class NoOoluthHotelLootProof
{
    internal static void VerifyApple()
    {
        var max=new NativePrologueInventory();var bag=new NativePrologueInventory(max.MaxVitality-240,max.MaxMana-45);bag.IntroduceArtsFromStory();
        var item=bag.Collect(NativePrologueInventory.HotelAppleSite)??throw new Exception("Pomme absente.");
        var before=(bag.Vitality,bag.Mana);var result=bag.UseApple("porteur");
        if(result!=(200,35)||bag.Vitality!=before.Vitality+200||bag.Mana!=before.Mana+35||bag.Count(HotelFinds.AppleKey)!=0||bag.Collect(NativePrologueInventory.HotelAppleSite)!=null)throw new Exception($"Pomme d’exploration : effet ou consommation invalide. {result} avant {before} après {bag.Vitality}/ {bag.Mana}");
        var restored=NativePrologueInventory.Restore(bag.Export());if(!restored.Collected(NativePrologueInventory.HotelAppleSite)||restored.Count(HotelFinds.AppleKey)!=0)throw new Exception("Pomme réapparue à la reprise.");
        var full=new NativePrologueInventory();full.Collect(NativePrologueInventory.HotelAppleSite);if(full.CanUseApple("porteur")||full.UseApple("porteur")!=(0,0)||full.Count(HotelFinds.AppleKey)!=1)throw new Exception("Pomme consommée à tort.");
        var battleBag=new NativePrologueInventory();battleBag.IntroduceArtsFromStory();var apple=battleBag.Collect(NativePrologueInventory.HotelAppleSite)!;
        var run=BattleCharsetReference.Start("Vérification",DateTimeOffset.UtcNow);var battle=run.RequireActiveTacticalCombat();var actor=battle.Allies.First();var ally=actor; var companion=battle.Allies.Skip(1).First();
        ally.DebugSetVitals(ally.MaxVitality-30,0);ally.SpendMana(10);int pv=ally.CurrentVitality,pm=ally.Mana;
        var session=SideBattleSession.StartScenario(run,battleBag);if(session.View.ActiveCombatantId!=actor.Id.Value)throw new Exception("Initiative pomme.");
        var card=session.View.UsableBattleItems.Single(i=>i.ItemId==apple.Id.Value);if(card.TargetingType!="SingleAlly"||card.LegalTargetIds?.Contains(ally.Id.Value)!=true||card.LegalTargetIds?.Contains(companion.Id.Value)!=true)throw new Exception("Cible pomme invalide.");
        try{session.Send(new("item",actor.Id.Value,battle.Enemies.First().Id.Value,Item:apple.Id.Value)).GetAwaiter().GetResult();throw new Exception("La pomme a ciblé un ennemi.");}catch(ConflictException){}
        var response=session.Send(new("item",actor.Id.Value,ally.Id.Value,Item:apple.Id.Value)).GetAwaiter().GetResult();
        if(ally.CurrentVitality!=Math.Min(ally.MaxVitality,pv+200)||ally.Mana!=Math.Min(ally.MaxMana,pm+35)||battleBag.Count(HotelFinds.AppleKey)!=0||session.View.UsableBattleItems.Any(i=>i.ItemId==apple.Id.Value)||!response.Events.Any(e=>e.Kind=="Item"&&e.SkillKey==HotelFinds.AppleKey))throw new Exception($"Pomme combat : {ally.CurrentVitality-pv} PV, {ally.Mana-pm} PM.");
        GD.Print("NOOOLUTH_HOTEL_APPLE_OK : menu, ciblage, soin 200, mana 35, consommation et reprise.");
    }
}
