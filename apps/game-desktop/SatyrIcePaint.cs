using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Painted ice uses the replay's actual targets, contacts and remaining charges.
/// The telegraph remains readable even when the rotating status overlay shows another effect.</summary>
public partial class SideBattle
{
    private void IceCrystal(Vector2 center,float height,float alpha=1)
    {
        if(alpha<=.001f||height<=1)return;
        var size=new Vector2(height*160/210,height);
        DrawTextureRect(Tex("combat-fx/satyr-ice-crystal.png"),new Rect2(center-size/2,size),false,new Color(1,1,1,alpha));
    }

    private bool IceCast(string key)=>phase=="action"&&cue?.SkillKey==key&&elapsed<motionDuration;
    private static bool TerrainSlow(CombatantStatusEffectDto e)=>e.Key==CampaignStatusCatalog.SlowKey&&
        e.Sources?.Any(o=>o.ActionName=="Terrain de glace")==true;

    private void DrawIceGround()
    {
        bool casting=IceCast(SatyrTalents.IceTerrain);
        var targets=roster.Where(u=>u.Combatant.Side=="Enemy"&&u.Combatant.CurrentVitality>0
                &&(u.Combatant.StatusEffects.Any(TerrainSlow)||casting&&cue!.Impacts.Any(i=>i.CombatantId==u.Combatant.Id)))
            .Select(u=>frames.GetValueOrDefault(u.Combatant.Id)).Where(f=>f!=null).ToArray();
        if(targets.Length==0)return;
        float minX=targets.Min(f=>f!.Foot.X-f.Bounds.Size.X*.62f),maxX=targets.Max(f=>f!.Foot.X+f.Bounds.Size.X*.62f);
        float minY=targets.Min(f=>f!.Foot.Y-f.Bounds.Size.Y*.24f),maxY=targets.Max(f=>f!.Foot.Y+f.Bounds.Size.Y*.18f);
        var rect=new Rect2(minX,minY,Math.Max(90,maxX-minX),Math.Max(36,maxY-minY));
        if(casting&&!hit)
        {
            var p=reduced?1:Mathf.SmoothStep(0,ActionContact,ActionClock);
            if(p<=.01f)return;
            var size=rect.Size*p;rect=new Rect2(rect.GetCenter()-size/2,size);
        }
        DrawTextureRect(Tex("combat-fx/satyr-frost-ground.png"),rect,false,new Color(1,1,1,.95f));
    }

    private void DrawIceMarks()
    {
        foreach(var unit in roster.Where(u=>u.Combatant.CurrentVitality>0))
        {
            var id=unit.Combatant.Id;
            if(!frames.TryGetValue(id,out var f))continue;
            var effects=unit.Combatant.StatusEffects;
            var r=new Rect2(f.Bounds.Position+Offset(id),f.Bounds.Size);
            var center=r.GetCenter();float h=r.Size.Y,w=r.Size.X;
            // Delayed spell warning never disappears during the rotation of decorative states.
            if(effects.Any(e=>e.Key==SatyrTalents.SuspendedIce)
                &&!(IceCast(SatyrTalents.StalactiteFall)&&cue!.TargetId==id))
                IceCrystal(center-new Vector2(0,h*1.10f),BattleFxReadability.MediumHeight*.94f,.95f);
            var mark=BattleStatusPaint.Selected(effects,visualClock);
            if(mark==BattleStatusPaint.Mark.FrostArmor)
            {
                float a=reduced?.7f:.60f+.22f*Mathf.Sin(visualClock*3);
                DrawArc(center,w*.47f,-1.2f,1.3f,36,new Color(.51f,.82f,.90f,.14f*a),10,true);
                DrawArc(center,w*.47f,1.9f,4.35f,36,new Color(.51f,.82f,.90f,.14f*a),10,true);
                foreach(int side in new[]{-1,1})
                {
                    var p=center+new Vector2(side*w*.42f,-h*.05f);
                    IceCrystal(p,h*.30f,a);
                    DrawArc(p,12,-1.5f,1.5f,18,new Color(.76f,.91f,.95f,.6f*a),1.6f,true);
                }
            }
            if(mark==BattleStatusPaint.Mark.Colossus)
            {
                int count=effects.FirstOrDefault(e=>e.Key==SatyrTalents.ColossusStatus)?.Stacks??0;
                foreach(var pos in PlatePositions(r).Skip(5-Math.Clamp(count,0,5)))IceCrystal(pos,h*.38f,.94f);
            }
        }
    }

    internal static Vector2[] PlatePositions(Rect2 r)
    {
        var c=r.GetCenter();var w=r.Size.X;var h=r.Size.Y;
        return [c+new Vector2(-w*.54f,h*.24f),c+new Vector2(-w*.46f,-h*.23f),
            c+new Vector2(0,-h*.76f),c+new Vector2(w*.46f,-h*.23f),c+new Vector2(w*.54f,h*.24f)];
    }

    private void IceFragments(Vector2 at,float scale,float p,float alpha)
    {
        for(int i=0;i<16;i++)
        {
            float angle=(i*2.399963f)%Mathf.Pi-Mathf.Pi;
            var pos=at+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*p*scale*(.4f+(i%5)*.11f)
                +new Vector2(0,p*p*scale*.28f);
            var d=new Vector2((i%3+2)*scale*.034f,(i%4+3)*scale*.035f)*(1-p*.6f);
            DrawColoredPolygon([pos-new Vector2(0,d.Y),pos+new Vector2(d.X,d.Y*.3f),pos-new Vector2(d.X*.7f,-d.Y*.5f)],
                new Color(.78f,.91f,.96f,alpha));
        }
    }

    private void DrawIceAction(TacticalCombatEventDto e,Vector2 from)
    {
        float p=reduced?1:Mathf.Clamp(ActionClock/Math.Max(.01f,ActionContact),0,1);
        float tail=1-Mathf.SmoothStep(ActionContact,motionDuration,ActionClock);
        bool release=e.SkillKey==SatyrTalents.StalactiteFall;
        if((e.SkillKey==SatyrTalents.Stalactite||release)&&e.TargetId is Guid victim&&frames.TryGetValue(victim,out var target))
        {
            var r=target.Bounds;var at=r.GetCenter()+Offset(victim);
            var high=at-new Vector2(0,r.Size.Y*1.10f);
            if(release)
            {
                if(!hit)IceCrystal(high.Lerp(at-new Vector2(0,r.Size.Y*.23f),p*p),BattleFxReadability.MediumHeight*.94f,.98f);
                else IceFragments(at,BattleFxReadability.MediumHeight,1-tail,tail);
            }
            else if(!hit)IceCrystal(high,BattleFxReadability.MediumHeight*.94f*Mathf.SmoothStep(0,1,p),p);
        }
        if(e.SkillKey==SatyrTalents.ManaBreath&&e.Visual=="satyr-mana-ice")
        {
            var recipients=e.Impacts.Select(i=>frames.GetValueOrDefault(i.CombatantId)).Where(f=>f!=null).ToArray();
            if(recipients.Length>0)
            {
                var end=new Vector2(recipients.Average(f=>f!.Bounds.GetCenter().X),recipients.Average(f=>f!.Bounds.GetCenter().Y));
                var center=from.Lerp(end,p);
                if(!hit)
                    for(int i=0;i<18;i++)
                    {
                        float q=(i+1)/18f;
                        var pos=center+new Vector2((i%5-2)*18-28,Mathf.Sin(i*2.4f)*Mathf.Lerp(15,100,p));
                        DrawColoredPolygon([pos-new Vector2(0,4*q),pos+new Vector2(5*q,0),pos+new Vector2(-3,4)*q],
                            new Color(.83f,.94f,.98f,p*.9f));
                    }
                else foreach(var f in recipients)IceFragments(f!.Bounds.GetCenter(),BattleFxReadability.MediumHeight*.65f,1-tail,tail*.8f);
            }
        }
        if(e.SkillKey==SatyrTalents.IceBurst)
        {
            foreach(var impact in e.Impacts.Where(i=>i.CombatantId!=e.ActorId))
            {
                if(!frames.TryGetValue(impact.CombatantId,out var f))continue;
                var to=f.Bounds.GetCenter()+Offset(impact.CombatantId);
                if(!hit)IceCrystal(from.Lerp(to,p)-new Vector2(0,Mathf.Sin(p*Mathf.Pi)*36),BattleFxReadability.MediumHeight*.32f,.92f);
                else IceFragments(to,BattleFxReadability.MediumHeight,1-tail,tail);
            }
        }
        // A plate breaks on actual state transition, including guard damage and periodic impacts.
        foreach(var impact in e.Impacts)
        {
            var old=impact.NonVitalityEffectsBefore?.FirstOrDefault(s=>s.Key==SatyrTalents.ColossusStatus)?.Stacks??0;
            var next=impact.NonVitalityEffectsAfter?.FirstOrDefault(s=>s.Key==SatyrTalents.ColossusStatus)?.Stacks??0;
            if(old>next&&hit&&frames.TryGetValue(impact.CombatantId,out var holder))
            {
                var plates=PlatePositions(holder.Bounds);
                for(int i=5-old;i<5-next;i++)IceFragments(plates[i]+Offset(impact.CombatantId),BattleFxReadability.MediumHeight*.50f,1-tail,tail);
            }
        }
    }

    internal static void VerifyIcePaint()
    {
        var mark=new CombatantStatusEffectDto(SatyrTalents.ColossusStatus,"Colosse","StatModifier","None",0,5,false,0,2,false);
        var armor=mark with {Key=SatyrTalents.FrostArmorStatus,Stacks=1};
        if(BattleStatusPaint.Selected([mark,armor],0)==BattleStatusPaint.Selected([mark,armor],2)
            ||PlatePositions(new Rect2(0,0,80,120)).Distinct().Count()!=5)
            throw new Exception("Le givre et les cinq plaques doivent suivre la rotation et la géométrie réelle.");
        foreach(var asset in new[]{"satyr-ice-crystal.png","satyr-frost-ground.png"})
            if(ResourceLoader.Load<Texture2D>("res://assets/combat-fx/"+asset) is not {} image||image.GetWidth()<=0)
                throw new Exception("Texture de glace manquante : "+asset);
        GD.Print("SATYR_ICE_PAINT_OK");
    }
}
