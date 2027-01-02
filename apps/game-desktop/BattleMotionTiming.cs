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
        if(e.SkillKey!=null&&Leds.GameEngine.Domain.Combats.Tactical.AnnexEnemySkills.IsSkill(e.SkillKey))return new(1.65f,.91f);
        if(e.SkillKey=="skill.story.eye.regard-infini")return new(3.2f,1.55f);
        if(e.SkillKey=="skill.intro.veilleur.disparition")return new(1.4f,.68f);
        if(e.SkillKey=="skill.intro.particule.chuchotement")return new(2.1f,1.23f);
        if(e.SkillKey=="skill.intro.salamandre.gerbe-de-flamme")return new(1.85f,.93f);
        if(e.SkillKey=="talent.intro.salamandre.aura-brulante")return new(1.18f,.68f);
        if(e.SkillKey=="skill.satyr.stalactite-fall")return new(1.25f,.65f);
        if(e.SkillKey=="skill.satyr.ice-burst")return new(1.65f,.91f);
        if(e.SkillKey?.StartsWith("skill.satyr.",StringComparison.Ordinal)==true && Leds.GameEngine.Domain.Combats.Tactical.SatyrTalents.IsIceSkill(e.SkillKey))return new(1.7f,.95f);
        if(e.SkillKey=="skill.satyr.lightning")return new(1.48f,.91f);
        if(e.SkillKey is "skill.satyr.burn" or "skill.satyr.mana-breath")return new(1.95f,1.18f);
        if(SideBattle.IsSweepingPerce(e))return new(2.55f,1.70f);
        if(e.SkillKey==Leds.GameEngine.Domain.Combats.Tactical.PorteurWindTalents.Slash)return new(1.95f,1.05f);
        if(e.SkillKey==Leds.GameEngine.Domain.Combats.Tactical.PorteurWindTalents.Haste)return new(1.65f,.91f);
        if(e.SkillKey==Leds.GameEngine.Domain.Combats.Tactical.PorteurWindTalents.Tailwind)return new(2.15f,1.12f);
        if(e.SkillKey=="skill.porteur.perce-nuit")return new(e.Impacts.Any(i=>i.EarthMarkBurst)?2f:1.34f,PerceContact);
        if(e.SkillKey==Leds.GameEngine.Domain.Combats.Tactical.PorteurFireTalents.Gerbes)return e.Visual==Leds.GameEngine.Domain.Combats.Tactical.PorteurFireTalents.EclatVisual?new(2.05f,1.05f):new(2.7f,1.8f);
        if(e.SkillKey==Leds.GameEngine.Domain.Combats.Tactical.PorteurFireTalents.Veille)return new(1.85f,.95f);
        if(e.SkillKey=="skill.mina.whirlwind")
        {
            if(e.StrikeTotal<=1)return new(2.45f,1.58f);
            if(e.StrikeNumber==1)return new(1.75f,1.20f);
            if(e.StrikeNumber==e.StrikeTotal)return new(1.45f,.48f);
            return new(.82f,.42f);
        }
        if(e.Impacts.Any(i=>i.PeriodicEffect?.EffectKey=="mina.wind.blessed-wounds"))return new(1.40f,.72f);
        if(e.Impacts.Any(i=>i.ReflectionCues?.Any(r=>r.Kind=="water")==true))return new(2.4f,1.05f);
        if(e.SkillKey=="skill.mane.water-shield")return new(1.95f,1.1f);
        if(e.SkillKey=="skill.mane.serenity")return new(1.9f,.95f);
        if(e.SkillKey=="skill.mane.wave")return new(3.1f,2.25f);
        if(e.SkillKey=="skill.mane.prayer")return new(1.70f,.88f);
        if(e.SkillKey=="skill.mane.light-halo")return e.Visual=="hizumi-halo-dawn"?new(2.85f,1.73f):new(2.3f,1.25f);
        if(e.SkillKey=="skill.mina.dark-vows")return new(3.2f,2.4f);
        if(e.SkillKey=="skill.mina.shadow-mark")return new(1.7f,.95f);
        if(e.SkillKey=="skill.mina.shadow-echo")return new(1.15f,.63f);
        if(e.SkillKey=="skill.mina.shadow-burst")return new(2.1f,1.30f);
        if(e.SkillKey=="skill.mina.last-breath")return new(1.8f,1.10f);
        if(e.SkillKey=="skill.mina.rengorgement")return new(1.95f,1.20f);
        if(e.SkillKey=="skill.mina.earth-strike")return new(2.5f,1.65f);
        if(e.SkillKey=="skill.mina.earth-golem")return new(2.0f,1.3f);
        if(e.SkillKey=="skill.mina.golem-burst")return new(2.0f,1.15f);
        if(e.SkillKey=="skill.mina.golem-return")return new(1.65f,.85f);
        if(e.SkillKey==Leds.GameEngine.Domain.Combats.Tactical.PorteurEarthTalents.Wall)return new(2.6f,e.Visual==Leds.GameEngine.Domain.Combats.Tactical.PorteurEarthTalents.WallBlastVisual?1.8f:1.55f);
        if(e.SkillKey==Leds.GameEngine.Domain.Combats.Tactical.PorteurEarthTalents.Crust)return new(1.7f,.95f);
        if(e.Impacts.Any(i=>i.EarthMarkBurst))return new(2f,.74f);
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
    // Do not slow the simulation, menu, or ambient movement. Stretch only the authored
    // action clock, then display results and let the scene breathe without action text.
    internal const float MotionScale=1.28f, FeedbackFade=.30f;
    internal readonly record struct Presentation(float Motion,float Contact,float ImpactHold,
        float FeedbackUntil,float Rest,float Scale)
    {
        internal float Total=>FeedbackUntil+Rest;
    }

    internal const float ReadoutStartRatio=.55f;
    internal readonly record struct ReadoutSchedule(float Lifetime,float Interval);
    internal static ReadoutSchedule ReadoutClock(float hold,int longest)
    {
        if(hold<=0||longest<=0)return new(0,0);
        float lifetime=hold/(1+Math.Max(0,longest-1)*ReadoutStartRatio);
        return new(lifetime,lifetime*ReadoutStartRatio);
    }

    internal static int ReadoutRows(TacticalImpactDto impact)
    {
        return SideBattle.ImpactLines(impact,false).Count(l=>l.Floats);
    }

    /// <summary>All finite atlas tracks share the same slowed contact clock as the poses.
    /// Rest follows the completed effect and feedback fade; commands remain locked until then.</summary>
    internal static Presentation Present(TacticalCombatEventDto e,float atlasEnd,bool reduced,bool continuingCombo=false,SideBattle.FeedbackTarget[]? cueFeedback=null)
    {
        if(SideBattle.SilentTick(e))return new(0,0,0,0,0,1);
        var t=For(e,reduced);
        float scale=reduced?1:MotionScale;
        float motion=(reduced?t.Duration:Math.Max(t.Duration,atlasEnd))*scale;
        float contact=t.Contact*scale;
        var feedback=cueFeedback??SideBattle.FloatingFeedbackTargets(e);
        var groups=feedback.Select(g=>g.Lines.Length).ToArray();
        // One independent sequence per recipient, simultaneously. The longest
        // sequence dictates the reading window, not the sum of everyone else's
        // messages. Reduced motion uses exactly the same reading clock.
        bool automatic=e.Automatic||e.Kind=="Tick";
        int longest=groups.Length==0?0:groups.Max();
        float lineLifetime=longest==1?(continuingCombo?1.35f:automatic?1.60f:1.75f)+(groups.Length>1?.32f:0):
            continuingCombo?.83f:automatic?.92f:1.01f;
        int slots=feedback.Length==0?0:feedback.Max(g=>SideBattle.ReadoutSlotCount(g.Lines));
        float read=longest==0?(SideBattle.ArtResult(e)!=null?1.65f:0):
            lineLifetime*(1+(slots-1)*ReadoutStartRatio);
        // Feedback begins at the impact contact, while choreography continues.
        // Each line keeps its lifetime, while later lines start sooner.
        float feedbackUntil=Math.Max(motion,contact+read)+FeedbackFade;
        float rest=continuingCombo?.20f:automatic?.52f:.65f;
        return new(motion,contact,read,feedbackUntil,rest,scale);
    }

    internal static float FeedbackOpacity(float elapsed,float until,float fade)
        =>1-Godot.Mathf.SmoothStep(Math.Max(0,until-fade),until,elapsed);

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
        if(shortCast.Motion<For(strike,false).Duration*1.20f || shortCast.Total-shortCast.Contact<2.35f || shortCast.ImpactHold<1.6f ||
            longCast.Total-longCast.Motion<.60f || reducedCast.Total-reducedCast.Contact<2.25f)
            throw new Exception("Le combat doit ralentir ses gestes et garder un vrai temps de respiration après les impacts.");
        bool Close(float a,float b)=>Math.Abs(a-b)<.0001f;
        var combo=Present(impact,.3f,false,true);
        if(!Close(shortCast.Motion,For(strike,false).Duration*MotionScale)||!Close(shortCast.Contact,For(strike,false).Contact*MotionScale)||
            !Close(longCast.Motion,3.8f*MotionScale)||longCast.ImpactHold<=shortCast.ImpactHold||
            reducedCast.Motion!=.38f||reducedCast.Contact!=.205f||reducedCast.ImpactHold!=longCast.ImpactHold||
            shortCast.Rest<.6f||reducedCast.Rest!=shortCast.Rest||combo.Rest>=shortCast.Rest||combo.ImpactHold<1.35f||
            FeedbackOpacity(shortCast.Contact+shortCast.ImpactHold-.01f,shortCast.FeedbackUntil,FeedbackFade)<.99f||
            FeedbackOpacity(shortCast.FeedbackUntil+.2f,shortCast.FeedbackUntil,FeedbackFade)!=0||
            longCast.FeedbackUntil<longCast.Motion-.001f)
            throw new Exception("Les poses et atlas doivent rester synchronisés, la lecture entière et le repos sans bandeau.");
        var detailed=impact with{Impacts=[new(id,12,false,Effectiveness:"Weak",Critical:true)]};
        var staged=Present(detailed,3.8f,false);
        var visible=SideBattle.FloatingFeedbackTargets(detailed).Single().Lines;
        var clock=ReadoutClock(staged.ImpactHold,SideBattle.ReadoutSlotCount(visible));
        var ready=ReadoutClock(Present(detailed,3.8f,true).ImpactHold,SideBattle.ReadoutSlotCount(visible));
        if(!Close(staged.FeedbackUntil,Math.Max(staged.Motion,staged.Contact+staged.ImpactHold)+FeedbackFade)||
            !Close(clock.Lifetime,1.01f)||clock.Interval>=clock.Lifetime||clock.Interval<=0||
            clock!=ready||staged.ImpactHold>=visible.Length*clock.Lifetime||
            !visible.Select(l=>l.FloatingText).SequenceEqual(["12","Faible","✦ Coup critique"]))
            throw new Exception("Le chiffre et la faiblesse doivent commencer au contact, sans raccourcir leur lecture.");
        Godot.GD.Print("COMBAT_PRESENTATION_PACING_OK : gestes et effets ralentis de 28 %, lecture, fondu et repos distincts, mode réduit.");
        Godot.GD.Print("SIDE_BATTLE_TIMING_OK");
    }
}
