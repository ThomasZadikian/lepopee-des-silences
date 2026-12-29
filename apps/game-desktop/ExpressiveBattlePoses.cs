using Godot;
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
    internal static bool WolfStrike(TacticalCombatEventDto? cue)=>cue?.SkillKey is "skill.wolf.bite" or "action.basic.attack" or "skill.basic.strike";
    internal static bool IsCast(string figure,TacticalCombatEventDto cue)
        => cue.SkillKey=="skill.porteur.perce-nuit"||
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
            if(IsGuard(cue))return Guard;
            if(reduced)return null;
            if(cue.Kind=="Item"||IsCast(figure,cue))
                return p<.14f?Prepare:p<.54f?Cast:p<.8f?Attack:Recover;
            return null;  // use the 16-cell authored attack atlas and its original pacing
        }
        return lowVitality?Critical:null;
    }

    // Two grounded approach bounds, with the second landing at the actual .54
    // BattleCharsets.Progress contact. Retreat is a continuous run with reversed facing,
    // not a new movement event; its shadow follows ground and never the raised sprite.
    internal readonly record struct WolfMotion(float GroundFraction,float Lift,int Pose,bool Returning);
    static float Smooth(float a,float b,float p)=>Mathf.SmoothStep(a,b,p);
    static float Arc(float a,float b,float p,float h)=>p>a&&p<b?
        h*Mathf.Sin(Mathf.Pi*(p-a)/(b-a)):0;
    internal static WolfMotion WolfAt(float p)
    {
        p=Mathf.Clamp(p,0,1);
        if(p<.10f)return new(0,0,WolfGrowl,false);
        if(p<.16f)return new(0,0,WolfPrepare,false);
        if(p<.32f)return new(.50f*Smooth(.16f,.32f,p),Arc(.16f,.32f,p,42),
            p<.24f?WolfRun1:WolfRun2,false);
        if(p<.37f)return new(.50f,0,WolfPrepare,false);
        if(p<.54f)return new(.50f+.50f*Smooth(.37f,.54f,p),Arc(.37f,.54f,p,60),
            p<.45f?WolfRun1:WolfAttack,false);
        if(p<.63f)return new(1,0,WolfAttack,false);
        if(p<.70f)return new(1,0,WolfRecover,false);
        if(p<.98f)return new(1-Smooth(.70f,.98f,p),0,
            ((int)((p-.70f)/.07f))%2==0?WolfRun1:WolfRun2,true);
        return new(0,0,WolfIdle,false);
    }

    // The approved A wolf is deliberately only 69px tall in the reference arena
    // (155px tactical projection width). Keep that painted ratio, not the old
    // broad selection rectangle's nominal height. Scale every pose uniformly.
    internal static Rect2 WolfDestination(Vector2 foot,float projectedWidth)
    {
        float unit=projectedWidth/155.13435f;
        return new(foot-new Vector2(96,132)*unit,new Vector2(192,144)*unit);
    }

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
        var bite=TacticalCombatEventDto.Skill(Guid.NewGuid(),"Loup","skill.wolf.bite","Morsure",Guid.NewGuid(),[]);
        var f=BattleMotionTiming.For(bite,false);var old=BattleMotionTiming.Present(bite,0,false);
        float contact=BattleCharsets.Progress(old.Contact,old.Contact,old.Motion);
        var peak1=WolfAt(.24f);var peak2=WolfAt(.455f);var landing=WolfAt(contact);
        if(Math.Abs(contact-.54f)>.001f||WolfAt(0).Lift!=0||peak1.Lift<40||peak2.Lift<58||
            WolfAt(.32f).Lift!=0||landing.Lift!=0||landing.GroundFraction!=1||landing.Pose!=WolfAttack||
            !WolfAt(.84f).Returning||WolfAt(1).GroundFraction!=0||WolfAt(1).Returning)
            throw new Exception("Le loup doit effectuer deux bonds et toucher uniquement au contact historique.");
        if(f!=new BattleMotionTiming.Timing(.96f,.518f)||!WolfStrike(bite)||
            Math.Abs(old.Contact-.518f*BattleMotionTiming.MotionScale)>.0001f||
            Math.Abs(old.Motion-.96f*BattleMotionTiming.MotionScale)>.0001f)
            throw new Exception("Le rendu ne doit pas changer la cadence de Morsure.");
        var point=new Vector2(300,420);
        if(WolfDestination(point,155.13435f).Position+new Vector2(96,132)!=point)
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
