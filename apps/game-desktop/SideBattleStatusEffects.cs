using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats.Tactical;

// Presentation only. The replay's roster is the source of truth: effects start and
// disappear on their real contact/expiry boundary, never on a UI-maintained timer.
internal static class BattleStatusPaint
{
    internal enum Mark { Poison, Curse, Slow, Dazzled, Burn, Restore, Guard, Blind, Silence, Stun, Buff, Debuff, Friction, Paralysis, LightningMark, Frenzy, Miniature, TimeStop, Veil, Stone, FrostArmor, Colossus, PeriodicDamage, Galvanized, Protection, Weakness, Haste, Bleeding, Weakened, DarkVows, WaterWard, Concentrated }
    // Each canonical status, not each talent/caster or generic animation kind, owns one slot.
    // The ordering is deterministic across all stages, targets, replays and saved runs.
    internal const float RotationSeconds=2f;
    internal const string BurningModule="status-burning", GalvanizedModule="status-galvanized";
    // Analyse is knowledge, not a gameplay status presented to the player.
    internal static bool IsVisible(CombatantStatusEffectDto effect) => !string.Equals(effect.Key,ThomasTalents.Analyzed,StringComparison.OrdinalIgnoreCase);
    internal static Mark[] Resolve(IEnumerable<CombatantStatusEffectDto> effects,bool alive)
        =>alive?effects.Where(IsVisible).GroupBy(e=>e.Key,StringComparer.Ordinal)
            .Select(g=>(Key:g.Key,Mark:Classify(g.First())))
            .Where(x=>x.Mark.HasValue).OrderBy(x=>x.Mark).ThenBy(x=>x.Key,StringComparer.Ordinal)
            .Select(x=>x.Mark!.Value).ToArray():[];
    internal static Vector2[] BurningAnchors(Rect2 r)
        =>Enumerable.Range(-1,3).Select(i=>new Vector2(r.GetCenter().X+i*r.Size.X*.29f,r.End.Y-2)).ToArray();
    private static Mark? Classify(CombatantStatusEffectDto e)
    {
        if(e.Key is MinaDreamEye.Illusion
            ||e.Key.StartsWith(MarshHunter.Warning,StringComparison.Ordinal)||e.Key==MarshHunter.Open
            ||e.Key.Contains("regard-infini")||e.Key.Contains("disparition"))return null;
        return e.Key switch
        {
            SatyrTalents.FrostArmorStatus=>Mark.FrostArmor,SatyrTalents.ColossusStatus=>Mark.Colossus,
            SatyrTalents.SuspendedIce or SatyrTalents.ColossusTaunt or SatyrTalents.PendingIceBurst or PorteurEarthTalents.MarkKey or MinaEarthTalents.GolemLifetime or MinaDarkTalents.MarkKey=>null,
            MinaDarkTalents.VowsKey=>Mark.DarkVows,
            HizumiWaterTalents.WardKey=>Mark.WaterWard,HizumiWaterTalents.FocusKey=>Mark.Concentrated,
            CampaignStatusCatalog.ProtectionKey=>Mark.Protection,CampaignStatusCatalog.WeaknessKey=>Mark.Weakness,CampaignStatusCatalog.WeakenedKey=>Mark.Weakened,
            CampaignStatusCatalog.HasteKey=>Mark.Haste,CampaignStatusCatalog.BleedingKey=>Mark.Bleeding,
            SatyrTalents.Friction=>Mark.Friction,CampaignStatusCatalog.ParalysisKey=>Mark.Paralysis,SatyrTalents.LightningMark=>Mark.LightningMark,
            "talent.porteur.frenesie"=>Mark.Frenzy,"mina.miniature"=>Mark.Miniature,"mina.world.stop" when e.Kind=="Stun"=>Mark.TimeStop,
            CombatArts.VeilStatus=>Mark.Veil,AnnexEnemySkills.StonePhysical or AnnexEnemySkills.StoneMagic or AnnexEnemySkills.Claw=>Mark.Stone,
            "poison"=>Mark.Poison,"curse"=>Mark.Curse,"slow"=>Mark.Slow,"status.dazzled"=>Mark.Dazzled,
            CampaignStatusCatalog.BurningKey=>Mark.Burn,CampaignStatusCatalog.GalvanizedKey=>Mark.Galvanized,
            _=>e.Kind switch
            {
                "DamageOverTime"=>Mark.PeriodicDamage,"HealOverTime"=>Mark.Restore,"GuardOverTime"=>Mark.Guard,
                "Blind"=>Mark.Blind,"Silence"=>Mark.Silence,"Stun"=>Mark.Stun,
                "StatModifier" when e.Stat=="Speed"&&e.Magnitude<0=>Mark.Slow,
                "StatModifier" when e.Stat=="Accuracy"&&e.Magnitude<0=>Mark.Dazzled,
                "StatModifier" or "AffinityModifier" when e.Polarity=="Buff"=>Mark.Buff,
                "StatModifier" or "AffinityModifier" when e.Polarity=="Debuff"=>Mark.Debuff,
                _=>null
            }
        };
    }

    internal static Mark? Selected(IEnumerable<CombatantStatusEffectDto> effects,float clock)
    {
        var marks=Resolve(effects,true);
        return marks.Length==0?null:marks[(int)Mathf.PosMod(Mathf.Floor(clock/RotationSeconds),marks.Length)];
    }

    internal static float Phase(float clock,bool reduced,int index)
        =>Mathf.PosMod((reduced?.36f:clock*.45f)+index*.381966f,1);
    internal static void Draw(CanvasItem canvas,Rect2 r,Mark? selected,float clock,bool reduced)
    {
        var c=r.GetCenter();float h=r.Size.Y,w=r.Size.X;
        float s=Mathf.Clamp(h/105f,.75f,1.35f);
        if(selected is not Mark mark || mark is Mark.Burn or Mark.Galvanized or Mark.Frenzy or Mark.Miniature or Mark.TimeStop or Mark.Veil or Mark.Stone or Mark.FrostArmor or Mark.Colossus or Mark.Protection or Mark.Weakness or Mark.Haste or Mark.Bleeding or Mark.Weakened or Mark.DarkVows)return;
        // The state icons and their durations are never rotated; only the world effect is.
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
                    case Mark.Friction:
                    case Mark.Paralysis:
                        float angle=(reduced?.5f:clock*.95f)+i*Mathf.Tau/3;
                        float side=mark==Mark.Paralysis?.48f:.40f;
                        at=c+new Vector2(Mathf.Cos(angle)*w*side,Mathf.Sin(angle)*h*.42f);
                        hue=new Color(mark==Mark.Paralysis?"e9ce75":"a5dfea",rise);
                        Vector2 end=at+new Vector2(Mathf.Cos(angle+.8f)*17*s,Mathf.Sin(angle+.8f)*20*s);
                        Vector2[] arc=[at,at.Lerp(end,.35f)+new Vector2(4,-3)*s,at.Lerp(end,.68f)+new Vector2(-4,2)*s,end];
                        canvas.DrawPolyline(arc,new Color(hue,.20f),6*s,true);
                        canvas.DrawPolyline(arc,hue,1.8f*s,true);
                        break;
                    case Mark.LightningMark:
                        if(i!=0)break;
                        at=new Vector2(c.X,r.End.Y-3*s);hue=new Color("a5dfea",rise*.85f);
                        Vector2[] ring=Enumerable.Range(0,37).Select(j=>at+new Vector2(Mathf.Cos(j*Mathf.Tau/36)*w*.40f,Mathf.Sin(j*Mathf.Tau/36)*9*s)).ToArray();
                        canvas.DrawPolyline(ring,new Color(hue,.18f),5*s,true);canvas.DrawPolyline(ring,hue,1.4f*s,true);
                        for(int k=0;k<4;k++)
                        {
                            float a=k*Mathf.Pi/2+.4f;var p1=at+new Vector2(Mathf.Cos(a)*w*.12f,Mathf.Sin(a)*4*s);
                            var p2=at+new Vector2(Mathf.Cos(a)*w*.36f,Mathf.Sin(a)*8*s);
                            canvas.DrawLine(p1,p2,hue,1.4f*s,true);
                        }
                        break;
                    case Mark.Poison:
                    case Mark.PeriodicDamage:
                    case Mark.Restore:
                        at=c+new Vector2(x+Mathf.Sin(p*Mathf.Tau)*5*s,h*(.42f-p*.63f));
                        hue=new Color(mark==Mark.Poison?"8bcf78":mark==Mark.PeriodicDamage?"cda8bf":"a9e3ca",rise);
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
        var analyzed=Effect(ThomasTalents.Analyzed);
        if(IsVisible(analyzed)||Resolve([analyzed],true).Length!=0)throw new Exception("Analysé est une connaissance, non un état ni une animation.");
        var all=new[]{Effect("poison","DamageOverTime"),Effect("curse","DamageOverTime"),Effect("slow"),Effect("status.dazzled")};
        var expected=new[]{Mark.Poison,Mark.Curse,Mark.Slow,Mark.Dazzled};
        if(!Resolve(all,true).SequenceEqual(expected)||!Resolve(all.Append(all[0]),true).SequenceEqual(expected)
            ||Resolve(all,false).Length!=0||Resolve([],true).Length!=0||Resolve(all.Skip(1),true).Contains(Mark.Poison)
            ||Phase(0,true,0)!=Phase(5,true,0)||Phase(0,false,0)==Phase(.7f,false,0))
            throw new Exception("Les effets persistants doivent suivre les états actifs, sans duplication ni mouvement forcé.");
        var alternating=new[]{Effect(SatyrTalents.Friction),Effect(CampaignStatusCatalog.ParalysisKey,"Stun"),Effect(SatyrTalents.LightningMark)};
        if(Selected(alternating,0)!=Mark.Friction||Selected(alternating,1.99f)!=Mark.Friction||
            Selected(alternating,2)!=Mark.Paralysis||Selected(alternating,4)!=Mark.LightningMark||Selected(alternating,6)!=Mark.Friction)
            throw new Exception("Le relais des états doit durer deux secondes sans modifier leur durée de combat.");
        // A state is identified by its canonical key, regardless of the caster or stacks.
        // Two different states must each keep their own two-second presentation slot,
        // even if both use the same fallback art.
        var burn=Effect(CampaignStatusCatalog.BurningKey,"DamageOverTime");
        var otherDot=Effect("test.dot","DamageOverTime");
        if(Resolve([burn,otherDot],true).Length!=2 ||
           Selected([burn,otherDot],0)==Selected([burn,otherDot],2) ||
           Resolve([burn,burn],true).Length!=1)
            throw new Exception("État unique par clé : Embrasement ne doit pas être confondu avec un DoT générique.");
        var repeatKind=new[]{Effect("test.regen-a","HealOverTime"),Effect("test.regen-b","HealOverTime")};
        if(Resolve(repeatKind,true).Length!=2 ||
           !Resolve([otherDot,burn],true).SequenceEqual(Resolve([burn,otherDot],true)) ||
           Selected([burn,otherDot],1.99f)!=Mark.Burn || Selected([burn,otherDot],2)!=Mark.PeriodicDamage ||
           Selected([burn,otherDot],4)!=Mark.Burn || Selected([otherDot],4)!=Mark.PeriodicDamage)
            throw new Exception("Le relais commun doit respecter les clés distinctes, l'ordre stable, et le retrait immédiat.");
        var anchors=BurningAnchors(new Rect2(300,200,100,80));
        if(anchors.Length!=3||anchors.Any(a=>Math.Abs(a.Y-278)>.01f)||
           Math.Abs(anchors[0].X-321)>.01f||Math.Abs(anchors[2].X-379)>.01f)
            throw new Exception("Embrasement : trois petites flammes au pied du combattant.");
        GD.Print("BATTLE_STATUS_CATALOG_ROTATION_OK");
        SideBattle.VerifyIcePaint();
        if(Selected([Effect(CampaignStatusCatalog.GalvanizedKey),burn],0)!=Mark.Burn||
            Selected([Effect(CampaignStatusCatalog.GalvanizedKey),burn],2)!=Mark.Galvanized)
            throw new Exception("Le relais Galvanisé/Embrasement doit passer par le même catalogue.");
        SideBattle.VerifyPorteurFirePaint();
        if(Selected([Effect(CampaignStatusCatalog.ProtectionKey),Effect(CampaignStatusCatalog.WeaknessKey)],0)!=Mark.Protection||
            Selected([Effect(CampaignStatusCatalog.ProtectionKey),Effect(CampaignStatusCatalog.WeaknessKey)],2)!=Mark.Weakness||
            Resolve([Effect(PorteurEarthTalents.MarkKey,"DamageOverTime")],true).Length!=0)
            throw new Exception("Protection/Faiblesse : un seul effet commun, Marque séparée.");
        SideBattle.VerifyPorteurEarthPaint();
        if(!SideBattle.IsPeriodicChip(Effect(PorteurEarthTalents.MarkKey,"DamageOverTime"))||
           !SideBattle.IsPeriodicChip(Effect("test.hot","HealOverTime"))||
           SideBattle.IsPeriodicChip(Effect(CampaignStatusCatalog.ProtectionKey))||
           SideBattle.PeriodicCharge(Effect(PorteurEarthTalents.MarkKey,"DamageOverTime") with {Stacks=9})!="9")
            throw new Exception("Le compteur des DoT/HoT doit être une donnée commune d’icône.");
        GD.Print("BATTLE_PERIODIC_STACK_BADGES_OK");
        var haste=Effect(CampaignStatusCatalog.HasteKey);
        var bleed=Effect(CampaignStatusCatalog.BleedingKey,"DamageOverTime");
        if(Resolve([haste,haste],true).Length!=1||Selected([haste,bleed],0)!=Mark.Haste||
           Selected([haste,bleed],2)!=Mark.Bleeding||Selected([haste,bleed],4)!=Mark.Haste||
           !SideBattle.IsPeriodicChip(bleed)||SideBattle.PeriodicCharge(bleed with {Stacks=2})!="2")
            throw new Exception("Célérité/Saignement doivent alterner par clé commune ; le DoT garde son badge.");
        SideBattle.VerifyPorteurWindPaint();
        GD.Print("SATYR_STATE_ROTATION_OK");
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

// A single, read-only view over the live replay status DTOs. The engine's
// shared status projection owns magnitudes, modifiers, sources and cadence.
public partial class SideBattle
{
    private sealed record StatusHit(Guid Fighter,string? Key,Rect2 Bounds);
    private readonly List<StatusHit> statusHits=[];
    private static CombatantStatusEffectDto[] VisibleStatuses(CombatantRuntimeDto c) => c.StatusEffects.Where(BattleStatusPaint.IsVisible).ToArray();
    private Guid statusFighter;
    private string? statusKey;
    private int statusPage;
    private bool StatusOpen=>statusFighter!=Guid.Empty;
    private CombatantRuntimeDto? StatusOwner=>roster.FirstOrDefault(u=>u.Combatant.Id==statusFighter)?.Combatant;
    private bool StatusAvailable=>phase=="ready"&&!busy&&!Ended&&!TutorialModal&&!HorizonModalOpen&&
        panel is not ("journal" or "meter" or "menu" or "reward" or "analysis" or "enemy-atlas" or "inspect" or "move");

    private void ResetStatusWindow(){statusFighter=Guid.Empty;statusKey=null;statusPage=0;statusHits.Clear();}
    private void OpenStatus(StatusHit hit)
    {
        if(!StatusAvailable)return;
        var owner=roster.FirstOrDefault(u=>u.Combatant.Id==hit.Fighter)?.Combatant;
        if(owner==null)return;
        var effects=VisibleStatuses(owner);
        if(effects.Length==0)return;
        var selected=effects.FirstOrDefault(e=>e.Key==hit.Key)??effects[0];
        statusFighter=owner.Id;statusKey=selected.Key;
        statusPage=Array.IndexOf(effects,selected)/6;
        Controls();QueueRedraw();
    }
    private void CloseStatus(){ResetStatusWindow();Controls();QueueRedraw();}
    private bool StatusInput(InputEvent e)
    {
        if(StatusOpen)
        {
            if(e is InputEventKey{Pressed:true,Keycode:Key.Escape}||
                e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Right})CloseStatus();
            return true;
        }
        if(!StatusAvailable||e is not InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left} mouse)return false;
        var point=GetGlobalTransformWithCanvas().AffineInverse()*mouse.Position;
        var hit=statusHits.LastOrDefault(h=>h.Bounds.HasPoint(point));
        if(hit==null)return false;
        OpenStatus(hit);return true;
    }
    private static Color StatusInk(CombatantStatusEffectDto status)=>status.Polarity switch
    {
        "Buff"=>new Color("a7ddb3"),"Debuff"=>new Color("e6ad9e"),
        _=>status.Kind=="DamageOverTime"?new Color("e6ad9e"):status.Kind=="HealOverTime"?new Color("a7ddb3"):gold
    };
    private void StatusChip(Guid id,string? key,string caption,Rect2 rect,Color color)
    {
        HPanel(rect,new Color("1e1b30f0"),new Color(color,.65f));
        LabelAt(caption,rect.Position.X+2,rect.End.Y-5,13,color,rect.Size.X-4,true);
        statusHits.Add(new(id,key,rect));
    }
    internal static bool IsPeriodicChip(CombatantStatusEffectDto status)=>status.Kind is "DamageOverTime" or "HealOverTime";
    internal static string PeriodicCharge(CombatantStatusEffectDto status)=>Math.Max(1,status.Stacks).ToString(System.Globalization.CultureInfo.InvariantCulture);
    private void PeriodicChip(Guid id,CombatantStatusEffectDto e,Rect2 rect)
    {
        // One universal icon with the actual stack count, not a floating label.
        Color color=StatusInk(e);bool heal=e.Kind=="HealOverTime";
        if(e.Key==PorteurEarthTalents.MarkKey)color=new Color("d2ac70");
        if(e.Key==CampaignStatusCatalog.BleedingKey)color=new Color("df8179");
        HPanel(rect,new Color("1e1b30f0"),new Color(color,.75f));
        Vector2 c=rect.Position+new Vector2(9,rect.Size.Y/2);
        if(heal)
        {
            DrawLine(c-new Vector2(5,0),c+new Vector2(5,0),color,2.3f,true);
            DrawLine(c-new Vector2(0,5),c+new Vector2(0,5),color,2.3f,true);
        }
        else if(e.Key==PorteurEarthTalents.MarkKey)
        {
            DrawColoredPolygon([c+new Vector2(0,-6),c+new Vector2(6,-1),c+new Vector2(4,5),c+new Vector2(-4,5),c+new Vector2(-6,-1)],color);
            DrawLine(c+new Vector2(-4,0),c+new Vector2(3,3),new Color("554135"),1.5f,true);
        }
        else
        {
            DrawColoredPolygon([c+new Vector2(0,-6),c+new Vector2(5,1),c+new Vector2(3,5),c+new Vector2(-3,5),c+new Vector2(-5,1)],color);
            DrawLine(c+new Vector2(-2,1),c+new Vector2(0,3),new Color("f5e4d3"),1f,true);
        }
        LabelAt(PeriodicCharge(e),rect.Position.X+15,rect.End.Y-5,13,color,rect.Size.X-16,true,true);
        if(StatusAvailable)statusHits.Add(new(id,e.Key,rect));
    }
    private void DrawPortraitStatuses(CombatantRuntimeDto c,Rect2 portrait)
    {
        if(!StatusAvailable)return;
        var effects=VisibleStatuses(c);
        if(effects.Length==0)return;
        var periodic=effects.Where(IsPeriodicChip).ToArray();
        // Keep the entire badge group within the portrait slot plus its margins.
        // Excess effects retain the existing accessible dossier button.
        int shown=Math.Min(2,periodic.Length);
        int hidden=effects.Length-shown;
        if(hidden>0&&shown==2){shown=1;hidden=effects.Length-shown;}
        const float chip=30,gap=2;
        float width=shown*(chip+gap)+(hidden>0?chip:0)-gap;
        float x=portrait.GetCenter().X-width/2,y=portrait.Position.Y-8;
        for(int i=0;i<shown;i++)
        {
            PeriodicChip(c.Id,periodic[i],new Rect2(x,y,chip,22));x+=chip+gap;
        }
        if(hidden>0)
        {
            var single=hidden==1?effects.Except(periodic.Take(shown)).FirstOrDefault():null;
            StatusChip(c.Id,single?.Key,$"◆{hidden}",new Rect2(x,y,chip,22),single!=null?StatusInk(single):gold);
        }
    }
    private void DrawStatusRow(CombatantRuntimeDto c,float x,float y,float width)
    {
        var effects=VisibleStatuses(c);
        if(effects.Length==0)return;
        if(!StatusAvailable){LabelAt(string.Join(" · ",effects.Select(StatusCaption)),x,y+17,13,gold,width);return;}
        effects=effects.OrderByDescending(IsPeriodicChip).ToArray();
        float right=x+width,at=x;
        for(int i=0;i<effects.Length;i++)
        {
            var e=effects[i];var caption=StatusCaption(e);bool periodic=IsPeriodicChip(e);
            var wanted=periodic?34:Math.Max(42,ThemeDB.FallbackFont.GetStringSize(caption,fontSize:13).X+14);
            float reserve=i<effects.Length-1?37:0;
            if(at+wanted+reserve>right)
            {
                if(i==0&&effects.Length==1)
                {
                    if(periodic)PeriodicChip(c.Id,e,new Rect2(x,y,Math.Min(34,width),22));
                    else StatusChip(c.Id,e.Key,caption,new Rect2(x,y,width,22),StatusInk(e));
                }
                else StatusChip(c.Id,null,$"+{effects.Length-i}",new Rect2(at,y,Math.Max(30,Math.Min(34,right-at)),22),gold);
                break;
            }
            if(periodic)PeriodicChip(c.Id,e,new Rect2(at,y,wanted,22));
            else StatusChip(c.Id,e.Key,caption,new Rect2(at,y,wanted,22),StatusInk(e));
            at+=wanted+3;
        }
    }
    private bool StatusControls()
    {
        if(!StatusOpen)return false;
        var owner=StatusOwner;
        var effects=owner==null?[]:VisibleStatuses(owner);
        if(effects.Length==0){ResetStatusWindow();return false;}
        int pages=(effects.Length+5)/6;
        statusPage=Math.Clamp(statusPage,0,pages-1);
        for(int i=0;i<Math.Min(6,effects.Length-statusPage*6);i++)
        {
            var effect=effects[statusPage*6+i];
            var b=Btn(StatusCaption(effect),()=>{statusKey=effect.Key;Controls();QueueRedraw();},313,285+i*55,337);
            if(effect.Key==statusKey)b.AddThemeColorOverride("font_color",gold);
        }
        if(statusPage>0)Btn("‹",()=>{statusPage--;Controls();QueueRedraw();},315,620,74);
        if(statusPage+1<pages)Btn("›",()=>{statusPage++;Controls();QueueRedraw();},575,620,74);
        Btn("Fermer · Échap",CloseStatus,1099,690,247);
        return true;
    }
    private static string StatusDuration(CombatantStatusEffectDto e)
    {
        if(e.IsPermanent)return "Sans durée fixe";
        if(e.TicksRemaining is not int ticks)return "Durée non renseignée";
        if(e.Key==CombatArts.VeilStatus)ticks--;
        long turns=Math.Max(1,((long)ticks+Leds.GameEngine.Domain.Combats.CombatTime.TicksPerTurn-1)/
            Leds.GameEngine.Domain.Combats.CombatTime.TicksPerTurn);
        return $"{turns} tour{(turns==1?"":"s")} restant{(turns==1?"":"s")}";
    }
    private static string[] StatusDescription(CombatantStatusEffectDto e)
    {
        List<string> lines=[$"Élément : {BattleDossierPanel.ElementLabel(e.Element)}."];
        if(e.Kind is "DamageOverTime" or "HealOverTime")
        {
            var amount=e.SignedPerTickAmount??(e.Kind=="DamageOverTime"?-e.PerTickAmount:e.PerTickAmount);
            lines.Add($"{amount:+0;-0;0} PV par application (avant garde ou plafond du soin).");
            if(e.TickIntervalTurns is int cadence)lines.Add($"Cadence : tous les {cadence} tour{(cadence>1?"s":"")}." );
            if(e.NextTickInTurns is int next)lines.Add($"Prochain déclenchement dans {next} tour{(next>1?"s":"")}.");
            if(e.Key==CampaignStatusCatalog.BurningKey)
                lines.Add($"Chaque cumul : {CampaignStatusCatalog.Burning.Magnitude} % des PV maximum par application.");
            if(e.Key==CampaignStatusCatalog.BleedingKey)
                lines.Add($"Chaque cumul : {CampaignStatusCatalog.BleedingPercent} % des PV maximum par application.");
            if(e.Key==CampaignStatusCatalog.RecoveryKey)
                lines.Add($"Chaque cumul : {CampaignStatusCatalog.Recovery.Magnitude} % des PV maximum rendus par application.");
            if(e.Key==CampaignStatusCatalog.PoisonKey)
                lines.Add($"Chaque cumul : {CampaignStatusCatalog.Poison.Magnitude} % des PV maximum par application.");
            if(!e.IsPermanent)lines.Add("Les cumuls augmentent la puissance sans remettre la durée à zéro.");
        }
        foreach(var m in e.Modifiers??[])
            lines.Add($"{m.Label} : {m.Value:+0.##;-0.##;0}{(m.Unit=="Percent"?" %":m.Unit=="PercentagePoints"?" pts de %":"")}.");
        if(!string.IsNullOrWhiteSpace(e.Detail))lines.Add(e.Detail);
        if(lines.Count==0)
            lines.Add(e.Key switch
            {
                AnnexEnemySkills.Burrow=>"Le Lithophage est intouchable sous terre jusqu’à son surgissement.",
                AnnexEnemySkills.TunnelReady=>"Le Lithophage est prêt à surgir sous un adversaire à son prochain tour.",
                _=>e.Kind=="StatModifier"&&e.Stat!="None"?$"{e.Stat} : {e.Magnitude:+0;-0}"+(e.IsMagnitudePercentOfBaseStat?" %":"")+".":"Effet actif sur ce combattant."
            });
        if(e.Sources is {Count:>0})
            lines.Add("Origine : "+string.Join(" · ",e.Sources.Select(s=>string.Join(" – ",new[]{s.ActionName,s.CasterName}.Where(x=>!string.IsNullOrWhiteSpace(x))))));
        return lines.ToArray();
    }
    private void DrawStatusWindow()
    {
        if(StatusOwner is not {} owner)return;
        var effects=VisibleStatuses(owner);
        if(effects.Length==0)return;
        var selected=effects.FirstOrDefault(e=>e.Key==statusKey)??effects[0];
        DrawRect(new Rect2(Vector2.Zero,Canvas),new Color("090711b8"));
        Box(285,194,1102,566,new Color("181528fb"));
        LabelAt("ÉTATS  ·  "+owner.DisplayName,315,249,31,gold,1035,false,true);
        DrawLine(new Vector2(680,270),new Vector2(680,670),edge,1);
        LabelAt(selected.DisplayName,711,308,32,StatusInk(selected),624,false,true);
        LabelAt($"{StatusDuration(selected)}  ·  {selected.Stacks} cumul{(selected.Stacks>1?"s":"")}",711,344,18,muted,621);
        var lines=StatusDescription(selected);
        DrawMultilineString(ThemeDB.FallbackFont,new Vector2(711,384),string.Join("\n",lines),
            HorizontalAlignment.Left,631,19,12,ink);
    }
}
