using Godot;

public partial class SideBattle
{
    private BattleCamera.Shot cameraShot;
    private Rect2 cameraBounds;
    private Vector2 cameraSource,cameraTarget;
    private Transform2D cameraPose=Transform2D.Identity;
    private readonly Dictionary<Node2D,Transform2D> cameraDecor=[];

    void CaptureCameraDecor()
    {
        foreach(var child in GetChildren().OfType<Node2D>())
            cameraDecor[child]=child.Transform;
    }

    void PlanCamera()
    {
        cameraShot=BattleCamera.Shot.A;
        if(reduced||cue is null||!frames.TryGetValue(cue.ActorId,out var source))return;
        cameraShot=BattleCamera.Select(cue,seats.Any(s=>s.Id==cue.ActorId&&s.Boss));
        if(cameraShot==BattleCamera.Shot.A)return;
        var bounds=source.Bounds;
        cameraSource=source.Bounds.GetCenter();
        var affected=cue.Impacts.Select(i=>i.CombatantId)
            .Concat(cue.TargetId is Guid t?[t]:[])
            .Concat(cue.RankChanges?.Select(r=>r.CombatantId)??[])
            .Append(cue.ActorId).Distinct();
        var centers=new List<Vector2>();
        foreach(var id in affected)
        {
            if(frames.TryGetValue(id,out var f))
            {
                bounds=bounds.Merge(f.Bounds);
                if(id!=cue.ActorId)centers.Add(f.Bounds.GetCenter());
            }
            if(movement?.TryGetValue(id,out var dest)==true)
            {bounds=bounds.Merge(dest.Bounds);if(id==cue.ActorId)centers.Add(dest.Bounds.GetCenter());}
        }
        foreach(var readout in readouts)bounds=bounds.Merge(readout.Box);
        cameraBounds=bounds.Grow(18);
        cameraTarget=centers.Count==0?cameraSource:centers.Aggregate(Vector2.Zero,(a,b)=>a+b)/centers.Count;
    }

    void UpdateCamera(float dt=0)
    {
        if(smoke||reduced){cameraPose=Transform2D.Identity;}
        else
        {
            var desired=phase=="action"?
                BattleCamera.Action(cameraShot,Canvas,cameraBounds,cameraSource,cameraTarget,elapsed,contactAt,motionDuration,feedbackUntil,visualClock,false):
                BattleCamera.Waiting(Canvas,visualClock,false);
            if(depthTour&&phase=="ready")
            {
                float z=1.12f;
                var center=Canvas*.5f+new Vector2(82*Mathf.Sin(visualClock*.49f),9*Mathf.Sin(visualClock*.33f));
                var offset=(Canvas*.5f-center*z).Clamp(Canvas*(1-z),Vector2.Zero);
                desired=new Transform2D(new(z,0),new(0,z),offset);
            }
            cameraPose=BattleCamera.Follow(cameraPose,desired,dt,false);
        }
        battleDepth?.Update(cameraPose);
        UpdateClearingDepth();
        foreach(var (node,original) in cameraDecor)
            if(GodotObject.IsInstanceValid(node))node.Transform=cameraPose*original;
    }

    void WorldTransform()=>DrawSetTransformMatrix(cameraPose);
    void ScreenTransform()=>DrawSetTransformMatrix(Transform2D.Identity);
}
