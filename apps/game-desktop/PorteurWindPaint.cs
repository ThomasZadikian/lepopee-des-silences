using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Approved 01A painted wind choreography; stable state marks are
/// handled only by BattleStatusPaint's common selector.</summary>
public partial class SideBattle
{
    internal static bool IsSweepingPerce(TacticalCombatEventDto e)
        =>e.SkillKey==PorteurInnate.Key&&e.Visual is PorteurWindTalents.SweepingFireVisual or PorteurWindTalents.SweepingEarthVisual;
    internal static float TailwindShift(float progress,bool reduced=false)
    {
        if(reduced||progress<=.28f||progress>=.86f)return 0;
        return 24*Mathf.Sin(Mathf.Pi*(progress-.28f)/.58f);
    }
    private void WindStroke(Vector2 pos,float h,float t,float alpha,float angle=0,float aspect=.32f)
        =>paint.DrawModule(this,"porteur-wind-streak",pos,h,t,reduced,true,Tex,angle:angle,camera:cameraPose,alpha:alpha,aspectY:aspect);
    private void WindGust(Vector2 pos,float h,float t,float alpha)
        =>paint.DrawModule(this,"porteur-wind-gust",pos,h,t,reduced,true,Tex,alpha:alpha);
    private bool ConfirmedWindContact(TacticalImpactDto i)=>!i.Missed&&!i.Dodged&&i.Effectiveness!="Immune"&&!i.VitalityCapacityOnly
        &&(i.VitalityDelta>0||i.GuardAbsorbed>0||i.AppliedEffects?.Count>0);
    private void DrawWindAction(TacticalCombatEventDto e,Vector2 origin,float sourceHeight)
    {
        float p=Mathf.Clamp(ActionClock/Math.Max(.01f,ActionContact),0,1),age=ActionClock-ActionContact;
        if(IsSweepingPerce(e))
        {
            var ids=(e.ThreatenedTargetIds??e.Impacts.Select(i=>i.CombatantId).ToArray()).Distinct()
                .Where(id=>frames.ContainsKey(id)&&seats.Any(s=>s.Id==id&&!s.Ally)).ToArray();
            if(ids.Length==0)return;
            bool earth=e.Visual==PorteurWindTalents.SweepingEarthVisual;
            string flight=earth?"porteur-earth-flight":"perce-night-flight",impact=earth?"porteur-earth-impact":"perce-night-burn";
            var group=new Vector2(ids.Average(id=>frames[id].Bounds.GetCenter().X),ids.Average(id=>frames[id].Bounds.GetCenter().Y));
            var front=new Vector2(ids.Min(id=>frames[id].Bounds.GetCenter().X)-sourceHeight*.65f,group.Y);
            if(!reduced&&!hit)
            {
                if(p<.65f)
                {
                    float q=p/.65f;
                    var path=FireArc(origin,origin.Lerp(front,.5f)+Vector2.Up*sourceHeight*.88f,front,q);
                    paint.DrawModule(this,flight,path.Point,sourceHeight*1.12f,ActionClock,reduced,true,Tex,
                        angle:path.Tangent.Angle(),camera:cameraPose);
                    paint.DrawModule(this,"porteur-wind-front",path.Point-new Vector2(sourceHeight*.16f,0),sourceHeight,
                        ActionClock,reduced,true,Tex,alpha:.64f,angle:-1.25f,camera:cameraPose);
                }
                else
                {
                    float q=(p-.65f)/.35f;
                    // One current travels along the living enemy formation; the
                    // warmed projectile heads converge on actual target anchors.
                    foreach(var id in ids)
                    {
                        var f=frames[id];var end=f.Bounds.GetCenter()+Offset(id);
                        var path=FireArc(front,front.Lerp(end,.5f)+Vector2.Up*sourceHeight*.18f,end,q);
                        WindStroke(path.Point-new Vector2(sourceHeight*.25f,0),sourceHeight*1.8f,ActionClock,.78f,path.Tangent.Angle());
                        paint.DrawModule(this,flight,path.Point,sourceHeight*.87f,ActionClock,reduced,true,Tex,
                            angle:path.Tangent.Angle(),camera:cameraPose);
                    }
                }
            }
            if(hit)foreach(var i in e.Impacts.Where(ConfirmedWindContact))
                if(seats.Any(s=>s.Id==i.CombatantId&&!s.Ally)&&frames.TryGetValue(i.CombatantId,out var f))
                    paint.DrawModule(this,impact,f.Foot+Offset(i.CombatantId),f.Bounds.Size.Y,Math.Max(0,age),reduced,false,Tex);
            return;
        }
        if(e.SkillKey==PorteurWindTalents.Slash)
        {
            var ids=hit?e.Impacts.Where(ConfirmedWindContact).Select(i=>i.CombatantId).Distinct():
                e.TargetId is Guid victim?[victim]:Enumerable.Empty<Guid>();
            foreach(var id in ids)
            {
                if(!frames.TryGetValue(id,out var f))continue;
                var c=f.Bounds.GetCenter()+Offset(id);float h=f.Bounds.Size.Y;
                if(!hit&&!reduced)
                    WindGust(c,h,ActionClock,Mathf.SmoothStep(0,.35f,p)*.83f);
                if(hit)
                {
                    float a=1-Mathf.SmoothStep(.25f,.76f,age);
                    WindGust(c,h,ActionClock,a*.65f);
                    // 01A: three cutting strokes visually, only one engine impact.
                    for(int j=0;j<3;j++)
                    {
                        float dt=age-j*.13f;
                        if(dt<0||dt>.63f)continue;
                        float ang=new[]{-.43f,1.01f,-1.22f}[j];
                        paint.DrawModule(this,"porteur-wind-blade",c+new Vector2(0,(j-1)*h*.11f),h,dt,reduced,false,Tex,camera:cameraPose,angle:ang);
                    }
                }
            }
        }
        else if(e.SkillKey is PorteurWindTalents.Haste or PorteurWindTalents.Tailwind)
        {
            var ids=(e.ThreatenedTargetIds??e.Impacts.Select(i=>i.CombatantId).Concat(e.TargetId is Guid t?[t]:[]).ToArray()).Distinct();
            bool all=e.SkillKey==PorteurWindTalents.Tailwind;
            foreach(var id in ids)
            {
                if(!frames.TryGetValue(id,out var f)||!seats.Any(s=>s.Id==id&&s.Ally))continue;
                var c=f.Bounds.GetCenter()+Offset(id);float h=f.Bounds.Size.Y;
                if(!hit&&!reduced)
                {
                    if(all)
                    {
                        float alpha=Mathf.SmoothStep(0,.35f,p)*.83f;
                        for(int j=0;j<3;j++)
                            WindStroke(c+new Vector2(-h*1.1f+p*h*1.65f,(j-1)*h*.23f),h*2.7f,ActionClock+j*.2f,alpha,-.12f);
                    }
                    else
                    {
                        var path=FireArc(origin,origin.Lerp(c,.5f)+Vector2.Up*sourceHeight*.35f,c,p);
                        WindStroke(path.Point,h*1.6f,ActionClock,.80f,path.Tangent.Angle());
                    }
                }
                if(hit)
                {
                    if(!reduced)WindGust(c,h,ActionClock,(1-Mathf.SmoothStep(.12f,.58f,age))*.72f);
                    if(all&&e.Impacts.Any(i=>i.CombatantId==id&&i.VitalityDelta<0))
                        paint.DrawModule(this,"mint",c,h,Math.Max(0,age),reduced,false,Tex,alpha:.85f);
                }
            }
        }
    }

    private void DrawWindState(Rect2 bounds,BattleStatusPaint.Mark state)
    {
        // Exactly one persistent visual per canonical key. Célérité is anchored
        // at the feet whether applied to one ally or the whole party.
        if(state==BattleStatusPaint.Mark.Haste)
            paint.DrawModule(this,"status-haste-wind",new Vector2(bounds.GetCenter().X,bounds.End.Y-2),
                bounds.Size.Y,visualClock,reduced,true,Tex);
        else if(state==BattleStatusPaint.Mark.Bleeding)
            paint.DrawModule(this,"status-bleeding-neutral",bounds.GetCenter(),bounds.Size.Y,visualClock,reduced,true,Tex);
    }

    internal static void VerifyPorteurWindPaint()
    {
        if(TailwindShift(0)!=0||TailwindShift(1)!=0||TailwindShift(.57f)<=0||TailwindShift(.57f,true)!=0||
           !Godot.ResourceLoader.Exists("res://assets/combat-fx/png/status-haste-wind.png")||
           !Godot.ResourceLoader.Exists("res://assets/combat-fx/png/status-bleeding-neutral.png"))
            throw new Exception("Vent arrière : déplacement uniquement visuel et états partagés requis.");
        GD.Print("PORTEUR_WIND_PAINT_OK");
    }
}
