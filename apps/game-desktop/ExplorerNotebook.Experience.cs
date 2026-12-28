using Godot;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Application.Progression;
using Leds.GameEngine.Application.Runs;
using Leds.GameEngine.Application.Runs.ChangeRunTalents;

internal sealed partial class ExplorerNotebook
{
    string[]? draft;
    void RenderTalents(Entry entry)
    {
        var xp=inventory().Experience;
        var plan=xp.PlanTalents(entry.Key,draft);
        var hero=plan.Hero;
        var innate=HeroTalentTrees.For(hero.Owner)!.Innate;
        var cost=xp.NextCost(entry.Key);
        Write(details,"Talents",Vector2.Zero,new(560,26),19,Gold);
        if(draft!=null){RenderSelection(entry,plan);return;}

        var pageBody=new Control{CustomMinimumSize=new(578,523)};
        details.AddChild(pageBody);
        Label TextAt(string value,int y,int size,Color color,int x=0,int width=565,bool title=false)
        {
            var label=Write(pageBody,value,new(x,y),new(width,25),size,color);
            if(title)label.AddThemeFontOverride("font",headings);
            return label;
        }
        var name=TextAt(entry.Name,0,50,Light,title:true);
        name.AutowrapMode=TextServer.AutowrapMode.Off;
        name.TextOverrunBehavior=TextServer.OverrunBehavior.TrimEllipsis;
        TextAt($"Niveau {plan.Level}",63,22,Light);
        TextAt("Expérience",144,34,Gold,width:234,title:true);
        TextAt(ExperienceInk.Balance(hero.Remainder,cost)+" XP",155,21,Light,225,340).HorizontalAlignment=HorizontalAlignment.Right;
        var next=cost==null?"Expérience en réserve":$"Prochain point de talent dans {ExperienceInk.Number(cost.Value-hero.Remainder)} XP";
        TextAt(next,232,20,Light);
        TextAt("TALENT INNÉ",286,17,Gold);
        TextAt(innate.Name,311,33,Light,title:true);
        int mana=innate.Key switch
        {
            ManeTalents.Compassion=>ManeTalents.Skills(hero.Talents).First(s=>s.Key==innate.Key).ManaCost,
            ThomasTalents.Analyst=>ThomasTalents.Skills(hero.Talents).First(s=>s.Key==innate.Key).ManaCost,
            MinaCombatKit.StandProud=>MinaCombatKit.Skills(hero.Talents).First(s=>s.Key==innate.Key).ManaCost,
            _=>PorteurInnate.ManaCost
        };
        TextAt($"{mana} PM",322,21,Gold,430,135).HorizontalAlignment=HorizontalAlignment.Right;
        var description=innate.Description.Split(" Coût : ")[0];
        var info=TextAt(description,357,19,Light);
        if(description.Length>190)info.AddThemeFontSizeOverride("font_size",17);
        pageBody.Draw+=()=>
        {
            ExperienceInk.Ornament(pageBody,new(282,114),282,Gold);
            float ratio=cost is int n?(float)hero.Remainder/n:1;
            ExperienceInk.Thread(pageBody,new(0,207),565,ratio,ratio);
            pageBody.DrawLine(new(0,274),new(565,274),new Color(Gold,.4f));
        };
        var invest=Styled(hero.Available>0?$"Investir   ·   {Available(hero.Available)}":"Consulter les talents",new(0,481),new(565,44),20);
        invest.Name="OpenTalents";
        invest.Pressed+=()=>EditTalents(hero.Talents);
        pageBody.AddChild(invest);
    }

    static string Available(int count)=>count==1?"1 point disponible":$"{count} points disponibles";
    void EditTalents(string[]? keys)
    {
        if(closing)return;
        draft=keys;
        Render();
        details.FindChildren("*","Button",true,false).OfType<Button>().FirstOrDefault(b=>!b.Disabled)?.GrabFocus();
    }

    void RenderSelection(Entry entry,TalentPlan plan)
    {
        var hero=plan.Hero;
        var original=inventory().Experience.Read(entry.Key);
        Write(details,$"{entry.Name}   ·   {Available(hero.Available)}",Vector2.Zero,new(565,36),23,Light);
        var scroll=new ScrollContainer{CustomMinimumSize=new(580,371),FollowFocus=true,HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled};
        var list=new VBoxContainer{CustomMinimumSize=new(551,0)};
        list.AddThemeConstantOverride("separation",10);
        details.AddChild(scroll);scroll.AddChild(list);
        void Line(string text,Color color)=>Write(list,text,Vector2.Zero,new(545,27),18,color);
        Line(plan.Choices.Length==0?"Parcours complet":"Prochain choix   ·   1 point",Gold);
        foreach(var slot in plan.Choices)
        {
            var select=Styled(slot.Talent.Name,Vector2.Zero,new(545,42),21);
            select.Disabled=hero.Available==0;
            select.Name="Choose-"+slot.Talent.Key.Replace('.','-');
            select.Pressed+=()=>EditTalents([..hero.Talents,slot.Talent.Key]);
            list.AddChild(select);
            Line(slot.Talent.Description,Light);
        }
        if(plan.Learned.Length>0)Line("Talents sélectionnés",Gold);
        foreach(var talent in plan.Learned)
        {
            Line(talent.Name,Gold);Line(talent.Description,Light);
        }
        Line("La redistribution est gratuite hors combat. Seule la validation enregistre les choix.",Gold);
        var actions=new HBoxContainer();
        actions.AddThemeConstantOverride("separation",10);
        details.AddChild(actions);
        void Option(string id,string label,bool disabled,Action pressed)
        {
            var b=Styled(label,Vector2.Zero,new(180,46),18);
            b.Name=id;b.Disabled=disabled;b.Pressed+=pressed;actions.AddChild(b);
        }
        Option("ResetTalents","Redistribuer",hero.Talents.Length==0,()=>EditTalents([]));
        Option("CancelTalents","Retour",false,()=>EditTalents(null));
        Option("CommitTalents","Valider",hero.Talents.SequenceEqual(original.Talents),()=>
        {
            if(closing||draft==null)return;
            inventory().Experience.SelectTalents(entry.Key,hero.Talents,false);
            inventoryChanged();current=entries();EditTalents(null);
        });
    }
}
