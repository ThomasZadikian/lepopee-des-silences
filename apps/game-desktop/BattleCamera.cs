using Godot;
using Leds.GameEngine.Application.Combats.Dtos;

/// <summary>One continuous camera, with three intensities rather than separate shots.
/// No combat state or underlying actor coordinate is changed.</summary>
internal static class BattleCamera
{
    internal enum Shot { A, B, C }
    internal static Shot Select(TacticalCombatEventDto? cue, bool boss)
    {
        if(cue is null || cue.Kind is "Tick" or "Turn" or "Ally" || cue.Automatic) return Shot.A;
        if(cue.Kind is not ("Skill" or "Move" or "Item")) return Shot.A;
        bool basic=cue.SkillKey is "action.basic.attack" or "action.basic.guard" or "skill.basic.strike" or "skill.basic.guard";
        return cue.Kind=="Skill"&&!basic&&(boss||cue.HeroicCues is {Count:>0}||
            cue.Impacts.Select(i=>i.CombatantId).Distinct().Count()>1||
            cue.Visual is "leap" or "quake" or "spin" or "flurry"||
            cue.SkillKey is "skill.intro.salamandre.gerbe-de-flamme" or "skill.porteur.perce-nuit" or "skill.porteur.rafale")
            ?Shot.C:Shot.B;
    }

    private static Transform2D Transform(Vector2 canvas,float scale,Vector2 desired,Rect2? focus=null)
    {
        Vector2 min=canvas*(1-scale);
        Vector2 offset=canvas/2-desired*scale;
        if(focus is Rect2 f)
        {
            // Keep action participants/feedback in the stage if the full bounds fit.
            var safe=new Rect2(48,218,canvas.X-96,canvas.Y-240);
            float Axis(float wanted,float lower,float upper,float worldMin)
            {
                float lo=Math.Max(lower,worldMin),hi=Math.Min(upper,0);
                return lo<=hi?Math.Clamp(wanted,lo,hi):Math.Clamp(wanted,worldMin,0);
            }
            offset=new(Axis(offset.X,safe.Position.X-f.Position.X*scale,safe.End.X-f.End.X*scale,min.X),
                Axis(offset.Y,safe.Position.Y-f.Position.Y*scale,safe.End.Y-f.End.Y*scale,min.Y));
        }
        else offset=offset.Clamp(min,Vector2.Zero);
        return new Transform2D(new(scale,0),new(0,scale),offset);
    }

    // Continuous, slow lateral dolly. The direction is retained across turns,
    // never restarted by a new menu, action or change in active character.
    internal static Transform2D Waiting(Vector2 canvas,float clock,bool reduced)
    {
        if(reduced)return Transform2D.Identity;
        float z=1.028f+.0025f*Mathf.Sin(clock*.26f);
        var center=canvas/2+new Vector2(17*Mathf.Sin(clock*.34f),6*Mathf.Sin(clock*.21f+.6f));
        return Transform(canvas,z,center);
    }

    // Follow the line of action from the caster towards the impact, with a
    // longer, gentler recovery. Only intensity depends on type; no cut or lock
    // to a predefined shot. Feedback retains the reserved readable frame.
    internal static Transform2D Action(Shot shot,Vector2 canvas,Rect2 focus,Vector2 source,Vector2 recipient,
        float elapsed,float contact,float motion,float total,float clock,bool reduced)
    {
        var idle=Waiting(canvas,clock,reduced);
        if(reduced||shot==Shot.A||elapsed<=0||elapsed>=total)return idle;
        float close=Math.Min(.38f,Math.Max(.14f,contact*.66f));
        float recover=Math.Min(.78f,Math.Max(.28f,total*.35f));
        float k=Mathf.SmoothStep(0,close,elapsed)*(1-Mathf.SmoothStep(Math.Max(close,total-recover),total,elapsed));
        float stageTravel=Mathf.SmoothStep(Math.Max(.02f,contact*.10f),Math.Max(.15f,contact+.12f),elapsed);
        float weight=shot==Shot.C?.29f:.20f;
        Vector2 travel=source.Lerp(recipient,stageTravel);
        // Keep the frame broad even while tracking the action. Directionality
        // is expressed primarily as lateral movement rather than enlargement.
        Vector2 center=focus.GetCenter().Lerp(travel,weight);
        center.Y=Mathf.Lerp(canvas.Y/2,center.Y,.23f);
        float proposed=shot==Shot.C?1.125f:1.075f;
        float cap=Math.Max(1f,Math.Min(proposed,Math.Min((canvas.X-96)/Math.Max(1,focus.Size.X),
            (canvas.Y-240)/Math.Max(1,focus.Size.Y))));
        float push=shot==Shot.C?.009f:.005f;
        float z=Math.Max(1f,cap-push*(1-stageTravel));
        // A very small kinetic response on contact; the camera settles before
        // text has to be read. No full-screen shake during selection.
        float age=elapsed-contact;
        if(age>=0&&age<.20f)
        {
            float strength=shot==Shot.C?3f:1.3f;
            Vector2 dir=(recipient-source).Normalized();
            center+=dir*(strength*Mathf.Sin(age*48)*(1-age/.20f));
        }
        var directed=Transform(canvas,z,center,focus);
        return idle.InterpolateWith(directed,k);
    }

    internal static Transform2D Follow(Transform2D current,Transform2D desired,float dt,bool reduced)
        =>reduced?Transform2D.Identity:current.InterpolateWith(desired,1-Mathf.Exp(-Math.Max(0,dt)*13f));

    internal static void Verify()
    {
        var canvas=new Vector2(1672,941);var focus=new Rect2(470,320,730,460);
        var id=Guid.NewGuid();var strike=TacticalCombatEventDto.Skill(id,"Porteur","action.basic.attack","Attaque",id,[]);
        var special=strike with {SkillKey="skill.porteur.perce-nuit",Visual="magic"};
        if(Select(null,false)!=Shot.A||Select(strike,true)!=Shot.B||Select(special,false)!=Shot.C||
            Select(special with{Automatic=true},true)!=Shot.A)throw new Exception("Caméra de combat : classification.");
        if(Waiting(canvas,1,false)==Waiting(canvas,5,false))throw new Exception("Le plan d'attente doit respirer.");
        var start=new Vector2(510,550);var end=new Vector2(1110,540);
        Transform2D Sample(Shot shot,float time,Rect2 region,bool reduced=false)=>
            Action(shot,canvas,region,start,end,time,.7f,1.3f,2.4f,5+time,reduced);
        var normal=Sample(Shot.B,.85f,focus);var cinematic=Sample(Shot.C,.85f,focus);
        if(cinematic.Scale.X<=normal.Scale.X||Math.Abs(Sample(Shot.B,.45f,focus).Origin.X-normal.Origin.X)<3)
            throw new Exception("Le suivi doit se déplacer latéralement et conserver ses deux intensités.");
        foreach(var shot in new[]{Shot.A,Shot.B,Shot.C})
            foreach(var region in new[]{focus,new Rect2(80,240,200,420),new Rect2(1400,240,220,420),new Rect2(90,270,1490,480)})
            {
                var current=Waiting(canvas,5,false);
                for(int i=0;i<=120;i++)
                {
                    float time=2.4f*i/120;
                    var desired=Sample(shot,time,region);
                    var t=Follow(current,desired,.02f,false);
                    var a=t*Vector2.Zero;var b=t*canvas;
                    if(a.X>.01f||a.Y>.01f||b.X<canvas.X-.01f||b.Y<canvas.Y-.01f)
                        throw new Exception("Caméra : bord du décor exposé.");
                    if((i==0||i==120)&&desired!=Waiting(canvas,5+time,false))throw new Exception("Caméra : continuité.");
                    if(Sample(shot,time,region,true)!=Transform2D.Identity)throw new Exception("Caméra : mouvement réduit.");
                    var p=new Vector2(840,550);
                    if((t.AffineInverse()*(t*p)).DistanceTo(p)>.01f)throw new Exception("Caméra : coordonnées de ciblage.");
                    current=t;
                }
            }
        GD.Print("SIDE_BATTLE_CAMERA_OK : dérive continue, suivi latéral, intensités, impacts, ciblage, mouvement réduit.");
    }
}
