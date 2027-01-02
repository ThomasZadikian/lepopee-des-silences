using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats.Tactical;

public partial class SideBattle
{
    private Texture2D DarkWash=>Tex("combat-illustre/art/mina-dark-wash.webp");
    private void PaintDarkWash(Vector2 at,float width,float height,float alpha)
    {
        if(alpha<=0)return;
        DrawTextureRect(DarkWash,new Rect2(at-new Vector2(width,height)/2,new Vector2(width,height)),false,new Color(1,1,1,Mathf.Clamp(alpha,0,1)));
    }
    private void DarkSeal(Vector2 foot,float h,int bank,float clock,float alpha=1)
    {
        float pulse=reduced?1:.95f+.055f*Mathf.Sin(clock*5);
        var size=new Vector2(h*1.72f,h*.43f)*pulse*(1+Math.Min(bank,100)*.0018f);
        DrawTextureRect(Tex("combat-illustre/art/mina-shadow-seal.webp"),new Rect2(foot+new Vector2(0,8)-size*.5f,size),false,new Color(1,1,1,alpha));
    }
    private void DrawShadowSeals()
    {
        // A talent counter, not an ordinary debuff animation: the ground remains
        // marked even if its holder has been defeated. The replay removes it.
        foreach(var unit in roster)
            if(unit.Combatant.StatusEffects.FirstOrDefault(e=>e.Key==MinaDarkTalents.MarkKey) is {} mark
                &&frames.TryGetValue(unit.Combatant.Id,out var f))
                DarkSeal(f.Foot+Offset(unit.Combatant.Id),f.Bounds.Size.Y,mark.Magnitude,visualClock);
    }

    private void DrawMinaDarkVowState(Rect2 bounds)
    {
        float h=bounds.Size.Y;
        var center=bounds.GetCenter();
        for(int i=0;i<5;i++)
        {
            float p=Mathf.PosMod((reduced?.5f:visualClock*.48f)+i*.21f,1);
            var at=center+new Vector2(Mathf.Sin(p*Mathf.Tau+i)*bounds.Size.X*.50f,h*(.42f-p*.76f));
            PaintDarkWash(at,h*(.56f+p*.33f),h*(.60f+p*.33f),.68f*Mathf.Sin(Mathf.Pi*p));
        }
    }

    private void DarkBurst(Vector2 at,float h,float age,float alpha=1)
    {
        float p=reduced?.52f:Mathf.Clamp(age/.72f,0,1);
        for(int j=0;j<5;j++)
        {
            float a=j*Mathf.Tau/5+.3f;
            PaintDarkWash(at+new Vector2(Mathf.Cos(a)*h*.72f,Mathf.Sin(a)*h*.42f)*p,
                h*(.76f+1.00f*p),h*(.63f+.8f*p),alpha*(1-p)*.90f);
        }
    }

    private void PrayerGlyphs(Vector2 origin,float h,float progress)
    {
        var tex=Tex("combat-illustre/art/mina-dark-glyphs.webp");
        for(int j=0;j<11;j++)
        {
            float q=Mathf.Clamp((progress-j*.025f)*1.45f,0,1);
            float up=Mathf.Sin(Mathf.Pi*q);
            float angle=q*5+j*.7f;
            var at=origin+new Vector2(Mathf.Cos(angle)*(h*.27f+h*.42f*up)-h*.23f*up,-h*1.38f*up);
            float side=BattleFxReadability.MediumHeight*.22f;
            float alpha=reduced?.75f:Mathf.Sin(q*Mathf.Pi)*.95f;
            DrawTextureRectRegion(tex,new Rect2(at-new Vector2(side/2,side/2),new Vector2(side,side)),
                new Rect2((j%6)*64,0,64,64),new Color(1,1,1,alpha));
        }
    }
    private void DrawMinaDarkAction(TacticalCombatEventDto e,Vector2 origin,float h)
    {
        float p=Mathf.Clamp(ActionClock/Math.Max(.01f,ActionContact),0,1),age=ActionClock-ActionContact;
        if(e.SkillKey==MinaDarkTalents.VowsSkill)
        {
            if(!hit)PrayerGlyphs(origin,h,reduced?.5f:p);
            else DarkBurst(origin,BattleFxReadability.MediumHeight,Math.Max(0,age),.78f);
        }
        if(e.SkillKey==MinaDarkTalents.MarkSkill&&e.TargetId is Guid id&&frames.TryGetValue(id,out var target))
        {
            if(!hit)PaintDarkWash(origin.Lerp(target.Foot,p)-Vector2.Down*(h*.55f*Mathf.Sin(p*Mathf.Pi)),BattleFxReadability.MediumHeight*.42f,BattleFxReadability.MediumHeight*.42f,.85f);
            if(hit&&e.Impacts.Any(i=>i.CombatantId==id&&i.AppliedEffects?.Any(s=>s.Key==MinaDarkTalents.MarkKey)==true))
                DarkSeal(target.Foot,target.Bounds.Size.Y,0,ActionClock,.92f);
        }
        if(e.SkillKey==MinaDarkTalents.EchoSkill&&e.TargetId is Guid victim&&frames.TryGetValue(victim,out var dest))
        {
            if(!hit)
            {
                var foot=dest.Foot+new Vector2(-h*1.07f*(1-p),-h*.45f*Mathf.Sin(p*Mathf.Pi));
                var tex=Tex("combat-illustre/art/mina-shadow-echo.webp");
                var size=tex.GetSize()*(h*1.30f/tex.GetHeight());
                PaintDarkWash(foot-Vector2.Down*size.Y*.48f,size.X*1.40f,size.Y*1.1f,.42f);
                DrawTextureRect(tex,new Rect2(foot-new Vector2(size.X/2,size.Y),size),false,new Color(1,1,1,Mathf.Min(1,.50f+2*p)));
            }
            else DarkBurst(dest.Bounds.GetCenter(),BattleFxReadability.MediumHeight,Math.Max(0,age),.92f);
        }
        if(e.SkillKey==MinaDarkTalents.BurstSkill&&e.TargetId is Guid sealedId&&frames.TryGetValue(sealedId,out var mark))
        {
            if(!hit)
            {
                DarkBurst(mark.Foot-Vector2.Down*h*.30f,BattleFxReadability.MediumHeight*1.45f,p*.60f);
                foreach(var id2 in e.ThreatenedTargetIds??[])
                    if(frames.TryGetValue(id2,out var foe))
                        for(int j=0;j<3;j++)
                        {
                            float q=Math.Max(0,p-j*.1f);
                            PaintDarkWash(mark.Foot.Lerp(foe.Bounds.GetCenter(),q)-Vector2.Down*h*.55f*Mathf.Sin(q*Mathf.Pi),
                                BattleFxReadability.MediumHeight*(1.15f-.16f*j),BattleFxReadability.MediumHeight*(.83f-.08f*j),.84f*Mathf.Sin(q*Mathf.Pi));
                        }
            }
            else foreach(var i in e.Impacts.Where(i=>i.VitalityDelta>0||i.GuardAbsorbed>0))
                if(frames.TryGetValue(i.CombatantId,out var foe))DarkBurst(foe.Bounds.GetCenter(),BattleFxReadability.MediumHeight,Math.Max(0,age));
        }
        if(e.SkillKey==MinaDarkTalents.PrayerSkill)
        {
            if(!hit)
                for(int j=0;j<8;j++)
                {
                    float a=j*Mathf.Tau/8;
                    PaintDarkWash(origin+new Vector2(Mathf.Cos(a)*h*.66f,Mathf.Sin(a)*h*.53f)*(1-p),h*.27f,h*.30f,.75f*(1-p));
                }

        }
        // Every real increase of a seal's captured HP sends ink downward. This works
        // for regular skills, allies, periodic ticks and the separate shadow hit.
        if(hit)
        {
            foreach(var i in e.Impacts.Where(i=>i.VitalityDelta>0&&!i.Missed&&!i.Dodged))
            {
                if(!frames.TryGetValue(i.CombatantId,out var f))continue;
                var after=i.NonVitalityEffectsAfter?.FirstOrDefault(s=>s.Key==MinaDarkTalents.MarkKey);
                var before=i.NonVitalityEffectsBefore?.FirstOrDefault(s=>s.Key==MinaDarkTalents.MarkKey);
                if(after==null||after.Magnitude<=(before?.Magnitude??0))continue;
                for(int j=0;j<5;j++)
                {
                    float q=Mathf.Clamp((age-j*.035f)/.46f,0,1);
                    var from=f.Bounds.GetCenter()+new Vector2((j-2)*h*.09f,-h*.12f);
                    PaintDarkWash(from.Lerp(f.Foot,q)+new Vector2(Mathf.Sin(q*Mathf.Pi)*(j-2)*h*.12f,0),
                        h*.22f,h*.24f,Mathf.Sin(q*Mathf.Pi)*.93f);
                }
            }
            if(e.SkillKey!=MinaDarkTalents.VowsSkill&&e.Impacts.Any(i=>i.CombatantId==e.ActorId&&i.VitalityDelta>0
                &&i.NonVitalityEffectsAfter?.Any(s=>s.Key==MinaDarkTalents.VowsKey)==true))
                DarkBurst(origin,BattleFxReadability.MediumHeight,Math.Max(0,age),.65f);
        }
    }
}
