namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>The Porteur's new, automatically learned first technique.</summary>
public static class PorteurInnate
{
    public const string Key = "skill.porteur.perce-nuit";
    public const string Name = "Perce-nuit";
    public const string Description = "Lance une gerbe de flamme depuis la lanterne sur l’ennemi ciblé. Inflige des dégâts et soigne le lanceur pour 50 % des dégâts infligés. Toutes ses techniques offensives utilisent sa statistique d’attaque la plus élevée.";
    public const string EarthDescription = "Lance un projectile de terre depuis la lanterne sur l’ennemi ciblé. Inflige des dégâts et soigne le lanceur pour 50 % des dégâts infligés. Toutes ses techniques offensives utilisent sa statistique d’attaque la plus élevée.";
    // Provisional tuning, pending the complete redesign of the Porteur's talents.
    public const int Power = 18;
    public const int ManaCost = 8;
    public static bool Drains(CombatantSkill skill)=>skill.Key==Key&&!PorteurWindTalents.Sweeping(skill);
    public static int DrainAmount(int actualVitalityLost,bool trinket=false)
    {
        int baseHeal=Math.Max(0,actualVitalityLost)/2;
        return trinket?(int)Math.Round(baseHeal*.90m,MidpointRounding.AwayFromZero):baseHeal;
    }
    public static CombatantSkill Skill(IReadOnlyCollection<string>? talentTags=null)
    {
        bool earth=talentTags?.Contains(PorteurEarthTalents.Earth(2))==true;
        bool sweep=talentTags?.Contains(PorteurWindTalents.Wind(4))==true;
        List<SkillStatusEffectSpec> effects=[];
        if(talentTags?.Contains(PorteurFireTalents.Fire(3))==true)effects.Add(CampaignStatusCatalog.Burning);
        if(earth)effects.Add(CampaignStatusCatalog.Weakness);
        return CombatantSkill.Create(Key, Name, "Damage", sweep?"AllEnemies":"SingleEnemy", "Damage",
            ManaCost, 0, Power, tags: [earth?"earth":"fire", "visual:magic", ..(talentTags??[])], category: "Magic", tacticalRange: 3,
            emotionalRegister: earth?"Earth":"Neutral",statusEffects:effects,tacticalAreaShape:sweep?TacticalAreaShape.Map:TacticalAreaShape.Single);
    }
}
