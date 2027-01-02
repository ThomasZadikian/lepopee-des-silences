using Godot;

// One framing policy for ordinary exploration; authored cutscenes keep their
// own optical choreography. All coordinates remain in map space.
internal enum ExplorationCameraProfile { Close, Middle, Wide }
internal sealed class ExplorationCamera
{
    const float ReferenceHeight=941f;
    internal static float Factor(ExplorationCameraProfile profile)=>profile switch
    {
        ExplorationCameraProfile.Close=>1.08f,
        ExplorationCameraProfile.Middle=>1f,
        _=>.78f
    };
    ExplorationCameraProfile? manual;
    Vector2 focus;
    float scale;
    bool initialized;
    internal ExplorationCameraProfile Profile(ExplorationCameraProfile contextual)=>manual??contextual;
    internal bool Handle(InputEvent e,ExplorationCameraProfile contextual)
    {
        // F7 is intentionally undisclosed in the HUD; F8 is climate debug.
        if(e is not InputEventKey{Pressed:true,Echo:false,Keycode:Key.F7})return false;
        manual=(ExplorationCameraProfile)(((int)Profile(contextual)+1)%3);return true;
    }
    internal float TargetScale(Vector2 viewport,ExplorationCameraProfile contextual)=>Factor(Profile(contextual))*viewport.Y/ReferenceHeight;
    internal static Vector2 PositionFor(Vector2 viewport,Vector2 extent,Vector2 focus,float scale)
    {
        var space=viewport-extent*scale;var desired=viewport*.5f-focus*scale;
        return new(space.X>=0?space.X*.5f:Mathf.Clamp(desired.X,space.X,0),
            space.Y>=0?space.Y*.5f:Mathf.Clamp(desired.Y,space.Y,0));
    }
    internal static Vector2 CenterFor(Vector2 viewport,Vector2 extent,Vector2 focus,float scale)
        =>(viewport*.5f-PositionFor(viewport,extent,focus,scale))/scale;
    internal void Suspend()=>initialized=false;
    internal void Apply(Node2D world,Vector2 viewport,Vector2 extent,Vector2 foot,float dt,bool reduced,ExplorationCameraProfile contextual)
    {
        var target=TargetScale(viewport,contextual);
        // If a smaller map fits entirely, keep it centered; larger maps pan
        // only within their actual extent. Never expose a strip beyond a wide map.
        if(!initialized){focus=foot;scale=target;initialized=true;}
        var blend=reduced||dt<=0?1:1-Mathf.Exp(-4.4f*dt);
        focus=focus.Lerp(foot,blend);scale=Mathf.Lerp(scale,target,blend);
        world.Scale=Vector2.One*scale;world.Position=PositionFor(viewport,extent,focus,scale);
    }
    internal static void Verify()
    {
        var camera=new ExplorationCamera();var view=new Vector2(1672,941);var map=new Vector2(5000,3500);
        if(Mathf.Abs(camera.TargetScale(view,ExplorationCameraProfile.Close)-1.08f)>.001f||
            camera.TargetScale(view,ExplorationCameraProfile.Wide)!=.78f)throw new Exception("Profils caméra non normalisés.");
        var key=new InputEventKey{Pressed=true,Keycode=Key.F7};
        if(!camera.Handle(key,ExplorationCameraProfile.Close)||camera.Profile(ExplorationCameraProfile.Close)!=ExplorationCameraProfile.Middle||
            !camera.Handle(key,ExplorationCameraProfile.Close)||camera.Profile(ExplorationCameraProfile.Close)!=ExplorationCameraProfile.Wide||
            !camera.Handle(key,ExplorationCameraProfile.Close)||camera.Profile(ExplorationCameraProfile.Close)!=ExplorationCameraProfile.Close)
            throw new Exception("Cycle des trois profils impossible.");
        if(PositionFor(view,map,Vector2.Zero,1.08f)!=Vector2.Zero||
            PositionFor(view,map,map,1.08f)!=view-map*1.08f||
            PositionFor(view,new(600,400),new(100,50),1)!=(view-new Vector2(600,400))*.5f)
            throw new Exception("Bornes ou centrage caméra incorrects.");
        GD.Print("EXPLORATION_CAMERA_PROFILES_OK : trois profils, cycle F7 et bornes communes.");
    }
}
