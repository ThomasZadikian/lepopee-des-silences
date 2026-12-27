using Godot;
using Leds.GameEngine.Application.Combats.Dtos;

public partial class SideBattle
{
    private BattleDossierPanel? dossier;
    private int atlasSelected=-1;
    private bool atlasIndex;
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
            return false;
        }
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
            AddChild(dossier);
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
        if(InspectedTree?.Talents.Count is not >0||dossier==null)return;
        if(profileLesson>=0&&CurrentLesson?.Key!="talents")return;
        atlasSelected=-1;atlasLesson=0;atlasIndex=false;panel="enemy-atlas";autoWait=3.0f;Controls();
    }

    private void CloseEnemyAtlas()
    {
        if(profileLesson>=0)
        {
            if(atlasSelected<0||atlasLesson<AtlasLastLesson)return;
            profileLesson++;autoWait=LessonReadTime(CurrentLesson?.Explanation);
        }
        atlasSelected=-1;atlasLesson=0;atlasIndex=false;panel="inspect";Controls();
    }

    private sealed record AtlasPoint(int Rank,float Radius,Vector2 Pos,EnemyTalentDto? Entry);
    private static readonly Vector2 AtlasCenter=new(836,459);
    private static readonly float AtlasScale=1.77f;
    private AtlasPoint[] AtlasPoints()
    {
        var tree=InspectedTree;
        if(tree==null)return [];
        var innate=tree.Talents.FirstOrDefault(t=>t.Kind.Equals("innate",StringComparison.OrdinalIgnoreCase));
        var branch=tree.Talents.Where(t=>t.Kind.Equals("branch",StringComparison.OrdinalIgnoreCase)||t.Kind.Equals("talent",StringComparison.OrdinalIgnoreCase)).ToArray();
        var final=tree.Talents.FirstOrDefault(t=>t.Kind.Equals("final",StringComparison.OrdinalIgnoreCase));
        var points=new List<AtlasPoint>();
        if(innate!=null)points.Add(new(0,0,AtlasCenter,innate));
        int classic=Math.Max(tree.BranchSize,branch.Length),count=classic+(final==null?0:1);
        for(int i=0;i<count;i++)
        {
            float radius=(30+(i+1)*127f/Math.Max(5,count))*AtlasScale,angle=Mathf.DegToRad(-115+i*75);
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

    private void AtlasControls()
    {
        atlasCore=null;atlasBack=null;atlasNext=null;atlasNodes.Clear();
        atlasBack=Btn("←  Retour à la fiche",CloseEnemyAtlas,1380,25,263,
            profileLesson>=0&&atlasLesson<AtlasLastLesson?"Lis les explications du talent avant de revenir à la fiche":null);
        if(profileLesson>=0&&atlasSelected>=0&&atlasLesson<AtlasLastLesson)
            atlasNext=Btn("Suivant   →",AdvanceAtlasLesson,1104,755,181);
        Btn("Talents actifs",()=>{atlasIndex=!atlasIndex;Controls();},30,112,175,profileLesson>=0?"Suis l’étape guidée":null);
        foreach(var p in AtlasPoints().Where(p=>p.Entry!=null))
        {
            int rank=p.Rank;
            float size=rank==0?92:48;
            var node=Btn("",()=>SelectAtlas(rank),p.Pos.X-size/2,p.Pos.Y-size/2,size,profileLesson>=0&&(rank!=0||atlasSelected>=0)?"Suis l’explication du talent inné":null);
            node.Size=new(size,size);node.TooltipText=p.Entry!.Name;
            foreach(var state in new[]{"normal","hover","focus","pressed","disabled"})
            {
                var style=new StyleBoxFlat{BgColor=Colors.Transparent,BorderColor=state=="normal"?Colors.Transparent:new Color("efd39a")};
                style.SetCornerRadiusAll((int)size/2);style.SetBorderWidthAll(2);node.AddThemeStyleboxOverride(state,style);
            }
            atlasNodes[rank]=node;if(rank==0)atlasCore=node;
        }
        if(atlasIndex)
        {
            int i=0;foreach(var p in AtlasPoints().Where(p=>p.Entry!=null))
            {
                int rank=p.Rank;Btn(p.Entry!.Name,()=>{atlasIndex=false;SelectAtlas(rank);},49,238+55*i++,275);
            }
        }
        if(atlasSelected>=0&&profileLesson<0)Btn("×",()=>{atlasSelected=-1;Controls();},1590,242,43);
    }
    private bool EnemyAtlasInput(InputEvent e)
    {
        if(!AtlasOpen)return false;
        if(e is InputEventKey{Pressed:true,Echo:false} k)
        {
            if(profileLesson>=0)
            {
                if(k.Keycode is Key.Enter or Key.Space)AdvanceAtlasLesson();
                else if(k.Keycode==Key.Escape&&atlasLesson>=AtlasLastLesson)CloseEnemyAtlas();
                GetViewport().SetInputAsHandled();
            }
            else if(k.Keycode==Key.Escape)
            {
                if(atlasSelected>=0){atlasSelected=-1;Controls();}
                else CloseEnemyAtlas();
                GetViewport().SetInputAsHandled();
            }
        }
        return true;
    }
    private Texture2D? atlasGradient,atlasMapGradient;
    private static Texture2D AtlasGradient(bool map)
    {
        using var img=Image.CreateEmpty(256,128,false,Image.Format.Rgba8);
        var baseColor=new Color("0c151c");var forest=new Color("253833");var violet=new Color("2f2538");
        for(int y=0;y<128;y++)for(int x=0;x<256;x++)
        {
            var v=new Vector2(x/255f,y/127f);Color color;
            if(map)
            {
                float radius=Math.Clamp((v-new Vector2(.42f,.42f)).Length()*1.7f,0,1);
                color=radius<.6f?new Color("35483a").Lerp(new Color("23382e"),radius/.6f):
                    new Color("23382e").Lerp(new Color("142820"),(radius-.6f)/.4f);
                color=color.Lerp(new Color("7a9c65"),.15f*Mathf.Max(0,1-(v-new Vector2(.23f,.60f)).Length()*3));
                color=color.Lerp(new Color("aa965b"),.10f*Mathf.Max(0,1-(v-new Vector2(.78f,.47f)).Length()*3));
            }
            else
            {
                color=baseColor.Lerp(forest,.86f*Mathf.Max(0,1-(v.X*.83f+v.Y*.32f)/.65f));
                color=color.Lerp(violet,.9f*Mathf.Max(0,1-(v-new Vector2(.91f,1.10f)).Length()/.65f));
            }
            img.SetPixel(x,y,color);
        }
        return ImageTexture.CreateFromImage(img);
    }
    private void DrawEnemyAtlas()
    {
        var tree=InspectedTree!;
        var u=roster.Single(x=>x.Combatant.Id==inspecting);var c=u.Combatant;
        // The reference palette is rendered as smooth, cached gradients (not paint bands).
        atlasGradient??=AtlasGradient(false);
        DrawTextureRect(atlasGradient,new Rect2(Vector2.Zero,Canvas),false);
        LabelAt("ATLAS DES VEILLES",30,34,15,gold);
        LabelAt(c.DisplayName,30,82,46,new Color("fff0cf"),1000,false,true);
        DrawLine(new(30,99),new(1642,99),new Color("d5bd7f50"));
        LabelAt($"Niveau {u.Level??1}  ·  +{u.TalentStatBonusPercent} % aux caractéristiques de base",232,141,17,new Color("bcd3c7"));
        LabelAt(tree.BranchName is {} branch?$"{branch} · {tree.BranchRank}/{tree.BranchSize}":"Aucune branche active",1040,141,17,new Color("bcd3c7"));
        var map=new Rect2(30,177,1612,650);atlasMapGradient??=AtlasGradient(true);DrawTextureRect(atlasMapGradient,map,false);DrawRect(map,new Color("8e7b594d"),false,1,true);
        for(int i=0;i<60;i++)
        {
            var p=map.Position+new Vector2((133*i+17*i*i+32)%895/895f*map.Size.X,(37*i+9*i*i+21)%410/410f*map.Size.Y);
            DrawCircle(p,i%7==0?2.3f:1f,new Color(new Color(i%7==0?"ffe4ae":"cbd1b2"),.20f+i%5*.105f));
        }
        Vector2 Sky(float x,float y)=>map.Position+new Vector2(x/900*map.Size.X,y/414*map.Size.Y);
        foreach(var trace in new Vector2[][]{
            [Sky(75,132),Sky(160,152),Sky(217,106),Sky(271,143),Sky(305,78)],
            [Sky(577,308),Sky(630,266),Sky(701,311),Sky(794,291),Sky(835,350)],
            [Sky(647,72),Sky(685,43),Sky(773,114),Sky(843,96)]})
            DrawPolyline(trace,new Color("c7cbb02e"),1,true);
        foreach(var star in new[]{Sky(114,89),Sky(680,95),Sky(383,313),Sky(329,54),Sky(840,261),Sky(207,361)})
        {
            var color=new Color("ffe4ae80");DrawLine(star-new Vector2(6,0),star+new Vector2(6,0),color,1,true);
            DrawLine(star-new Vector2(0,6),star+new Vector2(0,6),color,1,true);
        }
        float extent=280;
        foreach(float angle in new[]{0f,Mathf.Pi/2,Mathf.Pi/4,-Mathf.Pi/4})
        {
            var vec=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*extent;
            DrawLine(AtlasCenter-vec,AtlasCenter+vec,new Color("9d81b72c"),1,true);
        }
        var points=AtlasPoints();
        foreach(var p in points.Where(p=>p.Rank>0))
        {
            var color=new Color(p.Rank==atlasSelected?"efd39a":"b0a1c875");
            // Dashed reference ring tracks; circles exist only inside this atlas UI.
            for(int i=0;i<72;i++)DrawArc(AtlasCenter,p.Radius,i*Mathf.Tau/72,(i+.32f)*Mathf.Tau/72,4,color,1.3f,true);
            if(p.Entry==null)DrawCircle(p.Pos,5,new Color("9d89b680"));
        }
        AtlasPoint? previous=null;
        foreach(var p in points.Where(p=>p.Entry!=null))
        {
            if(previous!=null)DrawLine(previous.Pos,p.Pos,new Color("f9db9978"),1.4f,true);
            previous=p;
            if(p.Rank==0)Portrait(inspecting,new Rect2(p.Pos-new Vector2(46,46),new(92,92)),atlasSelected==0||profileLesson>=0);
            else
            {
                DrawCircle(p.Pos,24,new Color("171224"));DrawArc(p.Pos,24,0,Mathf.Tau,48,new Color(p.Rank==atlasSelected?"f6d395":"bda7df"),1.5f,true);
                LabelAt(p.Entry!.Kind.Equals("final",StringComparison.OrdinalIgnoreCase)?"◆":p.Rank.ToString(),p.Pos.X-20,p.Pos.Y+6,19,gold,40,true);
            }
        }
        if(atlasIndex)
        {
            Box(30,185,313,Math.Min(620,80+55*points.Count(p=>p.Entry!=null)),new Color("20302f"));
            LabelAt("ANNEAUX CLASSIQUES",49,216,15,gold);
        }
        var active=points.FirstOrDefault(p=>p.Rank==atlasSelected&&p.Entry!=null);
        if(active!=null)
        {
            Box(1200,226,442,270,new Color("20302f"));
            LabelAt(active.Rank==0?"TALENT INNÉ":active.Entry!.Kind.Equals("final",StringComparison.OrdinalIgnoreCase)?"TALENT FINAL":$"ANNEAU {active.Rank:00}",1220,262,16,gold);
            LabelAt(active.Entry!.Name,1220,307,31,new Color("fff0cf"),400,false,true);
            DrawWrapped(active.Entry.Detail,1220,345,400,19,25,ink);
            if(active.Rank>0)LabelAt("+10 % aux caractéristiques de base.",1220,468,17,new Color("9fcead"),400);
        }
        LabelAt("Consultation · seuls les talents actifs sont détaillés.",30,863,16,new Color("c9d8cd"));
        LabelAt(profileLesson>=0&&atlasLesson<AtlasLastLesson?"Lecture guidée en cours":"Échap · Retour à la fiche",1320,863,16,new Color("c9d8cd"));
        if(profileLesson>=0)
        {
            float pulse=BattleTargetHalo.Pulse(visualClock,reduced);
            // Reinforce the exact region the current explanation refers to.
            if(atlasLesson==1)DrawArc(AtlasCenter,51,0,Mathf.Tau,72,new Color(gold,pulse),2,true);
            if(atlasLesson==2)DrawRect(new Rect2(1200,226,442,270),new Color(gold,pulse),false,2,true);
            if(atlasLesson==3)
            {
                DrawRect(new Rect2(221,112,550,43),new Color(gold,pulse),false,2,true);
                DrawRect(new Rect2(1027,112,420,43),new Color(gold,pulse),false,2,true);
            }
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
