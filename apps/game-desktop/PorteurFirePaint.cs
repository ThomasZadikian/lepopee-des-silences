using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats.Tactical;

public partial class SideBattle
{
    internal static Vector2 GerbesApex(IReadOnlyCollection<Rect2> targets,float sourceHeight)
        =>new(targets.Average(t=>t.GetCenter().X),Math.Max(112,targets.Min(t=>t.Position.Y)-sourceHeight*.65f));
    internal static (Vector2 Point,Vector2 Tangent) FireArc(Vector2 from,Vector2 control,Vector2 to,float p)
        =>(from.Lerp(control,p).Lerp(control.Lerp(to,p),p),2*(1-p)*(control-from)+2*p*(to-control));
    private void FireProjectile(Vector2 from,Vector2 control,Vector2 to,float p,float height)
    {
        var path=FireArc(from,control,to,Mathf.Clamp(p,0,1));
        paint.DrawModule(this,"perce-night-flight",path.Point,BattleFxReadability.MediumHeight,.17f+.22f*p,reduced,false,Tex,
            angle:path.Tangent.Angle(),camera:cameraPose);
    }
    private void DrawPorteurFireAction(TacticalCombatEventDto e,Vector2 origin,float sourceHeight)
    {
        if(e.SkillKey is not (PorteurFireTalents.Gerbes or PorteurFireTalents.Veille))return;
        var ids=(e.ThreatenedTargetIds??e.Impacts.Select(i=>i.CombatantId).ToArray()).Distinct()
            .Where(id=>frames.ContainsKey(id)).ToArray();
        if(e.SkillKey==PorteurFireTalents.Gerbes)ids=ids.Where(id=>seats.Any(s=>s.Id==id&&!s.Ally)).ToArray();
        else ids=ids.Where(id=>seats.Any(s=>s.Id==id&&s.Ally)).ToArray();
        if(ids.Length==0)return;
        var bounds=ids.Select(id=>frames[id].Bounds).ToArray();
        bool celestial=e.Visual==PorteurFireTalents.EclatVisual;
        float p=Mathf.Clamp(ActionClock/Math.Max(.01f,ActionContact),0,1);
        var apex=GerbesApex(bounds,sourceHeight);
        if(e.SkillKey==PorteurFireTalents.Veille)
        {
            if(!reduced&&!hit)
                paint.DrawModule(this,"satyr-fire-orb",origin,BattleFxReadability.MediumHeight*.8f,ActionClock,reduced,true,Tex);
            if(hit)
            {
                float t=ActionClock-ActionContact;
                foreach(var id in ids)
                {
                    var f=frames[id];var foot=f.Foot+Offset(id);
                    paint.DrawModule(this,"perce-night-burn",foot,BattleFxReadability.MediumHeight*1.65f,t,reduced,false,Tex,
                        alpha:.54f,aspectY:.24f);
                }
            }
            return;
        }
        if(!reduced&&!hit)
        {
            if(celestial||p<.62f)
            {
                float q=celestial?p:p/.62f;
                var control=origin.Lerp(apex,.5f)+Vector2.Up*sourceHeight*.92f;
                FireProjectile(origin,control,apex,q,sourceHeight*1.12f);
            }
            else
            {
                float q=(p-.62f)/.38f;
                for(int i=0;i<ids.Length;i++)
                {
                    var target=bounds[i].GetCenter()+Offset(ids[i]);
                    var control=apex.Lerp(target,.5f)+new Vector2((i-(ids.Length-1)/2f)*sourceHeight*.41f,-sourceHeight*.13f);
                    FireProjectile(apex,control,target,q,sourceHeight*.84f);
                }
            }
        }
        if(hit)
        {
            float t=ActionClock-ActionContact;
            if(celestial)
            {
                paint.DrawModule(this,"perce-night-burn",apex+new Vector2(0,sourceHeight*.36f),BattleFxReadability.MediumHeight*1.8f,t,reduced,false,Tex);
                paint.DrawModule(this,"satyr-fire-impact",apex,BattleFxReadability.MediumHeight*2.6f,t,reduced,false,Tex);
            }
            else foreach(var id in ids)
            {
                if(!e.Impacts.Any(i=>i.CombatantId==id&&!i.Missed&&!i.Dodged&&(i.VitalityDelta>0||i.GuardAbsorbed>0)))continue;
                var f=frames[id];paint.DrawModule(this,"perce-night-burn",f.Foot+Offset(id),BattleFxReadability.MediumHeight,t,reduced,false,Tex);
            }
            foreach(var id in ids)
            {
                if(!e.Impacts.Any(i=>i.CombatantId==id&&i.AppliedEffects?.Any(s=>s.Key==CampaignStatusCatalog.DazzledKey)==true))continue;
                var f=frames[id];paint.DrawModule(this,"satyr-fire-impact",f.Bounds.GetCenter()+Offset(id),BattleFxReadability.MediumHeight,t,reduced,false,Tex,alpha:.78f);
            }
        }
    }
    internal static void VerifyPorteurFirePaint()
    {
        Rect2[] figures=[new(950,410,70,100),new(1100,510,80,100),new(1180,360,90,90)];
        var apex=GerbesApex(figures,100);
        if(apex.Y>=figures.Min(r=>r.Position.Y)||Math.Abs(apex.X-figures.Average(r=>r.GetCenter().X))>.01f)
            throw new Exception("Gerbes : la séparation doit se placer au-dessus des cibles réelles.");
        foreach(var f in figures)
        {
            var end=f.GetCenter();if(FireArc(apex,apex.Lerp(end,.5f),end,0).Point.DistanceTo(apex)>.01f||
                FireArc(apex,apex.Lerp(end,.5f),end,1).Point.DistanceTo(end)>.01f)
                throw new Exception("Gerbes : trajectoire non raccordée.");
        }
        GD.Print("PORTEUR_FIRE_PAINT_OK");
    }
}
