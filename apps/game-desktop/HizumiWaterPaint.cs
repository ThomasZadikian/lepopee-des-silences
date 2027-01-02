using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats.Tactical;

public partial class SideBattle
{
    private void WaterTexture(string name,Vector2 at,Vector2 size,float alpha)
    {
        if(alpha<=0)return;
        DrawTextureRect(Tex("combat-illustre/art/hizumi-water-"+name+".webp"),
            new Rect2(at-size*.5f,size),false,new Color(1,1,1,Mathf.Clamp(alpha,0,1)));
    }
    private void DrawWaterWard(Rect2 bounds,float clock)
    {
        var h=bounds.Size.Y;
        var a=reduced?.88f:.76f+.12f*Mathf.Cos(clock*3);
        WaterTexture("aura",bounds.GetCenter(),new Vector2(h*1.25f,h*1.41f),a);
        WaterTexture("remous",new(bounds.GetCenter().X,bounds.End.Y-2),new Vector2(h*1.33f,h*.31f),a*.55f);
    }
    private void DrawWaterRipples(Rect2 bounds,float clock)
    {
        var h=bounds.Size.Y;var foot=new Vector2(bounds.GetCenter().X,bounds.End.Y-1);
        for(int i=0;i<3;i++)
        {
            float p=Mathf.PosMod((reduced?.46f:clock*.65f)+i/3f,1);
            WaterTexture("remous",foot,new Vector2(h*(.25f+1.25f*p),h*(.08f+.35f*p)),Mathf.Sin(Mathf.Pi*p)*.68f);
        }
    }
    private void WaterSplash(Vector2 center,float h,float p)
    {
        h=BattleFxReadability.MediumHeight;
        if(p<0||p>=1)return;
        for(int i=0;i<12;i++)
        {
            var angle=i*2.39996f;
            var at=center+new Vector2(Mathf.Cos(angle)*h*.52f*p,Mathf.Sin(angle)*h*.36f*p-h*.28f*Mathf.Sin(Mathf.Pi*p));
            WaterTexture("goutte",at,new Vector2(h*(.065f+i%3*.02f),h*.15f)*(1-.4f*p),Mathf.Pow(1-p,.75f)*.85f);
        }
    }
    private void WaterFlight(Vector2 from,Vector2 to,float p,float h)
    {
        p=Mathf.Clamp(p,0,1);
        float q=Mathf.SmoothStep(0,1,p);
        float fx=BattleFxReadability.MediumHeight;
        for(int i=3;i>=1;i--)
        {
            float v=Math.Max(0,q-i*.075f);
            var point=from.Lerp(to,v)-new Vector2(0,Mathf.Sin(Mathf.Pi*v)*h*.35f);
            WaterTexture("goutte",point,new Vector2(fx*.075f,fx*.14f),.5f-i*.095f);
        }
        WaterTexture("bulle",from.Lerp(to,q)-new Vector2(0,Mathf.Sin(Mathf.Pi*q)*h*.35f),
            new Vector2(fx*.52f,fx*.52f),.98f);
    }
    // Approved 01B and low 05A from the actual arena anchors. Contact feedback
    // uses only recipients confirmed by the replay, never a new simulated effect.
    private void DrawHizumiWaterAction(TacticalCombatEventDto e,Vector2 origin,float h)
    {
        var progress=reduced?(hit?1f:.63f):Mathf.Clamp(ActionClock/Math.Max(.01f,ActionContact),0,1);
        var after=Math.Max(0,ActionClock-ActionContact);
        switch(e.SkillKey)
        {
            case HizumiWaterTalents.Shield:
                if(e.TargetId is Guid target&&frames.TryGetValue(target,out var d))
                {
                    var center=d.Bounds.GetCenter()+Offset(target);
                    if(!hit)WaterFlight(origin,center,progress,h);
                    else if(e.Impacts.Any(i=>i.CombatantId==target&&i.GuardGranted>0))
                        WaterSplash(center,d.Bounds.Size.Y,reduced?.35f:after/.65f);
                }
                break;
            case HizumiWaterTalents.Serenity:
                if(frames.TryGetValue(e.ActorId,out var own))
                {
                    var foot=own.Foot;
                    if(!hit)WaterTexture("goutte",foot-new Vector2(0,h*1.5f*(1-progress)),new Vector2(BattleFxReadability.MediumHeight*.17f,BattleFxReadability.MediumHeight*.26f),.96f);
                    else WaterSplash(foot,h,reduced?.35f:after/.65f);
                }
                break;
            case HizumiWaterTalents.Wave:
                var all=seats.Where(s=>!s.Dead&&frames.ContainsKey(s.Id)).Select(s=>frames[s.Id]).ToArray();
                if(all.Length==0)break;
                float minX=all.Min(f=>f.Foot.X)-h*1.4f,maxX=all.Max(f=>f.Foot.X)+h*.65f;
                float top=all.Min(f=>f.Foot.Y-f.Bounds.Size.Y),bottom=all.Max(f=>f.Foot.Y);
                float p=hit?Mathf.Lerp(.91f,1,Mathf.Clamp(after/.55f,0,1)):progress*.91f;
                float x=Mathf.Lerp(minX,maxX,Mathf.SmoothStep(0,1,p));
                float a=hit?1-Mathf.SmoothStep(0,.68f,after):Mathf.SmoothStep(0,.12f,progress);
                var centerY=(top+bottom)*.5f;
                for(int j=0;j<3;j++)
                    WaterTexture("remous",new(x-h*(.7f+j*.71f),bottom-h*.45f+j*h*.06f),new Vector2(BattleFxReadability.MediumHeight*2.4f,BattleFxReadability.MediumHeight*.75f),a*(.36f-j*.07f));
                WaterTexture("vague-a",new(x,centerY),new Vector2(BattleFxReadability.MediumHeight*3.4f,(bottom-top)*1.12f),a*.94f);
                foreach(var i in e.Impacts.Where(i=>i.GuardGranted>0&&frames.ContainsKey(i.CombatantId)))
                    if(!hit&&frames[i.CombatantId].Foot.X<x)
                        DrawWaterWard(frames[i.CombatantId].Bounds,ActionClock);
                if(hit)foreach(var i in e.Impacts.Where(i=>(i.VitalityDelta>0||i.GuardAbsorbed>0)&&frames.ContainsKey(i.CombatantId)))
                    WaterSplash(frames[i.CombatantId].Bounds.GetCenter(),frames[i.CombatantId].Bounds.Size.Y,reduced?.35f:after/.65f);
                break;
        }
        if(!hit)return;
        foreach(var impact in e.Impacts)
            foreach(var r in impact.ReflectionCues??[])
                if(r.Kind=="water"&&r.Phase=="return"&&frames.TryGetValue(r.OtherId,out var from)&&frames.TryGetValue(impact.CombatantId,out var to))
                {
                    float q=reduced?.8f:after/.62f;
                    if(q<=1)WaterFlight(from.Bounds.GetCenter(),to.Bounds.GetCenter(),q,from.Bounds.Size.Y*.85f);
                    else WaterSplash(to.Bounds.GetCenter(),to.Bounds.Size.Y,(after-.62f)/.65f);
                }
    }
}
