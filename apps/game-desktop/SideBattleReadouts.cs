using Godot;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Application.Combats.Dtos;

public partial class SideBattle
{
    internal sealed record ImpactLine(string Text,Color Ink,bool Repeatable=false);
    private sealed record ImpactGroup(Guid Target,string Name,Rect2 Box,ImpactLine[] Lines);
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
            if(!groupVeil||effect.Key!=CombatArts.VeilStatus)yield return new(effect.Name,gold);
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
    const int FeedbackPageSize=4, FeedbackRowsPerCard=6;
    internal static int FeedbackPageCount(TacticalCombatEventDto e)
        =>Math.Max(1,(FeedbackTargets(e).Sum(g=>(g.Lines.Length+FeedbackRowsPerCard-1)/FeedbackRowsPerCard)+FeedbackPageSize-1)/FeedbackPageSize);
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
    private void LayoutImpactReadouts(TacticalCombatEventDto e)
    {
        readouts.Clear();
        foreach(var g in FeedbackTargets(e))
            foreach(var lines in g.Lines.Chunk(FeedbackRowsPerCard))
                readouts.Add(new(g.Id,FeedbackName(g.Id),default,lines));
        impactPage=-1;
    }
    private int impactPage=-1;
    private bool impactFooter;
    // The camera is free to move, but text always occupies screen coordinates.
    // Prefer a stable position adjacent to the recipient. If the arena cannot
    // contain all cards, use an ordered, intentionally reserved footer.
    private void PositionImpactReadouts(int first,int count)
    {
        var projected=frames.ToDictionary(k=>k.Key,k=>
        {
            var world=k.Value.Bounds;
            world.Position+=Offset(k.Key);
            return new Rect2(cameraPose*world.Position,cameraPose*world.End-cameraPose*world.Position);
        });
        var blocked=projected.Values.Select(x=>x.Grow(6)).ToList();
        blocked.Add(new Rect2(0,0,Canvas.X,260)); // banner and Art summary
        var area=new Rect2(8,260,Canvas.X-16,535);
        var page=first/FeedbackPageSize;
        bool recalc=page!=impactPage;
        if(!recalc&&impactFooter)return;
        if(!recalc)
        {
            for(int j=first;j<first+count;j++)
            {
                var box=readouts[j].Box;
                if(!area.Encloses(box)||blocked.Any(r=>r.Intersects(box))){recalc=true;break;}
                blocked.Add(box.Grow(5));
            }
            if(!recalc)return;
            blocked=projected.Values.Select(x=>x.Grow(6)).ToList();
            blocked.Add(new Rect2(0,0,Canvas.X,260));
        }
        impactPage=page;impactFooter=false;
        for(int j=first;j<first+count;j++)
        {
            var g=readouts[j];
            if(!projected.TryGetValue(g.Target,out var target)){impactFooter=true;break;}
            var width=Math.Clamp(g.Lines.Select(l=>ThemeDB.FallbackFont.GetStringSize(l.Text,fontSize:23).X)
                .Append(ThemeDB.FallbackFont.GetStringSize(g.Name,fontSize:16).X).Max()+24,126,380);
            var height=31+g.Lines.Length*28;
            var goal=new Vector2(target.GetCenter().X-width/2,target.Position.Y-height-10);
            var box=FindLabelPlacement(goal,new Vector2(width,height),blocked);
            if(!area.Encloses(box)||blocked.Any(r=>r.Intersects(box))){impactFooter=true;break;}
            readouts[j]=g with{Box=box};blocked.Add(box.Grow(5));
        }
        if(!impactFooter)return;
        // A dense multi-target hit may occupy the entire field. The always-
        // visible lower rail (party UI is hidden during action) cannot collide
        // with the action title or with another readout.
        float cell=(Canvas.X-48)/count;
        float widthFooter=Math.Min(390,cell-8);
        float start=(Canvas.X-count*(widthFooter+8)+8)/2;
        for(int j=first;j<first+count;j++)
        {
            var g=readouts[j];float height=31+g.Lines.Length*28;
            readouts[j]=g with{Box=new Rect2(start+(j-first)*(widthFooter+8),Canvas.Y-18-height,widthFooter,height)};
        }
    }

    private void DrawImpactReadouts()
    {
        if(readouts.Count==0)return;
        float a=ActionFeedbackAlpha;
        if(a<=.001f)return;
        float age=Math.Max(0,elapsed-impactShownAt);
        int pages=(readouts.Count+FeedbackPageSize-1)/FeedbackPageSize;
        int page=Math.Min(pages-1,(int)(age/Math.Max(.01f,impactHold/pages)));
        int first=page*FeedbackPageSize,count=Math.Min(FeedbackPageSize,readouts.Count-first);
        PositionImpactReadouts(first,count);
        foreach(var group in readouts.Skip(first).Take(count))
        {
            var b=group.Box;
            // The dark scrim is measured per line, not a bordered damage card.
            // Target identity is only needed when the dense fallback is detached.
            void Floating(string text,float baseline,int size,Color tint)
            {
                float width=Math.Min(b.Size.X-6,ThemeDB.FallbackFont.GetStringSize(text,fontSize:size).X+14);
                DrawRect(new Rect2(b.GetCenter().X-width/2,baseline-size,width,size+7),new Color(.035f,.045f,.085f,.72f*a));
                LabelAt(text,b.Position.X+3,baseline,size,new Color(tint,a),b.Size.X-6,true);
            }
            if(impactFooter)Floating(group.Name,b.Position.Y+20,15,gold);
            for(int i=0;i<group.Lines.Length;i++)
                Floating(group.Lines[i].Text,b.Position.Y+ (impactFooter?47:23)+i*28,23,group.Lines[i].Ink);
        }
    }
}
