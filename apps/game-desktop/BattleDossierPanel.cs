using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Unit=Leds.GameEngine.Application.Combats.Dtos.TacticalCombatantRuntimeDto;

// Native port of EnemyBattleDossier.vue at 85f0aa289. The standard sidebar and
// tutorial share the same controls, information gates, and scrollable sections.
internal partial class BattleDossierPanel:Control
{
    internal sealed record Lesson(string Key,string Explanation,PanelContainer Target,StyleBoxFlat Normal,Button? Trigger=null);
    internal List<Lesson> Lessons {get;}=[];
    internal Guid FighterId {get;private set;}
    internal Button? TalentsButton {get;private set;}
    internal Button CloseButton {get;private set;}=null!;
    private ScrollContainer scroll=null!;
    private VBoxContainer contents=null!;
    private Lesson? highlighted;
    private StyleBoxFlat? highlightStyle;
    private static readonly Color Ink=new("f1e7de"),Dust=new("ddc6ae"),Gold=new("e4c185"),Edge=new("ae8852");
    internal const float Width=370,HeaderHeight=94,BodyHeight=416;
    private static StyleBoxFlat Style(Color bg,Color border,float margin=0,int radius=0)
    {
        var s=new StyleBoxFlat{BgColor=bg,BorderColor=border,ContentMarginLeft=margin,ContentMarginRight=margin,
            ContentMarginTop=margin,ContentMarginBottom=margin};
        s.SetBorderWidthAll(border.A>0?1:0);s.SetCornerRadiusAll(radius);return s;
    }
    private static Label Text(string text,int font=16,Color? color=null,bool wrap=false,Font? face=null)
    {
        var label=new Label{Text=text,MouseFilter=MouseFilterEnum.Ignore,SizeFlagsHorizontal=SizeFlags.ExpandFill,
            AutowrapMode=wrap?TextServer.AutowrapMode.WordSmart:TextServer.AutowrapMode.Off};
        label.AddThemeFontSizeOverride("font_size",font);label.AddThemeColorOverride("font_color",color??Ink);
        if(face!=null)label.AddThemeFontOverride("font",face);
        return label;
    }
    private static Button Button(string text,Action action,bool close=false)
    {
        var button=new Button{Text=text,MouseDefaultCursorShape=CursorShape.PointingHand};
        button.AddThemeFontSizeOverride("font_size",16);button.AddThemeColorOverride("font_color",new Color("fae2ad"));
        foreach(var state in new[]{"normal","hover","pressed","focus","disabled"})
            button.AddThemeStyleboxOverride(state,Style(new Color(state=="normal"?(close?"142a21":"30223b"):"49324c"),new Color("887449"),4,5));
        button.Pressed+=action;
        return button;
    }
    private PanelContainer Field(Container parent,string key,string title,string value,string explanation,bool vitality=false)
    {
        var style=Style(vitality?new Color("22192c"):Colors.Transparent,vitality?new Color("a88a5f80"):Colors.Transparent,5,vitality?4:0);
        if(!vitality){style.BorderColor=new Color("93774e42");style.BorderWidthBottom=1;}
        var p=new PanelContainer{CustomMinimumSize=new(0,29),SizeFlagsHorizontal=SizeFlags.ExpandFill};
        p.AddThemeStyleboxOverride("panel",style);parent.AddChild(p);
        var h=new HBoxContainer();h.AddThemeConstantOverride("separation",4);p.AddChild(h);
        h.AddChild(Text(title,15,Dust));
        var v=Text(value,16,vitality?new Color("c3e6df"):Ink);v.SizeFlagsHorizontal=SizeFlags.ShrinkEnd;h.AddChild(v);
        Lessons.Add(new(key,value=="???"?"Cette information reste inconnue.":explanation,p,style));return p;
    }
    private PanelContainer Line(Container parent,string key,string message,string explanation,Color? color=null,Color? bg=null)
    {
        var style=Style(bg??Colors.Transparent,Colors.Transparent,4,0);
        var row=new PanelContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};
        row.AddThemeStyleboxOverride("panel",style);parent.AddChild(row);
        row.AddChild(Text(message,15,color,wrap:true));Lessons.Add(new(key,explanation,row,style));return row;
    }
    private void Section(string title)
    {
        var separator=new HSeparator();separator.AddThemeStyleboxOverride("separator",Style(Colors.Transparent,new Color("93774e72")));
        contents.AddChild(separator);contents.AddChild(Text(title.ToUpperInvariant(),14,Dust));
    }
    private static string Number(decimal value)=>value.ToString("0.##",System.Globalization.CultureInfo.GetCultureInfo("fr-FR"));
    internal static string Register(string r)=>r.ToLowerInvariant() switch
    {"neutral"=>"Neutre","fire"=>"Feu","water"=>"Eau","ice"=>"Glace","lightning"=>"Foudre","earth"=>"Terre",
        "wind"=>"Vent","light"=>"Lumière","darkness"=>"Ténèbres",_=>"Neutre"};
    internal static string ElementLabel(string r)=>(r.ToLowerInvariant() switch
    {"fire"=>"▲","water"=>"◉","ice"=>"❄","lightning"=>"ϟ","earth"=>"◆","wind"=>"≈","light"=>"✦","darkness"=>"●",_=>"·"})+" "+Register(r);
    internal static Color RegisterColor(string r)=>new(r.ToLowerInvariant() switch
    {"fire"=>"ffad85","water"=>"77bdff","ice"=>"b0edff","lightning"=>"f6cf79","earth"=>"d2aa78",
        "wind"=>"a4e7b5","light"=>"fff0b8","darkness"=>"c8a9f3",_=>"d4d2e8"});


    internal void Build(Unit u,Texture2D face,Font serif,Color rarity,bool known,bool obscured,
        IReadOnlyDictionary<string,string>? descriptions,Action close,Action talents)
    {
        Name="EnemyBattleDossier";FighterId=u.Combatant.Id;
        var c=u.Combatant;bool ally=c.Side=="Player";float bodyHeight=ally?130:BodyHeight;
        Size=new(Width,HeaderHeight+bodyHeight);MouseFilter=MouseFilterEnum.Stop;ZIndex=60;
        var shell=new Panel{Size=Size,MouseFilter=MouseFilterEnum.Ignore};
        var shellStyle=Style(new Color("171224"),Edge,0,8);shellStyle.ShadowSize=12;shellStyle.ShadowColor=new Color("051014ad");
        shell.AddThemeStyleboxOverride("panel",shellStyle);AddChild(shell);

        var header=new PanelContainer{Position=new(1,1),Size=new(Width-2,HeaderHeight-1)};
        var headStyle=Style(new Color("231b30"),Colors.Transparent,11,7);headStyle.BorderColor=Edge;headStyle.BorderWidthBottom=2;
        header.AddThemeStyleboxOverride("panel",headStyle);AddChild(header);
        var headerBox=new VBoxContainer();headerBox.AddThemeConstantOverride("separation",4);header.AddChild(headerBox);
        var identity=new HBoxContainer();identity.AddThemeConstantOverride("separation",9);headerBox.AddChild(identity);
        var picture=new TextureRect{Texture=face,CustomMinimumSize=new(47,47),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered,MouseFilter=MouseFilterEnum.Ignore};identity.AddChild(picture);
        var labels=new VBoxContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill,Alignment=BoxContainer.AlignmentMode.Center};identity.AddChild(labels);
        labels.AddChild(Text(c.DisplayName,23,rarity,false,serif));
        var metadata=new HBoxContainer();headerBox.AddChild(metadata);
        const string rarityExplanation="La couleur du nom indique la rareté. La rareté renforce les caractéristiques de base indépendamment du niveau.";
        string identityText=c.Rarity?.Equals("Common",StringComparison.OrdinalIgnoreCase)==true
            ? "Le nom du loup est de couleur commune : il ne reçoit aucun bonus de rareté. Une rareté supérieure renforce ses caractéristiques de base."
            : rarityExplanation;
        Lessons.Add(new("identity",identityText,header,headStyle));
        if(u.Level is int level)
        {
            var badgeStyle=Style(Colors.Transparent,new Color("a68e62"),3,3);
            var badge=new PanelContainer();badge.AddThemeStyleboxOverride("panel",badgeStyle);
            badge.AddChild(Text($"Niveau {level}",13,new Color("fff1cd")));metadata.AddChild(badge);
            Lessons.Add(new("level",level==1?"Niveau 1 : le loup ne possède que son talent inné. Un ennemi gagne des niveaux en acquérant des talents, indépendamment de sa rareté.":$"Niveau {level} : le niveau reflète les talents acquis, indépendamment de la rareté.",badge,badgeStyle));
        }
        if(c.Status=="Defeated")metadata.AddChild(Text("K.O.",13,Gold));
        CloseButton=Button("×",close,true);CloseButton.Position=new(Width-45,10);CloseButton.Size=new(32,32);AddChild(CloseButton);
        scroll=new ScrollContainer{Position=new(11,HeaderHeight+7),Size=new(Width-22,bodyHeight-14),
            HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled};
        AddChild(scroll);
        contents=new VBoxContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};
        contents.AddThemeConstantOverride("separation",6);scroll.AddChild(contents);
        var bar=scroll.GetVScrollBar();
        bar.AddThemeStyleboxOverride("scroll",Style(new Color("21192c"),Colors.Transparent,0,3));
        bar.AddThemeStyleboxOverride("grabber",Style(new Color("866638"),Colors.Transparent,0,3));

        Field(contents,"vitality","Vitalité",obscured?"???":$"{c.CurrentVitality} / {c.MaxVitality}",$"Il reste {c.CurrentVitality} PV sur {c.MaxVitality} au combattant. Les dégâts diminuent cette réserve ; à zéro, il est K.O. Les soins ne dépassent jamais son maximum.",true);
        var resources=new GridContainer{Columns=2};resources.AddThemeConstantOverride("h_separation",8);contents.AddChild(resources);
        Field(resources,"guard","Garde",obscured?"???":c.Guard.ToString(),c.Guard==0?"Le loup n’a plus de garde : ses prochains dégâts reçus atteindront ses PV. La garde avait absorbé les premiers coups.":$"Ses {c.Guard} points de garde absorbent les dégâts avant ses PV. Une fois la garde épuisée, les dégâts restants touchent sa vie.");
        Field(resources,"mana","Mana",obscured?"???":$"{c.Mana} / {c.MaxMana}",$"Il dispose de {c.Mana} mana sur {c.MaxMana}. Les techniques peuvent en consommer. Au début de son tour, il récupère 4 % du maximum (au moins 1).");
        Field(resources,"charge","Charge",obscured?"???":Number(c.Charge),$"Charge actuelle : {Number(c.Charge)}. Les actions qui retirent ou rendent des PV, ainsi que les pertes de PV subies, font monter la charge. Certaines techniques en consomment.");
        if(ally)return;
        if(!known&&!obscured){Line(contents,"unknown","Une analyse est nécessaire pour en apprendre davantage.","");return;}
        if(!obscured&&c.EnemyTalents is {} tree)
        {
            Section("Talents actifs");
            Line(contents,"branch",tree.BranchName is {} branch?$"Branche : {branch} · {tree.BranchRank}/{tree.BranchSize} talents":"Aucune branche active",
                tree.BranchName==null?"Le loup n’a aucune branche active : seul son talent inné est disponible. D’autres ennemis peuvent acquérir des talents de branche qui modifient leurs capacités.":$"La branche {tree.BranchName} contient {tree.BranchRank} talents acquis sur {tree.BranchSize}. Ils modifient les capacités du combattant.");
            Line(contents,"bonus",$"Talents : +{u.TalentStatBonusPercent} % aux caractéristiques de base",
                $"Bonus actuel : +{u.TalentStatBonusPercent} %. Chaque talent non inné acquis ajoute {Leds.GameEngine.Domain.Combats.CombatTalentProgression.StatPercentPerPoint} % aux caractéristiques de base. Le talent inné ne coûte aucun point.");
            if(tree.Talents.Count>0)
            {
                var style=Style(Colors.Transparent,Colors.Transparent,3);
                var p=new PanelContainer();p.AddThemeStyleboxOverride("panel",style);contents.AddChild(p);
                TalentsButton=Button("✦  Voir les talents",talents);
                TalentsButton.SizeFlagsHorizontal=SizeFlags.ShrinkBegin;p.AddChild(TalentsButton);
                Lessons.Add(new("talents","Clique sur Voir les talents. L’Atlas des Veilles permet de consulter les talents actifs, leur effet et leur progression.",p,style,TalentsButton));
            }
        }
        Section("Profil");
        if(!obscured)
        {
            Line(contents,"register","Élément naturel : "+ElementLabel(c.NaturalEmotionalRegister),
                "L’élément naturel décrit la créature. Ses faiblesses et résistances lui sont propres. Une attaque normale est toujours neutre.");

        }
        var stats=new GridContainer{Columns=2};stats.AddThemeConstantOverride("h_separation",8);contents.AddChild(stats);
        foreach(var (key,title,value,explanation) in new (string,string,int,string)[]{
            ("attack","Attaque",c.AttackPower,$"Attaque : {c.AttackPower}. Elle détermine la puissance des attaques physiques, y compris les attaques de base physiques."),
            ("defense","Défense",c.Defense,$"Défense : {c.Defense}. Elle réduit les dégâts physiques reçus, y compris ceux d’une attaque de base physique."),
            ("magic-attack","Att. magique",c.MagicAttack,$"Attaque magique : {c.MagicAttack}. Elle amplifie les dégâts magiques, notamment ceux de Perce-nuit et des attaques de base magiques."),
            ("magic-defense","Déf. magique",c.MagicDefense,$"Défense magique : {c.MagicDefense}. Elle réduit les dégâts magiques reçus, y compris ceux d’une attaque de base magique."),
            ("speed","Vitesse",c.Speed,$"Vitesse : {c.Speed}. Au début de chaque tour complet, l’ordre d’initiative est recalculé : en règle générale, les plus rapides jouent en premier."),
            ("focus","Focus",c.Focus,$"Focus : {c.Focus}. Chaque point donne {Leds.GameEngine.Domain.Combats.Typing.CriticalHitCalibration.CritChancePerFocus*100:0} % de chance de critique, jusqu’à {Leds.GameEngine.Domain.Combats.Typing.CriticalHitCalibration.MaxCritChance*100:0} %. Une attaque de base peut aussi être critique. Les soins et les effets périodiques peuvent également être critiques.")})
            Field(stats,key,title,obscured?"???":value.ToString(),explanation);
        if(obscured)Field(stats,"evasion","Esquive","???","");
        Section("Affinités défensives");
        if(obscured){Line(contents,"affinities","???","");Section("Talents · actions");Line(contents,"skills","???","");return;}
        var affinities=c.IncomingAffinities.Where(a=>a.Outcome!="Neutral").ToArray();
        Line(contents,"affinities",affinities.Length==0?"Aucune faiblesse ni résistance signalée.":"Faiblesse ×1,5  ·  Résistance ×0,75",
            "Une faiblesse augmente les dégâts élémentaires de 50 %. Une résistance les réduit de 25 %. Les autres éléments sont neutres. Les attaques normales n’ont pas d’affinité.");
        foreach(var a in affinities)
        {
            string outcome=a.Outcome switch {"Weak"=>"Faiblesse","Resistant"=>"Résistance",_=>a.Outcome};
            var color=new Color(a.Outcome=="Weak"?"ffb0a1":a.Outcome=="Resistant"?"a7dbe6":"e6d2ee");
            Line(contents,"affinity-"+a.IncomingRegister,$"{ElementLabel(a.IncomingRegister)} · {outcome}"+(a.Outcome=="Immune"?"":$" · ×{a.EffectiveMultiplier:0.##}"),
                $"{ElementLabel(a.IncomingRegister)} : {outcome}. Le multiplicateur indique l’efficacité de cet élément sur le combattant et peut modifier les dégâts de ses techniques.",color);
        }
        Section("Talents · actions");
        if(c.Skills.Count==0)Line(contents,"skills","Aucun talent actif renseigné.","Les talents actifs sont les actions acquises du combattant.");
        foreach(var skill in c.Skills)
        {
            string category=skill.Category=="Magic"?"Magie":"Physique";
            string target=skill.TargetingType switch {"Self"=>"Sur lui-même","SingleEnemy"=>"Un adversaire","SingleAlly"=>"Un allié","AllEnemies"=>"Tous ses adversaires","AllAllies"=>"Tous ses alliés",_=>skill.TargetingType};
            var style=Style(new Color("332742"),Colors.Transparent,7);
            style.BorderColor=RegisterColor(skill.EmotionalRegister);style.BorderWidthLeft=2;
            var p=new PanelContainer();p.AddThemeStyleboxOverride("panel",style);contents.AddChild(p);
            var col=new VBoxContainer();col.AddThemeConstantOverride("separation",2);p.AddChild(col);
            col.AddChild(Text(skill.DisplayName+(skill.IsUltimate?"  ·  Ultime":""),17,RegisterColor(skill.EmotionalRegister)));
            col.AddChild(Text($"{category} · {ElementLabel(skill.EmotionalRegister)} · {target}"+(skill.ManaCost>0?$" · {skill.EffectiveManaCost??skill.ManaCost} mana":"")+(skill.ChargeCost>0?$" · {skill.ChargeCost} charge":""),14,Dust,true));
            var magnitude=SkillCardMagnitude.Lines(skill.Magnitude);
            foreach(var value in magnitude)col.AddChild(Text(value,14,Ink,true));
            if(descriptions?.GetValueOrDefault(skill.Key) is string description)
                col.AddChild(Text(BattleSkillDescriptions.WithoutBasePower(description,skill.Magnitude?.BasePower),14,Dust,true));
            string mana=skill.ManaCost==0?"aucun mana":$"{skill.EffectiveManaCost??skill.ManaCost} mana";
            string charge=skill.ChargeCost==0?"aucune charge":$"{skill.ChargeCost} charge";

            string guidance=$"{skill.DisplayName} : {category.ToLowerInvariant()}, {ElementLabel(skill.EmotionalRegister).ToLowerInvariant()}, {target.ToLowerInvariant()}. Coût : {mana}, {charge}.";
            Lessons.Add(new("skill-"+skill.Key,guidance,p,style));
        }
    }

    internal void SetLesson(int index,bool guided)
    {
        if(highlighted!=null)highlighted.Target.AddThemeStyleboxOverride("panel",highlighted.Normal);
        highlighted=null;highlightStyle=null;CloseButton.Disabled=guided;
        if(TalentsButton!=null)TalentsButton.Disabled=guided&&(index<0||index>=Lessons.Count||Lessons[index].Trigger!=TalentsButton);
        if(index<0||index>=Lessons.Count)return;
        highlighted=Lessons[index];highlightStyle=(StyleBoxFlat)highlighted.Normal.Duplicate();
        highlightStyle.BgColor=new Color("493747");highlightStyle.BorderColor=Gold;highlightStyle.SetBorderWidthAll(2);
        highlighted.Target.AddThemeStyleboxOverride("panel",highlightStyle);
        var target=highlighted.Target;
        if(scroll.IsAncestorOf(target))Callable.From(()=>{if(IsInstanceValid(scroll)&&IsInstanceValid(target)&&IsInsideTree()&&!IsQueuedForDeletion())scroll.EnsureControlVisible(target);}).CallDeferred();
    }

    internal void Pulse(float clock,bool reduced)
    {
        if(highlightStyle!=null)highlightStyle.BorderColor=new Color(Gold,BattleTargetHalo.Pulse(clock,reduced));
    }
}
