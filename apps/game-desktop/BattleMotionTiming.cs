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
        Godot.GD.Print("SIDE_BATTLE_TIMING_OK");
    }
}
