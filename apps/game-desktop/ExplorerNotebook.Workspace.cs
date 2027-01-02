using Godot;
using static ExpeditionUi;

internal sealed partial class ExplorerNotebook
{
    readonly Control workspace=new(){Position=new(-65,-36),Size=new(1672,941)};
    readonly Control content=new(){Size=new(1672,941),MouseFilter=MouseFilterEnum.Ignore};
    void InstallWorkspace()
    {
        spread.AddChild(workspace);Indigo(workspace);workspace.AddChild(content);
        chapters.MoveToFront();close.MoveToFront();
    }
    void Navigation()
    {
        bool wide=page is 0 or 2 or 3 or TalentsPage or ArtsPage;
        workspace.Visible=wide;
        chapters.Position=new(34,wide?3:12);
        chapters.Size=new(1280,60);
        for(int i=0;i<Chapters.Length;i++)
        {
            var tab=(Button)chapters.GetChild(i);
            bool archive=page is DiscoveriesPage or CompanionsPage or TrailsPage;
            tab.Visible=i switch
            {
                QuestsPage=>readQuests!=null,TrailsPage=>readTrails?.Invoke()!=null,
                CompanionsPage=>archive,_=>true
            };
            tab.Text=i==DiscoveriesPage&&!archive?"Archives":Chapters[i];
            tab.CustomMinimumSize=new(archive?Math.Max(70,tab.Text.Length*8+23):Math.Max(83,tab.Text.Length*10+34),55);
            tab.AddThemeFontSizeOverride("font_size",archive?NativeTypography.Body:NativeTypography.Section);
            Paint(tab,page==i);
            tab.Disabled=i==ArtsPage&&!artsUnlocked();
            tab.TooltipText=tab.Disabled?NativeProfile.ArtsLockedReason:"";
        }
        Clear(content);confirming=false;
        if(!wide)return;
        L(content,"Le Tome des Silences",72,878,400,48,29,Brass);
        L(content,page switch
        {
            TalentsPage or ArtsPage=>"Q / E   Personnage       Tab   Parcourir       Entrée   Choisir       Échap   Retour",
            2=>"Q / E   Personnage       ↑ ↓   Emplacement       Entrée   Choisir       Échap   Retour",
            3=>$"{GameControls.FavoriteKey}   Favori       Tab   Parcourir       Entrée   Choisir       Échap   Retour",
            _=>"Tab   Parcourir       Entrée   Fiche du personnage       Échap   Fermer"
        },580,878,1020,48,NativeUi.ShortcutFontSize,Mute,true);
        if(page==0)PartyGallery();
        else if(page==2)GearView();
        else if(page==3)InventoryView();
        else SkillView();
    }
    void PartyGallery()
    {
        const int pitch=378;
        int start=(1672-pitch*current.Length)/2;
        for(int i=0;i<current.Length;i++)
        {
            int target=i;
            var e=current[i];int x=start+pitch*i;
            var card=B(content,"",x,165,pitch-12,654,()=>{selected=target;Turn(1);});
            card.Name="Gallery-"+e.Key;
            card.TooltipText=e.Name+" · Voir les statistiques";
            Pic(card,Portrait(e,"figure"),6,12,350,408);
            Wash(card,1,411,364,241,"151022ef");
            L(card,e.Name,10,428,346,54,38,Brass,true);
            L(card,$"{e.Vitality} / {e.Stats.MaxVitality} PV      {e.Mana} / {e.Stats.Mana} PM",6,489,354,36,21,Ivory,true);
            var xp=inventory().Experience;var state=xp.Read(e.Key);
            L(card,ExperienceInk.Balance(state.Remainder,xp.NextCost(e.Key))+" XP",10,542,346,32,20,Mute,true);
            L(card,state.Available>0?$"Talents disponibles · {state.Available}":"Voir la fiche  ›",10,586,346,43,26,Brass,true);
        }
    }

    void ChangePerson(int index)
    {
        if(page==2){SelectHero(index);return;}
        if(index==selected)return;
        selected=index;draft=null;
        RenderWearer(index);RenderSkills();
        ((Button)wearer.FindChild("Wearer-"+current[index].Key,true,false)!).GrabFocus();
    }
    void RenderWearer(int index)
    {
        var hero=current[index];
        Clear(wearer);
        var city=Pic(wearer,GD.Load<Texture2D>("res://assets/noooluth/panoramas/city.webp"),0,12,405,666,true);
        city.Modulate=new Color(.94f,.84f,.87f,.62f);
        Wash(wearer,0,12,405,666,"120d2144");
        for(int i=0;i<current.Length;i++)
        {
            int target=i;
            var b=B(wearer,"",202-current.Length*42+84*i,20,78,78,()=>ChangePerson(target));
            b.Name="Wearer-"+current[i].Key;b.TooltipText=current[i].Name;
            Pic(b,Portrait(current[i],"face"),3,3,72,72);Paint(b,i==index);
        }
        Pic(wearer,Portrait(hero,"figure"),0,95,404,445);
        Wash(wearer,0,531,405,149,"100c1de3");
        L(wearer,hero.Name,2,540,401,61,41,Brass,true);
        void Meter(int x,string name,int n,int total,string color)
        {
            L(wearer,$"{name}   {n} / {total}",x,608,175,35,20,Ivory,true);
            if(name=="PV")HealthGauge.Attach(wearer,new Rect2(x,650,175,5),n,total);
            else{Wash(wearer,x,650,175,5,"362c3f");Wash(wearer,x,650,175f*n/Math.Max(1,total),5,color);}
        }
        Meter(18,"PV",hero.Vitality,hero.Stats.MaxVitality,HealthGauge.Ink(hero.Vitality,hero.Stats.MaxVitality).ToHtml());
        Meter(212,"PM",hero.Mana,hero.Stats.Mana,"95bff2");
    }
}
