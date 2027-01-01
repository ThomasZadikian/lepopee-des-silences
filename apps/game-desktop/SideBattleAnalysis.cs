using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Runs;

public partial class SideBattle
{
    private Guid? pendingProfile;
    private TacticalCombatantRuntimeDto[] EnemiesInPlay() =>
        roster.Where(u=>u.Combatant.Side=="Enemy" && u.Combatant.CurrentVitality>0).ToArray();
    private bool Readable(TacticalCombatantRuntimeDto unit) =>
        unit.Combatant.SourceDefinitionKey!=Run.HallExitGuardEnemyKey &&
        (unit.CanInspect || stage==BattleStage.Training && unit.Combatant.EnemyTalents!=null);

    private void Profile(Guid? id=null,int step=0)
    {
        if(phase!="ready" || TutorialAction!=null || busy || Ended)return;
        var list=EnemiesInPlay();
        if(list.Length==0)return;
        int first=Math.Max(0,Array.FindIndex(list,u=>u.Combatant.Id==id));
        inspecting=list[(first+step+list.Length)%list.Length].Combatant.Id;
        Browse("analysis");
    }

    private bool HasAtlas => roster.Any(u=>u.Combatant.Id==inspecting && Readable(u) && u.Combatant.EnemyTalents?.Talents.Count>0);
    private bool ProfileInput(InputEvent e)
    {
        if(phase!="ready"||TutorialAction!=null)return false;
        if(panel is not ("" or "inspect")||e is not InputEventKey{Pressed:true,Echo:false,Keycode:Key.I})return false;
        Profile(panel=="inspect"?inspecting:UnitAt(GetLocalMousePosition()));
        return true;
    }
}
