using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats.Tactical;

public partial class SideBattle
{
    private bool guardLessonShown,inspectionLessonComplete;
    private int profileLesson=-1,guideTalentStep;
    private Button? guideButton;
    private sealed record InspectionLesson(string Key,string Tab,string Explanation);
    private InspectionLesson[] guideLessons=[];
    private InspectionLesson? CurrentLesson=>profileLesson>=0&&profileLesson<guideLessons.Length?guideLessons[profileLesson]:null;
    private int DossierLessonCount=>guideLessons.Length;
    private const int GuideTalentLast=3;
    private static string TalentGuide(int n)=>n switch
    {
        0=>"Voici l’onglet Talents. Il présente le talent inné, les talents acquis et leurs effets.",
        1=>"Un talent inné est acquis dès le niveau 1, sans dépenser de point. Il définit une capacité de départ et ne donne pas de bonus de caractéristiques.",
        2=>"Morsure est le talent inné du loup. Cette technique physique vise un seul adversaire au corps à corps, en consommant du mana, sans charge.",
        _=>$"Les ennemis possèdent parfois une branche de talents. Chaque talent non inné acquis ajoute {Leds.GameEngine.Domain.Combats.CombatTalentProgression.StatPercentPerPoint} % aux caractéristiques de base. Le loup n’a aucune branche active."
    };
    private static InspectionLesson[] InspectionLessons(TacticalCombatantRuntimeDto u)
    {
        var c=u.Combatant;var l=new List<InspectionLesson>();
        void Add(string key,string tab,string text)=>l.Add(new(key,tab,text));
        Add("identity","Essentiel",c.Rarity?.Equals("Common",StringComparison.OrdinalIgnoreCase)==true?"Le nom du loup est de couleur commune : il ne reçoit aucun bonus de rareté. Une rareté supérieure renforce ses caractéristiques de base.":"La rareté renforce les caractéristiques de base indépendamment du niveau.");
        if(u.Level is int level)Add("level","Essentiel",level==1?"Niveau 1 : le loup ne possède que son talent inné. Un ennemi gagne des niveaux en acquérant des talents, indépendamment de sa rareté.":$"Niveau {level} : le niveau reflète les talents acquis.");
        Add("vitality","Essentiel",$"Il reste {c.CurrentVitality} PV sur {c.MaxVitality} au combattant. Les dégâts diminuent cette réserve ; à zéro, il est K.O. Les soins ne dépassent jamais son maximum.");
        Add("guard","Essentiel",c.Guard==0?"Le loup n’a plus de garde : ses prochains dégâts reçus atteindront ses PV. La garde avait absorbé une partie des premiers dégâts.":$"Ses {c.Guard} points de garde absorbent les dégâts avant ses PV.");
        Add("mana","Essentiel",$"Il dispose de {c.Mana} mana sur {c.MaxMana}. Les techniques peuvent en consommer. Au début de son tour, il récupère 4 % du maximum (au moins 1).");
        Add("charge","Essentiel",$"Charge actuelle : {c.Charge:0.##}. Les actions qui retirent ou rendent des PV, ainsi que les pertes de PV subies, font monter la charge. Certaines techniques en consomment.");
        if(c.EnemyTalents is {} tree)
        {
            Add("branch","Essentiel",tree.BranchName==null?"Le loup n’a aucune branche active : seul son talent inné est disponible. D’autres ennemis peuvent acquérir des talents de branche qui modifient leurs capacités.":$"La branche {tree.BranchName} contient {tree.BranchRank} talents acquis sur {tree.BranchSize}.");
            Add("bonus","Essentiel",$"Bonus actuel : +{u.TalentStatBonusPercent} %. Chaque talent non inné acquis ajoute {Leds.GameEngine.Domain.Combats.CombatTalentProgression.StatPercentPerPoint} % aux caractéristiques de base. Le talent inné ne coûte aucun point.");
            if(tree.Talents.Count>0)Add("talents","Talents",TalentGuide(0));
        }
        Add("register","Statistiques","L’élément naturel décrit la créature. Ses faiblesses et résistances lui sont propres. Une attaque normale est toujours neutre.");
        Add("attack","Statistiques",$"Attaque : {c.AttackPower}. Elle détermine la puissance des attaques physiques, y compris les attaques de base physiques.");
        Add("defense","Statistiques",$"Défense : {c.Defense}. Elle réduit les dégâts physiques reçus, y compris ceux d’une attaque de base physique.");
        Add("magic-attack","Statistiques",$"Attaque magique : {c.MagicAttack}. Elle amplifie les dégâts magiques. Le Porteur utilise automatiquement son attaque la plus élevée pour ses techniques offensives ; l’attaque de base reste physique.");
        Add("magic-defense","Statistiques",$"Défense magique : {c.MagicDefense}. Elle réduit les dégâts magiques reçus ; une attaque de base dépend toujours de la défense physique.");
        Add("speed","Statistiques",$"Vitesse : {c.Speed}. Au début de chaque tour complet, l’ordre d’initiative est recalculé : en règle générale, les plus rapides jouent en premier.");
        Add("focus","Statistiques",$"Focus : {c.Focus}. Chaque point donne {Leds.GameEngine.Domain.Combats.Typing.CriticalHitCalibration.CritChancePerFocus*100:0} % de chance de critique, jusqu’à {Leds.GameEngine.Domain.Combats.Typing.CriticalHitCalibration.MaxCritChance*100:0} %. Une attaque de base peut aussi être critique. Les soins et les effets périodiques peuvent également être critiques.");
        Add("affinities","Statistiques","Une faiblesse augmente les dégâts élémentaires de 50 %. Une résistance les réduit de 25 %. Les autres éléments sont neutres. Les attaques normales n’ont pas d’affinité.");
        foreach(var a in c.IncomingAffinities.Where(a=>a.Outcome!="Neutral"))
            Add("affinity-"+a.IncomingRegister,"Statistiques",$"{BattleDossierPanel.Register(a.IncomingRegister)} : {(a.Outcome=="Weak"?"Faiblesse":a.Outcome=="Resistant"?"Résistance":a.Outcome)}. Le multiplicateur indique l’efficacité de cet élément sur le combattant : ×{a.EffectiveMultiplier:0.##}.");
        foreach(var skill in c.Skills)
        {
            string target=skill.TargetingType switch {"Self"=>"sur lui-même","SingleEnemy"=>"un adversaire","SingleAlly"=>"un allié","AllEnemies"=>"tous ses adversaires","AllAllies"=>"tous ses alliés",_=>skill.TargetingType};
            Add("skill-"+skill.Key,"Talents",$"{skill.DisplayName} : {(skill.Category=="Magic"?"magie":"physique")}, {BattleDossierPanel.Register(skill.EmotionalRegister)}, {target}. Coût : {skill.EffectiveManaCost??skill.ManaCost} mana, {skill.ChargeCost} charge.");
        }
        return l.ToArray();
    }
    private string GuideExplanation=>CurrentLesson?.Key=="talents"?TalentGuide(guideTalentStep):CurrentLesson?.Explanation??"Certaines compétences permettent d’analyser les ennemis. Les états actifs sont visibles même pour un ennemi inconnu. L’analyse révèle ses statistiques, affinités et talents définitivement pour cette espèce.";
    private string GuideTitle=>CurrentLesson?.Key=="talents"?$"APPRENTISSAGE · ANALYSE {profileLesson+1}/{DossierLessonCount} · TALENTS {guideTalentStep+1}/{GuideTalentLast+1}":profileLesson<DossierLessonCount?$"APPRENTISSAGE · ANALYSE {profileLesson+1}/{DossierLessonCount}":"APPRENTISSAGE · ANALYSE";

    private Button? glowingButton;
    private StyleBoxFlat? glowingStyle;
    private bool TutorialModal=>phase=="tutorial-guard"||profileLesson>=0;
    private void ResetTutorial()
    {
        guardLessonShown=inspectionLessonComplete=false;profileLesson=-1;guideTalentStep=0;guideLessons=[];guideButton=null;
        glowingButton=null;glowingStyle=null;
    }

    private bool ShowGuardLesson(TacticalCombatEventDto e)
    {
        if(!IsClearing||guardLessonShown||e.SkillKey!=TacticalBasicAttack.Key||
            !seats.Any(s=>s.Id==e.ActorId&&s.Ally)||
            !e.Impacts.Any(i=>i.GuardAbsorbed>0&&seats.Any(s=>s.Id==i.CombatantId&&!s.Ally)))return false;
        guardLessonShown=true;
        Phase("tutorial-guard",0);autoWait=4.8f;
        return true;
    }

    private void OpenTutorialProfile(Guid id)
    {
        if(TutorialAction!=ClearingEncounter.InspectAction||!view.Enemies.Any(u=>u.Combatant.Id==id&&u.CanInspect))return;
        inspecting=id;guideLessons=InspectionLessons(view.Enemies.Single(u=>u.Combatant.Id==id));profileLesson=0;guideTalentStep=0;Browse("inspect");autoWait=LessonReadTime(GuideExplanation);
    }

    private void NextProfileLesson()
    {
        var count=DossierLessonCount;
        if(profileLesson<0)return;
        if(CurrentLesson?.Key=="talents"&&guideTalentStep<GuideTalentLast)
        {guideTalentStep++;autoWait=LessonReadTime(GuideExplanation);Controls();return;}
        if(profileLesson<count)
        {
            profileLesson++;guideTalentStep=0;autoWait=LessonReadTime(GuideExplanation);Controls();return;
        }
        profileLesson=-1;guideButton=null;inspectionLessonComplete=true;horizonTab="Essentiel";
        if(session is SideBattleSession preview)preview.CompleteClearingInspection();
        Browse("");autoWait=4f;
    }

    private bool TutorialControls()
    {
        if(phase=="tutorial-guard")
        {
            Btn("Continuer   →",Next,724,554,224);return true;
        }
        if(profileLesson>=0)return true;
        return false;
    }

    private bool TutorialInput(InputEvent e)
    {
        if(!TutorialModal)return false;
        if(e is InputEventKey{Pressed:true,Echo:false} k&&k.Keycode is Key.Enter or Key.Space)
        {
            if(phase=="tutorial-guard")Next();
            else NextProfileLesson();
            GetViewport().SetInputAsHandled();
        }
        return true; // Escape and outside clicks cannot skip the lesson.
    }

    private Button? TutorialFocusButton()
    {
        if(profileLesson>=0)return guideButton;
        if(TutorialModal)return buttons.FirstOrDefault(b=>!b.Disabled);
        if(phase!="ready"||TutorialAction==null)return null;
        string? prefix=panel switch
        {
            ""=>TutorialAction switch{TacticalBasicAttack.Key=>"Attaque",PorteurInnate.Key=>"Talents","item"=>"Objets","move"=>"Se déplacer",_=>null},
            "skills"=>TutorialAction==PorteurInnate.Key?PorteurInnate.Name:null,
            "items"=>TutorialAction=="item"?"Herbe médicinale":null,
            "move"=>null, // The legal lane itself glows during rank selection.
            _=>null
        };
        return prefix==null?null:buttons.FirstOrDefault(b=>!b.Disabled&&b.Text.StartsWith(prefix,StringComparison.Ordinal));
    }

    private void UpdateTutorialGlow()
    {
        var focus=TutorialFocusButton();
        if(focus!=glowingButton)
        {
            glowingButton=focus;glowingStyle=null;
            if(focus!=null)
            {
                var prior=focus.GetThemeStylebox("normal") as StyleBoxFlat;
                glowingStyle=prior==null?new StyleBoxFlat():(StyleBoxFlat)prior.Duplicate();
                glowingStyle.BgColor=new Color("332638");glowingStyle.SetBorderWidthAll(2);
                glowingStyle.ShadowSize=8;glowingStyle.ShadowOffset=Vector2.Zero;
                foreach(var state in new[]{"normal","hover","focus"})focus.AddThemeStyleboxOverride(state,glowingStyle);
            }
        }
        if(glowingStyle!=null)
        {
            float pulse=reduced?.7f:.65f+.35f*(.5f+.5f*Mathf.Sin(visualClock*3));
            glowingStyle.BorderColor=new Color(gold,pulse);
            glowingStyle.ShadowColor=new Color(gold,.28f*pulse);
        }
    }

    private void TickTutorial(float dt)
    {
        UpdateTutorialGlow();
        if(!automatic||!TutorialModal)return;
        if((autoWait-=dt)>0)return;
        if(phase=="tutorial-guard")Next();
        else NextProfileLesson();
    }

    private bool DrawTutorialGuard()
    {
        if(phase!="tutorial-guard")return false;
        DrawRect(new Rect2(Vector2.Zero,Canvas),new Color(.035f,.023f,.067f,.65f));
        Box(365,318,942,300);
        Center("APPRENTISSAGE · LA GARDE",367,21,gold,false);
        Center("Certains ennemis possèdent de la garde.",423,24,ink,false);
        Center("Cela leur permet d’encaisser un certain montant de dégât.",458,23,ink,false);
        Center("La garde peut-être obtenue soit via certaines compétences, soit naturellement.",493,21,ink,false);
        return true;
    }

    private string TutorialInstruction()
    {
        return TutorialAction switch
        {
            TacticalBasicAttack.Key=>panel=="target"?"Clique sur le loup pour confirmer la cible.":"Choisis Attaque, puis désigne le loup.",
            PorteurInnate.Key when view.RoundNumber==5=>panel switch
            {
                "target"=>"Perce-nuit atteint le loup malgré la distance. Clique pour l’achever.",
                "skills"=>"Perce-nuit est un talent magique : sa portée permet d’atteindre le loup.",
                _=>"L’attaque est hors de portée. Les talents magiques peuvent atteindre le loup."
            },
            "move"=>panel=="move"?"Clique sur le rang arrière. Le déplacement consomme ton action.":
                "Les rangs déterminent la portée des attaques. Choisis Se déplacer.",
            PorteurInnate.Key=>panel=="target"?"Clique sur le loup pour confirmer la cible.":
                panel=="skills"?"Choisis Perce-nuit : dégâts calculés sur la meilleure attaque et récupération de 50 % des dégâts en PV.":
                "Ouvre Talents pour utiliser Perce-nuit, ton premier talent inné.",
            "item"=>panel=="target"?"Clique sur le Porteur pour lui faire utiliser l’herbe.":
                panel=="items"?$"Choisis l’Herbe médicinale : elle restaure jusqu’à {Leds.GameEngine.Domain.Runs.CampaignConsumableBalance.MedicalHerb} PV.":"Ouvre Objets pour utiliser l’herbe récoltée.",
            ClearingEncounter.InspectAction=>"Le loup est désormais analysé. Clique sur le loup ou sur Fiches pour consulter sa fiche.",
            _=>""
        };
    }

    private string TutorialTitle()=>TutorialAction switch
    {
        TacticalBasicAttack.Key=>"APPRENTISSAGE · 1/6   L’attaque",
        PorteurInnate.Key when view.RoundNumber==5=>"APPRENTISSAGE · 6/6   La portée",
        "move"=>"APPRENTISSAGE · 5/6   Les rangs",
        PorteurInnate.Key=>"APPRENTISSAGE · 2/6   Perce-nuit",
        "item"=>"APPRENTISSAGE · 3/6   Les objets",
        ClearingEncounter.InspectAction=>"APPRENTISSAGE · 4/6   L’analyse",
        _=>""
    };

    // Automatic capture reads long lessons at a reasonable pace. The manual
    // tutorial never advances without the player's confirmation.
    private static float LessonReadTime(string? text)=>Mathf.Clamp(1.7f+(text?.Length??120)/28f,4f,8f);

}
