using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Runs;

public partial class SideBattle
{
    private Guid? pendingProfile;
    private bool fromProfile;
    private bool ProfileOpen => panel=="analysis";
    private TacticalCombatantRuntimeDto[] EnemiesInPlay() =>
        roster.Where(u=>u.Combatant.Side=="Enemy" && u.Combatant.CurrentVitality>0).ToArray();
    private bool Readable(TacticalCombatantRuntimeDto unit) =>
        unit.Combatant.SourceDefinitionKey!=Run.HallExitGuardEnemyKey &&
        (unit.CanInspect || stage==BattleStage.Training && unit.Combatant.EnemyTalents!=null);

    private void Profile(Guid? id=null,int step=0)
    {
        if(phase!="ready" || TutorialAction!=null || busy || Ended)return;
        var list=EnemiesInPlay();
        if(list.Length==0)return;
        int first=Math.Max(0,Array.FindIndex(list,u=>u.Combatant.Id==id));
        inspecting=list[(first+step+list.Length)%list.Length].Combatant.Id;
        Browse("analysis");
    }

    private bool HasAtlas => roster.Any(u=>u.Combatant.Id==inspecting && Readable(u) && u.Combatant.EnemyTalents?.Talents.Count>0);
    private void ProfileControls()
    {
        Btn("Échap    Retour au combat",()=>Browse(""),46,867,335,command:true);
        if(EnemiesInPlay().Length>1)
        {
            Btn("←  Précédent",()=>Profile(inspecting,-1),587,867,216,command:true);
            Btn("Suivant  →",()=>Profile(inspecting,1),826,867,216,command:true);
        }
        if(HasAtlas)Btn("Voir les talents    ↵",OpenEnemyAtlas,1160,867,430,command:true);
    }

    private bool ProfileInput(InputEvent e)
    {
        if(phase!="ready" || TutorialAction!=null)return false;
        if(!ProfileOpen)
        {
            if(panel is not ("" or "inspect") || e is not InputEventKey{Pressed:true,Echo:false,Keycode:Key.I})return false;
            Profile(panel=="inspect"?inspecting:UnitAt(GetLocalMousePosition()));
            return true;
        }
        if(e is InputEventKey{Pressed:true,Echo:false} k)
        {
            switch(k.Keycode)
            {
                case Key.Escape: case Key.I: Browse("");break;
                case Key.Left: Profile(inspecting,-1);break;
                case Key.Right: Profile(inspecting,1);break;
                case Key.Enter: case Key.KpEnter: if(HasAtlas)OpenEnemyAtlas();break;
            }
        }
        if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Right})Browse("");
        return true;
    }

    private void DrawProfile()
    {
        var u=roster.Single(v=>v.Combatant.Id==inspecting);
        var c=u.Combatant;
        bool known=Readable(u);
        Wash(0);
        LabelAt("A N A L Y S E     /     "+roomName,64,68,19,gold,870);
        LabelAt(!known?"Informations inconnues":u.CanInspect?"Espèce connue":"Entraînement",1020,68,21,Jade,575,true);
        Rule(50,96,1572);
        var center=new Vector2(380,437);
        foreach(float radius in new[]{255,267,302}) DrawArc(center,radius,0,Mathf.Tau,128,new Color(gold,.34f),1,true);
        for(int i=0;i<16;i++)
        {
            var p=center+Vector2.FromAngle(i*Mathf.Tau/16)*267;
            DrawCircle(p,i%4==0?4:2,gold);
        }
        Portrait(inspecting,new Rect2(93,169,574,517),full:true);
        LabelAt(c.DisplayName,34,762,48,RarityInk(c.Rarity),692,true,true);
        LabelAt(known?$"Niveau {u.Level??1}    ·    {BattleDossierPanel.ElementLabel(c.NaturalEmotionalRegister)}": "Espèce inconnue",50,805,21,gold,660,true);
        Rule(60,843,1552);
        LabelAt("Profil de combat",777,184,49,ink,570,false,true);
        if(!known)
        {
            LabelAt("Affinités et talents inconnus",779,330,31,muted);
            DrawWrapped(c.SourceDefinitionKey==Run.HallExitGuardEnemyKey?"Les informations de cet adversaire sont dissimulées.":
                "Utilisez l’Art Analyse de Satyr pour consigner cette espèce dans le Tome.",780,392,730,24,36,ink);
            return;
        }
        LabelAt($"GARDE   {c.Guard}",1372,176,18,gold,220,true);
        void Meter(float x,string label,int current,int max,Color tint)
        {
            LabelAt($"{label}     {current} / {max}",x,249,23,tint);
            DrawRect(new Rect2(x,268,365,5),new Color("ffffff30"));
            DrawRect(new Rect2(x,268,365*current/(float)Math.Max(1,max),5),tint);
        }
        Meter(780,"PV",c.CurrentVitality,c.MaxVitality,Jade);
        Meter(1212,"PM",c.Mana,c.MaxMana,Azure);
        int n=0;
        foreach(var (label,v) in new[]{("Attaque",c.AttackPower),("Défense",c.Defense),("Vitesse",c.Speed),
            ("Att. magique",c.MagicAttack),("Déf. magique",c.MagicDefense),("Focus",c.Focus)})
        {
            float x=780+n%3*277,y=333+n/3*53;
            LabelAt(label,x,y,20,muted);LabelAt(v.ToString(),x+166,y,22,ink,75,true);
            DrawLine(new(x,y+13),new(x+239,y+13),new Color(gold,.24f));n++;
        }
        LabelAt("AFFINITÉS DÉFENSIVES",780,457,17,gold);
        var traits=c.IncomingAffinities.Where(a=>a.Outcome!="Neutral").Select(a=>
            BattleDossierPanel.ElementLabel(a.IncomingRegister)+"  "+(a.Outcome switch {
                "Weak"=>$"Faiblesse ×{a.EffectiveMultiplier:0.##}",
                "Resistant"=>$"Résistance ×{a.EffectiveMultiplier:0.##}",_=>a.Outcome})).ToArray();
        DrawWrapped(traits.Length==0?"Aucune faiblesse ni résistance signalée.":string.Join("    ·    ",traits),780,498,812,20,25,ink);
        Rule(765,598,840);
        var innate=c.EnemyTalents?.Talents.FirstOrDefault(t=>t.Kind.Equals("innate",StringComparison.OrdinalIgnoreCase));
        LabelAt("TALENT INNÉ",780,638,17,gold);
        LabelAt(innate?.Name??"Aucun talent inné connu",778,690,39,ink,814,false,true);
        if(innate!=null)
        {
            var action=c.Skills.FirstOrDefault(skill=>skill.DisplayName==innate.Name);
            int y=725;
            if(action!=null)
            {
                LabelAt(string.Join("   ·   ",SkillCardMagnitude.Lines(action.Magnitude)),780,y,17,gold,822);
                y+=30;
            }
            DrawMultilineString(ThemeDB.FallbackFont,new(780,y),BattleSkillDescriptions.WithoutBasePower(innate.Detail,action?.Magnitude?.BasePower),
                HorizontalAlignment.Left,822,20,3,ink);
        }
    }
}
