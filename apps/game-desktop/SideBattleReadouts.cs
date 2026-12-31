using Godot;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Application.Combats.Dtos;

public partial class SideBattle
{
    private sealed record ImpactLine(string Text,Color Ink);
    private sealed record ImpactGroup(Rect2 Box,ImpactLine[] Lines);
    private readonly List<ImpactGroup> readouts=[];
    private static IEnumerable<ImpactLine> ImpactLines(TacticalImpactDto h,bool groupVeil)
    {
        if(h.Dodged){yield return new("Esquive",gold);yield break;}
        if(h.Missed){yield return new("Raté",gold);yield break;}
        if(h.Effectiveness=="Immune"){yield return new("Intouchable",gold);yield break;}
        if(h.Effectiveness=="Weak")yield return new("Faiblesse élémentaire",new Color("ffb0a1"));
        if(h.Effectiveness=="Resistant")yield return new("Résistance élémentaire",new Color("a7dbe6"));
        if(h.Critical)yield return new(h.VitalityDelta<0?"✦ Soin critique":"✦ Coup critique",gold);
        // Replay the actual signed engine delta, never a forecast or HP-capacity change.
        if(h.VitalityDelta>0&&!h.VitalityCapacityOnly)
            yield return new($"-{h.VitalityDelta} PV",red);
        if(h.VitalityDelta<0&&!h.VitalityCapacityOnly)
            yield return new($"+{-h.VitalityDelta} PV",new Color("79f2a5"));
        if(h.GuardAbsorbed>0)yield return new($"{h.GuardAbsorbed} absorbés",gold);
        if(h.GuardGranted>0)yield return new($"+{h.GuardGranted} garde",gold);
        foreach(var effect in h.AppliedEffects??[])
            if(!groupVeil||effect.Key!=CombatArts.VeilStatus)yield return new(effect.Name,gold);
        if(h.Defeated)yield return new("K.O.",red);
    }

    // One stable placement per recipient and cue, not one overlapping label
    // per impact or a new shifting solution on every animation frame.
    private void LayoutImpactReadouts(TacticalCombatEventDto e)
    {
        readouts.Clear();
        var blocked=frames.Values.Select(f=>f.Bounds).ToList();
        blocked.Add(new Rect2(0,0,Canvas.X,225));
        blocked.AddRange(labels.Values);
        foreach(var target in e.Impacts.GroupBy(i=>i.CombatantId)
            .Where(g=>frames.ContainsKey(g.Key)).OrderBy(g=>frames[g.Key].Foot.Y))
        {
            var lines=target.SelectMany(i=>ImpactLines(i,e.SkillKey==CombatArts.VeilSkill)).ToArray();
            if(lines.Length==0)continue;
            var frame=movement?.GetValueOrDefault(target.Key)??frames[target.Key];
            var width=Math.Clamp(lines.Max(l=>ThemeDB.FallbackFont.GetStringSize(l.Text,fontSize:26).X)+18,86,390);
            var height=lines.Length*32+10;
            var goal=new Vector2(frame.Foot.X-width/2,frame.Bounds.Position.Y-height-12);
            var box=FindLabelPlacement(goal,new Vector2(width,height),blocked);
            blocked.Add(box.Grow(3));readouts.Add(new(box,lines));
        }
    }

    private void DrawImpactReadouts()
    {
        float age=Math.Max(0,elapsed-impactShownAt);
        // Just a small lift at contact, followed by a steady readable moment.
        float lift=reduced?0:14*Mathf.SmoothStep(0,.27f,age);
        float a=ActionFeedbackAlpha;
        if(a<=.001f)return;
        foreach(var group in readouts)
            for(int i=0;i<group.Lines.Length;i++)
                LabelAt(group.Lines[i].Text,group.Box.Position.X,group.Box.Position.Y+27+i*32-lift,
                    26,new Color(group.Lines[i].Ink,a),group.Box.Size.X,true);
    }
}
