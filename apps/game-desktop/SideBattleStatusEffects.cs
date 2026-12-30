using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats.Tactical;

// Presentation only. The replay's roster is the source of truth: effects start and
// disappear on their real contact/expiry boundary, never on a UI-maintained timer.
internal static class BattleStatusPaint
{
    internal enum Mark { Poison, Curse, Slow, Dazzled, Burn, Restore, Guard, Blind, Silence, Stun, Buff, Debuff }
    internal static Mark[] Resolve(IEnumerable<CombatantStatusEffectDto> effects,bool alive)
        =>alive?effects.Select(Classify).OfType<Mark>().Distinct().OrderBy(m=>m).ToArray():[];
    private static Mark? Classify(CombatantStatusEffectDto e)
    {
        if(e.Key is "talent.porteur.frenesie" or "mina.miniature" or "mina.world.stop" or CombatArts.VeilStatus or MinaDreamEye.Illusion
            or AnnexEnemySkills.StonePhysical or AnnexEnemySkills.StoneMagic or AnnexEnemySkills.Claw
            ||e.Key.StartsWith(MarshHunter.Warning,StringComparison.Ordinal)||e.Key==MarshHunter.Open
            ||e.Key.Contains("regard-infini")||e.Key.Contains("disparition"))return null;
        return e.Key switch
        {
            "poison"=>Mark.Poison,"curse"=>Mark.Curse,"slow"=>Mark.Slow,"status.dazzled"=>Mark.Dazzled,
            _=>e.Kind switch
            {
                "DamageOverTime"=>Mark.Burn,"HealOverTime"=>Mark.Restore,"GuardOverTime"=>Mark.Guard,
                "Blind"=>Mark.Blind,"Silence"=>Mark.Silence,"Stun"=>Mark.Stun,
                "StatModifier" when e.Stat=="Speed"&&e.Magnitude<0=>Mark.Slow,
                "StatModifier" when e.Stat=="Accuracy"&&e.Magnitude<0=>Mark.Dazzled,
                "StatModifier" or "AffinityModifier" when e.Polarity=="Buff"=>Mark.Buff,
                "StatModifier" or "AffinityModifier" when e.Polarity=="Debuff"=>Mark.Debuff,
                _=>null
            }
        };
    }

    internal static float Phase(float clock,bool reduced,int index)
        =>Mathf.PosMod((reduced?.36f:clock*.45f)+index*.381966f,1);
    internal static void Draw(CanvasItem canvas,Rect2 r,IEnumerable<CombatantStatusEffectDto> effects,float clock,bool reduced)
    {
        var c=r.GetCenter();float h=r.Size.Y,w=r.Size.X;
        float s=Mathf.Clamp(h/105f,.75f,1.35f);
        foreach(var mark in Resolve(effects,true))
        {
            for(int i=0;i<3;i++)
            {
                float p=Phase(clock,reduced,i);
                float rise=.6f+.28f*Mathf.Sin(Mathf.Pi*p);
                float x=(i-1)*w*.36f;
                Vector2 at;
                Color hue;
                switch(mark)
                {
                    case Mark.Poison:
                    case Mark.Burn:
                    case Mark.Restore:
                        at=c+new Vector2(x+Mathf.Sin(p*Mathf.Tau)*5*s,h*(.42f-p*.63f));
                        hue=new Color(mark==Mark.Poison?"8bcf78":mark==Mark.Burn?"f19b65":"a9e3ca",rise);
                        canvas.DrawCircle(at,6*s,new Color(hue,.20f));
                        if(mark==Mark.Restore)
                        {
                            canvas.DrawLine(at-new Vector2(4,0)*s,at+new Vector2(4,0)*s,hue,2*s,true);
                            canvas.DrawLine(at-new Vector2(0,4)*s,at+new Vector2(0,4)*s,hue,2*s,true);
                        }
                        else if(mark==Mark.Poison)canvas.DrawArc(at,4*s,0,Mathf.Tau,16,hue,1.6f*s,true);
                        else canvas.DrawLine(at+new Vector2(-2,3)*s,at+new Vector2(2,-4)*s,hue,2.5f*s,true);
                        break;
                    case Mark.Curse:
                        at=c+new Vector2(Mathf.Sin(p*Mathf.Tau)*w*.44f,h*(.30f-p*.60f));
                        hue=new Color("c29ae9",rise);
                        canvas.DrawArc(at,9*s,p*Mathf.Tau,p*Mathf.Tau+Mathf.Pi*1.35f,22,new Color(hue,.26f),5*s,true);
                        canvas.DrawArc(at,8*s,p*Mathf.Tau,p*Mathf.Tau+Mathf.Pi*1.35f,22,hue,1.6f*s,true);
                        break;
                    case Mark.Slow:
                        at=new Vector2(c.X+x,r.End.Y-5*s);
                        hue=new Color("9cd9e4",rise*.78f);
                        canvas.DrawLine(at+new Vector2(-9,-2)*s,at+new Vector2(8,-2)*s,hue,2*s,true);
                        canvas.DrawLine(at+new Vector2(-4,-6)*s,at+new Vector2(1,-2)*s,hue,1.5f*s,true);
                        break;
                    case Mark.Dazzled:
                    case Mark.Blind:
                    case Mark.Stun:
                        at=c+new Vector2(Mathf.Cos(p*Mathf.Tau)*w*.36f,-h*.43f+Mathf.Sin(p*Mathf.Tau)*7*s
                        +(mark==Mark.Blind?10*s:mark==Mark.Stun?-8*s:0));
                        hue=new Color(mark==Mark.Dazzled?"ffe4a0":mark==Mark.Blind?"aaa8ce":"e4d8ff",rise);
                        if(mark==Mark.Blind)canvas.DrawArc(at,5*s,0,Mathf.Pi,16,hue,1.8f*s,true);
                        else
                        {
                            canvas.DrawLine(at-new Vector2(5,0)*s,at+new Vector2(5,0)*s,hue,1.7f*s,true);
                            canvas.DrawLine(at-new Vector2(0,5)*s,at+new Vector2(0,5)*s,hue,1.7f*s,true);
                        }
                        break;
                    case Mark.Guard:
                    case Mark.Silence:
                        at=c+new Vector2(i%2==0?-w*.48f:w*.48f,(i-1)*h*.21f);
                        hue=new Color(mark==Mark.Guard?"e8c987":"aec1e7",rise*.75f);
                        canvas.DrawArc(at,8*s,-1.2f,1.2f,20,hue,2*s,true);
                        break;
                    default:
                        float dir=mark==Mark.Buff?-1:1;
                        at=c+new Vector2(w*.48f,(i-1)*h*.23f+dir*p*5*s);
                        hue=new Color(mark==Mark.Buff?"bfdfb1":"cfa0ac",rise*.72f);
                        canvas.DrawLine(at+new Vector2(-4,-4*dir)*s,at,hue,1.7f*s,true);
                        canvas.DrawLine(at,at+new Vector2(4,-4*dir)*s,hue,1.7f*s,true);
                        break;
                }
            }
        }
    }

    internal static void Verify()
    {
        CombatantStatusEffectDto Effect(string key,string kind="StatModifier")=>new(key,key,kind,"None",1,1,false,0,1,false);
        var all=new[]{Effect("poison","DamageOverTime"),Effect("curse","DamageOverTime"),Effect("slow"),Effect("status.dazzled")};
        var expected=new[]{Mark.Poison,Mark.Curse,Mark.Slow,Mark.Dazzled};
        if(!Resolve(all,true).SequenceEqual(expected)||!Resolve(all.Append(all[0]),true).SequenceEqual(expected)
            ||Resolve(all,false).Length!=0||Resolve([],true).Length!=0||Resolve(all.Skip(1),true).Contains(Mark.Poison)
            ||Phase(0,true,0)!=Phase(5,true,0)||Phase(0,false,0)==Phase(.7f,false,0))
            throw new Exception("Les effets persistants doivent suivre les états actifs, sans duplication ni mouvement forcé.");
        GD.Print("BATTLE_STATUS_VISUALS_OK");
    }
}

internal static class BattleItemFlight
{
    internal static Vector2 Position(Vector2 from,Vector2 to,float p,bool reduced)
    {
        if(reduced)return from.Lerp(to,.5f)+new Vector2(0,-24);
        p=Mathf.Clamp(p,0,1);
        return from.Lerp(to,p)-new Vector2(0,Mathf.Sin(p*Mathf.Pi)*Mathf.Clamp(from.DistanceTo(to)*.20f,32,115));
    }
    internal static bool Visible(float elapsed,float contact)=>elapsed>=0&&elapsed<contact;
    internal static void Verify()
    {
        var a=new Vector2(500,340);var b=new Vector2(900,400);
        if(Position(a,b,0,false).DistanceTo(a)>.01f||Position(a,b,1,false).DistanceTo(b)>.01f
            ||Position(a,b,.5f,false).Y>=a.Lerp(b,.5f).Y||Position(a,b,0,true)!=Position(a,b,1,true)
            ||!Visible(.2f,.4f)||Visible(.4f,.4f))
            throw new Exception("Le projectile d’objet doit rejoindre la cible au contact réel.");
        GD.Print("BATTLE_ITEM_FLIGHT_OK");
    }
}

public partial class SideBattle
{
    private readonly Dictionary<string,Texture2D?> combatItemIcons=[];
    private void DrawCombatItemFlight(TacticalCombatEventDto e,Vector2 source)
    {
        if(e.Kind!=TacticalCombatEventDto.ItemKind||e.SkillKey==null||e.TargetId is not Guid target
           ||!frames.TryGetValue(target,out var destination)||!BattleItemFlight.Visible(elapsed,contactAt))return;
        if(!combatItemIcons.TryGetValue(e.SkillKey,out var icon))
            combatItemIcons[e.SkillKey]=icon=ExpeditionUi.Icon(e.SkillKey);
        if(icon==null)return;
        float p=Mathf.Clamp(elapsed/Math.Max(.01f,contactAt),0,1);
        var end=destination.Bounds.GetCenter()+Offset(target);
        var at=BattleItemFlight.Position(source,end,p,reduced);
        var dimensions=icon.GetSize();if(dimensions.X<=0||dimensions.Y<=0)return;
        var size=dimensions*(52f/Math.Max(dimensions.X,dimensions.Y));
        DrawCircle(at,28,new Color(.95f,.86f,.62f,.13f),true);
        DrawTextureRect(icon,new Rect2(at-size/2,size),false,new Color(1,1,1,.95f));
    }

    private void DrawGhostAtlasFigure(Rect2 area)
    {
        var cell=BattleCharsets.Cell(BattleCharsets.Frame("fantome-guerres",reduced?0:visualClock,null,0,float.PositiveInfinity));
        var size=cell.Size*Math.Min(area.Size.X/cell.Size.X,area.Size.Y/cell.Size.Y);
        DrawTextureRectRegion(PixelSheet("fantome-guerres"),new Rect2(area.GetCenter()-size/2,size),cell);
    }
}
