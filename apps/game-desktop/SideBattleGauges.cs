using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Combats.Tactical;

public partial class SideBattle
{
    private static readonly Color GaugeShadow = new("100c19ed"), LifeTrack = new("492e3b"),
        ManaTrack = new("29334e"), ManaInk = new("99ceff");
    private Guid gaugeFocus;

    // One rule shared by battlefield plaques, timeline arcs and exact detail.
    // A hit, an enemy turn or a low/guarded life total never opens a plaque.
    private bool AttackTargetSelection =>
        phase=="ready" && panel=="target" && !busy && selection is {} choice &&
        (TacticalBasicAttack.IsAnyBasicKey(choice.Order.Key) ||
         choice.Previews?.Any(p=>p.Kind=="Damage")==true ||
         Active?.Combatant.Skills.Any(s=>s.Key==choice.Order.Key && s.EffectType is "Damage" or "DamageVitality")==true);

    private bool CanRevealEnemyGauge(CombatantRuntimeDto c) =>
        AttackTargetSelection && c.Side=="Enemy" && c.CurrentVitality>0 &&
        selection!.Targets.Contains(c.Id);

    private readonly record struct EnemyGauge(bool Visible, bool ManaVisible, bool Critical,
        float Life, float Mana);

    private EnemyGauge GaugeFor(CombatantRuntimeDto c)
    {
        if (!CanRevealEnemyGauge(c))
            return default;
        float hp = Math.Clamp((float)c.CurrentVitality / Math.Max(1,c.MaxVitality), 0, 1);
        float mp = Math.Clamp((float)c.Mana / Math.Max(1,c.MaxMana), 0, 1);
        return new(true,c.MaxMana>0,hp<=.25f,hp,mp);
    }

    private void DrawEnemyArcs(CombatantRuntimeDto c, Rect2 portrait)
    {
        var g = GaugeFor(c);
        if(!g.Visible)return;
        var center = portrait.GetCenter();
        float radius = portrait.Size.X/2 + 5.5f;
        void Arc(float r,float width,Color track,Color fill,float amount,float guard=0)
        {
            void Stroke(float fraction,Color color,float thickness,float offset=0)
            {
                if (fraction <= 0) return;
                // Left to right along the lower edge of the portrait.
                DrawArc(center,r+offset,Mathf.Pi*(.8f-.6f*fraction),Mathf.Pi*.8f,36,color,thickness,true);
            }
            Stroke(1,GaugeShadow,width+2);
            Stroke(1,track,width);
            Stroke(amount,fill,width);
            if(guard>0)
            {
                Stroke(guard,HealthGauge.GuardFill,width);
                Stroke(guard,HealthGauge.GuardInk,1,-width/2+.5f);
                Stroke(guard,HealthGauge.GuardInk,1,width/2-.5f);
            }
        }
        Arc(radius,4.5f,LifeTrack,HealthGauge.Ink(c.CurrentVitality,c.MaxVitality),g.Life,
            HealthGauge.GuardFraction(c.Guard,c.MaxVitality));
        if(g.ManaVisible)Arc(radius+5,2.5f,ManaTrack,ManaInk,g.Mana);
    }

    private void GaugeStroke(Vector2 center,float width,float height,float ratio,Color track,Color fill)
    {
        Vector2 left = center - new Vector2(width/2,0);
        void Stroke(float amount, float thickness, Color color)
        {
            if(amount<=0)return;
            float w = width*amount, h = thickness/2, tip = Math.Min(w/3,3);
            DrawColoredPolygon([left, left+new Vector2(tip,-h),left+new Vector2(w-tip,-h),
                left+new Vector2(w,0),left+new Vector2(w-tip,h),left+new Vector2(tip,h)],color);
        }
        Stroke(1,height+2.5f,GaugeShadow);
        Stroke(1,height,track);
        Stroke(ratio,height,fill);
    }

    private void DrawEnemyGauges(bool compare)
    {
        foreach(var unit in roster)
        {
            var c=unit.Combatant;
            if(!CanRevealEnemyGauge(c)||!labels.TryGetValue(c.Id,out var box))continue;
            bool focus=c.Id==gaugeFocus, detail=focus||compare;
            if(!detail)continue;
            var center=box.GetCenter();
            var g=GaugeFor(c);
            if(!g.Visible)continue;
            const float w=114, h=7;
            var at=new Vector2(center.X,box.End.Y-(g.ManaVisible?12:5));
            HealthGauge.Paint(this,new Rect2(at-new Vector2(w/2,h/2),new Vector2(w,h)),c.CurrentVitality,c.MaxVitality,c.Guard);
            if(g.ManaVisible)
                GaugeStroke(at+new Vector2(0,9),w,3,g.Mana,ManaTrack,ManaInk);
            if(g.Critical)LabelAt("◆",at.X+w/2+1,at.Y+4,11,HealthGauge.Ink(c.CurrentVitality,c.MaxVitality),16,true);
            float baseline=at.Y-12;
            if(compare)
            {
                LabelAt($"{c.CurrentVitality} PV",center.X-(c.MaxMana>0?82:40),baseline,16,ink,80,true);
                if(c.MaxMana>0)LabelAt($"{c.Mana} PM",center.X+2,baseline,16,ManaInk,80,true);
            }
            else if(focus)
                LabelAt(c.DisplayName,box.Position.X,baseline,22,c.Rarity is null or "common" or "Common"?ink:RarityInk(c.Rarity),box.Size.X,true,true);
            if(compare && VisibleStatuses(c).Length>0)
                DrawStatusRow(c,box.Position.X,box.Position.Y,box.Size.X);
        }
    }

    private void DrawEnemyDetail()
    {
        if(gaugeFocus==Guid.Empty)return;
        var c=roster.FirstOrDefault(u=>u.Combatant.Id==gaugeFocus)?.Combatant;
        if(c==null||!CanRevealEnemyGauge(c))return;
        int count=1+(c.MaxMana>0?1:0)+(c.Guard>0?1:0);
        float x=836-count*70;
        Veilles.Panel(this,new Rect2(x-16,128,count*140+32,VisibleStatuses(c).Length>0?56:33),new Color("120e20c8"),new Color("d2a86460"));
        LabelAt($"{c.CurrentVitality} / {c.MaxVitality} PV",x,151,17,HealthGauge.Ink(c.CurrentVitality,c.MaxVitality),140,true);
        if(c.MaxMana>0)LabelAt($"{c.Mana} / {c.MaxMana} PM",x+140,151,16,ManaInk,140,true);
        if(c.Guard>0)LabelAt($"Garde {c.Guard}",x+(count-1)*140,151,16,gold,140,true);
        if(VisibleStatuses(c).Length>0)
            DrawStatusRow(c,x,157,count*140);
    }
}
