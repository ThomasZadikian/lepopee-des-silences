using Godot;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Application.Combats.Dtos;

public partial class SideBattle
{
    internal sealed record ImpactLine(string Text,Color Ink,bool Repeatable=false,string? EffectKey=null)
    {
        // Knowledge inscriptions are still authoritative effects, and remain in
        // FeedbackTargets and the journal. Only the floating text omits them.
        internal bool Floats=>EffectKey!=ThomasTalents.Analyzed;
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
        =>FeedbackTargets(e).Select(g=>new FeedbackTarget(g.Id,g.Lines.Where(l=>l.Floats).ToArray()))
            .Where(g=>g.Lines.Length>0).ToArray();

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
    private void LayoutImpactReadouts(TacticalCombatEventDto e)
    {
        readouts.Clear();
        foreach(var g in FloatingFeedbackTargets(e))
            readouts.Add(new(g.Id,FeedbackName(g.Id),
                frames.TryGetValue(g.Id,out var frame)?CurrentReadoutBounds(g.Id,frame):null,g.Lines));
    }

    // One slot at a time for each recipient; different recipients share the clock
    // and can report their impacts simultaneously. A label never masks a number
    // on the same target, nor can a repeated actual delta be lost.
    internal static int ReadoutIndex(float age,float slot,int count)
        =>age<0||slot<=0||count<=0||age>=slot*count?-1:Math.Min(count-1,(int)(age/slot));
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
        float slot=hold/readouts.Max(g=>g.Lines.Length);
        // Keep the text in the actual screen, not in the world transform. Use
        // the last known world frame when a lethal impact removed the recipient.
        const float gap=5;
        var safe=new Rect2(9,205,Canvas.X-18,Canvas.Y-205-122);
        var used=new List<Rect2>();
        var output=new List<ReadoutPlacement>();
        var font=ThemeDB.FallbackFont;
        for(int i=0;i<readouts.Count;i++)
        {
            var g=readouts[i];
            int index=ReadoutIndex(age,slot,g.Lines.Length);
            if(index<0)continue;
            var line=g.Lines[index];
            float progress=Math.Clamp((age-index*slot)/slot,0,1);
            if(frames.TryGetValue(g.Target,out var current))
            {
                g=g with{LastWorldBounds=CurrentReadoutBounds(g.Target,current)};
                readouts[i]=g;
            }
            bool detached=g.LastWorldBounds==null;
            var anchor=g.LastWorldBounds is Rect2 world
                ?cameraPose*new Vector2(world.GetCenter().X,world.Position.Y)
                :new Vector2(Canvas.X*(i+1)/(readouts.Count+1),safe.End.Y-18);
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
            used.Add(box.Grow(gap));
            output.Add(new(g.Target,index,line,text,box,size,ReadoutOpacity(progress),anchor,detached));
        }
        return output.ToArray();
    }

    private void DrawImpactReadouts()
    {
        if(readouts.Count==0||ActionFeedbackAlpha<=.001f)return;
        float age=Math.Max(0,elapsed-impactShownAt);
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
