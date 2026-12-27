using Godot;

// A discreet gilt stamp, reserved for completed narrative sequences.
internal sealed partial class NativeDiscoverySeal : Control
{
    public override void _Draw()
    {
        var gold=new Color("#d7ad73");
        var center=Size*.5f;
        float radius=Mathf.Min(Size.X,Size.Y)*.43f;
        DrawCircle(center,radius,new Color("#6a492b"));
        DrawArc(center,radius,0,Mathf.Tau,40,gold,1.8f,true);
        DrawArc(center,radius-3,0,Mathf.Tau,40,new Color(gold,.65f),1,true);
        DrawPolyline([center+new Vector2(-6,0),center+new Vector2(-2,4),center+new Vector2(6,-5)],gold,2.4f,true);
    }
}
