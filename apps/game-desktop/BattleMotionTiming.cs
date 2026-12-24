using Leds.GameEngine.Application.Combats.Dtos;

/// <summary>Historical poses.ts durations and contact point, now expressed in seconds.
/// The atlas may extend the hold after contact. Dedicated choreography shares the same contact clock as replay.</summary>
internal static class BattleMotionTiming
{
    internal record Timing(float Duration,float Contact);
    internal const float PerceContact=.74f;
    internal static Timing For(TacticalCombatEventDto e,bool reduced)
    {
        if(reduced)return new(.38f,.205f);
        if(e.SkillKey=="skill.intro.veilleur.disparition")return new(1.4f,.68f);
        if(e.SkillKey=="skill.intro.particule.chuchotement")return new(2.1f,1.23f);
        if(e.SkillKey=="skill.intro.salamandre.gerbe-de-flamme")return new(1.85f,.93f);
        if(e.SkillKey=="talent.intro.salamandre.aura-brulante")return new(1.18f,.68f);
        if(e.SkillKey=="skill.porteur.perce-nuit")return new(1.34f,PerceContact);
        string? motion=e.SkillKey=="skill.porteur.rafale"?"flurry":e.Visual;
        int ms=motion switch {
            "butler-bow"=>820,"butler-tea"=>740,"leap"=>1440,"spin"=>1050,
            "quake"=>920,"back-jump"=>820,"flurry"=>350,"spin-hit" or "spin-last"=>420,_=>640};
        if(e.Kind=="Move"&&motion is null)ms=640;
        bool basic=e.SkillKey is "action.basic.attack" or "action.basic.guard" or "skill.basic.strike" or "skill.basic.guard";
        double factor=e.Kind=="Skill"?(basic?1.15:1.5):1;
        ms=(int)Math.Round(ms*factor,MidpointRounding.AwayFromZero);
        int hit=(int)Math.Round(ms*.54,MidpointRounding.AwayFromZero);
        return new(ms/1000f,hit/1000f);
    }
    internal readonly record struct Presentation(float Motion,float Contact,float ImpactHold,float Total);

    internal static int ReadoutRows(TacticalImpactDto impact)
    {
        if(impact.Dodged||impact.Missed||impact.Effectiveness=="Immune")return 1;
        return (impact.Critical?1:0)+(impact.VitalityDelta!=0?1:0)+(impact.GuardAbsorbed!=0?1:0)
            +(impact.GuardGranted!=0?1:0)+(impact.AppliedEffects?.Count??0)+(impact.Defeated?1:0);
    }

    /// <summary>Motion and every finite atlas track keep their original clock.
    /// The replay then stays on a readable, settled frame before the next cue.</summary>
    internal static Presentation Present(TacticalCombatEventDto e,float atlasEnd,bool reduced)
    {
        var t=For(e,reduced);
        float motion=reduced?t.Duration:Math.Max(t.Duration,atlasEnd);
        var groups=e.Impacts.GroupBy(i=>i.CombatantId).Select(g=>g.Sum(ReadoutRows)).Where(n=>n>0).ToArray();
        // Accessibility reduces movement, not the time available to read.
        float read=groups.Length==0?0:1.35f+(groups.Length>1?.25f:0)+Math.Min(.7f,(groups.Max()-1)*.20f);
        float total=Math.Max(motion+.30f,t.Contact+read+.18f);
        return new(motion,t.Contact,read,total);
    }

    internal static void Verify()
    {
        var id=Guid.NewGuid();
        var strike=TacticalCombatEventDto.Skill(id,"Porteur","action.basic.attack","Attaque",id,[]);
        var leap=strike with {SkillKey="skill.porteur.bond",Visual="leap"};
        var flurry=leap with {SkillKey="skill.porteur.rafale"};
        var perce=strike with {SkillKey="skill.porteur.perce-nuit",Visual="magic"};
        if(For(strike,false)!=new Timing(.736f,.397f)||For(leap,false)!=new Timing(2.16f,1.166f)
            ||For(flurry,false)!=new Timing(.525f,.284f)||For(leap,true)!=new Timing(.38f,.205f)||For(perce,false)!=new Timing(1.34f,.74f)||For(perce,true)!=new Timing(.38f,.205f))
            throw new Exception("Le timing de contact historique a changé.");
        var impact=strike with{Impacts=[new(id,12,false)]};
        var group=impact with{Impacts=[new(id,12,false),new(Guid.NewGuid(),0,false,GuardAbsorbed:2),
            new(Guid.NewGuid(),0,false,Missed:true),new(Guid.NewGuid(),-8,false)]};
        var shortCast=Present(impact,.3f,false);
        var longCast=Present(group,3.8f,false);
        var reducedCast=Present(group,3.8f,true);
        if(shortCast.Motion!=For(strike,false).Duration||shortCast.Contact!=For(strike,false).Contact||
            shortCast.Total-shortCast.Contact<1.35f||longCast.Motion!=3.8f||longCast.Total<longCast.Motion+.29f||
            longCast.ImpactHold<shortCast.ImpactHold||reducedCast.Motion!=.38f||reducedCast.ImpactHold!=longCast.ImpactHold)
            throw new Exception("Le temps de lecture doit être indépendant de la pose ou du mouvement réduit.");
        Godot.GD.Print("COMBAT_PRESENTATION_PACING_OK : rythme des poses, fin des effets, lecture de chaque impact, mode réduit.");
        Godot.GD.Print("SIDE_BATTLE_TIMING_OK");
    }
}
