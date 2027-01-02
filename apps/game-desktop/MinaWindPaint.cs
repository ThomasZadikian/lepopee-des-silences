using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats.Tactical;

public partial class SideBattle
{
    // One approved low, painted gust. Neither the effect nor its motion chooses targets.
    private Vector2? whirlwindCenter;
    private Guid whirlwindOwner;
    private Vector2? WhirlwindCenter(TacticalCombatEventDto e)
    {
        if(e.StrikeNumber>1&&whirlwindOwner==e.ActorId&&whirlwindCenter.HasValue)return whirlwindCenter;
        var ids=e.ThreatenedTargetIds??e.Impacts.Select(i=>i.CombatantId).ToArray();
        var foes=ids.Where(id=>seats.Any(s=>s.Id==id&&!s.Ally)&&frames.ContainsKey(id)).Distinct().Select(id=>frames[id].Foot).ToArray();
        whirlwindOwner=e.ActorId;
        whirlwindCenter=foes.Length==0?null:foes.Aggregate(Vector2.Zero,(a,b)=>a+b)/foes.Length;return whirlwindCenter;
    }
    private Texture2D? mirroredOurson;
    private void PaintWhirlingBear(Vector2 foot,float height,bool still,float opacity=1)
    {
        var tex=OursonArt;
        float turn=still?1:Mathf.Cos(ActionClock*19);
        var size=tex.GetSize()*(height/tex.GetHeight());
        size.X*=.65f+.35f*Math.Abs(turn);
        var rect=new Rect2(foot-new Vector2(size.X/2,size.Y),size);
        // Keep the 2D silhouette upright; mirror the turn instead of a cartwheel.
        if(turn<0&&mirroredOurson==null){using var image=tex.GetImage();if(image.IsCompressed())image.Decompress();image.FlipX();mirroredOurson=ImageTexture.CreateFromImage(image);}
        DrawTextureRect(turn<0?mirroredOurson!:tex,rect,false,new Color(1,1,1,opacity));
    }
    private void PaintLowGust(Vector2 foot,float height,float alpha)
    {
        if(alpha<=0)return;
        paint.DrawModule(this,"porteur-wind-gust",foot-Vector2.Down*height*.3f,height*1.55f,ActionClock,reduced,true,Tex,alpha:alpha,aspectY:.48f);
        for(int i=0;i<4;i++)
        {
            float a=(reduced?0:ActionClock*8)+i*Mathf.Tau/4;
            var at=foot+new Vector2(Mathf.Cos(a)*height*.7f,-height*.18f+Mathf.Sin(a)*height*.12f);
            paint.DrawModule(this,"porteur-wind-streak",at,height*.86f,ActionClock+i*.09f,reduced,true,Tex,alpha:alpha*.80f);
        }
    }
    private void DrawMinaWindPersistentBeat()
    {
        // Between consecutive action contacts, keep Ourson at the same battlefield
        // location during the ordinary readout pause instead of returning or teleporting.
        if(phase=="action"&&cue is {SkillKey:MinaWindTalents.Whirlwind,StrikeNumber:>0} action
            &&action.StrikeNumber<action.StrikeTotal&&elapsed>=motionDuration&&WhirlwindCenter(action) is {} mid
            &&frames.TryGetValue(action.ActorId,out var owner))
        {
            PaintWhirlingBear(mid,owner.Bounds.Size.Y*1.25f,true);
            PaintLowGust(mid,owner.Bounds.Size.Y,.38f);
        }
    }
    private void DrawMinaWindAction(TacticalCombatEventDto e,Vector2 origin,float height)
    {
        float p=Mathf.Clamp(ActionClock/Math.Max(.01f,ActionContact),0,1),age=ActionClock-ActionContact;
        var landed=e.Impacts.Where(i=>!i.Missed&&!i.Dodged&&(i.VitalityDelta>0||i.GuardAbsorbed>0)&&frames.ContainsKey(i.CombatantId)
            &&seats.Any(s=>s.Id==i.CombatantId&&!s.Ally)).ToArray();
        if(e.SkillKey==MinaWindTalents.Whirlwind&&WhirlwindCenter(e) is {} center)
        {
            bool first=e.StrikeNumber<=1,last=e.StrikeTotal<=1||e.StrikeNumber>=e.StrikeTotal;
            var start=origin+new Vector2(height*.45f,height*.45f);
            if(!hit)
            {
                float move=first?(reduced?1:Mathf.SmoothStep(0,1,p/.66f)):1;
                var foot=start.Lerp(center,move)-Vector2.Down*(Mathf.Sin(move*Mathf.Pi)*height*1.18f);
                PaintWhirlingBear(foot,height*1.42f,reduced);
                if(p>.42f||!first)PaintLowGust(center,height*1.20f,reduced?1:Mathf.SmoothStep(0,1,(first?p-.42f:p+.2f)/.35f));
                if(p>.66f)foreach(var i in landed)
                {
                    float q=Mathf.Clamp((p-.66f)/.34f,0,1);
                    var end=frames[i.CombatantId].Bounds.GetCenter();
                    paint.DrawModule(this,"porteur-wind-blade",(center-Vector2.Down*height*.38f).Lerp(end,q),
                        height*.83f,ActionClock,reduced,false,Tex);
                }
            }
            else
            {
                float back=last?(reduced?1:Mathf.SmoothStep(.22f,.81f,age)):0;
                var foot=center.Lerp(start,back)-Vector2.Down*(Mathf.Sin(back*Mathf.Pi)*height*.75f);
                PaintWhirlingBear(foot,height*Mathf.Lerp(1.42f,.66f,back),reduced,1-back*.30f);
                PaintLowGust(center,height*1.20f,1-back);
                foreach(var i in landed)
                {
                    var f=frames[i.CombatantId];var at=f.Bounds.GetCenter()+Offset(i.CombatantId);
                    paint.DrawModule(this,"porteur-wind-blade",at,BattleFxReadability.MediumHeight,Math.Max(0,age),reduced,false,Tex);
                    paint.DrawModule(this,"porteur-wind-blade",at+new Vector2(10,8),BattleFxReadability.MediumHeight*.80f,Math.Max(0,age-.05f),reduced,false,Tex,angle:.8f,camera:cameraPose);
                }
            }
        }
        // Rémanence keeps its original bear track, timing and contact; the wind is a
        // supplemental one-shot, never a replacement of the original atlas action.
        if(e.MinaWindEcho&&hit)
            foreach(var i in landed)
            {
                var f=frames[i.CombatantId];var at=f.Bounds.GetCenter()+Offset(i.CombatantId);
                paint.DrawModule(this,"porteur-wind-blade",at,BattleFxReadability.MediumHeight*.83f,Math.Max(0,age),reduced,false,Tex);
                paint.DrawModule(this,"porteur-wind-blade",at+new Vector2(8,6),BattleFxReadability.MediumHeight*.7f,Math.Max(0,age-.05f),reduced,false,Tex,angle:.85f,camera:cameraPose);
            }
        if(hit)foreach(var i in landed.Where(i=>i.MinaDeepWound))
        {
            var f=frames[i.CombatantId];paint.DrawModule(this,"punch",f.Bounds.GetCenter()+Offset(i.CombatantId),
                f.Bounds.Size.Y*.90f,Math.Max(0,age),reduced,false,Tex,alpha:.85f);
        }
        // These cues are attached to the authoritative tick and actual capped
        // resource deltas. Only those that really recovered draw their pigment.
        foreach(var i in e.Impacts.Where(i=>i.PeriodicEffect?.EffectKey==MinaWindTalents.BlessedWounds&&frames.ContainsKey(i.CombatantId)))
        {
            var f=frames[i.CombatantId];var dest=f.Bounds.GetCenter();
            if(!hit)
            {
                float q=reduced?1:Mathf.SmoothStep(0,1,p);
                for(int j=0;j<2;j++)
                {
                    if(j==0&&i.VitalityDelta>=0||j==1&&i.ManaRestored<=0)continue;
                    for(int n=0;n<3;n++)
                    {
                        float v=Math.Max(0,q-n*.09f);
                        var at=origin.Lerp(dest,v)-Vector2.Down*(Mathf.Sin(v*Mathf.Pi)*height*(.73f+j*.24f));
                        paint.DrawModule(this,j==0?ResourceRestorationVisuals.Health:ResourceRestorationVisuals.Mana,at,height*(.76f-n*.13f),ActionClock,reduced,true,Tex,alpha:1-n*.22f);
                    }
                }
            }
        }
    }
}
