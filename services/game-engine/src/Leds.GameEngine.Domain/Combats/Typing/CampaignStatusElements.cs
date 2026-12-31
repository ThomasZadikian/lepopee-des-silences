using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.Domain.Combats.Typing;

public static class CampaignStatusElements
{
    public static EmotionalType Element(string key) => key switch
    {
        CampaignStatusCatalog.BurningKey => EmotionalType.Fire,
        CampaignStatusCatalog.ParalysisKey or SatyrTalents.Friction or SatyrTalents.LightningMark => EmotionalType.Lightning,
        CampaignStatusCatalog.PoisonKey or AnnexEnemySkills.PasteStatus or AnnexEnemySkills.StonePhysical
            or AnnexEnemySkills.StoneMagic or AnnexEnemySkills.Claw or AnnexEnemySkills.Burrow or AnnexEnemySkills.TunnelReady => EmotionalType.Earth,
        CampaignStatusCatalog.CurseKey or CampaignStatusCatalog.BlindKey or MinaDreamEye.Illusion
            or "prologue.veilleur.disparition" => EmotionalType.Darkness,
        CampaignStatusCatalog.DazzledKey or ManeTalents.CompassionRegeneration or ManeTalents.CompassionBurn
            or ManeTalents.CompassionGuard or ManeTalents.JoinedFocus or ManeTalents.Soothing => EmotionalType.Light,
        _=>EmotionalType.Neutral
    };
}
