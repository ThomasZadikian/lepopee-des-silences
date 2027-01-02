using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats.Tactical;

public partial class SideBattle
{
    private Texture2D OursonArt=>Tex("combat-illustre/art/mina-ourson.webp");
    private void PaintOurson(Vector2 foot,float height,float alpha=1)
    {
        var tex=OursonArt;
        var size=tex.GetSize()*(height/tex.GetHeight());
        DrawTextureRect(tex,new Rect2(foot-new Vector2(size.X/2,size.Y),size),false,new Color(1,1,1,alpha));
    }
    private Vector2 OursonAnchor(BattleProjection.Frame f)=>f.Foot+new Vector2(f.Bounds.Size.X*.65f,3);
    private void DrawMaterializedOurson()
    {
        var mina=roster.FirstOrDefault(u=>u.Combatant.SourceDefinitionKey=="character.mina"&&u.Combatant.CurrentVitality>0
            &&u.Combatant.Skills.Any(s=>s.Key==MinaCombatKit.StandProud&&s.Tags.Contains(MinaEarthTalents.Earth(4))));
        var golem=roster.FirstOrDefault(u=>u.Combatant.CurrentVitality>0&&MinaEarthTalents.IsGolem(u.Combatant.SourceDefinitionKey));
        if(golem!=null&&frames.TryGetValue(golem.Combatant.Id,out var gf))
        {
            var foot=gf.Foot+Offset(golem.Combatant.Id);
            var box=new Rect2(foot+new Vector2(-74,7),new Vector2(148,35));
            DrawRect(box,new Color("171421df"));
            HealthGauge.Paint(this,new Rect2(box.Position+new Vector2(8,23),new Vector2(132,5)),
                golem.Combatant.CurrentVitality,golem.Combatant.MaxVitality,golem.Combatant.Guard);
            LabelAt($"{golem.Combatant.CurrentVitality}/{golem.Combatant.MaxVitality} PV · {golem.Combatant.Guard} G",box.Position.X+5,box.Position.Y+17,12,ink,138,true);
            return;
        }
        if(mina==null||!frames.TryGetValue(mina.Combatant.Id,out var f))return;
        if(phase=="action"&&cue!=null&&(cue.ActorId==mina.Combatant.Id&&(cue.SkillKey is MinaEarthTalents.Rengorgement or MinaEarthTalents.Strike or MinaEarthTalents.Golem or MinaCombatKit.StandProud or MinaEarthTalents.Burst or MinaEarthTalents.Return or MinaWindTalents.Whirlwind)||cue.MinaSupportId==mina.Combatant.Id))return;
        var at=OursonAnchor(f)+Offset(mina.Combatant.Id);
        if(!reduced)at.Y-=2.2f*Mathf.Sin(visualClock*3);
        PaintOurson(at,f.Bounds.Size.Y*.50f);
    }

    private void DrawMinaWeakened(Rect2 bounds)
    {
        // Canonical Affaiblie, separate from Faiblesse; muted mineral grains around the body.
        for(int i=0;i<6;i++)
        {
            float a=i*Mathf.Tau/6+(reduced?0:visualClock*.75f);
            var mid=bounds.GetCenter()+new Vector2(Mathf.Cos(a)*bounds.Size.X*.50f,Mathf.Sin(a)*bounds.Size.Y*.27f);
            EarthRock(i,mid,bounds.Size.Y*.13f,bounds.Size.Y*.14f,1,.42f+.18f*Mathf.Sin(a));
        }
    }

    private void DrawMinaEarthAction(TacticalCombatEventDto e,Vector2 origin,float height)
    {
        float p=Mathf.Clamp(ActionClock/Math.Max(.01f,ActionContact),0,1),age=ActionClock-ActionContact;
        var impacted=e.Impacts.Where(i=>!i.Missed&&!i.Dodged&&(i.VitalityDelta>0||i.GuardAbsorbed>0)&&frames.ContainsKey(i.CombatantId)
            &&seats.Any(s=>s.Id==i.CombatantId&&!s.Ally)).ToArray();
        if(e.SkillKey==MinaEarthTalents.Rengorgement&&e.TargetId is Guid target&&frames.TryGetValue(target,out var trg))
        {
            if(!hit)
            {
                if(p>.12f&&frames.TryGetValue(e.ActorId,out var mf)
                    &&roster.FirstOrDefault(u=>u.Combatant.Id==e.ActorId)?.Combatant.StatusEffects.Any(status=>status.Key==CampaignStatusCatalog.GalvanizedKey)!=true)
                    DrawGalvanized(mf.Bounds);
                float q=reduced?1:Mathf.SmoothStep(0,1,(p-.27f)/.73f);
                var dest=trg.Foot-new Vector2(trg.Bounds.Size.X*.26f,0);
                var foot=(origin+new Vector2(height*.45f,height*.45f)).Lerp(dest,q)-Vector2.Down*(Mathf.Sin(q*Mathf.Pi)*height*.7f);
                PaintOurson(foot,height*Mathf.Lerp(.54f,1.48f,Mathf.SmoothStep(0,1,p/.28f)));
            }
            else if(impacted.Any(i=>i.CombatantId==target))
                paint.DrawModule(this,"bear",trg.Bounds.GetCenter()+Offset(target),trg.Bounds.Size.Y*1.25f,Math.Max(0,age)+.30f,reduced,false,Tex);
        }
        if(e.SkillKey==MinaEarthTalents.Strike)
        {
            var foes=seats.Where(s=>!s.Ally&&frames.ContainsKey(s.Id)&&!s.Dead).Select(s=>frames[s.Id]).ToArray();
            if(foes.Length>0)
            {
                var mid=foes.Aggregate(Vector2.Zero,(v,f)=>v+f.Foot)/foes.Length;
                if(!hit)
                {
                    float q=reduced?1:Mathf.SmoothStep(0,1,p/.65f);
                    var foot=(origin+Vector2.Down*height*.4f).Lerp(mid,q)-Vector2.Down*(Mathf.Sin(q*Mathf.Pi)*height*1.15f);
                    PaintOurson(foot,height*1.60f,1-Mathf.SmoothStep(.77f,1,p));
                    if(p>.55f)paint.DrawModule(this,"porteur-earth-impact",mid,BattleFxReadability.MediumHeight*2.7f,(p-.55f)*1.3f,reduced,false,Tex);
                    foreach(var i in impacted)
                    {
                        var dest=frames[i.CombatantId].Foot;
                        float t=Mathf.Clamp((p-.65f)/.35f,0,1);
                        if(t<=0)continue;
                        for(int j=0;j<3;j++)
                            EarthRock(j,mid.Lerp(dest,t)+new Vector2(j*13,-Mathf.Sin(t*Mathf.Pi)*height*(.35f+j*.14f)),height*.24f,height*.34f,1,1);
                    }
                }
                else foreach(var i in impacted)
                    paint.DrawModule(this,"porteur-earth-impact",frames[i.CombatantId].Foot,BattleFxReadability.MediumHeight*1.65f,Math.Max(0,age),reduced,false,Tex);
            }
        }
        if(e.SkillKey==MinaEarthTalents.Golem&&e.SpawnedId is Guid summoned)
        {
            var unit=session.View.Allies.FirstOrDefault(u=>u.Combatant.Id==summoned);
            if(unit!=null)
            {
                var frame=frames.GetValueOrDefault(summoned)??ProjectFormation([..seats,BattleProjection.From(unit,true)]).GetValueOrDefault(summoned);
                if(frame!=null)
                {
                    var q=reduced?1:Mathf.SmoothStep(0,1,p);
                    var foot=origin.Lerp(frame.Foot,q);
                    var texture=Tex("combat-illustre/art/mina-earth-golem.webp");
                    float h=height*Mathf.Lerp(.45f,1.75f,q);
                    var size=texture.GetSize()*(h/texture.GetHeight());
                    if(q<.35f)PaintOurson(foot,height*.7f,1-q/.35f);
                    DrawTextureRect(texture,new Rect2(foot-new Vector2(size.X/2,size.Y),size),false,new Color(1,1,1,q));
                    paint.DrawModule(this,"porteur-earth-impact",foot,BattleFxReadability.MediumHeight*2,ActionClock,reduced,false,Tex);
                }
            }
        }
        if((e.SkillKey is MinaEarthTalents.Burst or MinaEarthTalents.Return)&&e.TargetId is Guid gone&&frames.TryGetValue(gone,out var old))
        {
            if(e.SkillKey==MinaEarthTalents.Burst)
            {
                paint.DrawModule(this,"porteur-earth-impact",old.Foot,BattleFxReadability.MediumHeight*2.7f,ActionClock,reduced,false,Tex);
                if(!hit)foreach(var i in impacted)
                    for(int j=0;j<4;j++)
                        EarthRock(j,old.Foot.Lerp(frames[i.CombatantId].Foot,p)+new Vector2(j*10,-height*Mathf.Sin(Mathf.Pi*p)),height*.27f,height*.35f,1,1);
                if(hit)foreach(var i in impacted)
                    paint.DrawModule(this,"porteur-earth-impact",frames[i.CombatantId].Foot,BattleFxReadability.MediumHeight*1.65f,Math.Max(0,age),reduced,false,Tex);
            }
            else
            {
                PaintOurson(old.Foot.Lerp(origin+Vector2.Down*height*.5f,p),height*Mathf.Lerp(1.3f,.5f,p));
                if(hit)foreach(var i in e.Impacts.Where(i=>i.GuardGranted>0&&frames.ContainsKey(i.CombatantId)))
                    paint.DrawModule(this,"blueguard",frames[i.CombatantId].Bounds.GetCenter(),BattleFxReadability.MediumHeight,Math.Max(0,age),reduced,false,Tex);
            }
        }
        if(e.MinaSupportId is Guid support&&frames.TryGetValue(support,out var sf))
        {
            if(!hit)
            {
                var dest=impacted.Length>0?frames[impacted[0].CombatantId].Foot:origin+Vector2.Down*height*.4f;
                var q=reduced?1:Mathf.SmoothStep(0,1,p);
                PaintOurson(OursonAnchor(sf).Lerp(dest,q)-Vector2.Down*(Mathf.Sin(q*Mathf.Pi)*height*.6f),sf.Bounds.Size.Y*(.5f+.45f*q));
            }
            else foreach(var i in e.Impacts.Where(i=>frames.ContainsKey(i.CombatantId)&&(i.AppliedEffects?.Count>0||i.VitalityDelta>0||i.GuardAbsorbed>0)))
                paint.DrawModule(this,"porteur-earth-impact",frames[i.CombatantId].Foot,BattleFxReadability.MediumHeight*.95f,Math.Max(0,age),reduced,false,Tex,alpha:.60f);
        }
    }
}
