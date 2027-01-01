using Godot;
using Leds.GameEngine.Application.Combats.Dtos;

public partial class SideBattle
{
    private BattleDossierPanel? dossier;
    private int atlasSelected=-1;
    private Button? atlasCore,atlasBack,atlasNext;
    private int atlasLesson;
    private const int AtlasLastLesson=3;
    private readonly Dictionary<int,Button> atlasNodes=[];
    private bool AtlasOpen=>panel=="enemy-atlas";
    private bool DossierOpen=>panel=="inspect"||AtlasOpen;
    private BattleDossierPanel.Lesson? CurrentLesson=>dossier!=null&&profileLesson>=0&&profileLesson<dossier.Lessons.Count?dossier.Lessons[profileLesson]:null;
    private int DossierLessonCount=>dossier?.Lessons.Count??0;

    private bool DossierControls()
    {
        if(!DossierOpen)
        {
            if(dossier!=null){dossier.Hide();dossier.QueueFree();dossier=null;}
            if(ProfileOpen){ProfileControls();return true;}
            return false;
        }
        if(AtlasOpen && fromProfile){AtlasControls();return true;}
        var u=roster.Single(a=>a.Combatant.Id==inspecting);
        if(dossier==null||dossier.FighterId!=inspecting)
        {
            if(dossier!=null){dossier.Hide();dossier.QueueFree();}
            var seat=seats.Single(s=>s.Id==inspecting);
            dossier=new BattleDossierPanel();
            bool ally=seat.Ally;
            bool obscured=u.Combatant.SourceDefinitionKey==Leds.GameEngine.Domain.Runs.Run.HallExitGuardEnemyKey;
            bool known=ally||u.CanInspect||stage==BattleStage.Training&&u.Combatant.EnemyTalents!=null;
            dossier.Build(u,Tex(PortraitPath(seat,false)),serif,RarityInk(u.Combatant.Rarity),known,obscured,
                view.SkillDescriptions,()=>{if(profileLesson<0)Browse("");},OpenEnemyAtlas);
            var figure=frames[seat.Id].Bounds;
            float w=BattleDossierPanel.Width;
            float right=figure.End.X+14;
            float x=right+w<=Canvas.X-16?right:figure.Position.X-w-14;
            dossier.Position=new(Mathf.Clamp(x,16,Canvas.X-w-16),156);
            HorizonLayer().AddChild(dossier);
        }
        dossier.Visible=!AtlasOpen;
        if(AtlasOpen){AtlasControls();return true;}
        dossier.SetLesson(profileLesson,profileLesson>=0);
        // The reference sidebar is non-modal. In ordinary combat, keep the action dock.
        // During the tutorial the tutorial controller still owns the only advance action.
        return false;
    }

    private EnemyTalentTreeDto? InspectedTree=>roster.FirstOrDefault(u=>u.Combatant.Id==inspecting)?.Combatant.EnemyTalents;
    private void OpenEnemyAtlas()
    {
        if(!HasAtlas || (!ProfileOpen && dossier==null))return;
        if(profileLesson>=0&&CurrentLesson?.Key!="talents")return;
        if(AtlasPoints().FirstOrDefault(p=>p.Entry!=null) is not {} first)return;
        fromProfile=ProfileOpen;
        atlasSelected=profileLesson>=0?-1:first.Rank;
        atlasLesson=0;panel="enemy-atlas";autoWait=3.0f;Controls();
    }

    private void CloseEnemyAtlas()
    {
        if(profileLesson>=0)
        {
            if(atlasSelected<0||atlasLesson<AtlasLastLesson)return;
            profileLesson++;autoWait=LessonReadTime(CurrentLesson?.Explanation);
        }
        atlasSelected=-1;atlasLesson=0;panel=fromProfile?"analysis":"inspect";fromProfile=false;Controls();
    }

    private sealed record AtlasPoint(int Rank,float Radius,Vector2 Pos,EnemyTalentDto? Entry);
    private static readonly Vector2 AtlasCenter=new(390,482);
    private AtlasPoint[] AtlasPoints()
    {
        var tree=InspectedTree;
        if(tree==null)return [];
        var innate=tree.Talents.FirstOrDefault(t=>t.Kind.Equals("innate",StringComparison.OrdinalIgnoreCase));
        var branch=tree.Talents.Where(t=>t.Kind.Equals("branch",StringComparison.OrdinalIgnoreCase)||t.Kind.Equals("talent",StringComparison.OrdinalIgnoreCase)).ToArray();
        var final=tree.Talents.FirstOrDefault(t=>t.Kind.Equals("final",StringComparison.OrdinalIgnoreCase));
        var points=new List<AtlasPoint>();
        if(innate!=null)points.Add(new(0,0,profileLesson>=0?AtlasCenter:AtlasCenter+new Vector2(120,-188),innate));
        int classic=Math.Max(tree.BranchSize,branch.Length),count=classic+(final==null?0:1);
        for(int i=0;i<count;i++)
        {
            float radius=287,angle=-.68f+i*1.98f/Math.Max(1,count-1);
            points.Add(new(i+1,radius,AtlasCenter+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius,
                i==classic?final:branch.ElementAtOrDefault(i)));
        }
        return points.ToArray();
    }
    private void SelectAtlas(int rank)
    {
        if(profileLesson>=0&&atlasSelected>=0)return;
        atlasSelected=rank;
        if(profileLesson>=0)atlasLesson=1;
        autoWait=LessonReadTime(AtlasExplanation());Controls();
    }

    private string AtlasExplanation()=>atlasLesson switch
    {
        0=>"Le portrait central représente le talent inné : clique dessus pour le découvrir.",
        1=>"Un talent inné est acquis dès le niveau 1, sans dépenser de point. Il définit une capacité de départ et ne donne pas de bonus de caractéristiques.",
        2=>"Morsure est le talent inné du loup. Cette technique physique vise un seul adversaire au corps à corps, sans dépenser de mana ni de charge.",
        3=>$"Les ennemis qui possèdent une branche débloquent des anneaux de talents. Chaque talent non inné acquis ajoute {Leds.GameEngine.Domain.Combats.CombatTalentProgression.StatPercentPerPoint} % aux caractéristiques de base. Un talent final peut couronner une branche complète. Le loup n’a aucune branche active.",
        _=>""
    };

    private void AdvanceAtlasLesson()
    {
        if(!AtlasOpen||profileLesson<0)return;
        if(atlasSelected<0){SelectAtlas(0);return;}
        if(atlasLesson<AtlasLastLesson){atlasLesson++;autoWait=LessonReadTime(AtlasExplanation());Controls();return;}
        CloseEnemyAtlas();
    }

    private static float RowY(int index,int count)=>215+index*Math.Min(87,555f/Math.Max(1,count));
    private void AtlasControls()
    {
        atlasCore=null;atlasBack=null;atlasNext=null;atlasNodes.Clear();
        atlasBack=Btn("←  Retour à la fiche",CloseEnemyAtlas,1264,862,350,
            profileLesson>=0&&atlasLesson<AtlasLastLesson?"Lis les explications du talent avant de revenir à la fiche":null,command:true);
        if(profileLesson>=0 && atlasSelected>=0 && atlasLesson<AtlasLastLesson)
            atlasNext=Btn("Suivant   →",AdvanceAtlasLesson,1104,755,181);
        var points=AtlasPoints();
        for(int i=0;i<points.Length;i++)
        {
            var p=points[i];
            if(p.Entry==null)continue;
            int rank=p.Rank;
            float size=rank==0?92:48;
            string? why=profileLesson>=0 && (rank!=0||atlasSelected>=0)?"Suis l’explication du talent inné":null;
            var node=Btn("",()=>SelectAtlas(rank),p.Pos.X-size/2,p.Pos.Y-size/2,size,why);
            node.Size=new(size,size);node.TooltipText=p.Entry.Name;
            foreach(var state in new[]{"normal","hover","focus","pressed","disabled"})
            {
                var style=new StyleBoxFlat{BgColor=Colors.Transparent,BorderColor=state=="normal"?Colors.Transparent:new Color("efd39a")};
                style.SetCornerRadiusAll((int)size/2);style.SetBorderWidthAll(2);node.AddThemeStyleboxOverride(state,style);
            }
            atlasNodes[rank]=node;if(rank==0)atlasCore=node;
            if(profileLesson<0)
            {
                var b=Btn(p.Entry.Name,()=>SelectAtlas(rank),795,RowY(i,points.Length),313,command:true);
                if(rank==atlasSelected)b.AddThemeColorOverride("font_color",gold);
            }
        }
    }

    private bool EnemyAtlasInput(InputEvent e)
    {
        if(!AtlasOpen)return false;
        if(e is InputEventKey{Pressed:true,Echo:false} k)
        {
            if(profileLesson>=0)
            {
                if(k.Keycode is Key.Enter or Key.Space or Key.KpEnter)AdvanceAtlasLesson();
                else if(k.Keycode==Key.Escape&&atlasLesson>=AtlasLastLesson)CloseEnemyAtlas();
            }
            else if(k.Keycode==Key.Escape)CloseEnemyAtlas();
            else if(k.Keycode is Key.Up or Key.Down or Key.Left or Key.Right)
            {
                var ranks=AtlasPoints().Where(p=>p.Entry!=null).Select(p=>p.Rank).ToArray();
                int step=k.Keycode is Key.Up or Key.Left?-1:1;
                if(ranks.Length>0)SelectAtlas(ranks[(Array.IndexOf(ranks,atlasSelected)+step+ranks.Length)%ranks.Length]);
            }
            GetViewport().SetInputAsHandled();
        }
        if(profileLesson<0 && e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Right})CloseEnemyAtlas();
        return true;
    }

    private void DrawEnemyAtlas()
    {
        var tree=InspectedTree!;
        var u=roster.Single(x=>x.Combatant.Id==inspecting);
        Wash(0);
        LabelAt("ATLAS DES VEILLES    /    TALENTS ENNEMIS",60,58,18,gold);
        LabelAt(u.Combatant.DisplayName,58,127,53,ink,942,false,true);
        LabelAt(tree.BranchName??"Talent inné",1110,81,39,gold,493,true,true);
        var branch=tree.BranchSize>0?$"Branche {tree.BranchRank}/{tree.BranchSize}    ·    Bonus +{u.TalentStatBonusPercent} %":"Aucune branche active";
        LabelAt($"Niveau {u.Level??1}    ·    {branch}",1010,126,19,muted,610,true);
        Rule(53,163,1566);
        for(int i=0;i<110;i++)
        {
            var p=new Vector2(70+i*347%1540,180+i*227%641);
            DrawCircle(p,i%6==0?1.8f:1,new Color(gold,i%7==0?.48f:.19f));
        }
        foreach(float radius in new[]{153,170,231,283,294})
            DrawArc(AtlasCenter,radius,0,Mathf.Tau,128,new Color(gold,.28f),1,true);
        var points=AtlasPoints();
        if(profileLesson<0)
        {
            var area=new Rect2(237,334,308,298);
            if(seats.Any(s=>s.Id==inspecting&&s.Figure=="fantome-guerres"))DrawGhostAtlasFigure(area);
            else Portrait(inspecting,area,full:true);
        }
        AtlasPoint? previous=null;
        for(int i=0;i<points.Length;i++)
        {
            var p=points[i];
            bool chosen=p.Rank==atlasSelected;
            var tint=p.Entry==null?new Color("9690a1"):chosen?ink:gold;
            if(previous!=null)DrawLine(previous.Pos,p.Pos,new Color(tint,.6f),1.5f,true);
            previous=p;
            if(p.Rank==0 && profileLesson>=0)Portrait(inspecting,new Rect2(p.Pos-new Vector2(46,46),new(92,92)),true);
            else
            {
                DrawCircle(p.Pos,25,surface);
                DrawArc(p.Pos,25,0,Mathf.Tau,48,tint,1.4f,true);
                LabelAt(p.Rank==0?"✦":p.Rank.ToString(),p.Pos.X-23,p.Pos.Y+7,21,tint,46,true);
            }
            if(chosen || profileLesson>=0 && p.Rank==0)
                DrawArc(p.Pos,profileLesson>=0?52:32,0,Mathf.Tau,56,new Color(gold,BattleTargetHalo.Pulse(visualClock,reduced)),2,true);
            var y=RowY(i,points.Length);
            if(chosen)DrawRect(new(711,y-5,400,56),new Color("82522d68"));
            LabelAt(p.Rank==0?"INNÉ":p.Rank.ToString(),718,y+30,17,tint,77,true);
            if(p.Entry==null || profileLesson>=0)
                LabelAt(p.Entry?.Name??"Non acquis",795,y+31,23,tint,313,true,true);
            DrawLine(new(720,y+55),new(1111,y+55),new Color(gold,.27f));
        }
        DrawLine(new(1135,212),new(1135,792),new Color(gold,.4f));
        var selected=points.FirstOrDefault(p=>p.Rank==atlasSelected);
        if(selected?.Entry is {} talent)
        {
            LabelAt(selected.Rank==0?"TALENT INNÉ":talent.Kind.Equals("final",StringComparison.OrdinalIgnoreCase)?"TALENT FINAL":$"TALENT DE BRANCHE    /    {selected.Rank}",1172,253,17,gold);
            LabelAt(talent.Name,1170,326,39,ink,445,false,true);
            var action=u.Combatant.Skills.FirstOrDefault(skill=>skill.DisplayName==talent.Name);
            int detailY=397;
            if(action!=null)
            {
                foreach(var line in SkillCardMagnitude.Lines(action.Magnitude))
                {LabelAt(line,1172,detailY,19,gold,428);detailY+=29;}
                detailY+=10;
            }
            DrawWrapped(BattleSkillDescriptions.WithoutBasePower(talent.Detail,action?.Magnitude?.BasePower),1172,detailY,428,21,30,ink);
        }
        Rule(55,840,1562);
        LabelAt(profileLesson>=0?"Lecture guidée":"↑  ↓     Parcourir les talents acquis",64,898,20,muted);
        if(profileLesson>=0)
        {
            Box(365,696,942,130,new Color("171326f4"));
            LabelAt($"APPRENTISSAGE · LES TALENTS  {atlasLesson+1}/4",385,727,18,gold);
            DrawWrapped(AtlasExplanation(),385,755,atlasNext!=null?670:900,19,23,ink);
        }
    }

    private void DrawWrapped(string text,float x,float y,float width,int size,float spacing,Color color)
    {
        string line="";
        var font=ThemeDB.FallbackFont;
        foreach(var word in text.Split(' '))
        {
            var next=line==""?word:line+" "+word;
            if(line!=""&&font.GetStringSize(next,fontSize:size).X>width)
            {LabelAt(line,x,y,size,color,width);y+=spacing;line=word;}
            else line=next;
        }
        if(line!="")LabelAt(line,x,y,size,color,width);
    }
}
