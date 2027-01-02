using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Runs;

public partial class SideBattle
{
    private TacticalCombatantRuntimeDto[] EnemiesInPlay() =>
        roster.Where(u=>u.Combatant.Side=="Enemy" && u.Combatant.CurrentVitality>0).ToArray();
    private static bool Readable(TacticalCombatantRuntimeDto unit) => unit.CanInspect;

    private void Profile(Guid? id=null,int step=0)
    {
        if(phase!="ready" || busy || Ended)return;
        // The compulsory discovery step waits for the player's explicit click
        // on the target, Fiches or its keyboard shortcut.
        if(TutorialAction==ClearingEncounter.InspectAction)
        {
            var enemy=id??EnemiesInPlay().FirstOrDefault()?.Combatant.Id;
            if(enemy is Guid target)OpenTutorialProfile(target);
            return;
        }
        if(TutorialAction!=null)return;
        var list=roster.FirstOrDefault(u=>u.Combatant.Id==id)?.Combatant.Side=="Player"
            ? roster.Where(u=>u.Combatant.Side=="Player").ToArray() : EnemiesInPlay();
        if(list.Length==0)return;
        int first=Math.Max(0,Array.FindIndex(list,u=>u.Combatant.Id==id));
        inspecting=list[(first+step+list.Length)%list.Length].Combatant.Id;
        Browse("analysis");
    }

    private bool HasAtlas => roster.Any(u=>u.Combatant.Id==inspecting && Readable(u) && u.Combatant.EnemyTalents?.Talents.Count>0);
    private bool ProfileInput(InputEvent e)
    {
        if(phase!="ready"||TutorialAction is {} lesson&&lesson!=ClearingEncounter.InspectAction)return false;
        if(panel is not ("" or "inspect")||e is not InputEventKey{Pressed:true,Echo:false,Keycode:Key.I})return false;
        var underPointer=panel=="inspect"?inspecting:UnitAt(GetLocalMousePosition());
        Profile(underPointer==Guid.Empty?null:underPointer);
        return true;
    }
}
