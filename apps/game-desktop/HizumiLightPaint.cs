using Godot;
using Leds.GameEngine.Domain.Combats.Tactical;

public partial class SideBattle
{
    // Approved 03A: a muted golden ring on the floor, underneath the figures.
    // The independently shared restoration stars and red contacts are added
    // by BattlePaint solely from real impacts; full reserves do not emit stars.
    private void DrawHizumiHaloGround()
    {
        if(phase!="action"||cue?.SkillKey!=HizumiLightTalents.Halo||
            !frames.TryGetValue(cue.ActorId,out var source)||elapsed>=motionDuration)return;
        bool dawn=cue.Visual=="hizumi-halo-dawn";
        float p=reduced?.88f:Mathf.Clamp(ActionClock/Math.Max(.01f,ActionContact),0,1);
        var anchors=seats.Where(s=>!s.Dead&&(s.Ally||dawn)&&frames.ContainsKey(s.Id)).Select(s=>frames[s.Id].Foot).ToArray();
        if(anchors.Length==0)return;
        var start=source.Foot;
        var center=anchors.Aggregate(Vector2.Zero,(a,b)=>a+b)/anchors.Length;
        float radius=anchors.Max(a=>Math.Max(Math.Abs(a.X-center.X),Math.Abs(a.Y-center.Y)*2.65f))+source.Bounds.Size.Y*.38f;
        var at=start.Lerp(center,Mathf.SmoothStep(0,1,p));
        var size=new Vector2(Mathf.Lerp(BattleFxReadability.MediumHeight*.45f,radius*2.38f,p),Mathf.Lerp(BattleFxReadability.MediumHeight*.16f,radius*.81f,p));
        float a=!hit?Mathf.SmoothStep(0,.15f,p):1-Mathf.SmoothStep(0,.62f,ActionClock-ActionContact);
        DrawTextureRect(Tex("combat-illustre/art/hizumi-light-halo.webp"),new Rect2(at-size/2,size),false,new Color(1,1,1,a*.93f));
    }
}
