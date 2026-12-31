namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>The Porteur's new, automatically learned first technique.</summary>
public static class PorteurInnate
{
    public const string Key = "skill.porteur.perce-nuit";
    public const string Name = "Perce-nuit";
    public const string Description = "Lance une gerbe de flamme depuis la lanterne sur l’ennemi ciblé. Inflige des dégâts magiques et soigne le lanceur pour 50 % des dégâts infligés.";
    // Provisional tuning, pending the complete redesign of the Porteur's talents.
    public const int Power = 18;
    public const int ManaCost = 8;
    public static int DrainAmount(int actualVitalityLost,bool trinket=false)
    {
        int baseHeal=Math.Max(0,actualVitalityLost)/2;
        return trinket?(int)Math.Round(baseHeal*.90m,MidpointRounding.AwayFromZero):baseHeal;
    }
    public static CombatantSkill Skill(IReadOnlyCollection<string>? talentTags=null) => CombatantSkill.Create(Key, Name, "Damage", "SingleEnemy", "Damage",
        ManaCost, 0, Power, tags: ["fire", "visual:magic", ..(talentTags??[])], category: "Magic", tacticalRange: 3, emotionalRegister: "Neutral",
        statusEffects:talentTags?.Contains(PorteurFireTalents.Fire(3))==true?[CampaignStatusCatalog.Burning]:[]);
}
