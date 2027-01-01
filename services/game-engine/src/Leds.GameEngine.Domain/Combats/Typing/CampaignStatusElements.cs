using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.Domain.Combats.Typing;

public static class CampaignStatusElements
{
    public static EmotionalType Element(string key) => key switch
    {
        CampaignStatusCatalog.HasteKey=>EmotionalType.Wind,
        CampaignStatusCatalog.BleedingKey=>EmotionalType.Neutral,
        CampaignStatusCatalog.BurningKey or CampaignStatusCatalog.GalvanizedKey => EmotionalType.Fire,
        CampaignStatusCatalog.ParalysisKey or SatyrTalents.Friction or SatyrTalents.LightningMark => EmotionalType.Lightning,
        SatyrTalents.SuspendedIce or SatyrTalents.FrostArmorStatus or SatyrTalents.ColossusStatus or SatyrTalents.ColossusTaunt => EmotionalType.Ice,
        CampaignStatusCatalog.ProtectionKey or CampaignStatusCatalog.WeakenedKey or CampaignStatusCatalog.WeaknessKey or PorteurEarthTalents.MarkKey or CampaignStatusCatalog.PoisonKey or AnnexEnemySkills.PasteStatus or AnnexEnemySkills.StonePhysical
            or AnnexEnemySkills.StoneMagic or AnnexEnemySkills.Claw or AnnexEnemySkills.Burrow or AnnexEnemySkills.TunnelReady => EmotionalType.Earth,
        CampaignStatusCatalog.CurseKey or CampaignStatusCatalog.BlindKey or MinaDarkTalents.VowsKey or MinaDarkTalents.MarkKey or MinaDreamEye.Illusion
            or "prologue.veilleur.disparition" => EmotionalType.Darkness,
        HizumiWaterTalents.WardKey or HizumiWaterTalents.FocusKey=>EmotionalType.Water,
        CampaignStatusCatalog.DazzledKey or CampaignStatusCatalog.RecoveryKey or ManeTalents.CompassionRegeneration or ManeTalents.CompassionBurn
            or ManeTalents.CompassionGuard or ManeTalents.JoinedFocus or ManeTalents.Soothing => EmotionalType.Light,
        _=>EmotionalType.Neutral
    };
}
