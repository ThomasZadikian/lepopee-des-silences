using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Tactical;

public partial class SideBattle
{
    // One plan per replay event. Never integrate speed or sample the moving target on every draw.
    private readonly record struct Approach(Vector2 Travel,ExpressiveBattlePoses.Gait Gait);
    private Approach? approach;

    private static bool Planted(TacticalCombatEventDto e) =>
        e.Kind=="Item" || e.SkillKey!=null&&AnnexEnemySkills.IsSkill(e.SkillKey)|| ExpressiveBattlePoses.IsGuard(e) || CombatArts.IsArt(e.SkillKey) ||
        e.SkillKey?.StartsWith("skill.mina.",StringComparison.Ordinal)==true ||
        e.SkillKey?.StartsWith("skill.thomas.",StringComparison.Ordinal)==true ||
        e.SkillKey is SatyrTalents.ManaBreath or SatyrTalents.Burn or SatyrTalents.Lightning or SatyrTalents.StalactiteFall or SatyrTalents.IceBurst ||
        e.SkillKey!=null&&SatyrTalents.IsIceSkill(e.SkillKey)||
        e.SkillKey?.StartsWith("skill.mane.",StringComparison.Ordinal)==true ||
        e.Visual is TacticalActionVisual.MinaBear or "bow" or "crossbow" or "staff" or "magic"
            or "grimoire" or "book" or "sceptre" or "butler-bow" or "butler-tea" ||
        e.SkillKey is PorteurInnate.Key or PorteurFireTalents.Gerbes or PorteurFireTalents.Veille or PorteurEarthTalents.Wall or PorteurEarthTalents.Crust or PorteurWindTalents.Slash or PorteurWindTalents.Haste or PorteurWindTalents.Tailwind or "skill.guette-vase.affut" or
            PrologueEnemySkills.Disappear or PrologueEnemySkills.Whisper or
            PrologueEnemySkills.FlameBreath or PrologueEnemySkills.BurningAura;

    private Approach? PlanApproach(TacticalCombatEventDto e)
    {
        if(reduced||e.Kind is not ("Skill" or "Attack")||Planted(e)||e.TargetId is not Guid victim||
           !frames.TryGetValue(e.ActorId,out var actor)||!frames.TryGetValue(victim,out var target))return null;
        var a=seats.FirstOrDefault(s=>s.Id==e.ActorId);
        var b=seats.FirstOrDefault(s=>s.Id==victim);
        if(a==null||b==null||a.Ally==b.Ally||a.Figure is "dream-eye" or "wolf"||b.Figure=="wolf"||
           !BattleCharsets.Heights.ContainsKey(a.Figure)||!BattleCharsets.Heights.ContainsKey(b.Figure)||
           DreamFrozen(a.Id)||rewriteActor==a.Id)return null;

        var gait=ExpressiveBattlePoses.Style(a.Figure,e.Visual);
        var strike=ExpressiveBattlePoses.Advance(gait,.54f);
        var dest=FigurePose(b,target.Bounds);
        if(dest.Source is not Rect2 cell||cell.Size!=BattleCharsets.Cell(0).Size)return null;
        float height=a.Figure=="guette-vase"?actor.Bounds.Size.X*80/171:actor.Bounds.Size.Y;
        var attacker=BattleCharsets.Destination(a.Figure,new(actor.Bounds.GetCenter().X,actor.Bounds.End.Y),height);
        int direction=target.Bounds.GetCenter().X>actor.Bounds.GetCenter().X?1:-1;
        var travel=ContactTravel(PixelSheet(a.Figure),BattleCharsets.Cell(strike.Pose),attacker,
            dest.Art,cell,dest.Destination,direction);
        if(e.Impacts.Any(i=>i.CombatantId==victim&&(i.Dodged||i.Missed)))
            travel.X=direction*Math.Max(0,Math.Abs(travel.X)-24);
        return new(travel,gait);
    }

    // Find the closest two opaque edges on the same scanline. Coordinates include
    // the true atlas scales and off-centre pivots, including on a sloped arena.
    private Vector2 ContactTravel(Texture2D art,Rect2 cell,Rect2 dst,
        Texture2D other,Rect2 otherCell,Rect2 otherDst,int facing)
    {
        const float foot=132f/144;
        float dy=otherDst.Position.Y+otherDst.Size.Y*foot-(dst.Position.Y+dst.Size.Y*foot);
        float start=Math.Max(dst.Position.Y+dy,otherDst.Position.Y);
        float end=Math.Min(dst.End.Y+dy,otherDst.End.Y);
        var sourceMask=figureHitMask.Project(art,cell,dst);
        var targetMask=figureHitMask.Project(other,otherCell,otherDst);
        float nearest=float.MaxValue;
        for(float y=start;y<end;y++)
        {
            float x=sourceMask.Edge(y-dy,facing);
            if(!float.IsFinite(x))continue;
            float target=targetMask.Edge(y,-facing);
            if(float.IsFinite(target))nearest=Math.Min(nearest,(target-x)*facing);
        }
        if(nearest==float.MaxValue)return Vector2.Zero;
        return new(facing*Math.Max(0,nearest+4),dy);
    }

    private (Vector2 Shift,float Lift,int Pose,bool Returning)? ActionPresentation(Guid id)
    {
        if(reduced||phase!="action"||elapsed>=motionDuration||cue?.ActorId!=id)return null;
        if(approach is not {} plan)return DuelPresentation(id);
        float p=BattleCharsets.Progress(elapsed,contactAt,motionDuration);
        var motion=ExpressiveBattlePoses.Advance(plan.Gait,p);
        return(plan.Travel*motion.GroundFraction,motion.Lift,motion.Pose,false);
    }
}
