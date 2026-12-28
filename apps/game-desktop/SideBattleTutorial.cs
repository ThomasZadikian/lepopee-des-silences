using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats.Tactical;

public partial class SideBattle
{
    private bool guardLessonShown,inspectionLessonComplete;
    private int profileLesson=-1;
    private Button? glowingButton;
    private StyleBoxFlat? glowingStyle;
    private bool TutorialModal=>phase=="tutorial-guard"||profileLesson>=0;
    private void ResetTutorial()
    {
        guardLessonShown=inspectionLessonComplete=false;profileLesson=-1;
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
        inspecting=id;profileLesson=0;Browse("inspect");autoWait=LessonReadTime(CurrentLesson?.Explanation);
    }

    private void NextProfileLesson()
    {
        var count=DossierLessonCount;
        if(profileLesson<0||AtlasOpen||CurrentLesson?.Trigger!=null)return;
        if(profileLesson<count)
        {
            profileLesson++;autoWait=LessonReadTime(CurrentLesson?.Explanation);Controls();return;
        }
        profileLesson=-1;inspectionLessonComplete=true;
        if(session is SideBattleSession preview)preview.CompleteClearingInspection();
        Browse("");autoWait=4f;
    }

    private bool TutorialControls()
    {
        if(phase=="tutorial-guard")
        {
            Btn("Continuer   →",Next,724,554,224);return true;
        }
        if(profileLesson>=0)
        {
            if(CurrentLesson?.Trigger==null)Btn(profileLesson<DossierLessonCount?"Suivant   →":"Terminer   →",NextProfileLesson,1105,740,180);
            return true;
        }
        return false;
    }

    private bool TutorialInput(InputEvent e)
    {
        if(!TutorialModal)return false;
        if(e is InputEventKey{Pressed:true,Echo:false} k&&k.Keycode is Key.Enter or Key.Space)
        {
            if(phase=="tutorial-guard")Next();
            else if(CurrentLesson?.Trigger!=null)OpenEnemyAtlas();
            else NextProfileLesson();
            GetViewport().SetInputAsHandled();
        }
        return true; // Escape and outside clicks cannot skip the lesson.
    }

    private Button? TutorialFocusButton()
    {
        if(AtlasOpen&&profileLesson>=0)return atlasSelected<0?atlasCore:atlasLesson<AtlasLastLesson?atlasNext:atlasBack;
        if(profileLesson>=0&&CurrentLesson?.Trigger is Button trigger)return trigger;
        if(TutorialModal)return buttons.FirstOrDefault(b=>!b.Disabled);
        if(phase!="ready"||TutorialAction==null)return null;
        string? prefix=panel switch
        {
            ""=>TutorialAction switch{TacticalBasicAttack.Key=>"Attaque",PorteurInnate.Key=>"Talents","item"=>"Objets","move"=>"Se déplacer",_=>null},
            "skills"=>TutorialAction==PorteurInnate.Key?PorteurInnate.Name:null,
            "items"=>TutorialAction=="item"?"Herbe médicinale":null,
            "move"=>TutorialAction=="move"?(rankCursor=="back"?"Confirmer":"Arrière"):null,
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
                glowingStyle.BgColor=AtlasOpen&&focus==atlasCore?Colors.Transparent:new Color("332638");glowingStyle.SetBorderWidthAll(2);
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
        if(dossier!=null)dossier.Pulse(visualClock,reduced);
        UpdateTutorialGlow();
        if(!automatic||!TutorialModal)return;
        if((autoWait-=dt)>0)return;
        if(phase=="tutorial-guard")Next();
        else if(AtlasOpen)AdvanceAtlasLesson();
        else if(CurrentLesson?.Trigger!=null)OpenEnemyAtlas();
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
            "move"=>panel=="move"?"Choisis Arrière puis confirme. Le déplacement consomme ton action.":
                "Les rangs déterminent la portée des attaques. Choisis Se déplacer.",
            PorteurInnate.Key=>panel=="target"?"Clique sur le loup pour confirmer la cible.":
                panel=="skills"?"Choisis Perce-nuit : dégâts magiques et récupération de 50 % des dégâts en PV.":
                "Ouvre Talents pour utiliser Perce-nuit, ton premier talent inné.",
            "item"=>panel=="target"?"Clique sur le Porteur pour lui faire utiliser l’herbe.":
                panel=="items"?"Choisis l’Herbe médicinale : elle restaure jusqu’à 20 PV.":"Ouvre Objets pour utiliser l’herbe récoltée.",
            ClearingEncounter.InspectAction=>"Le loup est désormais analysé. Clique sur lui pour ouvrir sa fiche.",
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

    private void DrawProfileLesson()
    {
        if(profileLesson<0||AtlasOpen)return;
        Box(365,674,942,136,new Color("171326f4"));
        string title=profileLesson<DossierLessonCount?
            $"APPRENTISSAGE · L’ANALYSE  {profileLesson+1}/{DossierLessonCount}":"APPRENTISSAGE · L’ANALYSE";
        LabelAt(title,386,705,19,gold,900);
        var explanation=CurrentLesson?.Explanation ??
            "Certaines compétences permettent d’analyser les ennemis. Tant qu’un ennemi est inconnu, sa fiche détaillée ne peut pas être consultée. L’analyse la révèle.";
        DrawWrapped(explanation,386,734,CurrentLesson?.Trigger!=null?900:675,19,23,ink);
    }
}
