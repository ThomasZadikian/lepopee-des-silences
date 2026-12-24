using Godot;

// Approved, single native combat screen. Stage is only the presentation context;
// all encounters, including training and scripted bosses, use TacticalCombat.
internal enum BattleStage { Training, Clearing, Hall, Palier, ProloguePreview }

internal static class BattleScreen
{
    internal const string ScenePath="res://SideBattle.tscn";

    internal static SideBattle CreatePreview(BattleStage stage,Leds.GameEngine.Domain.Runs.RunItem? herb=null)
    {
        if(stage is not (BattleStage.Training or BattleStage.Clearing))
            throw new ArgumentException("Seuls les ateliers et le duel de prévisualisation sont jetables.");
        var battle=Instantiate();
        battle.Configure(stage,null,null,herb);
        return battle;
    }

    // A real traversal supplies an existing, authoritative, persisted combat.
    // The screen never starts a disposable encounter as a campaign fallback.
    internal static SideBattle CreateForSession(IBattleSession session,BattleStage stage,string title)
    {
        ArgumentNullException.ThrowIfNull(session);
        if(session is not (NativeCampaignSession or SpatialBattleSession)||stage==BattleStage.Training)
            throw new ArgumentException("Une traversée exige une session de campagne et un décor de combat.");
        var battle=Instantiate();
        battle.Configure(stage,session,title);
        return battle;
    }

    // The scenario tutorial is an authored one-off encounter (not a fallback for
    // a persistent Palace battle). It must receive the actually collected herb.
    internal static void OpenClearingTutorial(SceneTree tree,Leds.GameEngine.Domain.Runs.RunItem herb)
    {
        ArgumentNullException.ThrowIfNull(herb);
        OpenPreview(tree,BattleStage.Clearing,herb);
    }

    internal static void OpenPreview(SceneTree tree,BattleStage stage,Leds.GameEngine.Domain.Runs.RunItem? herb=null)
    {
        var battle=CreatePreview(stage,herb);
        var status=tree.ChangeSceneToNode(battle);
        if(status!=Error.Ok)
        {
            battle.Free();
            throw new InvalidOperationException($"Impossible de charger le combat unique : {status}");
        }
    }

    internal static void OpenProloguePreview(SceneTree tree)
    {
        var battle=Instantiate();
        battle.Configure(BattleStage.ProloguePreview,PrologueFollyEncounter.Preview(),"Souterrains · Atelier du prologue");
        if(tree.ChangeSceneToNode(battle)!=Error.Ok){battle.Free();throw new InvalidOperationException("Impossible de lancer le combat du prologue.");}
    }

    private static SideBattle Instantiate()=>GD.Load<PackedScene>(ScenePath).Instantiate<SideBattle>();

    internal static void Verify()
    {
        var training=CreatePreview(BattleStage.Training);
        var clearing=CreatePreview(BattleStage.Clearing);
        try
        {
            if(training.SceneFilePath!=ScenePath||clearing.SceneFilePath!=ScenePath||training.IsClearing||!clearing.IsClearing)
                throw new Exception("Le duel et l'atelier doivent instancier la même scène de combat.");
            try{CreatePreview(BattleStage.Hall);throw new Exception("Une salle de campagne ne peut pas ouvrir un atelier de secours.");}
            catch(ArgumentException){}
        }
        finally{training.Free();clearing.Free();}
        GD.Print("SINGLE_BATTLE_SYSTEM_OK");
    }
}
