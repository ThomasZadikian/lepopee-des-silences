using Godot;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Domain.Runs.Spatial;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Application.Common.Exceptions;

public partial class SideBattle
{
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

    private void Verify()
    {
        CheckLayout(["porteur", "training-fist"], 1, [new(542.307f, 510.981f, 149.181f, 127.947f), new(1055.332f, 487.375f, 92.454f, 104.525f)]);
        CheckLayout(["porteur", "mina", "mane-canon", "thomas", "veilleur-tapis", "porteur-plateau", "sentinelle-seuil"], 4,
            [new(519.452f,568.555f,151.788f,127.678f),new(368.752f,553.38f,106.723f,102.343f),
             new(279.276f,476.556f,111.961f,117.743f),new(588.688f,397.836f,128.275f,120.056f),
             new(1178.766f,441.464f,126.801f,112.751f),new(1329.573f,491.731f,98.029f,97.147f),new(1049.439f,518.288f,175.743f,158.308f)]);
        CheckLayout(["porteur", "training-fist", "grand-mannequin", "training-archer"], 1,
            [new(551.56f,506.513f,143.769f,118.614f),new(1111.259f,579.039f,95.796f,100.906f),
             new(1045.915f,466.136f,187.431f,155.91f),new(978.556f,346.929f,84.996f,87.233f)]);
        GD.Print("SIDE_BATTLE_PROJECTION_OK 13 anchors");
        void Drain()
        {
            for (int i = 0; i < 100 && duration > 0; i++) { if (phase == "action") Contact(); Next(); }
            if (duration > 0 || busy) throw new Exception("Événements non consommés.");
        }
        void Press(string label)
        {
            var b = buttons.Single(x => x.Text.StartsWith(label) && !x.Disabled);
            b.EmitSignal(Button.SignalName.Pressed);
            Drain();
        }
        Drain();
        var resumed = NativeRunCheckpoint.Decode(NativeRunCheckpoint.Encode(((SideBattleSession)session).Run));
        if (resumed.RequireActiveTacticalCombat().Id.Value != view.Id) throw new Exception("Combat perdu");
        if (!IsClearing)
        {
            VerifyTransport((SideBattleSession)session);
            foreach (var k in SideBattleSession.Presets)
            {
                Reset(k); Drain();
                var a = Active!; var target = a.BasicAttack!.LegalTargetIds.First();
                var before = life[target];
                try { session.Send(new("pass", Guid.NewGuid())).GetAwaiter().GetResult(); throw new Exception("Acteur périmé accepté"); }
                catch (ConflictException) { }
                Press("Attaque"); Choose(target); Drain();
                if (before - life[target] != a.BasicAttack.Damage) throw new Exception("Delta incorrect");
            }
            Reset("talent-interposition"); Drain(); Press("Techniques"); Press("Contre-garde");
            if (journal.Count == 0) throw new Exception("Réaction manquante");
            Reset("grand-mannequin"); Drain();
            if (view.Enemies.Count != 3 || view.Allies.Count != 3) throw new Exception("Équipes incomplètes");
            foreach (var box in labels.Values)
                if (frames.Values.Any(f => f.Bounds.Intersects(box))) throw new Exception("Étiquette sur un combattant.");
            Reset("talent-rafale"); Drain();
            Press("Techniques");
            if (!buttons.Any(b => b.Text.Contains("Rafale"))) throw new Exception("Rafale absente");
            Reset("melee"); Drain();
            var run = ((SideBattleSession)session).Run;
            run.AddRunItem(Leds.GameEngine.Domain.Runs.RunItem.Create("test.soins", "Soin", "Soin de test",
                Leds.GameEngine.Domain.Runs.RunItemType.Consumable, Leds.GameEngine.Domain.Runs.RunItemRarity.Common,
                1, Leds.GameEngine.Domain.Runs.RunItemEffectType.Heal, 10, isUsableInCombat: true));
            session = new SideBattleSession(run); Sync(); Browse("items");
            Press("Soin");
            if (selection != null) { Choose(selection.Targets.Last()); Drain(); }
            if (session.View.UsableBattleItems.Any(i => i.DefinitionKey == "test.soins")) throw new Exception("Objet non consommé");
            GD.Print("INFINITE_WAY_TRAINING_SMOKE_OK"); GetTree().Quit(); return;
        }
        if (seats.Length != 2 || seats[1].Figure != "wolf") throw new Exception("Loup absent");
        Press("Se déplacer"); Press("Milieu");
        if (view.Allies.Single().Rank != "middle") throw new Exception("Déplacement absent");
        Press("Attendre"); Reset(preset); Drain(); Press("Garde");
        if (!journal.Any(x => x.Contains("Garde"))) throw new Exception("Garde absente");
        for (int n = 0; n < 20 && !Ended; n++)
        {
            Press("Attaque");
            _UnhandledInput(new InputEventKey { Pressed = true, Keycode = Key.Key1 });
            Drain();
        }
        if (!Ended || view.DamageMeter?.Entries.Count == 0 || ((SideBattleSession)session).Run.ActiveCombatId != null) throw new Exception("Issue absente");
        Press("Bilan"); Press("Retour");
        GD.Print($"CLEARING_DUEL_OK scene={GetType().Name} status={view.Status} round={view.RoundNumber}");
        Press("Continuer");
    }

    private static void VerifyTransport(SideBattleSession local)
    {
        var dto = RunDto.FromDomain(local.Run);
        var opening = new SpatialHallBattleView(local.View.Id, 4, SpatialHallEncounterState.Active, null, dto, local.View);
        Guid request = Guid.Empty;
        var adapter = new SpatialBattleSession(opening, [], (o, _) =>
        {
            if (o.ExpectedRunRevision != 4 || o.CombatId != opening.CombatId || o.Action != SpatialHallTurnAction.EndTurn)
                throw new Exception("Mauvais ordre spatial");
            if (request == Guid.Empty) { request = o.RequestId; throw new IOException("Réponse perdue (test)"); }
            if (request != o.RequestId) throw new Exception("Identifiant de relance modifié");
            return Task.FromResult(new SpatialHallTurnResult(SpatialHallTurnStatus.Replayed, opening with { RunRevision = 5 }));
        }, CancellationToken.None);
        var pass = new SideBattleSession.Order("pass", local.View.ActiveCombatantId!.Value);
        try { adapter.Send(pass).GetAwaiter().GetResult(); throw new Exception("Réponse inattendue"); }
        catch (IOException) { }
        adapter.Send(pass).GetAwaiter().GetResult();
        if (adapter.Current.RunRevision != 5) throw new Exception("Révision incorrecte");
        GD.Print("SIDE_BATTLE_RETRY_OK");
    }
}
