using Godot;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Application.Combats.Dtos;

public partial class SideBattle
{
    internal sealed record ImpactLine(string Text,Color Ink,bool Repeatable=false,string? EffectKey=null)
    {
        // Knowledge inscriptions are still authoritative effects, and remain in
        // FeedbackTargets and the journal. Only the floating text omits them.
        internal bool ImpactDamage=>Repeatable&&(Text.StartsWith("-")&&Text.EndsWith(" PV")||Text.EndsWith(" absorbés"));
        internal bool Floats=>EffectKey!=ThomasTalents.Analyzed&&Text!="K.O.";
        // The journal retains the signed, unit-qualified delta. On the actor the
        // damage is simply a red number, healing carries its +, and secondary
        // resources keep their explicit units.
        internal string FloatingText=>Repeatable&&Text.EndsWith(" PV",StringComparison.Ordinal)
            ?Text[..^3].TrimStart('-'):Text;
    }
    private sealed record ImpactGroup(Guid Target,string Name,Rect2? LastWorldBounds,ImpactLine[] Lines);
    internal readonly record struct ReadoutPlacement(Guid Target,int Index,ImpactLine Line,string Text,
        Rect2 Box,int Size,float Alpha,Vector2 Origin,bool Detached);
    private readonly List<ImpactGroup> readouts=[];

    private readonly Dictionary<Guid,Rect2> pendingFeedbackAnchors=[];
    private readonly HashSet<Guid> delayedEnemyDeaths=[];
    private readonly Dictionary<(Guid Target,int Index),Rect2> stillReadoutBoxes=[];
    private bool feedbackComboContinues;
    // Feedback uses the same real contact frame as the replay and impact sound.
    private float FeedbackStart=>impactShownAt;
    private float FeedbackAge=>elapsed-FeedbackStart;
    internal static IEnumerable<ImpactLine> ImpactLines(TacticalImpactDto h,bool groupVeil)
    {
        if(h.Dodged){yield return new("Esquive",gold);yield break;}
        if(h.Missed){yield return new("Raté",gold);yield break;}
        if(h.Effectiveness=="Immune"){yield return new("Intouchable",gold);yield break;}
        if(h.Effectiveness=="Weak")yield return new("Faible",new Color("ffb0a1"));
        if(h.Effectiveness=="Resistant")yield return new("Résisté",new Color("a7dbe6"));
        if(h.LightningMarkConsumed)yield return new("Éclair · marque consumée",new Color("bbdef3"));
        if(h.FireAbsorbed)yield return new("Absorption des flammes",new Color("f6c886"));
        if(h.Critical)yield return new(h.VitalityDelta<0?"✦ Soin critique":"✦ Coup critique",gold);
        // Replay the actual signed engine delta, never a forecast or HP-capacity change.
        if(h.VitalityDelta>0&&!h.VitalityCapacityOnly)
            yield return new($"-{h.VitalityDelta} PV",red,true);
        if(h.VitalityDelta<0&&!h.VitalityCapacityOnly)
            yield return new($"+{-h.VitalityDelta} PV",new Color("79f2a5"),true);
        if(h.GuardAbsorbed>0)yield return new($"{h.GuardAbsorbed} absorbés",gold,true);
        if(h.GuardGranted>0)yield return new($"+{h.GuardGranted} garde",gold,true);
        if(h.ManaRestored>0)yield return new($"+{h.ManaRestored} PM",new Color("88c4ff"),true);
        foreach(var effect in h.AppliedEffects??[])
            if(!groupVeil||effect.Key!=CombatArts.VeilStatus)yield return new(effect.Name,gold,EffectKey:effect.Key);
        if(h.Defeated)yield return new("K.O.",red);
    }

    internal sealed record FeedbackTarget(Guid Id,ImpactLine[] Lines);
    internal static FeedbackTarget[] FeedbackTargets(TacticalCombatEventDto e)
    {
        // Keep the authoritative order and every numerical result; collapse
        // repeated semantic labels from the same action on the same target.
        var ordered=e.Impacts.Select(i=>(Id:i.CombatantId,Lines:ImpactLines(i,e.SkillKey==CombatArts.VeilSkill)))
            .Concat((e.HeroicCues??[]).Select(h=>(Id:h.TargetId,Lines:(IEnumerable<ImpactLine>)[new("✦ Talent héroïque",gold)])));
        return ordered.GroupBy(i=>i.Id).Select(g=>
        {
            var seen=new HashSet<string>(StringComparer.Ordinal);
            return new FeedbackTarget(g.Key,g.SelectMany(i=>i.Lines)
                .Where(l=>l.Repeatable||seen.Add(l.Text)).ToArray());
        }).Where(g=>g.Lines.Length>0).ToArray();
    }
    internal static FeedbackTarget[] FloatingFeedbackTargets(TacticalCombatEventDto e)
        =>FloatingFeedbackTargets([e]);

    internal static FeedbackTarget[] FloatingFeedbackTargets(IEnumerable<TacticalCombatEventDto> events)
        =>events.SelectMany(FeedbackTargets).GroupBy(g=>g.Id).Select(g=>
        {
            // Preserve the approved order: weakness/resistance and critical
            // labels precede their contextual number, then other results.
            // Keep every real repeated delta; only semantic labels are deduplicated.
            var seen=new HashSet<string>(StringComparer.Ordinal);
            var lines=g.SelectMany(x=>x.Lines).Where(l=>l.Floats&&(l.Repeatable||seen.Add(l.Text))).ToList();
            int damage=lines.FindIndex(l=>l.ImpactDamage);
            // Put the first real impact on the right, with its contextual label
            // on the left at the same instant. Journal ordering remains unchanged.
            if(damage>0)
            {
                var value=lines[damage];
                lines.RemoveAt(damage);
                lines.Insert(0,value);
            }
            return new FeedbackTarget(g.Key,lines.ToArray());
        }).Where(g=>g.Lines.Length>0).ToArray();

    internal static bool HasAudibleImpact(TacticalCombatEventDto e)
        =>e.Impacts.Any(i=>!i.Missed&&!i.Dodged&&i.Effectiveness!="Immune"&&
            ((i.VitalityDelta>0&&!i.VitalityCapacityOnly)||i.GuardAbsorbed>0));

    internal static bool ContinuesFeedbackCombo(TacticalCombatEventDto e,TacticalCombatEventDto? next)
    {
        if(next==null||e.Kind!=TacticalCombatEventDto.SkillKind||next.Kind!=e.Kind||
            e.ActorId!=next.ActorId||e.SkillKey!=next.SkillKey)return false;
        return e.SkillKey=="skill.porteur.rafale"||
            e.SkillKey==MinaWindTalents.Whirlwind&&e.StrikeNumber>0&&e.StrikeNumber<e.StrikeTotal&&
            next.StrikeNumber==e.StrikeNumber+1&&next.StrikeTotal==e.StrikeTotal;
    }

    private void ResetImpactFeedback()
    {
        readouts.Clear();

        pendingFeedbackAnchors.Clear();
        delayedEnemyDeaths.Clear();
        stillReadoutBoxes.Clear();
        feedbackComboContinues=false;
    }

    private FeedbackTarget[] PrepareCueFeedback(TacticalCombatEventDto e,TacticalCombatEventDto? following)
    {
        ResetImpactFeedback();
        feedbackComboContinues=ContinuesFeedbackCombo(e,following);
        return FloatingFeedbackTargets(e);
    }

    internal static bool SilentTick(TacticalCombatEventDto e)
        =>e.Kind==TacticalCombatEventDto.TickKind&&FeedbackTargets(e).Length==0&&
            e.MinaDetonations is not {Count:>0}&&e.HeroicCues is not {Count:>0}&&e.RankChanges is not {Count:>0}
            &&e.SpawnedId==null&&e.HallSconcesExtinguishedBy==null&&e.SentinelSeal==null;
    private string FeedbackName(Guid id)
    {
        var known=roster.Concat(session.View.Allies).Concat(session.View.Enemies)
            .DistinctBy(u=>u.Combatant.Id).ToArray();
        var target=known.FirstOrDefault(u=>u.Combatant.Id==id);
        if(target==null)return "Cible";
        var same=known.Where(u=>u.Combatant.DisplayName==target.Combatant.DisplayName).ToArray();
        return target.Combatant.DisplayName+(same.Length>1?$" · {Array.FindIndex(same,u=>u.Combatant.Id==id)+1}":"");
    }
    private Rect2 CurrentReadoutBounds(Guid id,BattleProjection.Frame frame)
    {
        var world=frame.Bounds;
        world.Position+=Offset(id);
        return world;
    }
    private void CaptureFeedbackAnchors(TacticalCombatEventDto e)
    {
        foreach(var g in FeedbackTargets(e))
            if(!delayedEnemyDeaths.Contains(g.Id)&&frames.TryGetValue(g.Id,out var frame))
                pendingFeedbackAnchors[g.Id]=CurrentReadoutBounds(g.Id,frame);
    }

    private void LayoutImpactReadouts(TacticalCombatEventDto e)
        =>LayoutImpactReadouts(FloatingFeedbackTargets(e));

    private void LayoutImpactReadouts(IEnumerable<FeedbackTarget> groups)
    {
        readouts.Clear();
        stillReadoutBoxes.Clear();
        foreach(var g in groups)
            readouts.Add(new(g.Id,FeedbackName(g.Id),
                delayedEnemyDeaths.Contains(g.Id)&&pendingFeedbackAnchors.TryGetValue(g.Id,out var fallen)?fallen:
                    frames.TryGetValue(g.Id,out var frame)?CurrentReadoutBounds(g.Id,frame):
                    pendingFeedbackAnchors.TryGetValue(g.Id,out var prior)?prior:null,g.Lines));
    }

    // Stagger the starts but keep the same lifetime/fade on each line. At most
    // two lines per target overlap; the alternating sides and collision solver
    // keep their glyph boxes separate, including reduced-motion mode.
    internal static IEnumerable<int> ReadoutIndices(float age,float lifetime,float interval,int count)
    {
        if(age<0||lifetime<=0||interval<=0||count<=0)yield break;
        for(int i=0;i<count;i++)
            if(age>=i*interval&&age<i*interval+lifetime)yield return i;
    }
    internal static int ReadoutStartSlot(ImpactLine[] lines,int index)
        =>index>0&&lines.Length>1&&lines[0].ImpactDamage&&!lines[1].Repeatable?index-1:index;
    internal static int ReadoutSlotCount(ImpactLine[] lines)
        =>lines.Length==0?0:1+ReadoutStartSlot(lines,lines.Length-1);
    internal static IEnumerable<int> ReadoutIndices(float age,float lifetime,float interval,ImpactLine[] lines)
    {
        if(age<0||lifetime<=0||interval<=0)yield break;
        for(int i=0;i<lines.Length;i++)
        {
            float start=ReadoutStartSlot(lines,i)*interval;
            if(age>=start&&age<start+lifetime)yield return i;
        }
    }

    private float TargetDamageFinishedAt(Guid id)
    {
        var g=readouts.FirstOrDefault(x=>x.Target==id);
        if(g==null||impactHold<=0)return FeedbackStart;
        var clock=BattleMotionTiming.ReadoutClock(impactHold,readouts.Max(x=>ReadoutSlotCount(x.Lines)));
        // Numbers retain their authoritative sequence; a defeated fighter can
        // disappear only once its last numerical result has faded.
        int last=Array.FindLastIndex(g.Lines,l=>l.Repeatable);
        if(last<0)last=g.Lines.Length-1;
        return FeedbackStart+clock.Interval*ReadoutStartSlot(g.Lines,last)+clock.Lifetime;
    }

    private readonly record struct EnemyDeathReadout(float Opacity,bool Releasing);
    private EnemyDeathReadout EnemyDeathDuringFeedback(Guid id)
    {
        if(phase!="action"||!delayedEnemyDeaths.Contains(id))return new(0,false);
        if(elapsed<TargetDamageFinishedAt(id))return new(1,false);
        float release=TargetDamageFinishedAt(id);
        return new(1-Mathf.SmoothStep(0,BattleMotionTiming.FeedbackFade,elapsed-release),true);
    }

    internal static float ReadoutOpacity(float progress)
        =>Mathf.SmoothStep(0,.12f,progress)*(1-Mathf.SmoothStep(.70f,1,progress));
    internal static Vector2 ReadoutOffset(int index,bool firstIsNumber,float progress,bool still)
    {
        float side=((index&1)==0)==firstIsNumber?1:-1;
        if(still)return new(side*18,-24);
        float t=Math.Clamp(progress,0,1);
        // From the top of the recipient, drift gently outwards and up on an arc.
        // The entire path is deliberately much shorter than a sprite.
        return new(side*(18+31*t),-24-54*t-7*Mathf.Sin(Mathf.Pi*t));
    }

    private ReadoutPlacement[] PositionImpactReadouts(float age,float hold,bool still)
    {
        if(readouts.Count==0||hold<=0)return [];
        var clock=BattleMotionTiming.ReadoutClock(hold,readouts.Max(g=>ReadoutSlotCount(g.Lines)));
        // Keep the text in the actual screen, not in the world transform. Use
        // the last known world frame when a lethal impact removed the recipient.
        const float gap=5;
        var safe=new Rect2(9,205,Canvas.X-18,Canvas.Y-205-122);
        var used=new List<Rect2>();
        var output=new List<ReadoutPlacement>();
        if(still)
            foreach(var group in readouts)
            foreach(int index in ReadoutIndices(age,clock.Lifetime,clock.Interval,group.Lines))
                if(stillReadoutBoxes.TryGetValue((group.Target,index),out var saved))used.Add(saved.Grow(gap));
        var font=ThemeDB.FallbackFont;
        for(int i=0;i<readouts.Count;i++)
        {
            var g=readouts[i];
            if(delayedEnemyDeaths.Contains(g.Target)&&pendingFeedbackAnchors.TryGetValue(g.Target,out var deadAnchor))
            {
                g=g with{LastWorldBounds=deadAnchor};
                readouts[i]=g;
            }
            else if(frames.TryGetValue(g.Target,out var current))
            {
                g=g with{LastWorldBounds=CurrentReadoutBounds(g.Target,current)};
                readouts[i]=g;
            }
            bool detached=g.LastWorldBounds==null;
            var anchor=g.LastWorldBounds is Rect2 world
                ?cameraPose*new Vector2(world.GetCenter().X,world.Position.Y)
                :new Vector2(Canvas.X*(i+1)/(readouts.Count+1),safe.End.Y-18);
            foreach(int index in ReadoutIndices(age,clock.Lifetime,clock.Interval,g.Lines))
            {
                var line=g.Lines[index];
                float progress=Math.Clamp((age-ReadoutStartSlot(g.Lines,index)*clock.Interval)/clock.Lifetime,0,1);
                string text=detached?g.Name+" · "+line.FloatingText:line.FloatingText;
                var motion=ReadoutOffset(index,g.Lines[0].Repeatable,progress,still);
                // Real amounts get larger, distinct digits; other messages remain
                // legible but secondary. Long localized labels never replace digits.
                int size=line.Repeatable?29:22;
                float width=font.GetStringSize(text,fontSize:size).X+8;
                float maxWidth=Math.Min(365,safe.Size.X);
                if(width>maxWidth)
                {
                    size=Math.Max(14,(int)(size*(maxWidth-8)/(width-8)));
                    width=font.GetStringSize(text,fontSize:size).X+8;
                }
                width=Math.Min(width,safe.Size.X);
                var extent=new Vector2(width,font.GetHeight(size)+6);
                var wanted=anchor+motion-extent*.5f;
                // Small, bounded lanes prevent a closely spaced multi-target attack
                // from drawing its simultaneous labels on top of one another.
                Rect2 Place(Vector2 at)=>new(new Vector2(
                    Math.Clamp(at.X,safe.Position.X,safe.End.X-extent.X),
                    Math.Clamp(at.Y,safe.Position.Y,safe.End.Y-extent.Y)),extent);
                if(still&&stillReadoutBoxes.TryGetValue((g.Target,index),out var fixedBox))
                {
                    output.Add(new(g.Target,index,line,text,fixedBox,size,(line.Repeatable?1-Mathf.SmoothStep(.70f,1,progress):ReadoutOpacity(progress)),anchor,detached));
                    continue;
                }
                var box=Place(wanted);
                float overlap(Rect2 r)=>used.Sum(block=>r.Intersection(block).Area);
                if(used.Any(r=>r.Intersects(box)))
                {
                    float best=float.MaxValue;
                    foreach(float dy in new[]{0f,-30f,30f,-60f,60f,-90f,90f})
                    foreach(float dx in new[]{0f,-48f,48f,-96f,96f})
                    {
                        var candidate=Place(wanted+new Vector2(dx,dy));
                        float score=overlap(candidate)*10000+candidate.Position.DistanceSquaredTo(wanted);
                        if(score<best){best=score;box=candidate;}
                    }
                }
                if(used.Any(r=>r.Intersects(box)))
                {
                    // Very dense ranks: find a genuinely free text-only lane rather
                    // than clipping or paginating a recipient's results.
                    float best=float.MaxValue;
                    var xs=used.SelectMany(r=>new[]{r.Position.X-extent.X-gap,r.End.X+gap})
                        .Append(wanted.X).Append(safe.Position.X).Append(safe.End.X-extent.X);
                    var ys=used.SelectMany(r=>new[]{r.Position.Y-extent.Y-gap,r.End.Y+gap})
                        .Append(wanted.Y).Append(safe.Position.Y).Append(safe.End.Y-extent.Y);
                    foreach(float y in ys)foreach(float x in xs)
                    {
                        var candidate=Place(new Vector2(x,y));
                        float score=overlap(candidate)*10000+candidate.Position.DistanceSquaredTo(wanted);
                        if(score<best){best=score;box=candidate;}
                    }
                }
                if(still)stillReadoutBoxes[(g.Target,index)]=box;
                used.Add(box.Grow(gap));
                output.Add(new(g.Target,index,line,text,box,size,(line.Repeatable?1-Mathf.SmoothStep(.70f,1,progress):ReadoutOpacity(progress)),anchor,detached));
            }
        }
        return output.ToArray();
    }

    private void DrawImpactReadouts()
    {
        if(readouts.Count==0||!hit||FeedbackAge<0||ActionFeedbackAlpha<=.001f)return;
        float age=FeedbackAge;
        var font=ThemeDB.FallbackFont;
        foreach(var r in PositionImpactReadouts(age,impactHold,reduced))
        {
            float a=r.Alpha*ActionFeedbackAlpha;
            if(a<=.001f)continue;
            // No cards, rectangles, dark scrims or borders: a restrained text
            // outline alone remains readable against bright painted effects.
            var baseline=new Vector2(r.Box.Position.X,r.Box.Position.Y+3+font.GetAscent(r.Size));
            DrawStringOutline(font,baseline,r.Text,HorizontalAlignment.Center,r.Box.Size.X,r.Size,2,
                new Color(.035f,.045f,.085f,.86f*a));
            DrawString(font,baseline,r.Text,HorizontalAlignment.Center,r.Box.Size.X,r.Size,new Color(r.Line.Ink,a));
        }
    }
}
