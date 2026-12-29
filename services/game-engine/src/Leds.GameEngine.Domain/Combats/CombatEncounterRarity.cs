namespace Leds.GameEngine.Domain.Combats;

/// <summary>Shared campaign rarity distribution. Encounter seeds must be persisted by their owner.</summary>
public static class CombatEncounterRarity
{
    static readonly string[] Rarities=["Common","Uncommon","Rare","Epic","Legendary",Combatant.ChromaticRarity];
    public static string Grade(decimal roll)=>Rarities[roll switch
    {
        <.001m=>5,<.013m=>4,<.043m=>3,<.133m=>2,<.353m=>1,_=>0
    }];
}
