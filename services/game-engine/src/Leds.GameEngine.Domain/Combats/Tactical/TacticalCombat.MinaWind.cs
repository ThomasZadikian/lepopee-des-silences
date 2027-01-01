using Leds.GameEngine.Domain.Combats.StatusEffects;

namespace Leds.GameEngine.Domain.Combats.Tactical;

public sealed partial class TacticalCombat
{
    // One benefit per source per actual bleed tick, with no payment for guard,
    // overheal, overkill, another caster, or a defeated Mina.
    private IReadOnlyList<PeriodicRecovery> RecoverFromMinaBleeding(IReadOnlyCollection<StatusTickEvent> ticks)
    {
        List<PeriodicRecovery> result=[];
        foreach(var tick in ticks.Where(t=>!t.Expired&&t.EffectKey==CampaignStatusCatalog.BleedingKey&&t.Kind==StatusEffectKind.DamageOverTime))
        foreach(var share in tick.SourceVitalityDamage??[])
        {
            var mina=Allies.FirstOrDefault(a=>a.Id.Value==share.SourceId&&!a.IsDefeated&&MinaWindTalents.Has(a,5));
            if(mina==null||share.VitalityDamage<=0)continue;
            int amount=MinaWindTalents.Recovery(share.VitalityDamage);
            if(amount<=0)continue;
            int hp=mina.CurrentVitality,mp=mina.Mana;
            if(!HealingBlocked&&hp<mina.MaxVitality)mina.ApplyHeal(Math.Min(amount,mina.MaxVitality-hp));
            mina.GainMana(amount);
            int life=mina.CurrentVitality-hp,mana=mina.Mana-mp;
            if(life>0||mana>0)result.Add(new(mina.Id.Value,life,mana));
        }
        return result;
    }
}
