using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Combats.Tactical;

public partial class SideBattle
{
    private CanvasLayer? horizonLayer;
    private HorizonDialog? horizonDialog;
    private string horizonTab="Essentiel";
    private sealed record HorizonReturn(string Panel,string Hint,Choice? Selection,Guid Keyboard,int Page,int ItemCursor,string? Reading);
    private HorizonReturn? horizonReturn;
    private static bool IsHorizonModalPanel(string p)=>p is "analysis" or "inspect" or "journal" or "meter" or "menu";
    private void CaptureHorizonReturn(string next)
    {
        if(IsHorizonModalPanel(next)&&!IsHorizonModalPanel(panel)&&profileLesson<0)
            horizonReturn=new(panel,hint,selection,keyboardTarget,page,itemCursor,reading?.Text);
    }
    private bool HorizonModalOpen=>horizonDialog!=null && GodotObject.IsInstanceValid(horizonDialog)&&!horizonDialog.IsQueuedForDeletion();
    private CanvasLayer HorizonLayer()
    {
        if(horizonLayer!=null&&GodotObject.IsInstanceValid(horizonLayer))return horizonLayer;
        horizonLayer=new CanvasLayer{Name="CombatModalLayer",Layer=100};AddChild(horizonLayer);return horizonLayer;
    }
    private void HideHorizonModal()
    {
        if(horizonDialog!=null && GodotObject.IsInstanceValid(horizonDialog)){horizonDialog.Hide();horizonDialog.QueueFree();}
        horizonDialog=null;
    }
    private void CloseHorizonModal()
    {
        if(profileLesson>=0)return;
        statusRevealKey=null;horizonTab="Essentiel";
        if(horizonReturn is {} previous)
        {
            horizonReturn=null;panel=previous.Panel;hint=previous.Hint;selection=previous.Selection;keyboardTarget=previous.Keyboard;page=previous.Page;itemCursor=previous.ItemCursor;
            Controls();if(previous.Reading!=null)reading=buttons.FirstOrDefault(b=>b.Text==previous.Reading)??reading;QueueRedraw();return;
        }
        Browse("");
    }
    private bool HorizonModalInput(InputEvent e)
    {
        if(!HorizonModalOpen)return false;
        if(profileLesson>=0)
        {
            if(e is InputEventKey{Pressed:true,Echo:false} guideKey&&guideKey.Keycode is Key.Enter or Key.Space or Key.KpEnter)NextProfileLesson();
            return true;
        }
        if(e is InputEventKey{Pressed:true,Echo:false} k)
        {
            if(k.Keycode is Key.Escape or Key.I){CloseHorizonModal();return true;}
            if(panel is "analysis" or "inspect")
            {
                if(k.Keycode is Key.Left or Key.Right){Profile(inspecting,k.Keycode==Key.Right?1:-1);return true;}
                if(k.Keycode is Key.Enter or Key.KpEnter && horizonTab is not ("Talents" or "États")&&horizonDialog!.Tabs.ContainsKey("Talents")) {horizonTab="Talents";Controls();return true;}
            }
        }
        if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Right})CloseHorizonModal();
        return true;
    }
    private bool HorizonModalControls()
    {
        // Guided and ordinary inspection share exactly the same shell and tabs.
        bool inspect=panel is "analysis" or "inspect";
        bool guided=inspect&&profileLesson>=0;
        if(guided)horizonTab=CurrentLesson?.Tab??"Essentiel";
        bool report=panel is "journal" or "meter" or "menu";
        if(!inspect&&!report){HideHorizonModal();return false;}
        HideHorizonModal();
        if(inspect&&roster.FirstOrDefault(u=>u.Combatant.Id==inspecting) is {} unit)
        {
            var c=unit.Combatant;bool player=c.Side=="Player",known=player||Readable(unit);
            var seat=seats.FirstOrDefault(x=>x.Id==c.Id);var picture=seat==null?null:Tex(PortraitPath(seat,false));
            var dialog=new HorizonDialog();string sub=known?$"Niveau {unit.Level??1} · {RarityFrench(c.Rarity)} · {BattleDossierPanel.Register(c.NaturalEmotionalRegister)} · {Rank(unit.Rank)}":"Analyse requise";
            string[] tabs=known?["Essentiel","Statistiques","Talents","États"]:["Essentiel","États"];
            if(!tabs.Contains(horizonTab))horizonTab="Essentiel";
            dialog.Build("FICHE DE COMBAT",c.DisplayName,sub,picture,serif,tabs,horizonTab,tab=>{if(guided)return;statusRevealKey=null;horizonTab=tab;Controls();},CloseHorizonModal);
            Control? reveal=null;
            // Statuses are visible evidence in battle, regardless of what the
            // bestiary knows about this species. Reading them must not reveal
            // the unknown creature's stats, affinities or talents.
            if(horizonTab=="États")
            {
                var effects=HorizonOrdered(c);
                if(effects.Length==0)dialog.Line("Aucun état actif.",HorizonLayout.Muted);
                foreach(var e in effects)
                {
                    var row=dialog.Talent(e.DisplayName,HorizonBeneficial(e)?"BONUS":"ALTÉRATION",
                        $"×{Math.Max(1,e.Stacks)} · {StatusDuration(e)}",string.Join("\n",StatusDescription(e)),HorizonStatusIcon(e));
                    if(e.Key==statusRevealKey)reveal=row;
                }
            }
            else if(!known)dialog.Line("Les statistiques, affinités et talents seront révélés après Analyse de Satyr. Les états actifs restent consultables.",HorizonLayout.Muted);
            else if(horizonTab=="Statistiques")
            {
                dialog.Field("Élément naturel",BattleDossierPanel.Register(c.NaturalEmotionalRegister),HorizonLayout.Muted);
                dialog.StatGrid(new (string,string)[]{("PV maximum",c.MaxVitality.ToString()),("PM maximum",c.MaxMana.ToString()),("Garde",c.Guard.ToString()),("Attaque physique",c.AttackPower.ToString()),("Défense physique",c.Defense.ToString()),("Attaque magique",c.MagicAttack.ToString()),("Défense magique",c.MagicDefense.ToString()),("Vitesse",c.Speed.ToString()),("Focus",c.Focus.ToString()),("Bonus de précision",$"{c.HitChanceBonusPercent:+0;-0;0} %"),("Esquive",c.Evasion.ToString()),("Bonus critique",$"{c.CriticalChanceBonusPercent:+0;-0;0} %")});
                WriteAffinities(dialog,c);
            }
            else if(horizonTab=="Talents")
            {
                var talents=c.EnemyTalents?.Talents??[];
                dialog.Line(talents.Count>0?$"{talents.Count} talent{(talents.Count>1?"s":"")} actif{(talents.Count>1?"s":"")}":"Talents et actions disponibles",HorizonLayout.Muted,14);
                var matched=new HashSet<string>();
                foreach(var t in talents.OrderBy(t=>t.Kind.Equals("innate",StringComparison.OrdinalIgnoreCase)?0:1))
                {
                    var skill=c.Skills.FirstOrDefault(s=>s.DisplayName==t.Name);if(skill!=null)matched.Add(skill.Key);
                    bool innate=t.Kind.Equals("innate",StringComparison.OrdinalIgnoreCase);
                    var meta=skill==null?"Passif · effet décrit":SkillMetadata(skill);
                    dialog.Talent(t.Name,innate?"INNÉ":skill==null?"PASSIF":"TALENT",meta,BattleSkillDescriptions.WithoutBasePower(t.Detail,skill?.Magnitude?.BasePower),HorizonSkillIcon(skill?.Key??t.Name,skill?.EmotionalRegister??c.NaturalEmotionalRegister),innate);
                }
                foreach(var skill in c.Skills.Where(s=>!matched.Contains(s.Key)&&!TacticalBasicAttack.IsAnyBasicKey(s.Key)))dialog.Talent(skill.DisplayName,skill.IsUltimate?"ULTIME":"ACTION",SkillMetadata(skill),BattleSkillDescriptions.WithoutBasePower(view.SkillDescriptions?.GetValueOrDefault(skill.Key)??SkillSummary(skill),skill.Magnitude?.BasePower),HorizonSkillIcon(skill.Key,skill.EmotionalRegister));
                if(talents.Count==0&&c.Skills.Count==0)dialog.Line("Aucun talent renseigné.");
            }
            else
            {
                dialog.Field("Ressources",$"PV {c.CurrentVitality}/{c.MaxVitality} · PM {c.Mana}/{c.MaxMana} · Garde {c.Guard}",HorizonLayout.Hp);
                dialog.Line($"Charge  {c.Charge:0.##}     ·     Rang  {Rank(unit.Rank)}");WriteAffinities(dialog,c);
                if(c.EnemyTalents is {} tree){dialog.Field("Progression",tree.BranchName is {} branch?$"{branch} · {tree.BranchRank}/{tree.BranchSize} talents":"Talent inné");dialog.Line($"Bonus de talents : +{unit.TalentStatBonusPercent} % · Bonus de rareté : +{c.RarityStatBonusPercent} %");}
                if(!player&&CampaignEnemyCatalog.Find(c.SourceDefinitionKey) is {} reward)dialog.Field("Récompense",$"{reward.BaseExperience} XP de base",HorizonLayout.Muted);
            }
            if(guided)guideButton=dialog.Guide(GuideTitle,GuideExplanation,profileLesson<DossierLessonCount?"Suivant   →":"Terminer   →",NextProfileLesson);
            if(!player&&!guided)
            {
                var row=new HFlowContainer{Name="ChoixEnnemis",SizeFlagsHorizontal=SizeFlags.ExpandFill};
                row.AddThemeConstantOverride("h_separation",5);row.AddThemeConstantOverride("v_separation",5);dialog.Body.AddChild(row);
                foreach(var e in EnemiesInPlay())
                {
                    var id=e.Combatant.Id;var b=HorizonDialog.Button(e.Combatant.DisplayName,()=>{statusRevealKey=null;inspecting=id;Controls();},id==inspecting);
                    b.SizeFlagsHorizontal=SizeFlags.ShrinkBegin;row.AddChild(b);
                }
            }
            horizonDialog=dialog;HorizonLayer().AddChild(dialog);dialog.FitToContent();
            if(reveal!=null)dialog.Reveal(reveal);statusRevealKey=null;
            return true;
        }
        if(report)
        {
            var dialog=new HorizonDialog();dialog.Build("COMBAT",panel=="meter"?"Bilan des dégâts":panel=="menu"?"Menu":"Journal de combat","Consultation sans consommation",null,serif,[],"",_=>{},CloseHorizonModal);
            if(panel=="menu"&&bound==null)
            {
                dialog.Body.AddChild(HorizonDialog.Button("Recommencer",()=>Reset(preset)));dialog.Body.AddChild(HorizonDialog.Button("Retour au titre",Finish));
                if(!IsClearing)foreach(var (key,title) in new[]{("melee","Mêlée"),("ranged","À distance"),("magic","Magie"),("area","Zone"),("grand-mannequin","Grand mannequin"),("talent-rafale","Rafale"),("talent-bond","Bond"),("talent-interposition","Interposition")})dialog.Body.AddChild(HorizonDialog.Button(title,()=>Reset(key)));
            }
            else foreach(var row in Report())dialog.Line(row);
            horizonDialog=dialog;HorizonLayer().AddChild(dialog);dialog.FitToContent();return true;
        }
        return false;
    }
    private static string RarityFrench(string? rarity)=>rarity?.ToLowerInvariant() switch {"common"=>"Commun","uncommon"=>"Non-commun","rare"=>"Rare","epic"=>"Épique","legendary"=>"Légendaire","chromatic"=>"Chromatique",_=>"Rareté non renseignée"};
    private static string SkillMetadata(CombatantSkillRuntimeDto s)=>$"{BattleDossierPanel.Register(s.EmotionalRegister)} · {s.EffectiveManaCost??s.ManaCost} PM · Puissance {s.BasePower} · Recharge {s.Cooldown} t · {s.TargetingType switch{"Self"=>"Lanceur","SingleEnemy"=>"Un ennemi","SingleAlly"=>"Un allié","AllEnemies"=>"Tous les ennemis","AllAllies"=>"Tous les alliés",_=>"Selon cible"}}";
    private static void WriteAffinities(HorizonDialog dialog,CombatantRuntimeDto c)
    {
        foreach(var (outcome,label,color) in new[]{("Weak","Faiblesses",HorizonLayout.Debuff),("Resistant","Résistances",HorizonLayout.Buff)})
        {
            var a=c.IncomingAffinities.Where(x=>x.Outcome==outcome).Select(x=>$"{BattleDossierPanel.Register(x.IncomingRegister)} ×{x.EffectiveMultiplier.ToString("0.##",System.Globalization.CultureInfo.GetCultureInfo("fr-FR"))}").ToArray();dialog.Field(label,a.Length==0?"Aucune connue":string.Join(" · ",a),color);
        }
    }
}
