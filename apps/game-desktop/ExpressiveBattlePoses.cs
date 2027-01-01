using Godot;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Application.Combats.Dtos;

// Approved pixel-expressif A drawings. This is presentation only: replay owns the
// clock, target, contact, and damage; BattlePaint owns the existing spell VFX.
internal static class ExpressiveBattlePoses
{
    internal const int Guard=0, Cast=1, Critical=2, Victory=3, Prepare=4, Attack=5, Recover=6, Hit=7;
    internal const int WolfIdle=0, WolfGrowl=1, WolfPrepare=2, WolfAttack=3,
        WolfRun1=4, WolfRun2=5, WolfHit=6, WolfRecover=7, WolfDown=8;
    internal static bool Hero(string figure)=>figure is "porteur" or "mina" or "thomas" or "mane-canon";
    internal static bool IsGuard(TacticalCombatEventDto? cue)=>cue?.Visual=="guard"||
        cue?.SkillKey is "skill.basic.guard" or "action.basic.guard";
    internal static bool DuelStrike(TacticalCombatEventDto? cue)=>cue?.SkillKey is "skill.wolf.bite" or "action.basic.attack" or "skill.basic.strike";
    internal static bool IsCast(string figure,TacticalCombatEventDto cue)
        => cue.SkillKey is PorteurInnate.Key or PorteurFireTalents.Gerbes or PorteurFireTalents.Veille or PorteurEarthTalents.Wall or PorteurEarthTalents.Crust or PorteurWindTalents.Slash or PorteurWindTalents.Haste or PorteurWindTalents.Tailwind||CombatArts.IsArt(cue.SkillKey)||
           cue.Visual==TacticalActionVisual.MinaBear||figure=="mina"&&cue.Kind=="Skill"||
           cue.Visual is "magic" or "grimoire" or "book" or "staff" or "sceptre"||
           (figure is "thomas" or "mane-canon") && cue.Kind=="Skill" && !IsGuard(cue);
    // A special state may select a separate authored pose without changing the historical
    // Frame/Progress contract shared by all other charsets.
    internal static int? HeroPose(string figure,TacticalCombatEventDto? cue,float p,float hitMs,
        bool opening,bool reduced,bool frozen,bool victory,bool lowVitality)
    {
        if(opening||frozen)return null;
        if(victory)return Victory;
        if(!reduced&&hitMs>=0&&hitMs<350)return hitMs<245?Hit:Recover;
        if(cue!=null&&p<1&&cue.Kind is not ("Pass" or "Interrupt" or "Tick" or "Move"))
        {
            if(cue.SkillKey is MinaDarkTalents.EchoSkill or MinaDarkTalents.BurstSkill or MinaDarkTalents.PrayerSkill)return Recover;
            if(IsGuard(cue))return Guard;
            if(reduced)return null;
            if(cue.Kind=="Item"||IsCast(figure,cue))
            {
                // Satyr opens the book early. Mina holds her command while Ourson
                // travels. Hizumi lifts her sceptre before releasing the gesture.
                var (ready,release)=figure switch
                {
                    "mina"=>(.18f,.72f),
                    "thomas"=>(.10f,.76f),
                    "mane-canon"=>(.22f,.66f),
                    _ when cue.SkillKey=="skill.porteur.perce-nuit"=>(.08f,.54f),
                    _=>(.14f,.54f)
                };
                return p<ready?Prepare:p<release?Cast:p<.82f?Attack:Recover;
            }
            return null;  // use the 16-cell authored attack atlas and its original pacing
        }
        return lowVitality?Critical:null;
    }

    // Only the clearing duel uses these sheets. Keep the tactical footprint and
    // selection unchanged. Travel is measured between visible pivots, not cell edges.
    internal const float WolfScale=1.20f;
    const float ReferenceWidth=155.13435f;
    static float WolfUnit(float width)=>width/ReferenceWidth*WolfScale;
    internal static Rect2 WolfDestination(Vector2 foot,float projectedWidth)
    {
        float unit=WolfUnit(projectedWidth);
        return new(foot-new Vector2(96,132)*unit,new Vector2(192,144)*unit);
    }

    internal static Vector2 Reach(BattleProjection.Frame hero,BattleProjection.Frame wolf,bool bite)
    {
        // Atlas offsets from (96,132): muzzle 58 px, chest 49 px,
        // sleeve 24 px, extended lantern 51 px. The atlas centres are
        // slightly displaced from the ground projections in perspective.
        var delta=new Vector2(wolf.Bounds.GetCenter().X-hero.Bounds.GetCenter().X,
            wolf.Bounds.End.Y-hero.Bounds.End.Y);
        float gap=(bite?58:49)*WolfUnit(wolf.Bounds.Size.X)
            +(bite?24:51)*hero.Bounds.Size.Y/BattleCharsets.Heights["porteur"];
        return delta-delta.LimitLength(gap);
    }

    internal readonly record struct Motion(float GroundFraction,float Lift,int Pose,bool Returning=false);
    static float Smooth(float a,float b,float p)=>Mathf.SmoothStep(a,b,p);
    static float Arc(float a,float b,float p,float h)
    {
        float t=Mathf.Clamp((p-a)/(b-a),0,1);
        return 4*h*t*(1-t);
    }
    // A little horizontal velocity through the first landing keeps both bounds connected.
    internal static Motion WolfAt(float p)
    {
        if(p<.10f)return new(0,0,WolfGrowl);
        if(p<.16f)return new(0,0,WolfPrepare);
        if(p<.32f)return new(.44f*Smooth(.16f,.34f,p),Arc(.16f,.32f,p,42),
            p<.24f?WolfRun1:WolfRun2);
        if(p<.36f)return new(.44f*Smooth(.16f,.34f,p),0,WolfPrepare);
        if(p<.54f)return new(.44f+.56f*Smooth(.36f,.54f,p),Arc(.36f,.54f,p,60),
            p<.445f?WolfRun1:WolfAttack);
        if(p<.605f)return new(1,0,WolfAttack);
        if(p<.66f)return new(1,0,WolfRecover);
        if(p<.96f)
        {
            float run=Smooth(.66f,.96f,p);
            // Alternate gathered and extended legs in sync with distance, then brake.
            float stride=(run*2)%1;
            return new(1-run,Arc(0,1,stride,10),stride<.5f?WolfRun1:WolfRun2,true);
        }
        return new(0,0,p<1?WolfRecover:WolfIdle);
    }

    // Existing 16-cell atlas. The lantern stays extended through the hit,
    // then the Porteur springs backwards while still facing the wolf.
    internal static Motion StrikeAt(float p)
    {
        if(p<.16f)return new(-.014f*Arc(0,.16f,p,1),0,4);
        if(p<.54f)return new(Smooth(.16f,.54f,p),Arc(.16f,.54f,p,17),
            p<.24f?5:p<.44f?6:p<.50f?7:8);
        if(p<.65f)return new(1,0,9);
        if(p<.95f)return new(1-Smooth(.65f,.95f,p),Arc(.65f,.95f,p,18),
            p<.72f?10:p<.86f?6:11);
        return new(0,0,0);
    }

    internal enum Gait { Step, Bound, Heavy, Drift, Ambush }
    internal static Gait Style(string figure,string? visual)=>figure switch
    {
        "guette-vase"=>Gait.Ambush,
        "prologue-salamandre" or "sentinelle-seuil" or "grand-mannequin" or "training-warden"=>Gait.Heavy,
        "prologue-veilleur" or "prologue-particule" or "page-inachevee" or "echo-politesse"
            or "veilleur-lanterne" or "veilleur-tapis" or "porteur-plateau"=>Gait.Drift,
        "porteur"=>Gait.Bound,
        _=>visual=="leap"?Gait.Bound:Gait.Step
    };

    // All contact drawings are held across 0.54, even when a rendered frame skips the exact cue.
    internal static Motion Advance(Gait gait,float p)
    {
        if(gait==Gait.Bound)return StrikeAt(p);
        if(p>=1)return new(0,0,0);
        var (push,brake,up,back)=gait switch
        {
            Gait.Heavy=>(.24f,.72f,3f,2f),
            Gait.Drift=>(.08f,.60f,23f,15f),
            Gait.Ambush=>(.31f,.68f,32f,7f),
            _=>(.17f,.65f,9f,6f)
        };
        if(p<push)return new(-.012f*Arc(0,push,p,1),0,p<push*.6f?4:5);
        if(p<.54f)
        {
            float advance=Smooth(push,.54f,p);
            return new(advance,Arc(push,.54f,p,up),advance<.4f?6:advance<.8f?7:advance<.96f?8:9);
        }
        if(p<brake)return new(1,0,9);
        float retreat=Smooth(brake,1,p);
        return new(1-retreat,Arc(brake,1,p,back),retreat<.42f?10:retreat<.96f?11:0);
    }

    // Lantern glass centres measured on the two unchanged Porteur sheets.
    internal static Vector2 Glass(bool expressive,int pose)=>expressive?pose switch
    {
        Guard=>new(58,107),Cast or Victory=>new(128,37),Critical=>new(141,118),
        Attack=>new(148,99),Hit=>new(139,79),_=>new(131,86)
    }:pose switch
    {
        4 or 5 or 10 or 11 or 14=>new(131,86),6=>new(136,90),
        7 or 8 or 9=>new(148,99),12 or 13=>new(139,79),_=>new(128,95)
    };

    internal static void Verify(Func<string,Texture2D> tex)
    {
        foreach(string figure in new[]{"porteur","mina","thomas","mane-canon","wolf","wolf-return"})
        {
            string key=figure=="wolf-return"?"wolf-expressive-return":figure+"-expressive";
            int count=figure.StartsWith("wolf")?12:8;
            var sheet=tex("hall-pixel/"+key+".webp");
            if(sheet.GetSize()!=new Vector2(768,count/4*144))throw new Exception("Atlas expressif incomplet : "+figure);
            using var image=sheet.GetImage();if(image.IsCompressed())image.Decompress();image.Convert(Image.Format.Rgba8);
            var data=image.GetData();
            for(int i=0;i<count;i++)
            {
                var cell=BattleCharsets.Cell(i);
                var b=ExplorationCharsets.Coverage(data,768,(int)cell.Position.X,(int)cell.Position.Y,192,144);
                if(b.Opaque<100||b.Top<1||b.Left<1||b.Right>191||Math.Abs(b.Bottom-132)>2)
                    throw new Exception($"Appui expressif ou pose tronquée : {figure}/{i}, {b}.");
            }
        }
        // The glint and spell must originate from the glass, including when
        // motion is disabled and the Porteur keeps his resting pose.
        foreach(bool expressive in new[]{true,false})
        {
            using var image=tex(expressive?"hall-pixel/porteur-expressive.webp":"hall-pixel/porteur.webp").GetImage();
            if(image.IsCompressed())image.Decompress();
            for(int i=0;i<(expressive?8:16);i++)
            {
                var pointOnGlass=BattleCharsets.Cell(i).Position+Glass(expressive,i);
                var color=image.GetPixel((int)pointOnGlass.X,(int)pointOnGlass.Y);
                if(color.A<.8f||color.R<.6f||color.R<=color.B)
                    throw new Exception($"Lanterne décalée, atlas expressif={expressive}, pose {i}, couleur {color}.");
            }
        }
        var bite=TacticalCombatEventDto.Skill(Guid.NewGuid(),"Loup","skill.wolf.bite","Morsure",Guid.NewGuid(),[]);
        var f=BattleMotionTiming.For(bite,false);var old=BattleMotionTiming.Present(bite,0,false);
        float contact=BattleCharsets.Progress(old.Contact,old.Contact,old.Motion);
        var peak1=WolfAt(.24f);var peak2=WolfAt(.455f);var landing=WolfAt(contact);
        if(Math.Abs(contact-.54f)>.001f||WolfAt(0).Lift!=0||peak1.Lift<40||peak2.Lift<58||
            WolfAt(.32f).Lift!=0||landing.Lift!=0||landing.GroundFraction!=1||landing.Pose!=WolfAttack||
            !WolfAt(.84f).Returning||WolfAt(1).GroundFraction!=0||WolfAt(1).Returning)
            throw new Exception("Le loup doit effectuer deux bonds et toucher uniquement au contact historique.");
        if(f!=new BattleMotionTiming.Timing(.96f,.518f)||!DuelStrike(bite)||
            Math.Abs(old.Contact-.518f*BattleMotionTiming.MotionScale)>.0001f||
            Math.Abs(old.Motion-.96f*BattleMotionTiming.MotionScale)>.0001f)
            throw new Exception("Le rendu ne doit pas changer la cadence de Morsure.");
        if(StrikeAt(0).GroundFraction!=0||StrikeAt(.08f).GroundFraction>=0||StrikeAt(.35f).Lift<16||
            StrikeAt(contact)!=new Motion(1,0,9)||StrikeAt(.8f).Lift<17||StrikeAt(1)!=new Motion(0,0,0)||
            WolfAt(.82f).Lift<=0||WolfAt(1).Lift!=0)
            throw new Exception("Élan, frappe ou retour au rang désynchronisé.");
        var point=new Vector2(300,420);
        var dst=WolfDestination(point,ReferenceWidth);
        if(!Mathf.IsEqualApprox(dst.Size.X,192*1.2f)||
            !point.IsEqualApprox(dst.Position+new Vector2(96,132)*(dst.Size.X/192)))
            throw new Exception("Pied du loup désancré.");
        var spell=bite with{SkillKey="skill.porteur.perce-nuit",Visual="magic"};
        var guard=bite with{SkillKey="action.basic.guard",Visual="guard"};
        if(HeroPose("porteur",spell,.35f,float.PositiveInfinity,false,false,false,false,false)!=Cast||
            HeroPose("mina",guard,.5f,float.PositiveInfinity,false,false,false,false,false)!=Guard||
            HeroPose("thomas",null,1,80,false,false,false,false,true)!=Hit||
            HeroPose("mane-canon",null,1,float.PositiveInfinity,false,false,false,false,true)!=Critical||
            HeroPose("porteur",null,1,float.PositiveInfinity,false,false,false,true,true)!=Victory||
            HeroPose("porteur",spell,.35f,float.PositiveInfinity,false,true,false,false,false)!=null)
            throw new Exception("Les poses expressives doivent respecter invocation, garde, impact, PV critiques, victoire et mouvement réduit.");
        GD.Print("SIDE_BATTLE_PIXEL_EXPRESSIF_OK : poses dédiées, deux bonds du loup, contact et ombre séparés, atlases intacts.");
    }
}
