using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Domain.Combats;
using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Runs;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Application.Common.Exceptions;

public partial class SideBattle
{
    // Exercise the real Control, including drawing and button routing, on disposable training encounters.
    private bool checkingDraw;
    private async Task VerifyCombatPages()
    {
        var original=preset;
        async Task DrawPage(string expected)
        {
            if(panel!=expected)throw new Exception($"Écran attendu {expected}, obtenu {panel} ({phase}, {hint}).");
            checkingDraw=true;
            QueueRedraw();
            for(int i=0;i<4 && checkingDraw;i++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            if(checkingDraw)throw new Exception($"Tracé Godot incomplet pour {expected}.");
        }
        void FinishReplay()
        {
            for(int i=0;i<100 && duration>0;i++)Next();
            if(phase!="ready" || busy)throw new Exception("Retour au choix de combat incomplet.");
        }
        void CommandKey(Key key)=>_UnhandledInput(new InputEventKey{Pressed=true,Keycode=key});
        Reset(BattleCharsetReference.Analysis);
        FinishReplay();
        await DrawPage("");
        CommandKey(Key.I);
        await DrawPage("analysis");
        var firstProfile=inspecting;
        CommandKey(Key.Right);
        if(firstProfile==inspecting)throw new Exception("Le changement de fiche doit suivre l’ordre des ennemis.");
        CommandKey(Key.Escape);
        CommandKey(Key.O);
        await DrawPage("items");
        CommandKey(Key.Enter);
        await DrawPage("target");
        if(!portraitTargets.Any(p=>p.Id==keyboardTarget && p.Bounds.Position.X>=HorizonLayout.Party(0,party.Length).Position.X-1 && UnitAt(p.Bounds.GetCenter())==keyboardTarget))
            throw new Exception("Les alliés doivent rester ciblables par le portrait.");
        if(AttackTargetSelection||view.Enemies.Any(e=>GaugeFor(e.Combatant).Visible))
            throw new Exception("Le choix d'un soin ne doit pas révéler les jauges ennemies.");
        CommandKey(Key.Escape);
        if(panel!=""||selection!=null)throw new Exception("Échap doit annuler le ciblage et rendre les raccourcis d’action.");
        CommandKey(Key.D);
        await DrawPage("move");
        CommandKey(Key.Escape);
        CommandKey(Key.T);
        await DrawPage("skills");
        if(reading==null || actionCards[reading].Body!=PorteurInnate.Description)
            throw new Exception("Description de Perce-nuit incorrecte.");
        var shown=Active!.Combatant.Skills.Single(s=>s.Key==PorteurInnate.Key);
        if(shown.Magnitude?.EstimatedDamage is not >0 || actionCards[reading].Magnitudes?.SequenceEqual(SkillCardMagnitude.Lines(shown.Magnitude))!=true)
            throw new Exception("Carte puissance et dégâts estimés incorrecte.");
        GD.Print("SPELL_MAGNITUDE_CARD_OK");

        CommandKey(Key.Enter);
        await DrawPage("target");
        var guarded=view.Enemies.ElementAt(1).Combatant.Id;
        if(!AttackTargetSelection||!GaugeFor(view.Enemies.Single(e=>e.Combatant.Id==keyboardTarget).Combatant).Visible)
            throw new Exception("Le choix de la cible d'un talent de dégâts doit révéler sa jauge.");
        if(selection?.Previews?.FirstOrDefault(p=>p.TargetId==keyboardTarget) is not {Amount:18,CasterHeal:9} ||
           selection.Previews.FirstOrDefault(p=>p.TargetId==guarded) is not {GuardAbsorbed:>0,Amount:0,CasterHeal:0})
            throw new Exception("Prévision de soin ou de garde invalide.");
        CommandKey(Key.Enter);
        for(int i=0;i<100&&duration>0&&!(phase=="action"&&cue?.SkillKey=="skill.porteur.perce-nuit");i++)Next();
        if(phase!="action"||cue?.SkillKey!="skill.porteur.perce-nuit")
            throw new Exception("Perce-nuit : passage de dessin de combat introuvable.");
        // Exercise the real CanvasItem before, then after contact, not only
        // the static target screen or the atlas manifest.
        AdvanceReplayTime(contactAt*.65f);
        await DrawPage("");
        AdvanceReplayTime(contactAt-elapsed+.12f);
        if(!hit)throw new Exception("La pose d'impact n'a pas suivi le contact de Perce-nuit.");
        await DrawPage("");
        GD.Print("BATTLE_EFFECT_DRAW_OK : peinture réelle avant et après le contact de Perce-nuit.");
        FinishReplay();
        CommandKey(Key.P);
        FinishReplay();
        CommandKey(Key.R);
        await DrawPage("arts");
        CommandKey(Key.Enter);
        await DrawPage("target");
        if(HorizonRecipients.Count!=view.Enemies.Count)throw new Exception("Analyse doit présenter toutes les cibles avant l'ordre.");
        CommandKey(Key.Enter);FinishReplay();
        await DrawPage("");
        if(HorizonModalOpen||!view.Enemies.All(e=>e.CanInspect))
            throw new Exception("Analyse doit révéler chaque ennemi sans ouvrir automatiquement une fiche.");
        Profile(view.Enemies.First().Combatant.Id);
        await DrawPage("analysis");
        if(!HasAtlas)throw new Exception("La fiche révélée doit s’ouvrir volontairement.");
        if(view.Enemies.Any(u=>VisibleStatuses(u.Combatant).Any(e=>e.Key==ThomasTalents.Analyzed))||
           statusHits.Any(h=>h.Key==ThomasTalents.Analyzed))
            throw new Exception("Le marqueur de connaissance Analysé ne doit pas être présenté comme un état.");
        CommandKey(Key.Enter);
        await DrawPage("analysis");
        if(horizonTab!="Talents"||horizonDialog?.Tabs.ContainsKey("Statistiques")!=true)throw new Exception("Navigation entre les talents impossible.");
        var beforeTabBounds=horizonDialog.PanelBounds;
        horizonDialog.Tabs["Statistiques"].EmitSignal(Button.SignalName.Pressed);
        if(horizonDialog.PanelBounds!=beforeTabBounds)throw new Exception("La fiche ne doit pas revenir à une pleine hauteur transitoire entre deux onglets.");
        if(horizonTab!="Statistiques")throw new Exception("Statistiques inaccessibles.");
        CommandKey(Key.Escape);
        CommandKey(Key.P);
        FinishReplay();
        if(replay.Seals.Count!=0)throw new Exception("Un atelier générique a réintroduit un Sceau historique.");
        await DrawPage("");
        // A fresh disposable fight: the actual native talent button exposes the
        // engine's reason, is inspectable, and cannot open a target or spend HP.
        Reset(BattleCharsetReference.Analysis);
        FinishReplay();
        var lowManaSession=(SideBattleSession)session;
        var lowManaFight=lowManaSession.Run.RequireActiveTacticalCombat();
        var lowManaHero=lowManaFight.Allies.Single(u=>u.Id.Value==view.ActiveCombatantId);
        lowManaHero.SpendMana(lowManaHero.Mana);
        int lowManaHp=lowManaHero.CurrentVitality;
        view=TacticalCombatRuntimeDto.FromDomain(lowManaFight,
            Leds.GameEngine.Application.Combats.CombatItemHelper.GetUsableBattleItems(lowManaSession.Run,lowManaFight),
            lowManaSession.Run);
        replay=BattleReplay.Open(view,[]);RebuildPresentation();Controls();
        CommandKey(Key.T);
        await DrawPage("skills");
        var blocked=buttons.Single(b=>b.Text.StartsWith("Perce-nuit"));
        if(!blocked.Disabled||actionCards[blocked].Cost!="Mana insuffisant."||
            blocked.TooltipText!="Mana insuffisant.")
            throw new Exception("Le talent non finançable doit afficher explicitement Mana insuffisant.");
        reading=blocked;
        CommandKey(Key.Enter);
        await DrawPage("skills");
        if(selection!=null||lowManaHero.Mana!=0||lowManaHero.CurrentVitality!=lowManaHp)
            throw new Exception("Le talent non finançable a ouvert un choix ou consommé des ressources.");
        try
        {
            await lowManaSession.Send(new(PorteurInnate.Key,lowManaHero.Id.Value,
                lowManaFight.Enemies.First().Id.Value,Confirm:true));
            throw new Exception("Une confirmation obsolète a permis de sacrifier de la vie.");
        }
        catch(ConflictException e) when(e.Message.Contains("Mana insuffisant")){}
        if(lowManaHero.Mana!=0||lowManaHero.CurrentVitality!=lowManaHp||
            lowManaFight.ActiveCombatantId!=lowManaHero.Id.Value)
            throw new Exception("Le refus de mana a modifié le combat.");
        GD.Print("COMBAT_MANA_NATIVE_OK : talent lisible, refus clavier et commande sans sacrifice.");
        Reset(BattleCharsetReference.Arts);
        FinishReplay();
        await DrawPage("");
        var blindStatus=roster.First(u=>u.Combatant.StatusEffects.Any(e=>e.Kind=="Blind")).Combatant;
        var blindEffect=blindStatus.StatusEffects.First(e=>e.Kind=="Blind");
        var statusBadge=statusHits.LastOrDefault(h=>h.Fighter==blindStatus.Id&&h.Key==blindEffect.Key)
            ??throw new Exception($"L’état Cécité ne dispose pas de zone interactive. Disponible : {StatusAvailable}, états : {string.Join(", ",blindStatus.StatusEffects.Select(s=>s.Key))}, zones : {string.Join(", ",statusHits.Select(s=>s.Key))}.");
        ClickCombatPoint(statusBadge.Bounds.GetCenter());
        if(!StatusOpen||inspecting!=blindStatus.Id||horizonDialog?.Tabs.ContainsKey("États")!=true)
            throw new Exception("Le véritable clic sur l’état n’ouvre pas l’onglet États du dossier.");
        await DrawPage("inspect");
        if(!StatusDescription(blindEffect).Any(x=>x.Length>20))
            throw new Exception("La fiche d’aveuglement doit utiliser le descriptif commun.");
        CommandKey(Key.Escape);
        if(StatusOpen||selection!=null||panel!="")
            throw new Exception("Fermer une fiche d’état doit rendre les actions sans en consommer.");
        var poison=new CombatantStatusEffectDto(CampaignStatusCatalog.PoisonKey,"Poison","DamageOverTime","None",
            7,3,false,21,3*CombatTime.TicksPerTurn,false,SignedPerTickAmount:-21,TickIntervalTurns:1,NextTickInTurns:1);
        var poisonText=string.Join(" ",StatusDescription(poison));
        if(!poisonText.Contains("-21 PV")||poisonText.Contains("Chaque cumul")||poisonText.Contains("Prochain déclenchement")||poisonText.Contains("sans remettre")||poisonText.Contains("avant garde")||
            StatusDuration(poison)!="3 tours restants")
            throw new Exception("Le descriptif doit refléter l’intensité cumulée et l’échéance réelle du poison.");
        GD.Print("BATTLE_STATUS_DETAIL_OK : clic réel, état individuel, durée/cumul, fermeture sans commande.");
        // A disposable reference with real Earth talents: route the actual command
        // through the normal menu, draw the lifted wall, then the contact and the
        // post-action replay badges. No test-only production rendering path.
        Reset(BattleCharsetReference.Earth);
        FinishReplay();
        CommandKey(Key.T);
        await DrawPage("skills");
        var wallButton=buttons.Single(b=>b.Text.StartsWith("Mur de terre")&&!b.Disabled);
        reading=wallButton;CommandKey(Key.Enter);
        if(panel=="target")CommandKey(Key.Enter);
        for(int i=0;i<100&&duration>0&&!(phase=="action"&&cue?.SkillKey==PorteurEarthTalents.Wall);i++)Next();
        if(phase!="action"||cue?.SkillKey!=PorteurEarthTalents.Wall||cue.Visual!=PorteurEarthTalents.WallBlastVisual)
            throw new Exception("Le vrai Mur de terre ne déclenche pas le rempart validé.");
        if(!cue.Impacts.Any(i=>i.AppliedEffects?.Any(e=>e.Key==CampaignStatusCatalog.ProtectionKey)==true)||
           !cue.Impacts.Any(i=>i.PeriodicEffectsAfter?.Any(e=>e.Key==PorteurEarthTalents.MarkKey)==true))
            throw new Exception("Mur de terre : protection ou Marque terrestre absente dans le replay réel.");
        AdvanceReplayTime(contactAt*.58f);await DrawPage("");
        AdvanceReplayTime(contactAt-elapsed+.12f);await DrawPage("");
        FinishReplay();await DrawPage("");
        var marked=roster.First(u=>u.Combatant.StatusEffects.Any(e=>e.Key==PorteurEarthTalents.MarkKey)).Combatant;
        var earthBadge=statusHits.LastOrDefault(h=>h.Fighter==marked.Id&&h.Key==PorteurEarthTalents.MarkKey)
            ??throw new Exception("La Marque terrestre n'a pas d'icône interactive commune.");
        ClickCombatPoint(earthBadge.Bounds.GetCenter());
        if(!StatusOpen||inspecting!=marked.Id)throw new Exception("Le clic sur le DoT doit ouvrir le dossier de sa cible, onglet États.");
        await DrawPage("inspect");CommandKey(Key.Escape);
        GD.Print("PORTEUR_EARTH_NATIVE_ACTION_OK : commande réelle, mur, contact, Protection et compteur DoT interactif.");
        // A fresh disposable Wind loadout for each real command. Each animation
        // is drawn in the native scene before and at authoritative contact.
        async Task<TacticalCombatEventDto> WindCast(string label,string key)
        {
            Reset(BattleCharsetReference.Wind);FinishReplay();
            CommandKey(Key.T);await DrawPage("skills");
            for(int j=0;j<4&&!buttons.Any(b=>b.Text.StartsWith(label)&&!b.Disabled);j++)
            {
                var next=buttons.FirstOrDefault(b=>b.Text.StartsWith("Suite"));
                if(next==null)break;
                next.EmitSignal(Button.SignalName.Pressed);await DrawPage("skills");
            }
            var button=buttons.Single(b=>b.Text.StartsWith(label)&&!b.Disabled);
            reading=button;CommandKey(Key.Enter);
            if(panel=="target")CommandKey(Key.Enter);
            for(int j=0;j<100&&duration>0&&!(phase=="action"&&cue?.SkillKey==key);j++)Next();
            if(phase!="action"||cue?.SkillKey!=key)throw new Exception("Le sort Vent n’est pas entré dans le replay réel : "+label);
            var action=cue;
            AdvanceReplayTime(contactAt*.65f);await DrawPage("");
            AdvanceReplayTime(contactAt-elapsed+.12f);await DrawPage("");
            FinishReplay();await DrawPage("");
            return action;
        }
        var slash=await WindCast("Taillade",PorteurWindTalents.Slash);
        if(slash.Visual!=PorteurWindTalents.SlashVisual||!slash.Impacts.Any(i=>i.PeriodicEffectsAfter?.Any(e=>e.Key==CampaignStatusCatalog.BleedingKey)==true))
            throw new Exception("Taillade 01A / Saignement : impact ou DoT manquant.");
        var bleedTarget=roster.First(u=>u.Combatant.StatusEffects.Any(e=>e.Key==CampaignStatusCatalog.BleedingKey)).Combatant;
        var bleedBadge=statusHits.LastOrDefault(h=>h.Fighter==bleedTarget.Id&&h.Key==CampaignStatusCatalog.BleedingKey)
            ??throw new Exception("Saignement doit employer le badge DoT commun.");
        ClickCombatPoint(bleedBadge.Bounds.GetCenter());
        if(!StatusOpen||inspecting!=bleedTarget.Id)throw new Exception("La fiche de Saignement est inaccessible.");
        await DrawPage("inspect");CommandKey(Key.Escape);
        var sweep=await WindCast("Perce-nuit",PorteurInnate.Key);
        if(!IsSweepingPerce(sweep)||sweep.ThreatenedTargetIds?.Count!=3||sweep.Impacts.Any(i=>i.CombatantId==sweep.ActorId&&i.VitalityDelta<0))
            throw new Exception("Vent embrasé doit frapper tous les ennemis sans soin du Porteur.");
        var tail=await WindCast("Vent arrière",PorteurWindTalents.Tailwind);
        if(tail.Visual!=PorteurWindTalents.TailwindVisual||tail.RankChanges?.Count>0||
           tail.ThreatenedTargetIds?.Count!=4||tail.Impacts.Count(i=>i.AppliedEffects?.Any(e=>e.Key==CampaignStatusCatalog.HasteKey)==true)!=4)
            throw new Exception("Vent arrière : quatre Célérités, pas de changement de rang.");
        GD.Print("PORTEUR_WIND_NATIVE_ACTION_OK : Taillade, Saignement interactif, Vent embrasé sans soin, Vent arrière sans déplacement réel.");
        async Task<TacticalCombatEventDto> MinaEarthCast(string label,string key)
        {
            Reset(BattleCharsetReference.MinaEarth);FinishReplay();
            if(Active?.Combatant.SourceDefinitionKey!="character.mina")
                throw new Exception("Le test Renforcement doit commencer avec Mina.");
            CommandKey(Key.T);await DrawPage("skills");
            for(int j=0;j<4&&!buttons.Any(b=>b.Text.StartsWith(label)&&!b.Disabled);j++)
            {
                var next=buttons.FirstOrDefault(b=>b.Text.StartsWith("Suite"));
                if(next==null)break;
                next.EmitSignal(Button.SignalName.Pressed);await DrawPage("skills");
            }
            var button=buttons.Single(b=>b.Text.StartsWith(label)&&!b.Disabled);
            reading=button;CommandKey(Key.Enter);
            if(panel=="target")CommandKey(Key.Enter);
            for(int j=0;j<100&&duration>0&&!(phase=="action"&&cue?.SkillKey==key);j++)Next();
            if(phase!="action"||cue?.SkillKey!=key)throw new Exception("Le talent de Mina n’est pas entré dans le replay réel : "+label);
            var action=cue;
            AdvanceReplayTime(contactAt*.65f);await DrawPage("");
            AdvanceReplayTime(contactAt-elapsed+.12f);await DrawPage("");
            FinishReplay();await DrawPage("");
            return action;
        }
        var rengorgement=await MinaEarthCast("Rengorgement",MinaEarthTalents.Rengorgement);
        if(!rengorgement.Impacts.Any(i=>i.AppliedEffects?.Any(e=>e.Key==CampaignStatusCatalog.GalvanizedKey)==true))
            throw new Exception("Rengorgement doit rendre Galvanisé via le catalogue commun.");
        var frappe=await MinaEarthCast("Frappe terrestre",MinaEarthTalents.Strike);
        if(frappe.ThreatenedTargetIds?.Count!=3||frappe.Visual!=TacticalActionVisual.MinaBear)
            throw new Exception("Frappe terrestre doit viser les trois adversaires.");
        var golem=await MinaEarthCast("Golem de terre",MinaEarthTalents.Golem);
        var summoned=view.Allies.Single(u=>MinaEarthTalents.IsGolem(u.Combatant.SourceDefinitionKey));
        if(golem.SpawnedId!=summoned.Combatant.Id||summoned.Combatant.CurrentVitality!=100||summoned.Combatant.Guard!=20||
           view.InitiativeOrder.Contains(summoned.Combatant.Id)||party.Length!=4||!seats.Any(s=>s.Figure=="mina-earth-golem"))
            throw new Exception("Golem : placement, garde, initiative ou rendu incorrect.");
        // A fifth combat figure must never become a fifth controllable hero; all
        // four actual heroes and enemies finish their normal initiatives.
        for(int j=0;j<12&&view.Allies.Any(u=>MinaEarthTalents.IsGolem(u.Combatant.SourceDefinitionKey)&&u.Combatant.CurrentVitality>0);j++)
        {
            if(phase!="ready"||Active==null)break;
            CommandKey(Key.P);FinishReplay();await DrawPage("");
        }
        if(view.Allies.Any(u=>MinaEarthTalents.IsGolem(u.Combatant.SourceDefinitionKey)&&u.Combatant.CurrentVitality>0))
            throw new Exception("Le golem temporaire n’a pas disparu après deux tours de Mina.");
        Reset(BattleCharsetReference.MinaEarth);FinishReplay();CommandKey(Key.P);FinishReplay();
        if(Active?.Combatant.SourceDefinitionKey!="character.player.self")throw new Exception("Matérialisation : le Porteur doit jouer après Mina.");
        CommandKey(Key.T);await DrawPage("skills");
        var supportWall=buttons.Single(b=>b.Text.StartsWith("Mur de terre")&&!b.Disabled);reading=supportWall;CommandKey(Key.Enter);
        if(panel=="target")CommandKey(Key.Enter);
        for(int j=0;j<100&&duration>0&&!(phase=="action"&&cue?.SkillKey==PorteurEarthTalents.Wall);j++)Next();
        if(cue?.MinaSupportId is null||cue.Impacts.Count(i=>i.NonVitalityEffectsAfter?.Any(e=>e.Key==CampaignStatusCatalog.ProtectionKey&&e.Stacks==2)==true)!=4)
            throw new Exception("Matérialisation : renfort du Mur et deux charges de Protection attendues sur les quatre héros.");
        AdvanceReplayTime(contactAt*.65f);await DrawPage("");AdvanceReplayTime(contactAt-elapsed+.12f);await DrawPage("");
        FinishReplay();
        GD.Print("MINA_EARTH_NATIVE_ACTION_OK : trois commandes, golem temporaire sans tour, retour en jeu et renfort du Mur de terre.");
        Reset(BattleCharsetReference.MinaWind);FinishReplay();
        CommandKey(Key.T);await DrawPage("skills");
        var echoButton=buttons.Single(b=>b.Text.StartsWith("Rémanence")&&!b.Disabled);reading=echoButton;CommandKey(Key.Enter);
        if(panel=="target")CommandKey(Key.Enter);
        for(int j=0;j<100&&duration>0&&!(phase=="action"&&cue?.SkillKey==MinaCombatKit.StandProud);j++)Next();
        if(cue?.Visual!=TacticalActionVisual.MinaBear||cue.MinaWindEcho!=true)
            throw new Exception("Couperets doit conserver exactement la piste de Rémanence avec les lames supplémentaires.");
        AdvanceReplayTime(contactAt*.65f);await DrawPage("");AdvanceReplayTime(contactAt-elapsed+.12f);await DrawPage("");FinishReplay();

        Reset(BattleCharsetReference.MinaWind);FinishReplay();CommandKey(Key.T);await DrawPage("skills");
        var torrent=buttons.Single(b=>b.Text.StartsWith("Tourbillon")&&!b.Disabled);reading=torrent;
        var card=Active!.Combatant.Skills.Single(s=>s.Key==MinaWindTalents.Whirlwind).Magnitude;
        if(card?.Hits!=2||card.MaxHits!=4||card.EstimatedDamageMax<=card.EstimatedDamage||
           !SkillCardMagnitude.Lines(card).Any(l=>l.Contains("2–4 coups")))
            throw new Exception("Prison de vent : le panneau doit montrer la fourchette réelle.");
        CommandKey(Key.Enter);if(panel=="target")CommandKey(Key.Enter);
        for(int j=0;j<100&&duration>0&&!(phase=="action"&&cue?.SkillKey==MinaWindTalents.Whirlwind);j++)Next();
        int resolvedStrikes=0;

        while(phase=="action"&&cue?.SkillKey==MinaWindTalents.Whirlwind)
        {
            if(cue.StrikeNumber!=++resolvedStrikes||cue.StrikeTotal is <2 or >4||cue.ThreatenedTargetIds?.Count!=3)
                throw new Exception("Prison de vent : impacts et cibles autoritaires attendus.");

            bool more=cue.StrikeNumber<cue.StrikeTotal;
            AdvanceReplayTime(contactAt*.65f);await DrawPage("");
            AdvanceReplayTime(contactAt-elapsed+.12f);await DrawPage("");
            var want=FloatingFeedbackTargets(cue);
            if(feedbackComboContinues!=more||want.Length!=readouts.Count||want.Any(g=>
                !readouts.Single(r=>r.Target==g.Id).Lines.SequenceEqual(g.Lines))||buttons.Count!=0)
                throw new Exception("Tourbillon : chaque impact doit garder ses propres résultats à son propre contact.");
            if(want.Any(g=>g.Lines.Any(l=>l.ImpactDamage))&&
               !PositionImpactReadouts(FeedbackAge,impactHold,reduced).Any(r=>r.Line.ImpactDamage&&r.Alpha>.98f))
                throw new Exception("Tourbillon : le chiffre réel doit apparaître dès le contact de chaque frappe.");
            Next();
        }
        if(resolvedStrikes is <2 or >4)throw new Exception("Prison de vent : deux à quatre vraies frappes attendues.");
        FinishReplay();
        bool drewRecovery=false;
        for(int j=0;j<7&&!drewRecovery;j++)
        {
            CommandKey(Key.P);
            for(int step=0;step<100&&duration>0;step++)
            {
                if(phase=="action"&&cue?.Impacts.Any(i=>i.PeriodicEffect?.EffectKey==MinaWindTalents.BlessedWounds&&i.ManaRestored>0)==true)
                {
                    var beneficiary=cue.Impacts.First(i=>i.PeriodicEffect?.EffectKey==MinaWindTalents.BlessedWounds);
                    if(beneficiary.VitalityDelta>=0||!ImpactLines(beneficiary,false).Any(l=>l.Text.Contains("PM")))
                        throw new Exception("Plaies bénies : les vrais résultats PV et PM doivent suivre le tick.");
                    AdvanceReplayTime(contactAt*.65f);await DrawPage("");AdvanceReplayTime(contactAt-elapsed+.12f);await DrawPage("");
                    drewRecovery=true;
                }
                Next();
            }
            FinishReplay();
        }
        if(!drewRecovery)throw new Exception("Plaies bénies : retour PV et PM absent dans le replay de l’action réelle.");
        GD.Print("MINA_WIND_NATIVE_ACTION_OK : Rémanence inchangée, Tourbillon 02A, impacts multiples, soin et mana sur le tick réel.");
        async Task<TacticalCombatEventDto> DarkCast(string label,string key)
        {
            if(Active?.Combatant.SourceDefinitionKey!="character.mina")throw new Exception("Le test Obscurité attend Mina.");
            CommandKey(Key.T);await DrawPage("skills");
            for(int j=0;j<4&&!buttons.Any(b=>b.Text.StartsWith(label)&&!b.Disabled);j++)
            {
                var next=buttons.FirstOrDefault(b=>b.Text.StartsWith("Suite"));
                if(next==null)break;
                next.EmitSignal(Button.SignalName.Pressed);await DrawPage("skills");
            }
            var button=buttons.Single(b=>b.Text.StartsWith(label)&&!b.Disabled);
            reading=button;CommandKey(Key.Enter);
            if(panel=="target")CommandKey(Key.Enter);
            for(int j=0;j<100&&duration>0&&!(phase=="action"&&cue?.SkillKey==key);j++)Next();
            if(cue?.SkillKey!=key)throw new Exception("Talent Obscurité absent du replay : "+label);
            var result=cue;
            AdvanceReplayTime(contactAt*.65f);await DrawPage("");AdvanceReplayTime(contactAt-elapsed+.12f);await DrawPage("");
            return result;
        }
        Reset(BattleCharsetReference.MinaDark);FinishReplay();
        var darkEcho=await DarkCast("Rémanence",MinaCombatKit.StandProud);
        if(darkEcho.Visual!=TacticalActionVisual.MinaBear)throw new Exception("Ombre d’Ourson a remplacé Rémanence.");
        bool darkEchoSeen=false;
        for(int j=0;j<100&&duration>0;j++)
        {
            if(cue?.SkillKey==MinaDarkTalents.EchoSkill)
            {
                if(!cue.Automatic||!cue.Impacts.Any(i=>i.VitalityDelta>0))throw new Exception("Ombre d’Ourson doit avoir un impact réel.");
                AdvanceReplayTime(contactAt*.65f);await DrawPage("");AdvanceReplayTime(contactAt-elapsed+.12f);await DrawPage("");darkEchoSeen=true;
            }
            Next();
        }
        FinishReplay();if(!darkEchoSeen)throw new Exception("L’ombre d’Ourson est absente.");
        Reset(BattleCharsetReference.MinaDark);FinishReplay();
        var mark=await DarkCast("Marque des ombres",MinaDarkTalents.MarkSkill);
        if(!mark.Impacts.Any(i=>i.AppliedEffects?.Any(s=>s.Key==MinaDarkTalents.MarkKey)==true))throw new Exception("Le sceau n’existe pas dans le moteur.");
        FinishReplay();await DrawPage("");
        bool burst=false;
        for(int j=0;j<12&&!burst;j++)
        {
            CommandKey(Key.P);
            for(int k=0;k<100&&duration>0;k++)
            {
                if(cue?.SkillKey==MinaDarkTalents.BurstSkill)
                {
                    if(cue.ThreatenedTargetIds?.Count!=3||!cue.Impacts.Any(i=>i.VitalityDelta>0))throw new Exception("Le sceau doit frapper les ennemis.");
                    AdvanceReplayTime(contactAt*.65f);await DrawPage("");AdvanceReplayTime(contactAt-elapsed+.12f);await DrawPage("");burst=true;
                }
                Next();
            }
            FinishReplay();
        }
        if(!burst)throw new Exception("La marque n’a pas explosé.");
        Reset(BattleCharsetReference.MinaDark);FinishReplay();
        var vows=await DarkCast("Vœux sombres",MinaDarkTalents.VowsSkill);
        if(!vows.Impacts.Any(i=>i.CombatantId==vows.ActorId&&i.VitalityDelta==14&&i.AppliedEffects?.Any(s=>s.Key==MinaDarkTalents.VowsKey)==true))
            throw new Exception("Vœux sombres : sacrifice et effet durable attendus.");
        FinishReplay();await DrawPage("");
        bool attacked=false,prayer=false;
        for(int j=0;j<26&&!prayer;j++)
        {
            if(!attacked&&Active?.Combatant.SourceDefinitionKey=="character.mina")
            {
                var attack=await DarkCast("Rémanence",MinaCombatKit.StandProud);
                if(!attack.Impacts.Any(i=>i.CombatantId==attack.ActorId&&i.VitalityDelta==3)||
                   !attack.Impacts.Any(i=>i.AppliedEffects?.Any(s=>s.Key==CampaignStatusCatalog.PoisonKey)==true))
                    throw new Exception("Sombrer dans la folie doit payer une fois et appliquer Poison.");
                attacked=true;
            }
            else CommandKey(Key.P);
            for(int k=0;k<100&&duration>0;k++)
            {
                if(cue?.SkillKey==MinaDarkTalents.PrayerSkill)
                {
                    if(!cue.Impacts.Any(i=>i.VitalityDelta<0))throw new Exception("Prière du dernier souffle doit restituer les PV sacrifiés.");
                    AdvanceReplayTime(contactAt*.65f);await DrawPage("");AdvanceReplayTime(contactAt-elapsed+.12f);await DrawPage("");prayer=true;
                }
                Next();
            }
            FinishReplay();
        }
        if(!attacked||!prayer)throw new Exception("Vœux sombres : l’attaque ou la restitution manque.");
        GD.Print("MINA_DARK_NATIVE_ACTION_OK : Ombre séparée, sceau 02A, Vœux sombres, Poison canonique et Prière.");
        async Task<TacticalCombatEventDto> HizumiCast(string label,string key,Func<Guid>? selectTarget=null,string preset=BattleCharsetReference.HizumiLight)
        {
            Reset(preset);FinishReplay();
            if(Active?.Combatant.SourceDefinitionKey!="character.mane")throw new Exception("Le test Lumière attend Hizumi.");
            CommandKey(Key.T);await DrawPage("skills");
            for(int j=0;j<4&&!buttons.Any(b=>b.Text.StartsWith(label)&&!b.Disabled);j++)
            {
                var next=buttons.FirstOrDefault(b=>b.Text.StartsWith("Suite"));
                if(next==null)break;
                next.EmitSignal(Button.SignalName.Pressed);await DrawPage("skills");
            }
            var button=buttons.Single(b=>b.Text.StartsWith(label)&&!b.Disabled);reading=button;CommandKey(Key.Enter);
            if(panel=="target")
            {
                if(selectTarget!=null)keyboardTarget=selectTarget();
                CommandKey(Key.Enter);
            }
            for(int j=0;j<100&&duration>0&&!(phase=="action"&&cue?.SkillKey==key);j++)Next();
            if(cue?.SkillKey!=key)throw new Exception("Commande Lumière absente : "+label);
            var result=cue;
            AdvanceReplayTime(contactAt*.65f);await DrawPage("");AdvanceReplayTime(contactAt-elapsed+.12f);await DrawPage("");
            return result;
        }
        var prayerHeal=await HizumiCast("Prière",HizumiLightTalents.Prayer,()=>view.Allies.First(u=>u.Combatant.SourceDefinitionKey=="character.player.self").Combatant.Id);
        var healed=prayerHeal.Impacts.Single(i=>i.VitalityDelta<0);
        if(!paint.TrackIds(healed.CombatantId).Contains(ResourceRestorationVisuals.Health)||
            healed.PeriodicEffectsAfter?.Single(e=>e.Key==CampaignStatusCatalog.PoisonKey).Stacks!=1||
            healed.PeriodicEffectsAfter?.Any(e=>e.Key==CampaignStatusCatalog.RecoveryKey)!=true)
            throw new Exception("Prière doit rendre les PV, retirer une charge, appliquer Récupération et dessiner les étoiles communes.");
        FinishReplay();
        var prayerAttack=await HizumiCast("Prière",HizumiLightTalents.Prayer,()=>view.Enemies.First().Combatant.Id);
        var damage=prayerAttack.Impacts.Single(i=>i.VitalityDelta>0);
        if(!paint.TrackIds(damage.CombatantId).Contains(ResourceRestorationVisuals.Damage))throw new Exception("Étoiles rouges de Prière absentes.");
        FinishReplay();
        var halo=await HizumiCast("Halo de lumière",HizumiLightTalents.Halo);
        if(halo.Visual!="hizumi-halo-dawn"||halo.Impacts.Count(i=>i.VitalityDelta<0)!=4||
           halo.Impacts.Count(i=>i.VitalityDelta>0)!=3||
           halo.Impacts.Where(i=>i.VitalityDelta<0).Any(i=>!paint.TrackIds(i.CombatantId).Contains(ResourceRestorationVisuals.Health))||
           halo.Impacts.Where(i=>i.VitalityDelta>0).Any(i=>!paint.TrackIds(i.CombatantId).Contains(ResourceRestorationVisuals.Damage)))
            throw new Exception("Halo 03A : quatre soins et trois impacts réels de Lumière de l’aube.");
        FinishReplay();
        GD.Print("HIZUMI_LIGHT_NATIVE_ACTION_OK : Prière allié et ennemi, Récupération, halo 03A et impacts Lumière.");
        var ward=await HizumiCast("Bouclier aqueux",HizumiWaterTalents.Shield,()=>view.Allies.First(u=>u.Combatant.SourceDefinitionKey=="character.player.self").Combatant.Id,BattleCharsetReference.HizumiWater);
        if(ward.Visual!="hizumi-water-shield"||ward.Impacts.Count(i=>i.GuardGranted>0)!=1||
            ward.Impacts.Any(i=>i.VitalityDelta!=0||i.ManaRestored>0))throw new Exception("Le bouclier aqueux doit offrir de la garde, pas de soin.");
        FinishReplay();
        var concentrate=await HizumiCast("Sérénité",HizumiWaterTalents.Serenity,null,BattleCharsetReference.HizumiWater);
        if(concentrate.Visual!="hizumi-serenity"||!concentrate.Impacts.Any(i=>i.NonVitalityEffectsAfter?.Any(e=>e.Key==HizumiWaterTalents.FocusKey)==true))
            throw new Exception("Concentré absent de la projection.");
        FinishReplay();
        var wave=await HizumiCast("Vague",HizumiWaterTalents.Wave,null,BattleCharsetReference.HizumiWater);
        if(wave.Visual!="hizumi-wave"||wave.Impacts.Count(i=>i.GuardGranted>0)!=4||
            wave.Impacts.Count(i=>i.VitalityDelta>0)!=3||wave.Impacts.Any(i=>i.VitalityDelta<0))
            throw new Exception("Vague 05A : quatre gardes réelles et trois impacts Eau.");
        FinishReplay();
        GD.Print("HIZUMI_WATER_NATIVE_ACTION_OK : bouclier 01B, Concentré et vague 05A sur sept cibles.");
        Reset(original);
        GD.Print("BATTLE_NOCTURNE_OK : rang, Perce-nuit, garde, soin, Analyse, profil, branche et Sceau.");
    }

    private void VerifyEnemyGauges()
    {
        if(labels.Count!=3||labels.Values.Any(b=>b.Size.X>190||b.Size.Y>48))
            throw new Exception("L’atelier conserve les panneaux ennemis permanents.");
        var enemy=view.Enemies.First().Combatant with
            { MaxVitality=100,CurrentVitality=66,Guard=0,Mana=18,MaxMana=30 };
        if(GaugeFor(enemy).Visible || GaugeFor(enemy with {CurrentVitality=25,Guard=1}).Visible)
            throw new Exception("Le repos, les PV critiques et la garde ne doivent pas révéler de jauge.");
        Attack();
        var legal=selection!.Targets;
        // Test a genuinely legal enemy in the same selection used by the HUD.
        enemy=enemy with {Id=legal[0]};
        var detail=GaugeFor(enemy);
        if(!AttackTargetSelection||!detail.Visible||!detail.ManaVisible||
           !Mathf.IsEqualApprox(detail.Life,.66f)||!Mathf.IsEqualApprox(detail.Mana,.6f)||
           !GaugeFor(enemy with {CurrentVitality=25}).Critical||
           GaugeFor(enemy with {CurrentVitality=26}).Critical||
           GaugeFor(enemy with {MaxMana=0,Mana=0}).ManaVisible||
           GaugeFor(enemy with {Mana=0}) is not {ManaVisible:true,Mana:0})
            throw new Exception("Jauges de sélection, seuil critique ou réserve vide incorrects.");
        if(GaugeFor(enemy with {CurrentVitality=0})!=default||GaugeFor(enemy with {Id=Guid.NewGuid()})!=default||
           GaugeFor(view.Allies.First().Combatant)!=default)
            throw new Exception("Jauges interdites pour les K.O., les cibles illégales ou les alliés.");
        var original=phase;
        foreach(var state in new[]{"action","enemy-choice","turn","verdict"})
        {
            phase=state;
            if(GaugeFor(enemy with {CurrentVitality=5,Guard=1}).Visible)
                throw new Exception("Jauge visible hors sélection : "+state);
        }
        phase=original;
        busy=true;
        if(GaugeFor(enemy).Visible)throw new Exception("Jauge pendant la confirmation de commande.");
        busy=false;
        if(keyboardTarget!=legal[0])throw new Exception("Première cible au clavier invalide.");
        _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.Left});
        if(keyboardTarget!=legal[^1])throw new Exception("Retour à la dernière cible invalide.");
        var point=GetGlobalTransformWithCanvas()*cameraPose*frames[legal[0]].Bounds.GetCenter();
        _UnhandledInput(new InputEventMouseMotion{Position=point});
        if(keyboardTarget!=legal[0])throw new Exception("Le survol ne reprend pas la main.");
        _UnhandledInput(new InputEventMouseMotion{Position=Vector2.Zero});
        if(keyboardTarget!=legal[0])throw new Exception("La cible doit rester stable hors de la zone de ciblage.");
        Browse("");
        if(AttackTargetSelection||GaugeFor(enemy).Visible)
            throw new Exception("La jauge ne s'efface pas immédiatement après l'annulation.");

        var landed=new TacticalImpactDto(enemy.Id,21,false);
        var critical=landed with {Critical=true,Effectiveness="Weak"};
        var guarded=landed with {VitalityDelta=0,GuardAbsorbed=21};
        var heal=landed with {VitalityDelta=-21};
        var periodic=landed with {PeriodicEffect=new("Poison",[enemy.Id])};
        var capacity=landed with {VitalityCapacityOnly=true};
        var missed=landed with {Missed=true};
        var dodged=landed with {Dodged=true};
        var immune=landed with {Effectiveness="Immune"};
        var partialGuard=landed with {GuardAbsorbed=9};
        if(ImpactLines(landed,false).SingleOrDefault()?.Text!="-21 PV"||
           !ImpactLines(critical,false).Any(l=>l.Text=="-21 PV")||
           !ImpactLines(critical,false).Any(l=>l.Text.Contains("Coup critique"))||
           ImpactLines(guarded,false).Single().Text!="21 absorbés"||
           !ImpactLines(partialGuard,false).Any(l=>l.Text=="-21 PV")||
           !ImpactLines(partialGuard,false).Any(l=>l.Text=="9 absorbés")||
           ImpactLines(heal,false).Single().Text!="+21 PV"||
           ImpactLines(periodic,false).SingleOrDefault()?.Text!="-21 PV"||
           ImpactLines(capacity,false).Any()||
           ImpactLines(missed,false).Single().Text!="Raté"||
           ImpactLines(dodged,false).Single().Text!="Esquive"||
           ImpactLines(immune,false).Single().Text!="Intouchable"||
           !ImpactLines(landed with{Effectiveness="Weak"},false).Select(l=>l.Text).SequenceEqual(["Faible","-21 PV"])||
           !ImpactLines(landed with{Effectiveness="Resistant"},false).Select(l=>l.Text).SequenceEqual(["Résisté","-21 PV"])||
           !Readout(landed).Contains("-21 PV")||!Readout(guarded).Contains("21 absorbés"))
            throw new Exception("Les impacts résolus doivent afficher leurs dégâts, soins et garde près de la cible, sans inventer de dégâts.");
        var tick=TacticalCombatEventDto.Tick(enemy.Id,"Loup",[periodic with{PeriodicEffect=new("Poison",[enemy.Id])}]);
        var snapshot=TacticalCombatEventDto.Tick(enemy.Id,"Loup",[capacity]);
        var regen=new TacticalImpactDto(enemy.Id,0,false,PeriodicEffect:new("Régénération du mana",[enemy.Id],"combat.mana-regeneration"),ManaRestored:5);
        var groupedTurn=TurnManaPresentation.Coalesce([tick with{Impacts=[periodic,regen]},TacticalCombatEventDto.Turn(enemy.Id,"Loup")]);
        var playerTurn=TurnManaPresentation.Coalesce([tick with{Impacts=[regen]}]);
        if(groupedTurn.Length!=2||groupedTurn[0].Impacts.Count!=1||groupedTurn[0].Impacts[0]!=periodic||
            groupedTurn[1].Kind!="Turn"||groupedTurn[1].Impacts.Single()!=regen||playerTurn.Length!=1||
            playerTurn[0].Kind!="Turn"||playerTurn[0].Impacts.Single()!=regen)
            throw new Exception("La régénération appartient à l’annonce du tour, sans rejouer les vrais ticks.");
        GD.Print("TURN_MANA_PRESENTATION_OK");
        if(!HasAudibleImpact(tick)||HasAudibleImpact(tick with{Impacts=[missed,dodged,immune,capacity,heal]})||ActionName(tick)!="Poison"||Readout(capacity)!=""||BattleMotionTiming.ReadoutRows(capacity)!=0||
           BattleMotionTiming.ReadoutRows(landed with{Effectiveness="Weak"})!=2||
           BattleMotionTiming.Present(snapshot,0,false).Total!=0)
            throw new Exception("Retour de combat : un tick purement technique doit être silencieux, un vrai tick nommé et la cadence identique aux lignes visibles.");
        var effect=new TacticalAppliedEffectDto("poison","Poison","DamageOverTime");
        var many=critical with{AppliedEffects=[effect,effect],GuardGranted=3,GuardAbsorbed=9};
        var mixed=tick with{Impacts=[many,many,heal with{CombatantId=view.Allies.First().Combatant.Id}]};
        var grouped=FeedbackTargets(mixed);
        if(grouped.Length!=2||grouped[0].Id!=enemy.Id||grouped[0].Lines.Count(l=>l.Text=="Poison")!=1||
           grouped[0].Lines.Count(l=>l.Text=="-21 PV")!=2||
           !Readout(many).Contains("3 garde")||!Readout(many).Contains("9 absorbés"))
            throw new Exception("Le retour ne doit ni répéter les libellés, ni perdre les vrais dégâts, soins et garde.");
        var analyzed=new TacticalAppliedEffectDto(ThomasTalents.Analyzed,"Analysé","StatModifier");
        var knowledge=tick with{Impacts=[landed with{AppliedEffects=[analyzed],ManaRestored=5}]};
        if(!FeedbackTargets(knowledge).Single().Lines.Any(l=>l.Text=="Analysé")||
            FloatingFeedbackTargets(knowledge).Single().Lines.Select(l=>l.Text).Contains("Analysé")||
            !FloatingFeedbackTargets(knowledge).Single().Lines.Any(l=>l.Text=="+5 PM")||
            BattleMotionTiming.ReadoutRows(knowledge.Impacts.Single())!=2)
            throw new Exception("Analysé doit rester dans le retour faisant foi/journal, sans texte flottant ; PM réels préservés.");
        var savedCamera=cameraPose;
        try
        {
            // Every target begins together at contact. Faster stagger
            // overlaps two adjacent elements but does not reduce their lifetime.
            LayoutImpactReadouts(mixed);
            float hold=BattleMotionTiming.Present(mixed,0,false).ImpactHold;
            var schedule=BattleMotionTiming.ReadoutClock(hold,readouts.Max(g=>ReadoutSlotCount(g.Lines)));
            var expected=FloatingFeedbackTargets(mixed).Single(g=>g.Id==enemy.Id).Lines;
            for(int i=0;i<expected.Length;i++)
            {
                var current=PositionImpactReadouts(ReadoutStartSlot(expected,i)*schedule.Interval+.35f*schedule.Lifetime,hold,false);
                var actual=current.Single(r=>r.Target==enemy.Id&&r.Index==i);
                int active=current.Count(r=>r.Target==enemy.Id);
                if(actual.Line!=expected[i]||actual.Text!=expected[i].FloatingText||actual.Alpha<.98f||
                    active<1||
                    current.SelectMany((g,j)=>current.Skip(j+1).Select(other=>g.Box.Intersects(other.Box))).Any(x=>x))
                    throw new Exception("Le retour par cible doit garder l'ordre et la lecture entière avec des débuts rapprochés, en parallèle.");
            }
            if(!expected.Take(3).Select(l=>l.FloatingText).SequenceEqual(["21","Faible","✦ Coup critique"])||
                heal.VitalityDelta!=-21||ImpactLines(heal,false).Single().FloatingText!="+21"||
                ImpactLines(guarded,false).Single().FloatingText!="21 absorbés"||
                ImpactLines(knowledge.Impacts.Single(),false).Single(l=>l.Text.Contains("PM")).FloatingText!="+5 PM"||
                PositionImpactReadouts(-.01f,hold,false).Length!=0||
                PositionImpactReadouts(hold+.01f,hold,false).Length!=0||
                Math.Abs(schedule.Lifetime-.92f)>.001f||schedule.Interval>=schedule.Lifetime||
                ReadoutOpacity(0)!=0||ReadoutOpacity(.35f)<.98f||ReadoutOpacity(1)!=0||
                ReadoutOffset(0,false,0,false).X>=0||ReadoutOffset(1,false,0,false).X<=0||
                ReadoutOffset(0,true,0,false).X<=0||
                ReadoutOffset(0,false,0,false).DistanceTo(ReadoutOffset(0,false,1,false)) is <60 or >80||
                ReadoutOffset(0,false,0,true)!=ReadoutOffset(0,false,1,true))
                throw new Exception("Durée intacte, arc, alternance, fondu et mouvement réduit des impacts incorrects.");
            // The second label stays absolutely still after the first fades.
            var stillDuring=PositionImpactReadouts(.75f*schedule.Lifetime,hold,true).Single(r=>r.Target==enemy.Id&&r.Index==2);
            var stillAfter=PositionImpactReadouts(1.05f*schedule.Lifetime,hold,true).Single(r=>r.Target==enemy.Id&&r.Index==2);
            if(stillDuring.Box!=stillAfter.Box)throw new Exception("Une ligne en mouvement réduit ne doit pas sauter après le fondu de la précédente.");
            // Even five concurrent targets (including absent recipients) remain
            // readable in screen coordinates at all supported camera zooms.
            var layout=tick with{Impacts=[..grouped.Select(g=>new TacticalImpactDto(g.Id,21,false)),
                ..Enumerable.Range(0,3).Select(_=>new TacticalImpactDto(Guid.NewGuid(),0,false,AppliedEffects:[effect]))]};
            LayoutImpactReadouts(layout);
            float duration=BattleMotionTiming.Present(layout,0,false).ImpactHold;
            foreach(var zoom in new[]{1f,1.075f,1.125f})
            {
                cameraPose=new Transform2D(new(zoom,0),new(0,zoom),Canvas*.5f*(1-zoom));
                var simultaneous=PositionImpactReadouts(duration*.35f,duration,false);
                if(simultaneous.Length!=5||simultaneous.Count(r=>r.Detached)!=3||
                    simultaneous.Any(g=>!new Rect2(Vector2.Zero,Canvas).Encloses(g.Box))||
                    simultaneous.SelectMany((g,i)=>simultaneous.Skip(i+1).Select(other=>g.Box.Intersects(other.Box))).Any(x=>x))
                    throw new Exception("Les impacts simultanés ne doivent pas se superposer ni sortir de l'écran.");
            }
            // K.O. remains an authoritative journal event, not a floating
            // label. If the projection is gone, retain the last real anchor.
            var lethal=tick with{Impacts=[landed with{Defeated=true}]};
            if(!FeedbackTargets(lethal).Single().Lines.Any(l=>l.Text=="K.O.")||
                FloatingFeedbackTargets(lethal).Single().Lines.Any(l=>l.Text=="K.O."))
                throw new Exception("Le K.O. doit rester dans le journal uniquement.");
            LayoutImpactReadouts(lethal);
            var frame=frames[enemy.Id];frames.Remove(enemy.Id);
            try
            {
                float lethalHold=BattleMotionTiming.Present(lethal,0,false).ImpactHold;
                var first=PositionImpactReadouts(lethalHold*.20f,lethalHold,false).Single();
                var last=PositionImpactReadouts(lethalHold*.70f,lethalHold,false).Single();
                if(first.Detached||last.Detached||first.Text!="21"||first.Line.Text!="-21 PV"||last.Text!="21"||
                    first.Origin!=last.Origin)
                    throw new Exception("Le dernier impact doit survivre à la disparition de son cadre.");
            }
            finally{frames[enemy.Id]=frame;}
            var strike1=TacticalCombatEventDto.Skill(enemy.Id,"Mina",MinaWindTalents.Whirlwind,"Tourbillon",
                enemy.Id,[landed with{Effectiveness="Weak",VitalityDelta=11}]) with{StrikeNumber=1,StrikeTotal=2};
            var strike2=strike1 with{StrikeNumber=2,Impacts=[landed with{VitalityDelta=7,Defeated=true}]};
            var combo=FloatingFeedbackTargets([strike1,strike2]).Single().Lines;
            if(!ContinuesFeedbackCombo(strike1,strike2)||ContinuesFeedbackCombo(strike2,strike1)||
                BattleMotionTiming.Present(strike1,0,false,true).ImpactHold<=0||
                !combo.Select(l=>l.FloatingText).SequenceEqual(["11","Faible","7"]))
                throw new Exception("Les deux frappes d'un même geste doivent garder tous leurs dégâts réels, sans K.O. et avec lecture à chaque contact.");
        }
        finally{cameraPose=savedCamera;readouts.Clear();}
        int journalBefore=journal.Count,queueBefore=queue.Count;
        if(queueBefore!=0)throw new Exception("Le test silencieux exige une frontière de tour.");
        Enqueue([snapshot with{Impacts=[new TacticalImpactDto(enemy.Id,0,false,NonVitalityEffectsAfter:enemy.StatusEffects.Where(s=>s.Kind is not ("DamageOverTime" or "HealOverTime")).ToArray())]}]);
        ReplayQuietSnapshots();
        if(queue.Count!=0||journal.Count!=journalBefore||phase!=original)
            throw new Exception("Un snapshot d'état ne doit déclencher ni bandeau ni journal.");
        GD.Print("BATTLE_FEEDBACK_NORMALIZED_OK : texte au contact réel, ordonnancement réel, cadence rapprochée, mouvement réduit, fondu et K.O. uniquement au journal.");
        GD.Print("ENEMY_GAUGES_OK : portraits, ciblage offensif uniquement, PV, PM, garde ; chiffres d’impact rétablis, prévision flottante masquée.");
    }

    // Ground, projected width and height independently evaluated in formation.ts @85f0aa28.
    private static void CheckLayout(string[] figures, int allies, Vector4[] expected)
    {
        var seats = figures.Select((key, i) => new BattleProjection.Seat(Guid.NewGuid(), i < allies, key,
            figures.Length == 7 ? i % 3 : 0, i < allies ? i : i - allies, false, key == "grand-mannequin")).ToArray();
        var frames = BattleProjection.Project(seats, new(1600, 900));
        for (int i = 0; i < seats.Length; i++)
        {
            var f = frames[seats[i].Id];
            var got = new Vector4(f.Foot.X, f.Foot.Y, f.Bounds.Size.X, f.Bounds.Size.Y);
            if (got.DistanceTo(expected[i]) > .01f) throw new Exception($"Projection {figures[i]} {got} ≠ {expected[i]}");
        }
    }

    private static void CheckUndergroundFloor(Vector2 canvas, float scale)
    {
        string[] figures=["porteur","mina","thomas","mane-canon","prologue-veilleur","prologue-particule","prologue-particule"];
        var original=figures.Select((figure,i)=>new BattleProjection.Seat(Guid.NewGuid(),i<4,figure,0,
            i<4?i:i-4,false,false)).ToArray();
        const BattleProjection.FloorProfile ground=BattleProjection.FloorProfile.PrologueUnderground;
        bool OnFloor(Vector2 p) => p.X>=.110f*canvas.X && p.X<=.890f*canvas.X
            && p.Y>=.4723f*canvas.Y && p.Y<=.750f*canvas.Y;
        void Check(BattleProjection.Seat[] formation)
        {
            var historical=BattleProjection.Project(formation,canvas,scale);
            var fixedFloor=BattleProjection.Project(formation,canvas,scale,ground);
            foreach(var seat in formation)
            {
                var old=historical[seat.Id];var now=fixedFloor[seat.Id];
                var artFoot=new Vector2(now.Bounds.GetCenter().X,now.Bounds.End.Y);
                if(!OnFloor(now.Foot)||!OnFloor(artFoot)||old.Bounds.Size!=now.Bounds.Size||
                   ((old.Foot-old.Bounds.Position)-(now.Foot-now.Bounds.Position)).LengthSquared()>.0001f)
                    throw new Exception($"Appui souterrain invalide : {seat.Figure}, rang {seat.Rank}, {now.Foot}/{artFoot}.");
            }
        }

        // Every assignment of seven slots to the three ranks (3^7). Alternate
        // live, KO, missing escort and boss-camera rosters to cover replay reflows.
        for(int variant=0;variant<2187;variant++)
        {
            int code=variant;
            var formation=original.Select(s=>{var ranked=s with {Rank=code%3};code/=3;return ranked;}).ToArray();
            Check(formation);
            Check([..formation.Take(6)]);
            int down=(variant/3)%7;
            Check(formation.Select((s,i)=>i==down?s with {Dead=true}:s).ToArray());
            if(variant%9==0)Check(formation.Select((s,i)=>i==4?s with {Boss=true}:s).ToArray());
        }

        var first=BattleProjection.Project(original,canvas,scale,ground);
        // Use the same geometry after a move: safe through the complete eased
        // interpolation, including the slight upward gait bob before landing.
        foreach(var seat in original)
            for(int rank=1;rank<=2;rank++)
            {
                var changed=original.Select(s=>s.Id==seat.Id?s with {Rank=rank}:s).ToArray();
                var last=BattleProjection.Project(changed,canvas,scale,ground);
                foreach(var id in first.Keys)
                    for(int step=0;step<=20;step++)
                    {
                        float k=step/20f;
                        var p=first[id].Foot.Lerp(last[id].Foot,k)
                            +Vector2.Up*(Mathf.Sin(k*Mathf.Pi)*Mathf.Abs(Mathf.Sin(k*3*Mathf.Pi))*6);
                        if(!OnFloor(p))throw new Exception($"Transition de rang hors de la dalle : {p}.");
                    }
            }
        GD.Print("SIDE_BATTLE_UNDERGROUND_FLOOR_OK 6804 rosters, tailles inchangées");
    }

    private void ClickCombatPoint(Vector2 local)
    {
        var viewport=GetViewport();
        var point=GetGlobalTransformWithCanvas()*local;
        viewport.PushInput(new InputEventMouseMotion{Position=point,GlobalPosition=point},true);
        viewport.PushInput(new InputEventMouseButton{Position=point,GlobalPosition=point,ButtonIndex=MouseButton.Left,Pressed=true,ButtonMask=MouseButtonMask.Left},true);
        viewport.PushInput(new InputEventMouseButton{Position=point,GlobalPosition=point,ButtonIndex=MouseButton.Left,Pressed=false},true);
    }

    // Called by the actual encounter proofs, not by an isolated mock roster.
    internal void VerifyMonsterLiveAtlases()
    {
        string[] expressive=["fantome-guerres","allie-tombe","porcelaire","mue","lithophage","prologue-veilleur","prologue-particule","prologue-salamandre","guette-vase","dream-eye"];
        var monsters=seats.Where(s=>!s.Ally&&expressive.Contains(s.Figure)).ToArray();
        if(monsters.Length==0)throw new Exception("Le combat attendu ne contient aucun monstre Pixel expressif.");
        foreach(var seat in monsters)
        {
            var bounds=frames[seat.Id].Bounds;bounds.Position+=Offset(seat.Id);
            var (art,destination,source)=FigurePose(seat,bounds);
            if(source is not Rect2 cell||cell.Size!=new Vector2(192,144)||art!=PixelSheet(seat.Figure))
                throw new Exception("Le monstre doit utiliser son véritable atlas : "+seat.Figure);
            float scale=destination.Size.X/192;
            var anchor=new Vector2(bounds.GetCenter().X,bounds.End.Y-(seat.Figure=="dream-eye"?36:0));
            if((destination.Position+new Vector2(96,132)*scale).DistanceTo(anchor)>.05f)
                throw new Exception("Ancre du monstre modifiée : "+seat.Figure);
        }
        GD.Print("MONSTER_PIXEL_EXPRESSIF_LIVE_OK "+stage+" : "+string.Join(", ",monsters.Select(s=>s.Figure)));
    }

    private void VerifyTeamMotion()
    {
        // Controlled Hall roster, with the same atlas masks and projection as the player.
        var hero=seats.Single(s=>s.Figure=="porteur");
        var target=seats.First(s=>!s.Ally);
        foreach(var seat in seats)
        {
            var enemy=seat.Ally?target:hero;
            string visual=seat.Figure switch
            {
                "mina"=>"mina-bear","thomas"=>"grimoire","mane-canon"=>"sceptre",_=>"sword"
            };
            var attack=TacticalCombatEventDto.Skill(seat.Id,seat.Figure,"action.basic.attack","Attaque",enemy.Id,[],visual:visual);
            var plan=PlanApproach(attack);
            if(reduced||visual!="sword")
            {
                if(plan!=null)throw new Exception("Le lanceur doit rester à son rang : "+seat.Figure);
                if(!reduced&&ExpressiveBattlePoses.HeroPose(seat.Figure,attack,.54f,float.PositiveInfinity,
                    false,false,false,false,false)!=ExpressiveBattlePoses.Cast)
                    throw new Exception("Pose de lancement absente : "+seat.Figure);
                continue;
            }
            if(plan is not {} move||move.Travel.X*(seat.Ally?1:-1)<=0)
                throw new Exception("Approche dirigée vers le mauvais camp : "+seat.Figure);
            var miss=PlanApproach(attack with{Impacts=[new(enemy.Id,0,false,Missed:true)]});
            if(miss==null||Math.Abs(move.Travel.X)-Math.Abs(miss.Value.Travel.X)<23)
                throw new Exception("La frappe manquée atteint la cible.");
            if(PlanApproach(attack with{TargetId=seat.Id})!=null||
               PlanApproach(attack with{Visual="guard"})!=null||
               PlanApproach(attack with{Visual="bow"})!=null)
                throw new Exception("La garde et les tirs ne doivent pas déclencher une approche.");
        }
        foreach(var gait in Enum.GetValues<ExpressiveBattlePoses.Gait>())
        {
            var start=ExpressiveBattlePoses.Advance(gait,0);
            var contact=ExpressiveBattlePoses.Advance(gait,.54f);
            var finish=ExpressiveBattlePoses.Advance(gait,1);
            if(start.GroundFraction!=0||start.Lift!=0||contact!=new ExpressiveBattlePoses.Motion(1,0,9)||
                finish!=new ExpressiveBattlePoses.Motion(0,0,0))
                throw new Exception("Mauvais appui : "+gait);
            for(int i=1;i<100;i++)
            {
                var m=ExpressiveBattlePoses.Advance(gait,i/100f);
                if(m.Lift<0||m.GroundFraction is < -.02f or > 1.001f||m.Pose is <0 or >11)
                    throw new Exception("Trajectoire hors gabarit : "+gait);
            }
        }
        GD.Print("SIDE_BATTLE_TEAM_MOTION_OK");
    }

    private void Verify()
    {
        HorizonLayout.Verify();
        if(IsClearing)PrologueVisualChecks.VerifyLive(this,"duel");
        BattleScreen.Verify();
        CheckLayout(["porteur", "training-fist"], 1, [new(542.307f, 510.981f, 149.181f, 127.947f), new(1055.332f, 487.375f, 92.454f, 104.525f)]);
        CheckLayout(["porteur", "mina", "mane-canon", "thomas", "prologue-veilleur", "prologue-particule", "porcelaire"], 4,
            [new(509.41232f,572.79736f,157.21942f,132.24716f),new(353.31973f,557.0793f,110.542175f,106.00546f),
             new(260.64154f,477.5066f,115.96802f,121.95624f),new(581.126f,395.96918f,132.86572f,124.35278f),
             new(1192.3202f,441.1586f,109.4458f,120.83865f),new(1348.5243f,493.22467f,106.89746f,80.89728f),new(1058.3656f,520.73126f,143.11157f,69.771545f)]);
        CheckLayout(["porteur", "training-fist", "grand-mannequin", "training-archer"], 1,
            [new(551.56f,506.513f,143.769f,118.614f),new(1111.259f,579.039f,95.796f,100.906f),
             new(1045.915f,466.136f,187.431f,155.91f),new(978.556f,346.929f,84.996f,87.233f)]);
        var auditSeats=new[]{new BattleProjection.Seat(Guid.NewGuid(),true,"porteur",0,0,false,false),new BattleProjection.Seat(Guid.NewGuid(),false,"wolf",0,0,false,false)};
        var old=BattleProjection.Project(auditSeats,Canvas);var wide=BattleProjection.Project(auditSeats,Canvas,ArenaScale);
        if(wide[auditSeats[0].Id].Foot.DistanceTo(wide[auditSeats[1].Id].Foot)<=old[auditSeats[0].Id].Foot.DistanceTo(old[auditSeats[1].Id].Foot)||
            auditSeats.Any(a=>Math.Abs(wide[a.Id].Bounds.Size.Y/old[a.Id].Bounds.Size.Y-1/Mathf.Sqrt(ArenaScale))>.001f))
            throw new Exception("L'arène élargie doit préserver les échelles relatives et aérer la formation.");
        GD.Print("SIDE_BATTLE_PROJECTION_OK 13 anchors, arène C contrôlée");
        CheckUndergroundFloor(Canvas,ArenaScale);
        BattleReplayChecks.Verify();
        BattleMotionTiming.Verify();
        BattleCamera.Verify();
        BattleDepthScenery.Verify();
        BattleArtSeal.Verify(Tex);
        BattleCharsets.Verify(Tex);
        VerifyActivePortraitContract();
        ExpressiveBattlePoses.Verify(Tex);
        BattleTargetHalo.Verify();
        BattleFigureHitMask.Verify();
        VerifyScriptedReplay();
        paint.Verify(Tex);
        BattleStatusPaint.Verify();
        BattleItemFlight.Verify();
        bool sawEnemyChoice=false,sawWolfChoreography=false;
        // Measure the two *painted* silhouettes on the contact frame before
        // applying damage. A transparent cell border must not count as a hit.
        void CheckDuelContact()
        {
            var a=seats.Single(s=>s.Figure=="porteur");
            var b=seats.Single(s=>s.Figure=="wolf");
            var left=FigurePose(a,new(frames[a.Id].Bounds.Position+Offset(a.Id),frames[a.Id].Bounds.Size));
            var right=FigurePose(b,new(frames[b.Id].Bounds.Position+Offset(b.Id),frames[b.Id].Bounds.Size));
            var overlap=left.Destination.Intersection(right.Destination);
            int separation=int.MaxValue;
            for(int y=(int)overlap.Position.Y;y<overlap.End.Y;y++)
            {
                int l=(int)overlap.End.X,r=(int)overlap.Position.X;
                while(l>=overlap.Position.X&&!figureHitMask.Contains(left.Art,left.Source,left.Destination,new(l,y)))l--;
                while(r<overlap.End.X&&!figureHitMask.Contains(right.Art,right.Source,right.Destination,new(r,y)))r++;
                if(l>=overlap.Position.X&&r<overlap.End.X)separation=Math.Min(separation,r-l);
            }
            if(separation is > 0 or < -25)
                throw new Exception($"Écart des silhouettes au contact de {cue?.SkillKey} : {separation} px.");
            GD.Print($"CLEARING_DUEL_CONTACT_OK {cue?.SkillKey} distance={separation}px");
        }
        void Drain()
        {
            for(int i=0;i<100&&duration>0;i++)
            {
                if(phase=="enemy-choice")
                {
                    if(hit||buttons.Count!=0)throw new Exception("Le choix ennemi doit précéder les impacts sans action joueur.");
                    sawEnemyChoice=true;
                }
                if(phase=="action")
                {
                    if(cue is {} quiet&&SilentTick(quiet))throw new Exception("Snapshot silencieux affiché comme action.");
                    if(cue is { } e &&
                       (e.Kind!="Skill"||e.Automatic||e.SkillKey is "action.basic.attack" or "skill.basic.strike" or "action.basic.guard" or "skill.basic.guard")&&ArtSealActive)
                        throw new Exception("Le rejeu a montré un sceau sur une action de base ou un effet non lancé.");
                    if(!reduced&&cue is {} shown&&FeedbackTargets(shown).Length>0&&duration-contactAt<1.15f)
                        throw new Exception("Le résultat de l’impact doit rester lisible au moins 1,15 seconde avant la suite.");
                    // Read the real enemy cue and its production clock, without resolving any
                    // event early. Restore elapsed before the existing replay drain applies contact.
                    if(!reduced&&!sawWolfChoreography&&cue is {} attack&&
                        ExpressiveBattlePoses.DuelStrike(attack)&&seats.FirstOrDefault(x=>x.Id==attack.ActorId)?.Figure=="wolf")
                    {
                        float originalElapsed=elapsed;
                        var id=attack.ActorId;
                        var originalLife=new Dictionary<Guid,int>(life);
                        try
                        {
                            foreach(float sample in new[]{.24f,.455f,.54f,.84f})
                            {
                                elapsed=sample<=.54f?contactAt*sample/.54f:
                                    contactAt+(motionDuration-contactAt)*(sample-.54f)/.46f;
                                var m=DuelPresentation(id)??throw new Exception("Présentation du loup absente.");
                                if(sample==.54f)CheckDuelContact();
                                var ground=GroundContact(id);
                                if(ground.Ground.DistanceTo(frames[id].Foot+m.Shift)>.01f||
                                    Math.Abs(ground.Lift-m.Lift)>.01f||
                                    (sample is .24f or .455f && m.Lift<=0)||
                                    (sample==.54f && (m.Lift>.01f||m.Pose!=ExpressiveBattlePoses.WolfAttack))||
                                    (sample==.84f&&!m.Returning)||
                                    (frames[id].Foot+Offset(id)).DistanceTo(ground.Ground-new Vector2(0,ground.Lift))>.01f)
                                    throw new Exception("L'appui, la réception ou le retour du loup sont désynchronisés.");
                            }
                            if(hit||life.Any(pair=>originalLife[pair.Key]!=pair.Value))
                                throw new Exception("Une pose du loup a modifié le résultat du rejeu.");
                            sawWolfChoreography=true;
                            GD.Print("WOLF_PIXEL_EXPRESSIF_LIVE_OK : cue réel, deux bonds, ombre au sol, réception au contact et aucun impact supplémentaire.");
                        }
                        finally{elapsed=originalElapsed;}
                    }
                    Contact();
                }
                Next();
            }
            if (duration > 0 || busy) throw new Exception("Événements non consommés.");
        }
        void Press(string label)
        {
            var b = buttons.Single(x => x.Text.StartsWith(label) && !x.Disabled);
            b.EmitSignal(Button.SignalName.Pressed);
            Drain();
        }
        Drain();
        VerifyMeterAccess(false);
        if(!IsClearing)
        {
            // Validate the actual dialogue phase and its user-facing button, not only the DTO protocol.
            cue=new TacticalCombatEventDto(ScriptDialogueKind,view.Allies.First().Combatant.Id,
                "Porteur",null,"Une réplique de contrôle",null,[]);
            Phase("action",.81f);
            if(!CompleteScriptedCue()||phase!="script-dialogue"||duration!=0||
                buttons.Count!=1||buttons[0].Text!="Afficher")
                throw new Exception("Le dialogue de combat doit suspendre le replay.");
            if(!CompleteScriptedCue()||!ScriptedInput(new InputEventKey{Pressed=true,Keycode=Key.Escape})||phase!="script-dialogue")
                throw new Exception("Le dialogue de combat ne peut pas être passé par Échap.");
            buttons.Single().EmitSignal(Button.SignalName.Pressed);
            if(phase!="script-dialogue"||buttons.Single().Text!="Continuer")throw new Exception("Le premier clic doit afficher la réplique sans la passer.");
            buttons.Single().EmitSignal(Button.SignalName.Pressed);Drain();
            if(phase=="script-dialogue")throw new Exception("Le bouton Continuer n'a pas repris la scène.");
            GD.Print("COMBAT_DIALOGUE_GATE_OK");
            Reset(preset);Drain();
        }
        var resumed = NativeRunCheckpoint.Decode(NativeRunCheckpoint.Encode(((SideBattleSession)session).Run));
        if (resumed.RequireActiveTacticalCombat().Id.Value != view.Id) throw new Exception("Combat perdu");
        if (!IsClearing)
        {
            CombatCriticalRulesProof.Verify();
            VerifyPriestessProtection();
            VerifyEngravedStones();
            VerifyGreenStone();
            VerifyFolieFinds();
            VerifyCombatArts();
            if(Tex(SalamanderBreathAtlas).GetSize()!=new Vector2(1536,1024)||
                SalamanderBreathCell(7).End!=new Vector2(1536,1024))
                throw new Exception("Planche aquarelle de la Gerbe de flamme invalide.");
            GD.Print("SALAMANDER_BREATH_PAINT_OK : huit poses peintes, ancre et format de planche.");
            PrologueFollyEncounter.Verify();
            FolieBattleProof.Verify();
            GrottoBattleProof.Verify();
            foreach (var k in SideBattleSession.Presets)
            {
                Reset(k); Drain();
                var a = Active!; var target = a.BasicAttack!.LegalTargetIds.First();
                var before = life[target];
                try { session.Send(new("pass", Guid.NewGuid())).GetAwaiter().GetResult(); throw new Exception("Acteur périmé accepté"); }
                catch (ConflictException) { }
                Press("Attaque"); Choose(target); Drain();
                int predicted=a.BasicAttack.TargetPreviews!.Single(p=>p.TargetId==target).Amount;
                if (before - life[target] != predicted) throw new Exception("Delta incorrect par rapport à la prévision non critique");
            }
            Reset("melee");Drain();
            var beforeArts=view.ActiveCombatantId;
            var journalBefore=journal.Count;
            var owner=Active!.Combatant.SourceDefinitionKey;
            var expectedArts=new (string Owner,string Alias,string Key,string Name,string Action)[]
            {
                ("character.player.self","porteur","art.porteur.travers-le-voile","À travers le voile","reveal-hidden"),
                ("character.mane","mane","art.hizumi.apaisement","Apaisement","calm-presence"),
                ("character.mina","mina","art.mina.telekinesie","Télékinésie","move-heavy-object"),
                ("character.thomas","thomas","art.satyr.erudition","Érudition","read-ancient-text")
            };
            foreach(var expected in expectedArts)
            {
                var artsForOwner=CharacterArts.For(expected.Owner);
                if(artsForOwner.Count!=1||artsForOwner[0].Key!=expected.Key||
                    artsForOwner[0].Name!=expected.Name||artsForOwner[0].ExplorationActionKey!=expected.Action||
                    artsForOwner[0].CombatSkillKey==null||string.IsNullOrWhiteSpace(artsForOwner[0].ExplorationDescription)||CharacterArts.For(expected.Alias).Single()!=artsForOwner[0]||
                    CharacterArts.CanUseInExploration(artsForOwner[0],expected.Owner,false)||
                    !CharacterArts.CanUseInExploration(artsForOwner[0],expected.Owner,true)||
                    !CharacterArts.CanUseInCombat(artsForOwner[0],expected.Owner,true,100,artsForOwner[0].CombatManaCost,[])||
                    expectedArts.Where(e=>e.Owner!=expected.Owner).Any(e=>CharacterArts.CanUseInExploration(artsForOwner[0],e.Owner,true)))
                    throw new Exception($"Art personnel incorrect : {expected.Name}. Les effets et coûts de combat doivent être raccordés.");
            }
            if(!CharacterArts.IsEligible(owner)||CharacterArts.IsEligible("intro.veilleur")||
               CharacterArts.IsEligible("character.elise")||CharacterArts.For("intro.veilleur").Count!=0)
               throw new Exception("Les Arts restent réservés aux origines validées.");
            var arts=buttons.Single(b=>b.Text.StartsWith("Arts"));
            if(!arts.Disabled||CharacterArts.CanAccess(owner,NativeProfile.ArtsIntroduced)||
               !CharacterArts.CanAccess(owner,true)||CharacterArts.CanAccess("intro.veilleur",true))
                throw new Exception("Les Arts restent réservés aux origines validées après le déblocage narratif.");
            arts.EmitSignal(Button.SignalName.Pressed);
            Browse("arts");
            if(panel!=""||selection!=null||view.ActiveCombatantId!=beforeArts||journal.Count!=journalBefore||
               !buttons.Any(b=>b.Text.StartsWith("Talents")&&!b.Disabled))
                throw new Exception("Le menu Arts verrouillé est inaccessible sans consommer d’action.");
            // Disposable definitions exercise the rules without granting an Art.
            var artA=new CharacterArtDefinition("test.art.a",CharacterArts.CanonicalOwner(owner),"A","test.skill.a","test.action.a");
            var artB=artA with {Key="test.art.b",CombatSkillKey="test.skill.b"};
            if(!CharacterArts.CanUseInCombat(artA,owner,true,10,5,[])||
               CharacterArts.CanUseInCombat(artA,owner,false,10,5,[])||
               CharacterArts.CanUseInCombat(artA,owner,true,4,5,[])||
               CharacterArts.CanUseInCombat(artA,owner,true,10,0,[])||
               CharacterArts.CanUseInCombat(artB,owner,true,10,5,[artA.Key])||
               CharacterArts.CanUseInCombat(artA,owner,true,10,5,[artA.Key],2)||
               !CharacterArts.CanUseInCombat(artB,owner,true,10,5,[artA.Key],2)||
               CharacterArts.CanUseInCombat(artA,"character.mina",true,10,5,[])||
               !CharacterArts.CanUseInExploration(artA,owner,true)||
               !CharacterArts.CanUseInExploration(artA,owner,true)||
               CharacterArts.CanUseInExploration(artA,owner,false))
                throw new Exception("Le contrat des Arts doit respecter mana, propriétaire, limite commune, non-répétition et exploration illimitée.");
            GD.Print("COMBAT_ARTS_CATEGORY_OK : quatre Arts personnels, effets de combat, origine explicite, Talents distincts, verrou et contrat des usages.");
            Reset("talent-interposition"); Drain(); Press("Talents"); Press("Contre-garde");
            if (journal.Count == 0) throw new Exception("Réaction manquante");
            Reset("grand-mannequin"); Drain();
            if (view.Enemies.Count != 3 || view.Allies.Count != 3) throw new Exception("Équipes incomplètes");
            foreach (var box in labels.Values)
                if (frames.Values.Any(f => f.Bounds.Intersects(box))) throw new Exception("Étiquette sur un combattant.");
            foreach(var presetKey in new[]{BattleCharsetReference.Arts,BattleCharsetReference.Talents})
            {
                Reset(presetKey);Drain();
                if(!view.ArtsIntroduced||view.Allies.Count!=4||view.Enemies.Count!=3||
                    view.Allies.Any(a=>a.Arts?.Count!=1||!a.Combatant.Skills.Any(s=>s.Key.StartsWith("skill.")&&!s.Key.StartsWith("skill.basic.")))||
                    Active!.Combatant.CurrentVitality!=60||
                    Active.Combatant.StatusEffects.Any(s=>s.Key=="test.art.blind")!=(presetKey==BattleCharsetReference.Arts))
                    throw new Exception("L’atelier du lavis doit exposer les quatre Arts et les quatre talents innés.");
            }
            GD.Print("LAVIS_HALL_OK");
            VerifyEnemyGauges();
            Press("Se déplacer");
            var origin = Active!.Rank;
            void RankKey(Key key) => _UnhandledInput(new InputEventKey { Pressed = true, Keycode = key });
            if (rankCursor != origin || rankFeet.Count != 3 || !rankFeet[origin].IsEqualApprox(frames[Active.Combatant.Id].Foot))
                throw new Exception("Le sélecteur doit partir du rang actuel.");
            RankKey(Key.Left);
            if (rankCursor != "middle") throw new Exception("Milieu inaccessible.");
            RankKey(Key.Left);
            if (rankCursor != "back" || Active.Rank != origin) throw new Exception("Déplacement avant confirmation.");
            RankKey(Key.Right);
            if (rankCursor != "middle") throw new Exception("Retour au milieu impossible.");
            RankKey(Key.Escape);
            if (panel != "" || Active.Rank != origin) throw new Exception("Annulation incorrecte.");
            Press("Se déplacer");
            var movingHero = Active.Combatant.Id;
            if (rankCursor != origin || buttons.Any(b=>b.Text.StartsWith("Confirmer")||RankOrder.Any(r=>b.Text==Rank(r))))
                throw new Exception("Le sélecteur conserve la destination annulée ou un bouton de rang.");
            var enemyLane=HorizonLanes().First(l=>!l.Ally&&l.Rank==1);
            ClickCombatPoint(cameraPose*enemyLane.Center[1]);
            if(panel!="move"||Active.Rank!=origin)throw new Exception("Un rang ennemi ne doit pas déclencher le déplacement.");
            var middleMovementLane=HorizonLanes().First(l=>l.Ally&&l.Rank==1);
            ClickCombatPoint(cameraPose*middleMovementLane.Center[1]);Drain();
            if (view.Allies.Single(u => u.Combatant.Id == movingHero).Rank != "middle" || panel == "move")
                throw new Exception("La destination confirmée ne correspond pas au déplacement.");
            Reset(BattleCharsetReference.Talents);Drain();
            Press("Se déplacer");
            var keyboardHero=Active!.Combatant.Id;
            var keyboardRank=Active.LegalMoveRanks!.First();
            RankKey(Array.IndexOf(RankOrder,keyboardRank)<Array.IndexOf(RankOrder,rankCursor)?Key.Left:Key.Right);
            var expectedKeyboardRank=rankCursor;
            if(!CanMoveTo(expectedKeyboardRank))throw new Exception("Destination clavier inaccessible.");
            RankKey(Key.Enter);Drain();
            if(view.Allies.Single(u=>u.Combatant.Id==keyboardHero).Rank!=expectedKeyboardRank)
                throw new Exception("Entrée ne déclenche pas le déplacement sélectionné.");
            GD.Print("RANK_SELECTOR_OK");
            Reset(BattleCharsetReference.Key);Drain();
            if(buttons.Single(b=>b.Text=="Fuir").Disabled==false)throw new Exception("Le rang avant ne doit pas permettre la fuite.");
            for(int i=0;i<5&&!view.CanFlee;i++)Press("Attendre");
            if(Active?.Rank!="back"||buttons.Single(b=>b.Text=="Fuir").Disabled)throw new Exception("Bouton de fuite arrière indisponible.");
            Press("Fuir");
            if(view.Status!="Escaped")throw new Exception("La commande graphique de fuite doit résoudre la rencontre.");
            GD.Print("HORIZON_FLEE_BUTTON_OK");
            Reset(BattleCharsetReference.Key);Drain();
            VerifyTeamMotion();
            if(view.Allies.Count!=4||view.Enemies.Count!=3||seats.Any(s=>!BattleCharsets.Heights.ContainsKey(s.Figure)))
                throw new Exception("Le plateau de comparaison doit charger les sept charsets de campagne et d’atelier.");
            Press("Objets");Press("Soin de contrôle");
            if(selection is null||selection.Targets.Length!=4||selection.Targets.Any(t=>!view.Allies.Any(a=>a.Combatant.Id==t)))
                throw new Exception("Le soin de comparaison doit proposer uniquement les alliés vivants.");
            Browse("");if(selection!=null)throw new Exception("L’annulation doit effacer les cibles.");
            // Simulate a K.O. in this disposable encounter and reproject its real legal targets.
            var comparison=((SideBattleSession)session).Run;
            var defeated=comparison.RequireActiveTacticalCombat().Allies.Last();
            defeated.ApplyVitalityDamage(defeated.CurrentVitality);
            session=new SideBattleSession(comparison);Sync();Browse("");
            Press("Objets");Press("Soin de contrôle");
            if(selection is null||selection.Targets.Contains(defeated.Id.Value)||selection.Targets.Length!=3)
                throw new Exception("Un allié K.O. ne doit pas recevoir un halo de soin.");
            Browse("");Press("Attaque");Choose(selection!.Targets.First());Drain();
            Reset("dummy-deni-4");Drain();
            var dossierRun=((SideBattleSession)session).Run;
            dossierRun.LearnAnalyzedEnemy(view.Enemies.First().Combatant.SourceDefinitionKey);
            session=new SideBattleSession(dossierRun);Sync();Browse("");
            inspecting=view.Enemies.First().Combatant.Id;Browse("inspect");
            if(!HorizonModalOpen||horizonLayer?.Layer!=100||horizonDialog?.Tabs.ContainsKey("Talents")!=true||buttons.Any(b=>b.Text=="Attaque"))
                throw new Exception("Le dossier doit être modal, au-dessus du combat et bloquer ses commandes.");
            var talentEntries=roster.Single(u=>u.Combatant.Id==inspecting).Combatant.EnemyTalents?.Talents.Count??0;
            horizonDialog.Tabs["Talents"].EmitSignal(Button.SignalName.Pressed);
            if(horizonTab!="Talents"||talentEntries!=4||horizonDialog.Body.GetChildren().OfType<PanelContainer>().Count()<talentEntries)
                throw new Exception("Le dossier doit présenter tous les talents acquis.");
            horizonDialog.Tabs["Essentiel"].EmitSignal(Button.SignalName.Pressed);
            if(horizonTab!="Essentiel"||panel!="inspect")throw new Exception("Retour au dossier incorrect.");
            horizonDialog.CloseButton.EmitSignal(Button.SignalName.Pressed);
            if(panel!=""||HorizonModalOpen)throw new Exception("La fermeture doit rendre la main au combat.");
            GD.Print("HORIZON_DOSSIER_OK");
            GD.Print("NATIVE_DOSSIER_BRANCH_ATLAS_OK");
            Reset("talent-rafale"); Drain();
            Press("Talents");
            if (!buttons.Any(b => b.Text.Contains("Rafale"))) throw new Exception("Rafale absente");
            Reset("melee"); Drain();
            var run = ((SideBattleSession)session).Run;
            var first=Leds.GameEngine.Domain.Runs.RunItem.Create("test.soins", "Soin", "Soin de test",
                Leds.GameEngine.Domain.Runs.RunItemType.Consumable, Leds.GameEngine.Domain.Runs.RunItemRarity.Common,
                1, Leds.GameEngine.Domain.Runs.RunItemEffectType.Heal, 10, maxStack:1,isUsableInCombat: true);
            var second=Leds.GameEngine.Domain.Runs.RunItem.Create("test.soins", "Soin", "Soin de test",
                Leds.GameEngine.Domain.Runs.RunItemType.Consumable, Leds.GameEngine.Domain.Runs.RunItemRarity.Common,
                1, Leds.GameEngine.Domain.Runs.RunItemEffectType.Heal, 10, maxStack:1,isUsableInCombat: true);
            run.AddRunItem(first);run.AddRunItem(second);
            run.AddRunItem(Leds.GameEngine.Domain.Runs.RunItem.Create("test.field", "Objet de terrain", "Objet de test",
                Leds.GameEngine.Domain.Runs.RunItemType.Consumable,Leds.GameEngine.Domain.Runs.RunItemRarity.Common,
                1,Leds.GameEngine.Domain.Runs.RunItemEffectType.Heal,10,isUsableInCombat:false));
            session = new SideBattleSession(run); Sync(); Browse("items");
            var grouped=battleItemGroups.Single(g=>g.First.DefinitionKey=="test.soins");
            if(grouped.Quantity!=2||grouped.Instances.Length!=2||battleItemGroups.Any(g=>g.First.DefinitionKey=="test.field")||
                GroupBattleItems([grouped.First,grouped.First with{ItemId=Guid.NewGuid(),EffectAmount=11}]).Length!=2)
                throw new Exception("Le sac doit regrouper seulement les instances de même effet combat.");
            var exact=grouped.First.ItemId;
            var expectedRemaining=grouped.Instances.Single(i=>i.ItemId!=exact).ItemId;
            Press("Soin");
            if(selection?.Order.Item!=exact)throw new Exception("Le sac doit utiliser l’identifiant réel de la première instance.");
            Browse("");if(selection!=null||session.View.UsableBattleItems.Count(i=>i.DefinitionKey=="test.soins")!=2)
                throw new Exception("Annuler un objet ne doit rien consommer.");
            Browse("items");
            itemCursor=Array.FindIndex(battleItemGroups,g=>g.First.DefinitionKey=="test.soins");
            if(!BattleItemInput(new InputEventKey{Pressed=true,Keycode=Key.Enter})||selection?.Order.Item!=exact)
                throw new Exception("Sélection clavier de l’objet indisponible.");
            if(selection != null){Choose(selection.Targets.Last());Drain();}
            if(session.View.UsableBattleItems.Single(i=>i.DefinitionKey=="test.soins").ItemId!=expectedRemaining)
                throw new Exception("Une utilisation ne doit consommer que l’instance réellement choisie.");
            GD.Print("BATTLE_ITEM_STACK_PANEL_OK");
            GD.Print("INFINITE_WAY_TRAINING_SMOKE_OK"); GetTree().Quit(); return;
        }
        if (seats.Length != 2 || seats[1].Figure != "wolf") throw new Exception("Loup absent");
        if(view.Enemies.Single().Combatant.Guard is <19 or >21||view.Enemies.Single().CanInspect||
            view.UsableBattleItems.Count(i=>i.DisplayName=="Herbe médicinale"&&i.Quantity==1)!=1)
            throw new Exception("Le tutoriel exige 20 points de garde, une herbe récoltée et une fiche non analysée.");
        if(view.RoundNumber!=1||Active?.Combatant.Side!="Player"||
            buttons.Any(b=>(b.Text.StartsWith("Talents")||b.Text.StartsWith("Arts"))&&!b.Disabled))
            throw new Exception("Le premier tour doit enseigner uniquement l’attaque classique.");
        var heroId=Active.Combatant.Id;
        var wolfId=view.Enemies.Single().Combatant.Id;
        int startingWolfVitality=view.Enemies.Single().Combatant.CurrentVitality;
        try { session.Send(new(PorteurInnate.Key,heroId,wolfId)).GetAwaiter().GetResult(); throw new Exception("Le tutoriel permet de sauter le premier exercice."); }
        catch (ConflictException) { }
        if(TutorialFocusButton()?.Text!="Attaque")throw new Exception("L’attaque doit briller.");
        var attackButton=buttons.Single(b=>b.Text=="Attaque"&&!b.Disabled);
        ClickCombatPoint(attackButton.GetRect().GetCenter());
        if(panel!="target"||selection?.Targets.SequenceEqual([wolfId])!=true)
            throw new Exception("Le clic réel sur le bouton Attaque n’a pas ouvert le ciblage.");
        ClickCombatPoint(frames[wolfId].Bounds.GetCenter());
        if(phase=="ready"||selection!=null)
            throw new Exception("Le clic réel sur le loup n’a pas confirmé la cible.");
        // Exercise the real frame clock: contact cannot resolve early, readout is
        // fully legible, a quiet recovery follows, then the existing guard lesson.
        var attackCue=cue;
        if(phase!="action"||attackCue?.SkillKey!=TacticalBasicAttack.Key||contactAt<=.08f)
            throw new Exception("Le premier impact doit suivre le geste du Porteur.");
        int beforeGuard=replay.Units.Single(u=>u.Combatant.Id==wolfId).Combatant.Guard;
        AdvanceReplayTime(contactAt-.02f);
        if(hit||replay.Units.Single(u=>u.Combatant.Id==wolfId).Combatant.Guard!=beforeGuard||buttons.Count!=0)
            throw new Exception("L’impact ou les commandes sont apparus trop tôt.");
        if(!reduced)
        {
            float prior=elapsed;
            try { elapsed=contactAt; CheckDuelContact(); }
            finally { elapsed=prior; }
        }
        else if(Offset(heroId)!=Vector2.Zero||DuelPresentation(heroId)!=null)
            throw new Exception("Déplacement du Porteur en mouvement réduit.");
        AdvanceReplayTime(.05f); // Cross contact on a late frame.
        if(!hit||replay.Units.Single(u=>u.Combatant.Id==wolfId).Combatant.Guard>=beforeGuard)
            throw new Exception("Le résultat réel doit être appliqué au contact.");
        if(FeedbackAge<0||!HasAudibleImpact(attackCue)||impactAudioAt!=FeedbackStart||!PositionImpactReadouts(FeedbackAge,impactHold,reduced).Any(r=>r.Line.ImpactDamage&&r.Alpha>.98f))
            throw new Exception("Le contact doit appliquer le résultat, le son et le chiffre au même instant.");
        AdvanceReplayTime(FeedbackStart-elapsed+impactHold*.35f);
        if(PositionImpactReadouts(FeedbackAge,impactHold,reduced).Single().Alpha<.98f||
            ActionFeedbackAlpha<.99f||cue!=attackCue||buttons.Count!=0)
            throw new Exception("Le résultat doit être pleinement lisible après l'animation entière, sans commandes.");
        AdvanceReplayTime(FeedbackStart+impactHold-.04f-elapsed);
        if(ActionFeedbackAlpha<.99f||readouts.Count==0||cue!=attackCue||buttons.Count!=0)
            throw new Exception("Le résultat a disparu avant la fin du temps de lecture.");
        AdvanceReplayTime(feedbackUntil+recoveryTime*.5f-elapsed);
        if(phase!="action"||cue!=attackCue||ActionFeedbackAlpha!=0||elapsed<motionDuration||buttons.Count!=0)
            throw new Exception("Le repos doit laisser le décor respirer avant le prochain événement.");
        AdvanceReplayTime(duration-elapsed+.01f);
        GD.Print("CLEARING_PACED_ACTION_OK : attente réelle du contact, lecture, fondu, repos sans commandes.");
        Drain();
        if(phase!="tutorial-guard"||!guardLessonShown||life[wolfId]!=startingWolfVitality-attackCue.Impacts.Single(i=>i.CombatantId==wolfId).VitalityDelta||
            replay.Units.Single(u=>u.Combatant.Id==wolfId).Combatant.Guard>=20)
            throw new Exception("La première attaque doit consommer la garde avant les PV et ouvrir son explication.");
        if(!TutorialInput(new InputEventKey{Pressed=true,Keycode=Key.Escape})||phase!="tutorial-guard")
            throw new Exception("L’explication de la garde ne peut pas être contournée.");
        Press("Continuer");
        if(view.RoundNumber!=2||Active?.Combatant.Id!=heroId||
            buttons.Any(b=>b.Text=="Attaque"&&!b.Disabled))
            throw new Exception("Le deuxième tour doit enseigner uniquement Perce-nuit.");
        if(Active.Combatant.Skills.All(s=>s.Key!="skill.porteur.perce-nuit")||view.CounterGuard!=null)
            throw new Exception("Le nouveau talent inné doit remplacer Contre-garde.");
        try { session.Send(new(TacticalBasicAttack.Key,heroId,wolfId)).GetAwaiter().GetResult(); throw new Exception("Le deuxième exercice est contournable."); }
        catch (ConflictException) { }
        int missing=Active.Combatant.MaxVitality-Active.Combatant.CurrentVitality;
        int manaBefore=Active.Combatant.Mana;
        int wolfBefore=life[wolfId];
        if(TutorialFocusButton()?.Text.StartsWith("Talents")!=true)throw new Exception("Talents doit briller.");
        Press("Talents");
        if(TutorialFocusButton()?.Text.StartsWith("Perce-nuit")!=true)throw new Exception("Perce-nuit doit briller.");
        Press("Perce-nuit");
        if(selection?.Targets.SequenceEqual([wolfId])!=true)throw new Exception("Le loup doit être ciblable.");
        var damagePreview=selection?.Previews?.FirstOrDefault(p=>p.TargetId==wolfId);
        if(damagePreview is null)
            throw new Exception("La prévision de dégâts de Perce-nuit doit rester disponible pour la fiche du sort.");
        // The visual tag is a second way to point at the same live target.
        if(UnitAt(labels[wolfId].GetCenter())!=wolfId)throw new Exception("La plaque du loup doit être ciblable.");
        cameraPose=BattleCamera.Waiting(Canvas,3,false);
        if(UnitAt(cameraPose*labels[wolfId].GetCenter())!=wolfId||UnitAt(cameraPose*frames[wolfId].Bounds.GetCenter())!=wolfId)
            throw new Exception("Le ciblage doit suivre le travelling.");
        cameraPose=Transform2D.Identity;
        GD.Print("SIDE_BATTLE_TARGET_LAYOUT_OK");
        var events= session.Send(selection!.Order with {Target=wolfId}).GetAwaiter().GetResult().Events;
        var flame=events.Single(e=>e.SkillKey=="skill.porteur.perce-nuit");
        var damage=flame.Impacts.Single(e=>e.CombatantId==wolfId).VitalityDelta;
        var healing=-flame.Impacts.Single(e=>e.CombatantId==heroId).VitalityDelta;
        if(damage<=0||damage>wolfBefore||healing<=0||healing!=Math.Min(missing,damage/2)||
           session.View.Allies.Single().Combatant.Mana>=manaBefore)
            throw new Exception("Perce-nuit doit infliger des dégâts réels et soigner le lanceur.");
        Enqueue(events);panel="";selection=null;Next();
        if(!ArtSealActive)throw new Exception("Perce-nuit réel ne déclenche pas le sceau.");
        if(!readouts.Any(g=>g.Lines.Any(l=>l.Text==$"-{damage} PV"))||
           !readouts.Any(g=>g.Lines.Any(l=>l.Text==$"+{healing} PV")))
            throw new Exception("Le rejeu de Perce-nuit doit afficher les dégâts et soins réellement résolus.");
        Drain();
        if(ArtSealActive)throw new Exception("Sceau persistant en dehors d’une invocation.");
        if(Ended||view.RoundNumber!=3||life[wolfId]<=0||view.Enemies.Single().CanInspect)
            throw new Exception("Le loup doit survivre aux deux attaques et rester non analysé.");
        if(TutorialFocusButton()?.Text.StartsWith("Objets")!=true)throw new Exception("Objets doit briller.");
        Press("Objets");
        if(TutorialFocusButton()?.Text.StartsWith("Herbe médicinale")!=true)throw new Exception("L’herbe doit briller.");
        Press("Herbe médicinale");
        if(selection?.Targets.SequenceEqual([heroId])!=true)throw new Exception("Le Porteur doit être ciblable.");
        var herb= view.UsableBattleItems.Single(i=>i.DefinitionKey==ClearingEncounter.HerbKey);
        int missingBeforeItem=Active!.Combatant.MaxVitality-Active.Combatant.CurrentVitality;
        try { session.Send(selection!.Order with {Target=wolfId}).GetAwaiter().GetResult(); throw new Exception("Herbe appliquée au loup."); }
        catch(ConflictException) { }
        var itemEvents=session.Send(selection!.Order with {Target=heroId}).GetAwaiter().GetResult().Events;
        var itemImpact=itemEvents.Single(e=>e.Kind=="Item").Impacts.Single(e=>e.CombatantId==heroId);
        if(-itemImpact.VitalityDelta!=Math.Min(180,missingBeforeItem)||session.View.UsableBattleItems.Any(i=>i.ItemId==herb.ItemId))
            throw new Exception("L’herbe doit réellement soigner 180 PV au maximum et être consommée.");
        Enqueue(itemEvents);panel="";selection=null;Next();Drain();
        if(view.RoundNumber!=4||!view.Enemies.Single().CanInspect||TutorialAction!=ClearingEncounter.InspectAction)
            throw new Exception("Le loup doit être analysé au quatrième tour.");
        if(HorizonModalOpen||panel!=""||profileLesson>=0||
            !buttons.Any(b=>b.Text.Contains("Fiches")&&!b.Disabled)||!TutorialInstruction().Contains("Clique"))
            throw new Exception("L’analyse guidée doit attendre le clic volontaire du joueur.");
        try { session.Send(new(TacticalBasicAttack.Key,heroId,wolfId)).GetAwaiter().GetResult(); throw new Exception("Analyse ignorée."); }
        catch(ConflictException) { }
        ClickCombatPoint(labels[wolfId].GetCenter());
        if(profileLesson!=0||panel!="inspect")
            throw new Exception("Le clic réel doit ouvrir la fiche analysée du loup.");
        GD.Print("CLEARING_POINTER_TARGET_OK");
        if(!HorizonModalOpen||horizonDialog==null||horizonDialog.GetParent()!=horizonLayer||horizonLayer?.Layer!=100||
           horizonDialog.Tabs.Count!=4||!horizonDialog.Tabs.ContainsKey("États")||!horizonDialog.CloseButton.Disabled)
            throw new Exception("Le dossier guidé doit utiliser le même composant Horizon modal.");
        var lessons=guideLessons;
        if(profileLesson!=0||lessons.Length<10||!lessons.Any(r=>r.Key=="talents")||lessons.Any(r=>string.IsNullOrEmpty(r.Explanation)))
            throw new Exception("Le dossier guidé doit présenter les statistiques et les talents.");
        string[] requiredLessons=["identity","level","vitality","guard","mana","charge","branch","bonus","talents","register","attack","defense","magic-attack","magic-defense","speed","focus","affinities","affinity-fire","skill-skill.wolf.bite"];
        if(!requiredLessons.All(key=>lessons.Any(l=>l.Key==key))||
            !lessons.Single(l=>l.Key=="vitality").Explanation.Contains(view.Enemies.Single().Combatant.MaxVitality.ToString())||
            !lessons.Single(l=>l.Key=="bonus").Explanation.Contains("10 %")||
            !lessons.Single(l=>l.Key=="skill-skill.wolf.bite").Explanation.Contains("Morsure")||
            !lessons.Single(l=>l.Key=="defense").Explanation.Contains("attaque de base physique")||
            !lessons.Single(l=>l.Key=="magic-defense").Explanation.Contains("défense physique")||
            !lessons.Single(l=>l.Key=="focus").Explanation.Contains("Une attaque de base peut aussi être critique")||
            !lessons.Single(l=>l.Key=="affinities").Explanation.Contains("50 %")||
            !lessons.Single(l=>l.Key=="affinity-fire").Explanation.Contains("Feu"))
            throw new Exception("Chaque donnée du vrai dossier doit avoir une explication concrète.");
        for(int i=0;i<lessons.Length;i++)
        {
            if(profileLesson!=i||CurrentLesson!=lessons[i]||horizonTab!=lessons[i].Tab||
               horizonDialog==null||horizonDialog.Tabs.Values.Any(b=>!b.Disabled))
                throw new Exception("Le tutoriel doit afficher son onglet dans la fiche Horizon et ne pas permettre de sauter des étapes.");
            CloseHorizonModal();
            if(profileLesson!=i||!HorizonModalOpen)throw new Exception("La fermeture ne doit pas sauter le tutoriel.");
            if(lessons[i].Key=="talents")
            {
                for(int step=0;step<=GuideTalentLast;step++)
                {
                    if(guideTalentStep!=step||guideButton==null||TutorialFocusButton()!=guideButton||horizonTab!="Talents")
                        throw new Exception("Les talents doivent être expliqués dans l’onglet Horizon.");
                    if(step==2&&!GuideExplanation.Contains("Morsure"))throw new Exception("Morsure doit être expliquée.");
                    if(step==GuideTalentLast&&!GuideExplanation.Contains("10 %"))throw new Exception("Le bonus de talent doit être expliqué.");
                    guideButton.EmitSignal(Button.SignalName.Pressed);
                }
            }
            else
            {
                if(guideButton==null||TutorialFocusButton()!=guideButton||!guideButton.Text.StartsWith("Suivant"))
                    throw new Exception("L’étape suivante doit briller.");
                guideButton.EmitSignal(Button.SignalName.Pressed);
            }
        }
        if(profileLesson!=lessons.Length||guideButton?.Text.StartsWith("Terminer")!=true)
            throw new Exception("L’explication finale de l’analyse est absente.");
        guideButton.EmitSignal(Button.SignalName.Pressed);
        inspecting=wolfId;Browse("inspect");
        if(!HorizonModalOpen||horizonDialog?.Tabs.ContainsKey("Talents")!=true||buttons.Any(b=>b.Text=="Se déplacer"&&!b.Disabled))
            throw new Exception("Le dossier ordinaire doit rester modal et empêcher les commandes derrière lui.");
        horizonDialog.Tabs["Talents"].EmitSignal(Button.SignalName.Pressed);
        if(horizonTab!="Talents")throw new Exception("Le dossier doit rester réutilisable en dehors du tutoriel.");
        horizonDialog.Tabs["Essentiel"].EmitSignal(Button.SignalName.Pressed);
        if(panel!="inspect")throw new Exception("Le retour à la fiche ne doit pas la fermer.");
        horizonDialog.CloseButton.EmitSignal(Button.SignalName.Pressed);
        GD.Print("NATIVE_DOSSIER_ATLAS_OK");
        GD.Print("CLEARING_DOSSIER_EXPLANATIONS_OK");
        if(TutorialAction!="move"||panel!=""||view.RoundNumber!=4||TutorialFocusButton()?.Text!="Se déplacer")
            throw new Exception("Après l’analyse, le quatrième tour doit présenter le changement de rang.");
        Press("Se déplacer");
        if(TutorialFocusButton()!=null||!CanMoveTo("back")||CanMoveTo("middle")||buttons.Any(b=>b.Text.StartsWith("Confirmer")))
            throw new Exception("Seul le rang arrière doit être proposé directement dans l’arène.");
        RankInput(new InputEventKey {Pressed=true,Keycode=Key.Left});
        if(rankCursor!="back")throw new Exception("Le tutoriel doit sauter le rang interdit.");
        var middleLane=HorizonLanes().Single(l=>l.Ally&&l.Rank==1);
        ClickCombatPoint(cameraPose*middleLane.Center[1]);
        if(panel!="move"||Active?.Combatant.Id!=heroId||Active.Rank=="back")
            throw new Exception("Un clic sur le rang interdit a déplacé le Porteur.");
        try { session.Send(new("move",heroId,Rank:"middle")).GetAwaiter().GetResult(); throw new Exception("Le rang imposé est contournable."); }
        catch(ConflictException) { }
        var backLane=HorizonLanes().Single(l=>l.Ally&&l.Rank==2);
        int journalBeforeMove=journal.Count;
        ClickCombatPoint(cameraPose*backLane.Center[1]);Drain();
        if(journal.Skip(journalBeforeMove).Count(line=>line.Contains("Déplacement · Arrière"))!=2)
            throw new Exception("Le clic doit produire les deux changements de rang dans l’ordre.");
        if(Ended||view.RoundNumber!=5||Active?.Combatant.Id!=heroId||view.Allies.Single().Rank!="back"||view.Enemies.Single().Rank!="back")
            throw new Exception("Au cinquième tour, les deux combattants doivent être à l’arrière.");
        var attack=buttons.Single(b=>b.Text=="Attaque");
        if(!attack.Disabled||attack.TooltipText!="Hors de portée"||Active.BasicAttack?.LegalTargetIds.Count!=0)
            throw new Exception("L’attaque classique doit être réellement hors de portée.");
        try { session.Send(new(TacticalBasicAttack.Key,heroId,wolfId)).GetAwaiter().GetResult(); throw new Exception("Attaque hors de portée acceptée."); }
        catch(ConflictException) { }
        if(TutorialFocusButton()?.Text.StartsWith("Talents")!=true)throw new Exception("La technique à distance doit être suggérée.");
        Press("Talents");Press("Perce-nuit");
        if(selection?.Targets.SequenceEqual([wolfId])!=true)throw new Exception("Perce-nuit doit atteindre le loup à l’arrière.");
        Choose(wolfId);
        if(phase!="action"||cue?.SkillKey!=PorteurInnate.Key)
            throw new Exception("Le cinquième tour doit bien jouer Perce-nuit à distance.");
        // The new balance preserves the fifth turn lesson, not a forced fifth-turn kill.
        // Continue through normal legal player commands; never set boss HP or bypass the engine.
        for(int extra=0;extra<12&&!(cue?.Impacts.Any(i=>i.CombatantId==wolfId&&i.Defeated)??false);extra++)
        {
            Drain();
            if(Ended||Active?.Combatant.Id!=heroId)throw new Exception("Le duel doit rester jouable après la leçon de rang.");
            var hero=Active.Combatant;
            var spell=hero.Skills.Single(s=>s.Key==PorteurInnate.Key);
            var order=hero.Mana>=spell.ManaCost&&spell.LegalTargetIds?.Contains(wolfId)==true
                ?new SideBattleSession.Order(PorteurInnate.Key,heroId,wolfId)
                :Active.BasicAttack?.LegalTargetIds.Contains(wolfId)==true
                    ?new SideBattleSession.Order(TacticalBasicAttack.Key,heroId,wolfId)
                    :new SideBattleSession.Order("move",heroId,Rank:"front");
            var more=session.Send(order).GetAwaiter().GetResult().Events;
            Enqueue(more);panel="";selection=null;Next();
        }
        if(phase!="action"||cue==null||!cue.Impacts.Any(i=>i.CombatantId==wolfId&&i.Defeated))
            throw new Exception("Le duel doit livrer un impact létal réel après la leçon.");
        AdvanceReplayTime(contactAt-elapsed+.02f);
        if(life[wolfId]!=0||!hit||EnemyDeathDuringFeedback(wolfId)!=new EnemyDeathReadout(1,false)||
            !PositionImpactReadouts(FeedbackAge,impactHold,reduced).Any(r=>r.Target==wolfId&&r.Line.ImpactDamage&&r.Alpha>.98f)||buttons.Count!=0)
            throw new Exception("La mort moteur doit être effective au contact, mais la silhouette attendre la fin du chiffre.");
        float deathRelease=TargetDamageFinishedAt(wolfId);
        var lethalGroup=readouts.Single(g=>g.Target==wolfId);
        int finalNumber=Array.FindLastIndex(lethalGroup.Lines,l=>l.Repeatable);
        var lethalSchedule=BattleMotionTiming.ReadoutClock(impactHold,readouts.Max(g=>ReadoutSlotCount(g.Lines)));
        if(finalNumber<0||Math.Abs(deathRelease-(FeedbackStart+ReadoutStartSlot(lethalGroup.Lines,finalNumber)*lethalSchedule.Interval+lethalSchedule.Lifetime))>.001f)
            throw new Exception("Le dernier impact létal doit posséder son propre créneau de lecture avant la disparition.");
        // Faible et Critique may precede the real amount. Sample the number's
        // actual slot, not a fraction of the full multi-label sequence.
        float numberAge=ReadoutStartSlot(lethalGroup.Lines,finalNumber)*lethalSchedule.Interval+.35f*lethalSchedule.Lifetime;
        AdvanceReplayTime(FeedbackStart+numberAge-elapsed);
        var duringDeath=EnemyDeathDuringFeedback(wolfId);
        var damageReadouts=PositionImpactReadouts(FeedbackAge,impactHold,reduced);
        if(duringDeath!=new EnemyDeathReadout(1,false)||
            !damageReadouts.Any(r=>r.Target==wolfId&&r.Index==finalNumber&&r.Line==lethalGroup.Lines[finalNumber]&&r.Alpha>.98f)||
            readouts.SelectMany(r=>r.Lines).Any(l=>l.Text=="K.O."))
            throw new Exception($"Le loup doit rester intégralement visible pendant ses dégâts, sans texte K.O. : animation={motionDuration:F3}, âge={FeedbackAge:F3}, fin={deathRelease:F3}, opacité={duringDeath.Opacity:F3}, {string.Join(" | ",damageReadouts.Select(r=>$"{r.Index}:{r.Text}={r.Alpha:F2}"))}.");
        AdvanceReplayTime(deathRelease-elapsed+BattleMotionTiming.FeedbackFade*.35f);
        var released=EnemyDeathDuringFeedback(wolfId);
        if(!released.Releasing||released.Opacity<=0||released.Opacity>=1||buttons.Count!=0)
            throw new Exception("La disparition doit démarrer uniquement après le dernier chiffre de dégâts.");
        GD.Print("BATTLE_FEEDBACK_DELAYED_DEATH_OK : mort réelle et chiffre au contact, puis disparition après lecture.");
        Drain();
        if(!Ended||view.Status!="Completed"||life[wolfId]!=0)
            throw new Exception("La dernière attaque doit gagner réellement le combat après la leçon.");
        GD.Print("CLEARING_RANK_RANGE_VICTORY_OK");
        VerifyPerceNuit();
        GD.Print("CLEARING_TUTORIAL_OK");
        GD.Print("CLEARING_GUARD_ITEM_INSPECTION_OK");
        if(!sawEnemyChoice)throw new Exception("Menu ennemi non observé.");
        if(!reduced&&!sawWolfChoreography)throw new Exception("Aucune morsure réelle rejouée avec le nouveau charset.");
        if (!Ended || view.DamageMeter?.Entries.Count == 0 || ((SideBattleSession)session).Run.ActiveCombatId != null) throw new Exception("Issue absente");
        VerifyMeterAccess(true);
        GD.Print($"CLEARING_DUEL_OK scene={GetType().Name} status={view.Status} round={view.RoundNumber}");
        Press("Continuer");
    }

    private void VerifyMeterAccess(bool verdict)
    {
        bool developer=OS.GetCmdlineUserArgs().Contains("--developer");
        string label=verdict?"Bilan des dégâts":"Compteur de dégâts";
        var meterButton=buttons.SingleOrDefault(b=>b.Text==label);
        if((meterButton!=null)!=developer)
            throw new Exception($"Le compteur doit être réservé au mode développeur ({label}).");
        var prior=panel;
        if(developer)
        {
            meterButton!.EmitSignal(Button.SignalName.Pressed);
            if(panel!="meter"||(verdict&&Report().Length==0))
                throw new Exception("Le relevé développeur doit rester consultable.");
            (horizonDialog??throw new Exception("Fenêtre de journal absente.")).CloseButton.EmitSignal(Button.SignalName.Pressed);
        }
        else
        {
            Browse("meter");
            if(panel!=prior)throw new Exception("Le relevé ne doit pas être ouvrable en mode joueur.");
        }
        if(!verdict&&!buttons.Any(b=>b.Text.StartsWith("Journal"))||
            verdict&&!buttons.Any(b=>b.Text.StartsWith("Continuer")))
            throw new Exception("Le journal joueur et le retour doivent rester disponibles.");
        GD.Print($"BATTLE_METER_ACCESS_OK {(developer?"developer":"player")} {(verdict?"verdict":"ready")}");
    }

    private static void VerifyPerceNuit()
    {
        foreach(var (enemyVitality,guard,missing) in new[]{(9,0,80),(46,400,80),(46,0,1),(46,0,0)})
        {
            var fight=ClearingEncounter.Start("Test",DateTimeOffset.UtcNow).RequireActiveTacticalCombat();
            var hero=fight.Allies.Single();var wolf=fight.Enemies.Single();
            if(missing>0)hero.ApplyVitalityDamage(missing);
            wolf.DebugSetVitals(enemyVitality,guard);
            var skill=hero.PermanentSkills.Single(s=>s.Key==PorteurInnate.Key);
            if(skill.Category!="Magic"||skill.TargetingType!="SingleEnemy"||
                Leds.GameEngine.Application.Runs.ChangeRunTalents.HeroTalentTrees.For("character.player.self")?.Innate.Key!=skill.Key)
                throw new Exception("Le talent inné et sa fiche doivent être cohérents.");
            int before=hero.CurrentVitality;
            new Leds.GameEngine.Application.Combats.Effects.CombatSkillEffectResolver().Resolve(fight,hero,skill,[wolf]);
            int lost=enemyVitality-wolf.CurrentVitality;
            if(guard>0&&lost!=0||guard==0&&lost<=0||hero.CurrentVitality-before!=Math.Min(missing,lost/2))
                throw new Exception($"Perce-nuit incorrect : garde={guard}, PV retirés={lost}, soin={hero.CurrentVitality-before}");
        }
        GD.Print("PERCE_NUIT_DAMAGE_HEAL_OK");
    }

    private static void VerifyEngravedStones()
    {
        var inventory=new NativePrologueInventory();
        inventory.Collect(NativePrologueInventory.PencilSite);
        inventory.ReturnAlexPencil();
        inventory.Collect(NativePrologueInventory.BlueSite);
        inventory=NativePrologueInventory.Restore(inventory.Export());
        var item=inventory.Items.Single(i=>i.DefinitionKey==Leds.GameEngine.Domain.Runs.EngravedStones.RedKey);
        var blue=inventory.Items.Single(i=>i.DefinitionKey==Leds.GameEngine.Domain.Runs.EngravedStones.BlueKey);
        if(!item.CanConsumeInCombat||!blue.CanConsumeInCombat||item.IsUsableOutsideCombat||blue.IsUsableOutsideCombat)
            throw new Exception("Les deux pierres sont des objets utilisables uniquement en combat.");
        var run=BattleCharsetReference.Start("Vérification",DateTimeOffset.UtcNow);
        var native=SideBattleSession.StartScenario(run,inventory);
        if(run.RunItems.Count(i=>i.DefinitionKey==ClearingEncounter.HerbKey)!=2||
           run.RunItems.Count(i=>i.Id==item.Id||i.Id==blue.Id)!=2)
            throw new Exception("Les trois récompenses et la pierre bleue doivent être transférées sans doublon ni fusion.");
        var combat=run.RequireActiveTacticalCombat();
        var actor=combat.Allies.First();
        var target=combat.Allies.Last();
        var before=target.EffectiveAttackPower;
        Guid? acting=native.View.ActiveCombatantId;
        if(acting!=actor.Id.Value)throw new Exception("Initiative du test incorrecte.");
        var targets=native.View.UsableBattleItems.Single(i=>i.ItemId==item.Id.Value).LegalTargetIds;
        if(targets is null||targets.Count!=4||targets.Any(id=>combat.Enemies.Any(e=>e.Id.Value==id)))
            throw new Exception("La pierre rouge doit proposer exclusivement les alliés.");
        try
        {
            native.Send(new("item",actor.Id.Value,combat.Enemies.First().Id.Value,Item:item.Id.Value)).GetAwaiter().GetResult();
            throw new Exception("Une pierre ne doit pas viser un ennemi.");
        }
        catch(ConflictException){}
        if(item.Quantity!=1)throw new Exception("Une cible illégale ne doit pas consommer l’objet.");
        native.Send(new("item",actor.Id.Value,target.Id.Value,Item:item.Id.Value)).GetAwaiter().GetResult();
        if(item.Quantity!=0||target.EffectiveAttackPower!=before+(int)Math.Round(target.BaseStatSnapshot.AttackPower*.10)||
            actor.EffectiveAttackPower!=actor.BaseStatSnapshot.AttackPower||
            native.View.UsableBattleItems.Any(i=>i.ItemId==item.Id.Value))
            throw new Exception("L’attaque de l’allié ciblé et la consommation de la pierre rouge doivent être effectives.");
        var next=native.View.ActiveCombatantId!.Value;
        native.Send(new("item",next,target.Id.Value,Item:blue.Id.Value)).GetAwaiter().GetResult();
        if(blue.Quantity!=0||target.EffectiveMagicDamageReductionPercent!=5||
            native.View.UsableBattleItems.Any(i=>i.ItemId==blue.Id.Value))
            throw new Exception("La réduction magique de la pierre bleue et sa consommation doivent être effectives.");
        var recovered=NativePrologueInventory.Restore(inventory.Export());
        if(recovered.Count(item.DefinitionKey)!=0||recovered.Count(blue.DefinitionKey)!=0||
           recovered.Count(ClearingEncounter.HerbKey)!=2)
            throw new Exception("Les consommations des deux pierres doivent survivre à la reprise sans retirer les herbes.");
        // Exercise the real resolver with a deterministic zero-focus attacker.
        // Physical hits stay identical and magic hits alone get the blue reduction.
        var foe=combat.Enemies.First();
        var resolver=new Leds.GameEngine.Application.Combats.Effects.CombatSkillEffectResolver();
        int ResolveHit(Combatant source,Combatant recipient,string category)
        {
            source.ApplyEquipmentCombatModifiers(100,0,0,criticalChanceBonusPercent:-100);
            recipient.DebugSetVitals(recipient.MaxVitality,0);
            var skill=CombatantSkill.Create("test.stone."+category,"Impact contrôlé","Damage","SingleEnemy","Damage",
                0,0,30,category:category,emotionalRegister:"Neutral");
            resolver.Resolve(combat,source,skill,[recipient]);
            return recipient.MaxVitality-recipient.CurrentVitality;
        }
        int buffedMagic=ResolveHit(foe,target,"Magic");
        int buffedPhysical=ResolveHit(foe,target,"Physical");
        int increasedAttack=ResolveHit(target,foe,"Physical");
        // Preserve the encounter alive throughout the remaining turns.
        target.DebugSetVitals(target.MaxVitality,0);foe.DebugSetVitals(foe.MaxVitality,0);
        for(int turn=1;turn<=3;turn++)
        {
            for(int step=0;step<12&&combat.ActiveCombatantId!=target.Id.Value;step++)combat.AdvanceToNextCombatant();
            if(combat.ActiveCombatantId!=target.Id.Value||target.EffectiveAttackPower<=before||target.EffectiveMagicDamageReductionPercent!=5)
                throw new Exception($"Les deux pierres doivent durer jusqu’au tour {turn} de l’allié.");
            combat.AdvanceToNextCombatant();
            if(turn==3?(target.EffectiveAttackPower!=before||target.EffectiveMagicDamageReductionPercent!=0):
                (target.EffectiveAttackPower<=before||target.EffectiveMagicDamageReductionPercent!=5))
                throw new Exception($"Expiration des pierres incorrecte après le tour {turn}.");
        }
        int normalMagic=ResolveHit(foe,target,"Magic");
        int normalPhysical=ResolveHit(foe,target,"Physical");
        int normalAttack=ResolveHit(target,foe,"Physical");
        if(normalMagic<=0||buffedMagic!=(int)Math.Round(normalMagic*.95,MidpointRounding.AwayFromZero)||
           buffedPhysical!=normalPhysical||increasedAttack<=normalAttack)
            throw new Exception($"Impact des pierres incorrect : magie {buffedMagic}/{normalMagic}, physique {buffedPhysical}/{normalPhysical}, attaque {increasedAttack}/{normalAttack}.");
        GD.Print("ENGRAVED_STONES_OK : inventaire réel, cible alliée, consommation persistante, dégâts réels et trois tours complets.");
    }

    private void VerifyCombatArts()
    {
        var now=DateTimeOffset.UtcNow;
        var run=BattleCharsetReference.Start("Vérification Arts",now);
        var battle=run.RequireActiveTacticalCombat();
        var party=battle.Allies.ToArray();
        var hero=party[0];var mina=party[1];var satyr=party[2];var hizumi=party[3];
        var foe=battle.Enemies.First();
        var locked=new SideBattleSession(run);
        void Refuse(SideBattleSession native,SideBattleSession.Order order,Combatant caster)
        {
            int before=caster.Mana;
            try {native.Send(order).GetAwaiter().GetResult();throw new Exception("Art illégal accepté.");}
            catch(ConflictException){}
            if(caster.Mana!=before||native.View.ActiveCombatantId!=caster.Id.Value)
                throw new Exception("Le refus d’un Art ne doit rien consommer.");
        }
        Refuse(locked,new(CombatArts.VeilSkill,hero.Id.Value,hero.Id.Value),hero);
        var inventory=new NativePrologueInventory();
        inventory.IntroduceArtsFromStory();
        var native=SideBattleSession.StartScenario(run,inventory);
        if(!native.View.ArtsIntroduced||native.View.Allies.Single(a=>a.Combatant.Id==hero.Id.Value).Arts!.Single().ManaCost!=10)
            throw new Exception("Arts de scénario non déverrouillés.");
        Refuse(native,new(CombatArts.AnalyseSkill,hero.Id.Value,foe.Id.Value),hero);
        var veil=native.Send(new(CombatArts.VeilSkill,hero.Id.Value,hero.Id.Value)).GetAwaiter().GetResult();
        var veilCue=veil.Events.First(e=>e.SkillKey==CombatArts.VeilSkill);
        paint.Prepare(veilCue,Tex);
        var protection=native.View.Allies.First().Combatant.StatusEffects.Single(s=>s.Key==CombatArts.VeilStatus);
        if(ArtResult(veilCue)!="Groupe protégé" || StatusCaption(protection)!="Voile · 3 tours" ||
           StatusCaption(protection with {TicksRemaining=CombatTime.TicksPerTurn+1})!="Voile · 1 tour" ||
           veilCue.Impacts.Any(i=>ImpactLines(i,true).Any()))
            throw new Exception("Le Voile doit annoncer une protection de groupe et une durée en tours.");
        if(party.Any(a=>!paint.TrackIds(a.Id.Value).Contains("bless")))throw new Exception("Protection visible sur chaque allié.");
        if(hero.Mana!=20||!CombatArts.HasUsed(battle,hero)||party.Any(a=>!a.StatusEffects.Any(e=>e.Key==CombatArts.VeilStatus)))
            throw new Exception("Voile : coût, limite et protection de groupe.");
        hero.DebugSetVitals(hero.MaxVitality,0);
        hero.ApplyDamage(20);
        if(hero.CurrentVitality!=hero.MaxVitality-19)throw new Exception("Voile : réduction réelle au dernier point d’application.");
        Refuse(native,new(CombatArts.TelekinesisSkill,mina.Id.Value,foe.Id.Value,Register:CombatArts.Advance),mina);
        var movement=native.Send(new(CombatArts.TelekinesisSkill,mina.Id.Value,foe.Id.Value,Register:CombatArts.Repel)).GetAwaiter().GetResult();
        if(mina.Mana!=20||movement.Events.First(e=>e.SkillKey==CombatArts.TelekinesisSkill).RankChanges?.Count!=1)
            throw new Exception("Télékinésie : coût et déplacement de rang autorisé.");
        paint.Prepare(movement.Events.First(e=>e.SkillKey==CombatArts.TelekinesisSkill),Tex);
        if(!paint.TrackIds(foe.Id.Value).Contains("bear"))throw new Exception("Peluche absente du déplacement.");
        var scan=native.Send(new(CombatArts.AnalyseSkill,satyr.Id.Value,foe.Id.Value)).GetAwaiter().GetResult();
        paint.Prepare(scan.Events.First(e=>e.SkillKey==CombatArts.AnalyseSkill),Tex);
        if(!paint.TrackIds(foe.Id.Value).Contains("scan"))throw new Exception("Lecture sans inscription.");
        var scannedEnemies=battle.Enemies.Where(e=>!e.IsDefeated).ToArray();
        if(satyr.Mana!=20||scan.Events.First(e=>e.SkillKey==CombatArts.AnalyseSkill).ThreatenedTargetIds?.ToHashSet().SetEquals(scannedEnemies.Select(e=>e.Id.Value))!=true||
            scannedEnemies.Any(e=>!run.KnowsAnalyzedEnemy(e.SourceDefinitionKey)||!inventory.KnownAnalyzedEnemyKeys.Contains(e.SourceDefinitionKey)))
            throw new Exception("Analyse : connaissance permanente de toutes les cibles non conservée.");
        // Nouveau combat avec de nouvelles instances, issu de l’inventaire sérialisable :
        // la lecture dépend de la définition et non de l’instance ou d’un état actif.
        var restored=NativePrologueInventory.Restore(inventory.Export());
        var restoredAnalysisSession=SideBattleSession.StartScenario(BattleCharsetReference.Start("Vérification mémoire Analyse",now),restored);
        if(restoredAnalysisSession.View.Enemies.Any(e=>!e.CanInspect)||!scannedEnemies.All(e=>restored.KnownAnalyzedEnemyKeys.Contains(e.SourceDefinitionKey)))
            throw new Exception("Analyse : le bestiaire restauré doit révéler les mêmes espèces au combat suivant.");
        GD.Print("ANALYSE_ALL_LIVING_PERMANENT_OK");
        hero.DebugSetVitals(hero.MaxVitality-20,0);
        hero.ApplyStatusEffect(Leds.GameEngine.Domain.Combats.StatusEffects.CombatStatusEffect.Create(
            "test.art.silence","Silence",Leds.GameEngine.Domain.Combats.StatusEffects.StatusEffectKind.Silence,
            battle.StatusClockFor(hero.Id.Value),30,sourceCombatantId:foe.Id.Value));

        var soothe=native.Send(new(CombatArts.SoothingSkill,hizumi.Id.Value,hero.Id.Value)).GetAwaiter().GetResult();
        var soothingCue=soothe.Events.First(e=>e.SkillKey==CombatArts.SoothingSkill);
        paint.Prepare(soothingCue,Tex);
        if(ArtResult(soothingCue)!="Altération dissipée")throw new Exception("Dissipation non signalée.");
        if(!paint.TrackIds(hero.Id.Value).Contains(ResourceRestorationVisuals.Health))throw new Exception("Soin sans étoiles communes.");
        GD.Print("LAVIS_ARTS_EVENTS_OK");
        if(hizumi.Mana!=23||hero.StatusEffects.Any(e=>e.Key=="test.art.silence")||
           soothe.Events.First(e=>e.SkillKey==CombatArts.SoothingSkill).Impacts?.Single().VitalityDelta!=-5)
            throw new Exception("Apaisement : coût, dissipation et 5 % de PV maximum.");
        var saved=NativePrologueInventory.Restore(inventory.Export());
        var next=SideBattleSession.StartScenario(BattleCharsetReference.Start("Reprise",now),saved);
        if(!next.View.Enemies.Single(e=>e.Combatant.SourceDefinitionKey==foe.SourceDefinitionKey).CanInspect)
            throw new Exception("La connaissance de l’ennemi doit survivre à la rencontre suivante.");
        for(int i=0;i<20&&battle.ActiveCombatantId!=hero.Id.Value;i++)battle.AdvanceToNextCombatant();
        Refuse(native,new(CombatArts.VeilSkill,hero.Id.Value,hero.Id.Value),hero);
        // Independent, deterministic physical/magical/periodic damage and
        // recipient turn-clock assertions, with no enemy AI in the measurement.
        var durationFight=BattleCharsetReference.Start("Durée Voile",now).RequireActiveTacticalCombat();
        var protectedHero=durationFight.Allies.First();
        var enemy=durationFight.Enemies.First();
        CombatArts.ApplyVeil(durationFight,protectedHero);
        var resolver=new Leds.GameEngine.Application.Combats.Effects.CombatSkillEffectResolver();
        int ResolveHit(string category)
        {
            enemy.ApplyEquipmentCombatModifiers(100,0,0,criticalChanceBonusPercent:-100);
            protectedHero.DebugSetVitals(protectedHero.MaxVitality,0);
            var skill=CombatantSkill.Create("test.voile."+category,"Impact contrôlé","Damage","SingleEnemy","Damage",
                0,0,30,category:category,emotionalRegister:"Neutral");
            resolver.Resolve(durationFight,enemy,skill,[protectedHero]);
            return protectedHero.MaxVitality-protectedHero.CurrentVitality;
        }
        int reducedMagic=ResolveHit("Magic"),reducedPhysical=ResolveHit("Physical");
        protectedHero.DebugSetVitals(protectedHero.MaxVitality,0);
        var clock=durationFight.StatusClockFor(protectedHero.Id.Value);
        protectedHero.ApplyStatusEffect(Leds.GameEngine.Domain.Combats.StatusEffects.CombatStatusEffect.Create(
            "test.art.poison","Poison",Leds.GameEngine.Domain.Combats.StatusEffects.StatusEffectKind.DamageOverTime,
            clock,CombatTime.TicksPerTurn,20,tickInterval:CombatTime.TicksPerTurn,sourceCombatantId:enemy.Id.Value));
        protectedHero.TickStatusEffects(clock+CombatTime.TicksPerTurn);
        if(protectedHero.CurrentVitality!=protectedHero.MaxVitality-19)throw new Exception("Le Voile doit aussi réduire les dégâts périodiques.");
        protectedHero.DispelOneStatusStack(e=>e.Key=="test.art.poison");
        protectedHero.DebugSetVitals(protectedHero.MaxVitality,0);
        // The caster uses the Art during their current activation; its three
        // recipient turns are the three following full activations.
        durationFight.AdvanceToNextCombatant();
        for(int turn=1;turn<=3;turn++)
        {
            for(int step=0;step<12&&durationFight.ActiveCombatantId!=protectedHero.Id.Value;step++)durationFight.AdvanceToNextCombatant();
            if(!protectedHero.StatusEffects.Any(e=>e.Key==CombatArts.VeilStatus))
                throw new Exception($"Le Voile doit couvrir le tour {turn}.");
            durationFight.AdvanceToNextCombatant();
            if(protectedHero.StatusEffects.Any(e=>e.Key==CombatArts.VeilStatus)!=(turn<3))
                throw new Exception($"Expiration du Voile incorrecte après le tour {turn}.");
        }
        int magic=ResolveHit("Magic"),physical=ResolveHit("Physical");
        if(reducedMagic!=(int)Math.Round(magic*.95,MidpointRounding.AwayFromZero)||
           reducedPhysical!=(int)Math.Round(physical*.95,MidpointRounding.AwayFromZero))
            throw new Exception($"Le Voile doit réduire les deux catégories de dégâts ({reducedMagic}/{magic}, {reducedPhysical}/{physical}).");
        GD.Print("COMBAT_ARTS_EFFECTS_OK : verrou, coûts 10/10/10/7, ciblage refusé, protection réelle, mouvement, analyse persistante, apaisement, limite.");
    }

    private static void VerifyFolieFinds()
    {
        var bag=new NativePrologueInventory();
        bag.IntroduceArtsFromStory();
        bag.ObserveLensNote();bag.ReadLensNote();bag.ObserveLensRock();bag.MoveLensRock();
        var herb1=bag.Collect("folie-herbe-1");
        var herb2=bag.Collect("folie-herbe-2");
        var fragment=bag.Collect("folie-fragment");
        var key=bag.Collect("folie-cle");
        if(herb1?.DefinitionKey!=ClearingEncounter.HerbKey||herb2?.DefinitionKey!=ClearingEncounter.HerbKey||
           fragment is null||key is null||bag.Count(ClearingEncounter.HerbKey)!=2||
           !fragment.CanConsumeInCombat||fragment.IsUsableOutsideCombat||key.CanConsumeInCombat||key.IsUsableOutsideCombat||
           bag.Collect("folie-cle")!=null||!NativePrologueInventory.Valid(bag.Export()))
            throw new Exception("Les quatre trouvailles de la Folie doivent être uniques et utilisables conformément à leur définition.");
        var saved=bag.Export();
        bag=NativePrologueInventory.Restore(saved);
        if(!NativePrologueInventory.Equivalent(saved,bag.Export()))
            throw new Exception("Les quatre trouvailles doivent survivre à la reprise.");
        fragment=bag.Items.Single(i=>i.Id==fragment.Id);
        var run=BattleCharsetReference.Start("Vérification",DateTimeOffset.UtcNow);
        var native=SideBattleSession.StartScenario(run,bag);
        var combat=run.RequireActiveTacticalCombat();
        var actor=combat.Allies.First();
        var foe=combat.Enemies.First();
        var item=native.View.UsableBattleItems.Single(i=>i.ItemId==fragment.Id.Value);
        if(item.TargetingType!="SingleEnemy"||item.LegalTargetIds is null||
           !item.LegalTargetIds.ToHashSet().SetEquals(combat.Enemies.Where(e=>!e.IsDefeated).Select(e=>e.Id.Value)))
            throw new Exception("Le fragment doit cibler uniquement un ennemi vivant.");
        try
        {
            native.Send(new("item",actor.Id.Value,actor.Id.Value,Item:fragment.Id.Value)).GetAwaiter().GetResult();
            throw new Exception("Le fragment ne doit pas viser un allié.");
        }
        catch(ConflictException){}
        if(fragment.Quantity!=1)throw new Exception("Une cible invalide ne doit pas consommer le fragment.");
        native.Send(new("item",actor.Id.Value,foe.Id.Value,Item:fragment.Id.Value)).GetAwaiter().GetResult();
        if(fragment.Quantity!=0||!foe.StatusEffects.Any(e=>e.DisplayName=="Aveuglement"))
            throw new Exception("L’objet consommé doit appliquer l’aveuglement.");
        var resolver=new Leds.GameEngine.Application.Combats.Effects.CombatSkillEffectResolver();
        foe.ApplyEquipmentCombatModifiers(100,0,0,criticalChanceBonusPercent:-100);
        foreach(var ally in combat.Allies)ally.DebugSetVitals(ally.MaxVitality,12);
        var hp=combat.Allies.Select(a=>(a.CurrentVitality,a.Guard)).ToArray();
        var group=CombatantSkill.Create("test.folie.blind","Attaque de zone","Damage","AllEnemies","Damage",
            0,0,30,category:"Magic",emotionalRegister:"Neutral");
        var missed=resolver.Resolve(combat,foe,group,combat.Allies);
        if(!combat.Allies.Select(a=>(a.CurrentVitality,a.Guard)).SequenceEqual(hp)||
           missed.LogEntries.Count(e=>e.Type=="AttackMissed")!=combat.Allies.Count||
           foe.StatusEffects.Any(e=>e.DisplayName=="Aveuglement"))
            throw new Exception("La prochaine attaque de zone doit rater toutes ses cibles sans toucher les PV ni la garde.");
        resolver.Resolve(combat,foe,group,combat.Allies);
        if(combat.Allies.Select(a=>(a.CurrentVitality,a.Guard)).SequenceEqual(hp))
            throw new Exception("La deuxième attaque ne doit plus être aveuglée.");
        // Even a guaranteed basic hit misses; a non-attacking activation
        // does not consume the effect early, but the owner’s turn expires it.
        CombatBlindness.Apply(combat,actor,foe,"Fragment bioluminescent");
        var victim=combat.Allies.Last();
        victim.DebugSetVitals(victim.MaxVitality,12);
        var basicMiss=resolver.Resolve(combat,foe,TacticalBasicAttack.For(foe),[victim]);
        if(victim.CurrentVitality!=victim.MaxVitality||victim.Guard!=12||
            !basicMiss.LogEntries.Any(e=>e.Type=="AttackMissed")||foe.StatusEffects.Any(e=>e.Kind==Leds.GameEngine.Domain.Combats.StatusEffects.StatusEffectKind.Blind))
            throw new Exception("L’attaque de base doit rater même si elle est normalement garantie.");
        foreach(var ally in combat.Allies)ally.DebugSetVitals(ally.MaxVitality,0);
        CombatBlindness.Apply(combat,actor,foe,"Fragment bioluminescent");
        CombatBlindness.Apply(combat,actor,foe,"Fragment bioluminescent");
        for(int i=0;i<20&&combat.ActiveCombatantId!=foe.Id.Value;i++)combat.AdvanceToNextCombatant();
        if(combat.ActiveCombatantId!=foe.Id.Value||foe.StatusEffects.Count(e=>e.Key==CombatBlindness.Status)!=1)
            throw new Exception("L’aveuglement doit survivre jusqu’au prochain tour du porteur sans cumuler.");
        combat.AdvanceToNextCombatant();
        if(foe.StatusEffects.Any(e=>e.Key==CombatBlindness.Status))
            throw new Exception("L’aveuglement doit disparaître à la fin du tour, même sans attaque.");
        var recovered=NativePrologueInventory.Restore(bag.Export());
        if(recovered.Count(fragment.DefinitionKey)!=0||!recovered.Collected("folie-fragment")||recovered.Count(key.DefinitionKey)!=1)
            throw new Exception("La consommation et la clé doivent persister.");
        GD.Print("FOLIE_FINDS_COMBAT_OK : quatre objets uniques, ciblage hostile, attaque ratée, consommation et reprise.");
    }

    private static void VerifyGreenStone()
    {
        var run=BattleCharsetReference.Start("Vérification",DateTimeOffset.UtcNow);
        var item=Leds.GameEngine.Domain.Runs.EngravedStones.CreateGreen();
        if(!item.CanConsumeInCombat||!item.IsUsableOutsideCombat||
            Leds.GameEngine.Domain.Rewards.MerchantTrade.SalePrice(item)!=0||
            Leds.GameEngine.Domain.Runs.EngravedStones.EffectLabel(item)!=Leds.GameEngine.Domain.Runs.EngravedStones.GreenEffect)
            throw new Exception("La pierre verte doit être un consommable de groupe sans prix.");
        run.AddRunItem(item);
        var combat=run.RequireActiveTacticalCombat();
        var party=combat.Allies.ToArray();var actor=party[0];var living=party[1];var capped=party[2];var defeated=party[3];
        actor.DebugSetVitals(actor.MaxVitality-25,0);
        living.DebugSetVitals(living.MaxVitality-30,0);
        capped.DebugSetVitals(capped.MaxVitality-4,0);
        defeated.ApplyVitalityDamage(defeated.CurrentVitality);
        combat.OnCombatantDefeated(defeated.Id.Value);
        var native=new SideBattleSession(run);
        if(native.View.ActiveCombatantId!=actor.Id.Value)throw new Exception("Initiative du test de pierre verte incorrecte.");
        var card=native.View.UsableBattleItems.Single(i=>i.ItemId==item.Id.Value);
        if(card.TargetingType!="AllAllies"||card.TacticalAreaShape!="Map"||
            card.LegalTargetIds is null||card.LegalTargetIds.Count!=3||card.LegalTargetIds.Contains(defeated.Id.Value))
            throw new Exception("La pierre verte doit viser l’ensemble des alliés vivants.");
        int[] before=combat.Allies.Select(a=>a.CurrentVitality).ToArray();
        int[] enemiesBefore=combat.Enemies.Select(a=>a.CurrentVitality).ToArray();
        try
        {
            native.Send(new("item",actor.Id.Value,combat.Enemies.First().Id.Value,Item:item.Id.Value)).GetAwaiter().GetResult();
            throw new Exception("Une pierre verte ne doit pas viser un ennemi.");
        }
        catch(ConflictException){}
        if(item.Quantity!=1||combat.Allies.Select(a=>a.CurrentVitality).SequenceEqual(before)==false)
            throw new Exception("Une cible illégale ne doit pas consommer la pierre verte.");
        var response=native.Send(new("item",actor.Id.Value,Item:item.Id.Value)).GetAwaiter().GetResult();
        var use=response.Events.First(e=>e.Kind=="Item"&&e.SkillKey==item.DefinitionKey);
        if(item.Quantity!=0||native.View.UsableBattleItems.Any(i=>i.ItemId==item.Id.Value)||
            actor.CurrentVitality!=Math.Min(actor.MaxVitality,before[0]+120)||living.CurrentVitality!=Math.Min(living.MaxVitality,before[1]+120)||
            capped.CurrentVitality!=capped.MaxVitality||defeated.CurrentVitality!=0||
            !combat.Enemies.Select(a=>a.CurrentVitality).SequenceEqual(enemiesBefore))
            throw new Exception("La pierre verte doit soigner 120 PV par allié vivant et ne doit pas réanimer.");
        if(use.Impacts?.Count!=3||Leds.GameEngine.Domain.Rewards.MerchantTrade.SalePrice(item)!=0)
            throw new Exception("La pierre verte requiert trois soins réels et aucun prix de vente.");
        GD.Print("GREEN_STONE_OK : soin réel de 120 PV (plafonné) pour tous les alliés vivants, plafond, aucun ennemi ni résurrection et consommation unique.");
    }

    private static void VerifyPriestessProtection()
    {
        var inventory=new NativePrologueInventory();
        if(inventory.ReceivePriestessBlessing())throw new Exception("La stèle doit d’abord être lue.");
        inventory.ObservePriestessInscription();
        if(!inventory.ReceivePriestessBlessing()||inventory.ReceivePriestessBlessing())
            throw new Exception("Bénédiction unique par scénario.");
        var state=inventory.Export();
        inventory=NativePrologueInventory.Restore(state);
        if(!NativePrologueInventory.Equivalent(state,inventory.Export())||!inventory.PriestessPending)
            throw new Exception("La bénédiction doit survivre à la reprise avant combat.");
        var run=ClearingEncounter.Start("Test",DateTimeOffset.UtcNow);
        var battle=run.RequireActiveTacticalCombat();
        // This is the actual one-off scenario session factory, not the atelier.
        SideBattleSession.StartScenario(run,inventory);
        var hero=battle.Allies.Single();
        if(inventory.PriestessPending||!inventory.PriestessReceived||!hero.HasPriestessBlessing||
            inventory.TransferPriestessBlessing(battle)||!hero.StatusEffects.Any(s=>s.Key==Combatant.PriestessBlessingKey))
            throw new Exception("Transfert unique de la récompense au combat de scénario.");
        hero.DebugSetVitals(100,10);
        var restored=NativeRunCheckpoint.Decode(NativeRunCheckpoint.Encode(run)).RequireActiveTacticalCombat();
        hero=restored.Allies.Single();
        if(!hero.HasPriestessBlessing||hero.PreviewPriestessDamage(30)!=15||!hero.HasPriestessBlessing||
            hero.DispelOneStatusStack(s=>s.Key==Combatant.PriestessBlessingKey))
            throw new Exception("La garde et le survol ne consomment pas la charge, sauvegarde comprise.");
        hero.ApplyVitalityDamage(10);
        if(!hero.HasPriestessBlessing||hero.CurrentVitality!=90)throw new Exception("Un coût en PV n’est pas un coup.");
        hero.ApplyDamage(30);
        if(hero.CurrentVitality!=85||hero.Guard!=0||hero.HasPriestessBlessing)
            throw new Exception("Le premier coup de 30 doit coûter 15 et consommer la bénédiction.");
        if(!NativeDiscoveries.Read(inventory).Single().Resolved||!NativeDiscoveries.Read(NativePrologueInventory.Restore(inventory.Export())).Single().Resolved)
            throw new Exception("Le journal doit conserver le sceau après consommation et reprise.");
        hero.ApplyDamage(30);
        if(hero.CurrentVitality!=55)throw new Exception("Le second coup ne doit plus être réduit.");
        // Real attack resolver, no tutorial or new encounter connected to Temple.
        var actual=ClearingEncounter.Start("Test",DateTimeOffset.UtcNow).RequireActiveTacticalCombat();
        var target=actual.Allies.Single();var wolf=actual.Enemies.Single();
        int initialVitality=target.MaxVitality;
        target.DebugSetVitals(initialVitality,0);
        target.GrantPriestessBlessing();
        var resolver=new Leds.GameEngine.Application.Combats.Effects.CombatSkillEffectResolver();
        wolf.ApplyEquipmentCombatModifiers(100,0,0,criticalChanceBonusPercent:-100);
        int raw=TacticalBasicAttack.DamageAgainst(wolf,target,actual.UsesCampaignBalance);
        resolver.Resolve(actual,wolf,TacticalBasicAttack.For(wolf),[target]);
        if(target.CurrentVitality!=initialVitality-(raw/2+raw%2)||target.HasPriestessBlessing)
            throw new Exception("Résolution du premier impact de combat incorrecte.");
        resolver.Resolve(actual,wolf,TacticalBasicAttack.For(wolf),[target]);
        if(target.CurrentVitality!=initialVitality-(raw/2+raw%2)-raw)
            throw new Exception("Le second impact du vrai résolveur doit être entier.");
        GD.Print("PRIESTESS_BLESSING_COMBAT_OK : transfert, reprise, premier coup et garde, second entier, aucun effet sur coût PV.");
    }
}
