using Godot;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;

public partial class MainMenu
{
    async void OpenGhostPreview()
    {
        try
        {
            var tree=GetTree();var bag=new NativePrologueInventory();
            bag.IntroduceArtsFromStory();
            var run=PrologueFollyEncounter.StartWithEnemies("Porteur",DateTimeOffset.UtcNow,bag,"preview.emperor",[CampaignEnemyCatalog.Spawn(GhostEnemySkills.Ghost),CampaignEnemyCatalog.Spawn(GhostEnemySkills.Soldier),CampaignEnemyCatalog.Spawn(GhostEnemySkills.Soldier)]);
            var scene=GD.Load<PackedScene>(BattleScreen.ScenePath).Instantiate<SideBattle>();
            scene.Configure(BattleStage.AnnexEncounter,SideBattleSession.StartScenario(run,bag),"Chambre retirée · Fantôme des vieilles guerres");
            if(tree.ChangeSceneToNode(scene)!=Error.Ok)throw new Exception("Échec du preview.");
            await tree.ToSignal(tree,SceneTree.SignalName.SceneChanged);
            await tree.ToSignal(tree.CreateTimer(5),SceneTreeTimer.SignalName.Timeout);
            await tree.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            var path=OS.GetCmdlineUserArgs().FirstOrDefault(s=>s.StartsWith("--ghost-capture="))?.Split('=',2)[1];
            if(path!=null&&tree.Root.GetTexture().GetImage().SavePng(path)!=Error.Ok)throw new Exception("Capture impossible.");
            GD.Print("GHOST_PREVIEW_NATIVE_OK");tree.Quit();
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
}
