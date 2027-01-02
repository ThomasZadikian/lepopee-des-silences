using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Application.Progression;
using Leds.GameEngine.Application.Runs;
using Leds.GameEngine.Application.Runs.ChangeRunTalents;
using static ExpeditionUi;

internal sealed partial class ExplorerNotebook
{
    string[]? draft;
    Control skillList=null!,skillDetail=null!;
    Control? talentLockNotice;
    Button? talentLockOrigin;
    bool TalentLockOpen=>talentLockNotice!=null;
    void OpenTalentLock(string family,string reason,Button origin)
    {
        if(TalentLockOpen)return;
        talentLockOrigin=origin;
        var viewport=GetViewportRect().Size;
        var overlay=new Control{Name="TalentLockNotice",Size=viewport,ZIndex=30,MouseFilter=MouseFilterEnum.Stop};
        talentLockNotice=overlay;AddChild(overlay);
        overlay.AddChild(new ColorRect{Color=new Color("080718b5"),Size=viewport,MouseFilter=MouseFilterEnum.Ignore});
        var box=Region(overlay,(viewport.X-680)/2,(viewport.Y-240)/2,680,240);
        Panel(box,0,0,680,240);
        L(box,family,28,12,624,65,35,Brass,true);
        var message=L(box,reason,30,82,620,72,24,Ivory,true,true);
        message.Name="TalentLockMessage";
        var ok=B(box,"Fermer",224,164,232,52,CloseTalentLock,23);
        ok.Name="CloseTalentLock";Paint(ok,false,primary:true);ok.GrabFocus();
    }
    void CloseTalentLock()
    {
        if(talentLockNotice is {} overlay){RemoveChild(overlay);overlay.QueueFree();talentLockNotice=null;}
        if(IsInstanceValid(talentLockOrigin)&&talentLockOrigin!.IsVisibleInTree())talentLockOrigin.GrabFocus();
        talentLockOrigin=null;
    }
    bool HandleTalentLock(InputEventKey key)
    {
        if(!TalentLockOpen)return false;
        if(key.IsActionPressed(GameControls.Cancel)||key.Keycode is Key.Enter or Key.KpEnter or Key.Space)
            CloseTalentLock();
        GetViewport().SetInputAsHandled();return true;
    }
    void SkillView()
    {
        wearer=Region(content,67,140,408,705);
        RenderWearer(selected);
        skillList=Region(content,505,144,480,702);
        Panel(content,1010,145,597,700);
        skillDetail=Region(content,1038,169,540,650);
        RenderSkills();
    }
    void RenderSkills()
    {
        Clear(skillList);Clear(skillDetail);
        var entry=current[selected];var xp=inventory().Experience;
        var plan=xp.PlanTalents(entry.Key,draft);
        var hero=plan.Hero;
        var innate=HeroTalentTrees.For(hero.Owner)!.Innate;
        // A read-only preview uses the same native roster factory as the
        // prologue/jungle battles, including actual equipment, talent stats,
        // starting passives and the draft selections. Cache once per card;
        // never construct a combat on a draw tick or mutate the save.
        var projections=new Dictionary<string,IReadOnlyList<(CombatantSkill Skill,SkillMagnitudeDto Value)>>();
        IReadOnlyList<(CombatantSkill Skill,SkillMagnitudeDto Value)> PreviewKit(IReadOnlyCollection<string> keys)
        {
            string receipt=string.Join("|",keys.Order());
            if(projections.TryGetValue(receipt,out var cached))return cached;
            var battle=PrologueFollyEncounter.StartWithEnemies(NativeProfile.DisplayName,DateTimeOffset.UtcNow,inventory(),
                "skill-card-preview",[CampaignEnemyCatalog.Spawn(CampaignEnemyCatalog.Wolf)],(hero.Owner,keys)).RequireActiveTacticalCombat();
            var actor=battle.Allies.Single(c=>c.SourceDefinitionKey==hero.Owner);
            var result=actor.Skills.Select(skill=>(skill,CombatSkillEffectResolver.PreviewMagnitude(battle,actor,skill))).ToArray();
            projections.Add(receipt,result);return result;
        }
        var innateAction=PreviewKit(hero.Talents).Single(x=>x.Skill.Key==innate.Key);
        void Innate(int y)
        {
            L(skillDetail,$"TALENT INNÉ   ·   {innateAction.Skill.ManaCost} PM",0,y,520,31,17,Brass);
            L(skillDetail,innate.Name,0,y+33,535,50,35);
            var lines=SkillCardMagnitude.Lines(innateAction.Value);
            L(skillDetail,lines[0],0,y+84,530,27,19,Brass);
            L(skillDetail,lines[1],0,y+111,530,27,19,Ivory);
            var body=BattleSkillDescriptions.WithoutBasePower(innate.Description.Split(" Coût : ")[0],innateAction.Value.BasePower);
            L(skillDetail,body,0,y+143,531,109,19,Ivory,false,true);
        }
        if(page==ArtsPage)
        {
            RenderArts(entry);
            Innate(0);
            Wash(skillDetail,0,263,534,1,"b8986577");
            L(skillDetail,"RESSOURCES",0,286,522,38,18,Brass);
            L(skillDetail,$"Mana actuel     {entry.Mana} / {entry.Stats.Mana} PM",0,344,530,43,23);
            if(CharacterArts.For(entry.Key).FirstOrDefault() is {CombatSkillKey:not null} art)
            {
                int left=entry.Mana-art.CombatManaCost;
                L(skillDetail,left>=0?$"Après l’Art en combat     {left} PM":"Mana insuffisant pour l’Art en combat",0,407,534,58,21,left<0?Loss:Mute);
            }
            Paint(B(skillDetail,"Consulter les talents",0,586,538,62,()=>Turn(TalentsPage),27),false,primary:true);
            return;
        }
        L(skillList,"Talents",0,0,255,59,46);
        L(skillList,Available(hero.Available),220,10,258,42,18,Brass,true);
        var cost=xp.NextCost(entry.Key);
        L(skillList,cost==null?"Réserve":"Prochain point",0,83,205,45,21);
        L(skillList,ExperienceInk.Balance(hero.Remainder,cost)+" XP",218,83,255,45,20,Brass,true);
        Wash(skillList,0,136,476,7,"453344");Wash(skillList,0,136,cost is int n?476f*hero.Remainder/n:476,7,"e2b474");
        L(skillList,plan.Choices.Length==0?"PARCOURS COMPLET":"PROCHAIN CHOIX   ·   1 POINT",0,163,472,40,17,Brass);
        var (_,grid)=Grid(skillList,1,0,214,476,402,9);
        var choices=new Dictionary<Button,HeroTalentNode>();
        Control display=Region(skillDetail,0,0,535,279);
        void Preview(Button b)
        {
            foreach(var other in choices.Keys)Paint(other,other==b);
            Clear(display);
            var node=choices[b];
            L(display,"APERÇU   ·   "+(node.LockReason!=null?"SCELLÉ":hero.Talents.Contains(node.Key)?"SÉLECTIONNÉ":"1 POINT"),0,0,514,33,18,Brass);
            L(display,node.Name,0,38,529,57,38);
            if(node.LockReason is {} reason)
            {
                L(display,reason,0,106,531,145,22,Mute,false,true);
                return; // A sealed placeholder never enters a generated combat preview.
            }
            var keys=hero.Talents.Contains(node.Key)?hero.Talents:[..hero.Talents,node.Key];
            var spell=PreviewKit(keys).FirstOrDefault(x=>x.Skill.DisplayName==node.Name);
            int y=96;
            if(spell.Skill!=null)
            {
                foreach(var line in SkillCardMagnitude.Lines(spell.Value))
                {L(display,line,0,y,529,27,18,Brass);y+=27;}
            }
            L(display,BattleSkillDescriptions.WithoutBasePower(node.Description,spell.Value?.BasePower),
                0,y,531,269-y,19,Ivory,false,true);
        }
        void Choice(HeroTalentNode node,string family,bool learned)
        {
            Button b=null!;
            b=B(grid,"",0,0,451,88,()=>
            {
                Preview(b);
                if(node.LockReason is {} reason){OpenTalentLock(family,reason,b);return;}
                if(!learned&&draft!=null&&hero.Available>0)EditTalents([..hero.Talents,node.Key]);
            });
            choices.Add(b,node);b.Name=(learned?"Learned-":"Choose-")+node.Key.Replace('.','-');
            b.TooltipText=BattleSkillDescriptions.WithoutBasePower(node.Description);
            L(b,learned?"✓  Sélectionné":family,17,6,412,29,17,learned?Gain:Mute);
            L(b,node.Name,17,33,414,47,30,node.LockReason!=null?Mute:Brass);
            b.FocusEntered+=()=>Preview(b);
        }
        foreach(var slot in plan.Choices)Choice(slot.Talent,slot.Family,false);
        foreach(var node in plan.Learned)Choice(node,"",true);
        if(choices.Count!=0)Preview(choices.First().Key);
        Wash(skillDetail,0,281,534,1,"b8986577");Innate(302);
        L(skillList,draft==null?"Consultez les effets avant de faire votre choix.":"Seule la validation enregistre vos choix.",0,624,470,67,19,Mute,false,true);
        if(draft==null&&hero.Available==0&&hero.Talents.Length==0)
            L(skillDetail,"Le prochain point débloquera votre premier choix.",0,574,535,76,20,Brass,true,true);
        else if(draft==null)
        {
            var open=B(skillDetail,hero.Available>0?"Investir un point":"Gérer les talents",0,586,536,62,()=>EditTalents(hero.Talents),27);
            open.Name="OpenTalents";Paint(open,false,primary:true);
        }
        else
        {
            var reset=B(skillDetail,"Redistribuer",0,587,178,61,()=>EditTalents([]),20);
            reset.Name="ResetTalents";reset.Disabled=hero.Talents.Length==0;
            reset.TooltipText="Redistribution gratuite hors combat.";
            B(skillDetail,"Annuler",187,587,145,61,()=>EditTalents(null)).Name="CancelTalents";
            var commit=B(skillDetail,"Valider",341,587,195,61,()=>
            {
                if(closing||draft==null)return;
                xp.SelectTalents(entry.Key,hero.Talents,false);
                inventory().RefreshTalentResources();
                inventoryChanged();current=entries();EditTalents(null);
            },26);
            commit.Name="CommitTalents";commit.Disabled=hero.Talents.SequenceEqual(xp.Read(entry.Key).Talents);
            Paint(commit,false,primary:true);
        }
    }
    static string Available(int count)=>count==1?"1 point disponible":$"{count} points disponibles";
    void EditTalents(string[]? keys)
    {
        if(closing)return;
        draft=keys;RenderSkills();
        var next=skillDetail.FindChild(keys==null?"OpenTalents":"CommitTalents",true,false) as Button;
        if(next is {Disabled:false})next.GrabFocus();
        else skillList.FindChildren("*","Button",true,false).OfType<Button>().FirstOrDefault()?.GrabFocus();
    }
    void RenderArts(Entry hero)
    {
        L(skillList,"Arts",0,0,455,65,46);
        var arts=CharacterArts.For(hero.Key);
        if(arts.Count==0){L(skillList,"Aucun Art appris.",0,98,469,69,25);return;}
        var art=arts[0];
        L(skillList,"EXPLORATION",0,92,471,35,18,Brass);
        L(skillList,art.Name,0,131,352,49,32);
        L(skillList,art.ExplorationActionKey=="reveal-hidden"?"Gratuit":$"{art.ExplorationManaCost} PM",346,131,125,49,19,Brass,true);
        L(skillList,art.ExplorationDescription,0,181,470,100,21,Ivory,false,true);
        Wash(skillList,0,290,469,1,"b8986577");
        L(skillList,"COMBAT",0,313,468,32,18,Brass);
        if(art.CombatSkillKey!=null)
        {
            L(skillList,art.CombatName??art.Name,0,353,361,48,32);
            L(skillList,$"{art.CombatManaCost} PM",346,353,125,48,19,Brass,true);
            L(skillList,art.CombatDescription,0,400,472,110,20,Ivory,false,true);
            L(skillList,"Une utilisation par personnage et par combat.",0,508,473,47,18,Mute);
        }
        else L(skillList,"Indisponible en combat.",0,356,470,50,21);
        if(toggleVeil!=null&&artsUnlocked()&&art.ExplorationActionKey=="reveal-hidden")
        {
            var active=veilActive?.Invoke()==true;
            var b=B(skillList,active?"Désactiver le voile":"Activer « À travers le voile »",0,600,469,58,()=>
            {
                if(!artsUnlocked()||closing)return;
                toggleVeil();Close();
            });
            b.Name="ToggleVeil";b.Disabled=!active&&(!NativeProfile.VeilCycle.Ready||hero.Vitality<=0);
            if(!active&&!NativeProfile.VeilCycle.Ready)b.TooltipText="Recharge du Voile en cours.";
        }
        if(hero.Key!="mane"||!artsUnlocked())return;
        for(int i=0;i<current.Length;i++)
        {
            var ally=current[i];
            var b=B(skillList,$"{ally.Name.Split(' ')[0]} · {ally.Vitality}/{ally.Stats.MaxVitality} PV",i%2*238,566+i/2*59,232,54,()=>
            {
                if(closing||!entries().Any(e=>e.Key==ally.Key)||!inventory().CanSoothe(ally.Key))return;
                var button=skillList.GetNodeOrNull<Button>("Soothe-"+ally.Key);
                var center=button==null?new Vector2(740,710):GetGlobalTransform().AffineInverse()*button.GetGlobalRect().GetCenter();
                if(inventory().Soothe(ally.Key)<=0)return;
                inventoryChanged();current=entries();RenderWearer(selected);RenderSkills();
                AddChild(new FieldRecoveryBurst(center,true,false));
            },17);
            b.Name="Soothe-"+ally.Key;b.Disabled=!inventory().CanSoothe(ally.Key);
            b.TooltipText=art.ExplorationDescription;
        }
    }
}
