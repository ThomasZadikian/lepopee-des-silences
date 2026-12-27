using Godot;

// Moteno's agreed building: the broad arch west of the circular fountain
// in city-annex. The interior is a three-floor native stage. The briefing remains a separate story event.
internal static class NoOoluthLabLocation
{
    internal static readonly Vector2 DoorFoot=new(8570,9608);
    internal static bool Hit(Vector2 at)=>new Rect2(DoorFoot-new Vector2(115,215),new(230,216)).HasPoint(at);
    internal const string MarkerId="story-moteno-lab";
    internal const string Direction="Le laboratoire se trouve dans l’annexe, à gauche de la grande fontaine. Vous reconnaîtrez son télescope sur le toit.";
    internal static NoOoluthCartography.EventMarker Marker()=>new(MarkerId,"Laboratoire de Moteno",DoorFoot,true,"city");
}
