using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats.Tactical;

// Native disposable visual/interaction reference. Uses the real session,
// SideBattle input, engine DTO and CanvasItem draw, never campaign saves.
public partial class SideBattle
{
    private async void HorizonProofDeferred()
    {
        try
        {
            var args=OS.GetCmdlineUserArgs();string? folder=args.FirstOrDefault(x=>x.StartsWith("--horizon-capture="))?.Split('=',2)[1];
            bool capture=folder!=null&&DisplayServer.GetName()!="headless";
            if(folder!=null&&!capture)GD.Print("HORIZON_RENDER_UNAVAILABLE headless driver");
            if(capture)System.IO.Directory.CreateDirectory(folder!);
            async Task Draw(string file)
            {
                checkingDraw=true;QueueRedraw();
                for(int i=0;i<5&&checkingDraw;i++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                if(checkingDraw)throw new Exception("Horizon : le CanvasItem n'a pas dessiné "+file);
                if(capture){for(int i=0;i<3;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);QueueRedraw();await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);var image=GetViewport().GetTexture().GetImage();if(image==null||image.IsEmpty())throw new Exception("Capture réelle vide.");if(image.SavePng(System.IO.Path.Combine(folder!,file+".png"))!=Error.Ok)throw new Exception("Capture non sauvegardée.");GD.Print($"HORIZON_CAPTURE_OK {file} {image.GetWidth()}x{image.GetHeight()}");}
            }
            void Ready()
            {
                for(int i=0;i<100&&duration>0;i++)Next();
                if(phase!="ready"||busy)throw new Exception("Horizon : pas de choix actif.");
            }
            void KeyPress(Key key)=>_UnhandledInput(new InputEventKey{Pressed=true,Keycode=key});
            void Spell(string name)
            {
                Browse("skills");for(int i=0;i<3&&!buttons.Any(b=>b.Text.StartsWith(name)&&!b.Disabled);i++)buttons.First(b=>b.Text.StartsWith("Suite")).EmitSignal(Button.SignalName.Pressed);
                var b=buttons.Single(x=>x.Text.StartsWith(name)&&!x.Disabled);b.EmitSignal(Button.SignalName.Pressed);
            }
            Reset(BattleCharsetReference.Horizon);
            for(int i=0;i<100&&duration>0&&phase!="turn";i++)Next();
            if(phase!="turn"||cue==null||duration!=HorizonLayout.TurnDuration(reduced)||
                HorizonTurnSeat() is not {} turnSeat||turnSeat.Id!=cue.ActorId||!turnSeat.Ally||
                !ResourceLoader.Exists("res://assets/"+PortraitPath(turnSeat,true)))
                throw new Exception("Le bandeau doit présenter plus longtemps le combattant qui joue, en portrait entier.");
            if(HorizonLayout.TurnFigure.Position.Y>=HorizonLayout.TurnBanner.Position.Y||
                HorizonLayout.TurnFigure.End.Y<=HorizonLayout.TurnBanner.End.Y||
                HorizonLayout.TurnBanner.Size.Y>HorizonLayout.P(0,70).Y)
                throw new Exception("Le portrait entier doit dépasser le bandeau affiné.");
            await Draw("00-tour-allie");
            Ready();HorizonLayout.Verify();await Draw("01-normal");
            // Run the same production camera/idle functions with the actual formation.
            var savedSmoke=smoke;var savedReduced=reduced;var savedClock=visualClock;var savedCamera=cameraPose;
            try
            {
                smoke=false;reduced=false;visualClock=.25f;UpdateCamera(1);var firstCamera=cameraPose;
                var actorSeat=seats.First(a=>a.Ally&&life.GetValueOrDefault(a.Id)>0);
                var firstPose=FigurePose(actorSeat,frames[actorSeat.Id].Bounds);
                visualClock=3.25f;UpdateCamera(1);var secondPose=FigurePose(actorSeat,frames[actorSeat.Id].Bounds);
                if(firstCamera==cameraPose||(firstPose.Source==secondPose.Source&&firstPose.Destination==secondPose.Destination))throw new Exception("Attente figée : caméra ou sprites.");
                reduced=true;UpdateCamera(1);if(cameraPose!=Transform2D.Identity)throw new Exception("Mouvements réduits ignorés.");
            }
            finally{smoke=savedSmoke;reduced=savedReduced;visualClock=savedClock;cameraPose=savedCamera;UpdateCamera(0);}
            if(buttons.Where(b=>shortcuts.Values.Contains(b)).Any(b=>b.GetRect().End.Y>HorizonLayout.SideDock(false).End.Y+.1f))throw new Exception("Commandes hors cadre.");
            GD.Print("HORIZON_IDLE_AND_COMPACT_OK");
            var hero=Active!.Combatant;var foes=roster.Where(u=>u.Combatant.Side=="Enemy").ToArray();var mina=party.Single(u=>u.Combatant.SourceDefinitionKey=="character.mina").Combatant;
            if(hero.SourceDefinitionKey!="character.thomas"||foes[0].Combatant.StatusEffects.Count!=4||foes[2].Combatant.StatusEffects.Count!=8||mina.StatusEffects.Count!=4)throw new Exception("Le cas 4/8/4 n'est pas entièrement réel.");
            foreach(var c in new[]{foes[0].Combatant,foes[2].Combatant,mina})
            {
                var hits=statusHits.Where(h=>h.Fighter==c.Id&&h.Key!=null).ToArray();
                if(hits.Length!=c.StatusEffects.Count||hits.Select(h=>h.Key).Distinct().Count()!=hits.Length)throw new Exception($"Puces {c.DisplayName} : {hits.Length}/{c.StatusEffects.Count}.");
                foreach(var h in hits)if(h.Bounds.Position.X<0||h.Bounds.End.X>Canvas.X||h.Bounds.Position.Y<0||h.Bounds.End.Y>Canvas.Y)throw new Exception("Puces hors écran.");
            }
            GD.Print("HORIZON_STATUS_GRID_OK");
            Browse("move");await Draw("01b-rangs-directs");
            var legalLane=HorizonLanes(HorizonLayout.SoloBoss(seats)).First(l=>l.Ally&&CanMoveTo(RankOrder[2-l.Rank]));
            if(RankAt(cameraPose*legalLane.Center[1])!=RankOrder[2-legalLane.Rank]||
                buttons.Any(b=>b.Text.StartsWith("Confirmer")))throw new Exception("Le rang doit être sélectionnable sur sa ligne, sans confirmation.");
            Browse("");
            Browse("skills");if(buttons.Any(b=>b.Text.Contains(" PM")))throw new Exception("Coût redondant dans la liste des talents.");await Draw("02-talents");Browse("items");await Draw("03-objets");Browse("");
            int mana=hero.Mana;int round=view.RoundNumber;
            Attack();await Draw("03b-attaque-compacte");
            if(panel!="target"||dock.Size.Y>=HorizonLayout.P(0,250).Y||
                buttons.Single(b=>b.Text.Contains("Échap")).GetThemeFontSize("font_size")!=NativeUi.ShortcutFontSize)
                throw new Exception("Le ciblage simple doit tenir dans un cadre compact.");
            Browse("");
            Spell("Souffle de mana");await Draw("04-zone");
            if(panel!="target"||selection==null||selection.Targets.Length!=3||HorizonRecipients.Count!=3||selection.WireTarget(selection.Targets[1])!=hero.Id||Active!.Combatant.Mana!=mana||view.RoundNumber!=round||buttons.Any(b=>b.Text.StartsWith("Confirmer")))throw new Exception("Horizon : zone anticipée ou mauvais centre protocole.");
            var legalBefore=selection.Targets.ToArray();Profile(legalBefore[0]);await Draw("04b-zone-fiche");KeyPress(Key.Escape);
            if(panel!="target"||selection?.Targets.SequenceEqual(legalBefore)!=true||Active!.Combatant.Mana!=mana)throw new Exception("La fiche doit restituer le ciblage exact.");
            // Execute through the actual click target (not the wire-center caster).
            var click=frames[selection.Targets[1]].Bounds.GetCenter();ClickCombatPoint(cameraPose*click);
            for(int i=0;i<100&&duration>0&&!(phase=="action"&&cue?.SkillKey==SatyrTalents.ManaBreath);i++)Next();
            if(cue?.SkillKey!=SatyrTalents.ManaBreath||cue.ThreatenedTargetIds?.Count!=3)throw new Exception("Le clic réel doit lancer la zone sur 3 ennemis.");
            if(capture){AdvanceReplayTime(Math.Min(.22f,contactAt*.7f));await Draw("04c-action-bandeau");}
            Reset(BattleCharsetReference.Horizon);Ready();hero=Active!.Combatant;mana=hero.Mana;
            Spell("Armure de givre");await Draw("05-lanceur");
            if(panel!="target"||selection?.Targets.SequenceEqual([hero.Id])!=true||Active!.Combatant.Mana!=mana)throw new Exception("Le sort personnel doit attendre son lanceur.");
            KeyPress(Key.Enter);for(int i=0;i<100&&duration>0&&!(phase=="action"&&cue?.SkillKey==SatyrTalents.FrostArmor);i++)Next();
            if(cue?.SkillKey!=SatyrTalents.FrostArmor)throw new Exception("Entrée ne déclenche pas l'armure.");
            GD.Print("HORIZON_TARGETING_OK");
            Reset(BattleCharsetReference.Horizon);Ready();await Draw("06-before-modal");hero=Active!.Combatant;mana=hero.Mana;round=view.RoundNumber;
            var target=roster.First(u=>u.Combatant.Side=="Enemy").Combatant.Id;Profile(target);await Draw("07-essentiel");
            if(!HorizonModalOpen||horizonLayer?.Layer!=100||horizonDialog?.MouseFilter!=MouseFilterEnum.Stop||buttons.Count!=0)throw new Exception("Overlay modal non prioritaire.");
            if(horizonDialog!.CloseButton.GetThemeFontSize("font_size")!=NativeUi.ShortcutFontSize||
                horizonDialog.Body.GetChildren().OfType<Label>().Any(l=>l.Text is "Faiblesses" or "Résistances" or "Ennemis présents" or "Récompenses")||
                horizonDialog.Body.GetNodeOrNull<HBoxContainer>("Champ-Faiblesses")?.GetChildren().OfType<Label>().Count()!=2||
                horizonDialog.Body.GetNodeOrNull<HBoxContainer>("Champ-Récompense")?.GetChildren().OfType<Label>().Last().Text.EndsWith(" XP de base")!=true||
                horizonDialog.Body.GetNodeOrNull<HFlowContainer>("ChoixEnnemis")?.GetChildren().OfType<Button>().Count()!=foes.Length)
                throw new Exception("Les raccourcis et les champs courts de la fiche doivent rester compacts.");
            var modalPanel=horizonDialog.GetChildren().OfType<Panel>().Single();
            if(modalPanel.GetThemeStylebox("panel") is not StyleBoxFlat glass||glass.BgColor.A>=.9f)
                throw new Exception("Les fenêtres doivent utiliser la matière translucide des commandes.");
            var behind=roster.Where(u=>u.Combatant.Side=="Enemy").Last().Combatant;
            // A shorter modal can place a legitimate enemy-list button over
            // the old world-click fixture. Test the barrier separately, then
            // test that those visible buttons are intentionally clickable.
            var backgroundPoint=cameraPose*frames[behind.Id].Bounds.GetCenter();
            var mouse=new InputEventMouseButton{Position=backgroundPoint,GlobalPosition=backgroundPoint,ButtonIndex=MouseButton.Left,Pressed=true};
            if(!HorizonModalInput(mouse)||inspecting!=target)throw new Exception("Le clic monde fuit derrière la fenêtre.");
            KeyPress(Key.A);KeyPress(Key.T);if(!HorizonModalOpen||selection!=null||view.RoundNumber!=round||Active!.Combatant.Mana!=mana)throw new Exception("Une commande fuit derrière la fenêtre.");
            GD.Print("HORIZON_MODAL_LAYER_OK");
            var other=horizonDialog.Body.GetNode<HFlowContainer>("ChoixEnnemis").GetChildren().OfType<Button>().Single(b=>b.Text==behind.DisplayName);
            ClickCombatPoint(other.GetGlobalRect().GetCenter());await Draw("07b-autre-ennemi");
            if(inspecting!=behind.Id)throw new Exception("Les boutons ennemis restent cliquables.");
            var initialEnemy=roster.Single(u=>u.Combatant.Id==target).Combatant;
            var first=horizonDialog!.Body.GetNode<HFlowContainer>("ChoixEnnemis").GetChildren().OfType<Button>().Single(b=>b.Text==initialEnemy.DisplayName);
            ClickCombatPoint(first.GetGlobalRect().GetCenter());await Draw("07c-retour-ennemi");
            if(inspecting!=target)throw new Exception("Retour au premier ennemi impossible.");
            horizonDialog!.Tabs["Statistiques"].EmitSignal(Button.SignalName.Pressed);await Draw("08-statistiques");
            var statCards=horizonDialog!.Body.GetChildren().OfType<GridContainer>().Single().GetChildren().OfType<PanelContainer>().ToArray();
            if(statCards.Length!=12||statCards.Any(c=>c.GetChildren().OfType<HBoxContainer>().Single().GetChildren().OfType<Label>().Count()!=2))
                throw new Exception("Les statistiques doivent tenir dans des lignes à deux valeurs.");
            horizonDialog!.Tabs["Talents"].EmitSignal(Button.SignalName.Pressed);await Draw("09-six-talents");
            if(horizonDialog!.Body.GetChildren().OfType<PanelContainer>().Count()<6||roster.Single(u=>u.Combatant.Id==target).Combatant.EnemyTalents?.Talents.Count!=6)throw new Exception($"Les six talents ne sont pas présentés : cards={horizonDialog.Body.GetChildren().OfType<PanelContainer>().Count()}, inspecting={inspecting}, target={target}, tab={horizonTab}.");
            KeyPress(Key.Escape);if(HorizonModalOpen||panel!=""||view.RoundNumber!=round||Active!.Combatant.Mana!=mana)throw new Exception("La fiche consomme une action.");
            // The very same status shell is now glass and adapts to content.
            var effects=roster.Single(u=>u.Combatant.Id==target).Combatant.StatusEffects;
            OpenStatus(new StatusHit(target,effects.First().Key,default));
            for(int i=0;i<3;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            await Draw("10-etats");
            if(!StatusOpen||!HorizonModalOpen||
                horizonDialog!.Body.GetChildren().OfType<PanelContainer>().Count()!=effects.Count)
                throw new Exception($"Les états courts doivent tenir dans une fiche adaptée, sans perdre les lignes. status={StatusOpen}, modal={HorizonModalOpen}, height={horizonDialog?.PanelBounds.Size.Y}, cards={horizonDialog?.Body.GetChildren().OfType<PanelContainer>().Count()}, effects={effects.Count}.");
            KeyPress(Key.Escape);
            // The one-state case reported by Thomas, using the exact same
            // status renderer and one real effect from this fixture.
            var brief=new HorizonDialog();
            var single=effects.First();
            brief.Build("ÉTATS EN COURS","Le Veilleur","1 état actif",null,serif,[],"",_=>{},()=>{});
            brief.Talent(single.DisplayName,"ALTÉRATION",StatusDuration(single),string.Join("\n",StatusDescription(single)),HorizonStatusIcon(single));
            HorizonLayer().AddChild(brief);brief.FitToContent();
            for(int i=0;i<5;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            if(brief.PanelBounds.Size.Y>=HorizonLayout.Modal.Size.Y*.66f)
                throw new Exception($"Une fiche d’état unique ne doit pas remplir la hauteur : {brief.PanelBounds.Size.Y}, body={brief.Body.GetCombinedMinimumSize().Y}.");
            await Draw("10b-etat-unique");brief.Hide();brief.QueueFree();
            // Real roster and turn cue, isolated visual fixture of an enemy
            // announcement; actual combat resolution is tested separately.
            var enemy=roster.Single(u=>u.Combatant.Id==target).Combatant;
            cue=TacticalCombatEventDto.Turn(enemy.Id,enemy.DisplayName);BeginTurn();
            if(HorizonTurnSeat() is not {Ally:false} enemySeat||enemySeat.Id!=enemy.Id||
                !ResourceLoader.Exists("res://assets/"+PortraitPath(enemySeat,true)))
                throw new Exception("L’ennemi doit apparaître en portrait entier dans le bandeau.");
            await Draw("11-tour-ennemi");
            GD.Print("HORIZON_INLINE_DETAILS_OK");
            GD.Print("HORIZON_GLASS_TURN_COMPACT_OK");
            GD.Print("HORIZON_DOSSIER_OK");
            GD.Print("HORIZON_NATIVE_PROOF_OK");GetTree().Quit(0);
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
}
