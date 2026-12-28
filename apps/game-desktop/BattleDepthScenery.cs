using Godot;

/// <summary>Prototype for authored battle stages. The combat floor remains
/// the exact camera-space of actor feet, shadows and spell trajectories.
/// Distant and foreground planes respond differently to lateral travel.</summary>
internal sealed class BattleDepthScenery
{
    internal readonly record struct Profile(float Far,float Middle,float Near,float Air);
    internal static Profile For(string key)=>key switch
    {
        "A"=>new(.68f,.84f,1.30f,1.12f),
        "B"=>new(.36f,.68f,1.72f,1.30f),
        "C"=>new(.08f,.48f,2.18f,1.55f),
        _=>throw new ArgumentOutOfRangeException(nameof(key))
    };

    readonly Vector2 canvas;
    readonly Profile profile;
    readonly Sprite2D floor;
    internal string BaseAsset { get; }
    readonly Texture2D middle,foreground;
    readonly bool grotto;
    private Transform2D pose=Transform2D.Identity;
    private readonly GradientTexture2D dust=new()
    {
        Width=64,Height=64,Fill=GradientTexture2D.FillEnum.Radial,FillFrom=new(.5f,.5f),FillTo=new(1,.5f),
        Gradient=new Gradient{Colors=[new Color(1,1,1,.95f),new Color(1,1,1,.20f),new Color(1,1,1,0)],Offsets=[0,.18f,1]}
    };

    internal BattleDepthScenery(CanvasItem owner,Vector2 extent,string variant,bool grottoStage,Func<string,Texture2D> texture)
    {
        canvas=extent;profile=For(variant);grotto=grottoStage;
        string asset="battle-stage/depth/"+(grotto?"grotte":"folie");
        BaseAsset=asset+"-base.webp";
        var plate=texture(BaseAsset);
        middle=texture(asset+"-middle.webp");
        foreground=texture(asset+"-foreground.webp");
        // The source is one authored painting: vault pillars and reflected
        // floor share the same geometry. Keep it rigid instead of blending
        // or shearing a second displaced copy. True independent alpha planes
        // (middle, foreground and far/near particles) still provide parallax.
        floor=new Sprite2D{Name="DalleEtVoutesDeCombat",Texture=plate,Centered=false,ZIndex=-1800};
        owner.AddChild(floor);
    }

    // Panning around the optical center gives real relative displacement
    // without shearing or distorting any individual painting.
    internal static Transform2D Plane(Transform2D camera,Vector2 extent,float depth,float overscan=0)
    {
        float s=camera.Scale.X;
        var center=extent*.5f;
        var pan=camera.Origin-center*(1-s);
        float zoom=s+overscan;
        var shift=new Vector2(pan.X*depth,pan.Y*(overscan>0?depth:1));
        var origin=(center*(1-zoom)+shift).Clamp(extent*(1-zoom),Vector2.Zero);
        return new Transform2D(new(zoom,0),new(0,zoom),origin);
    }

    internal void Update(Transform2D camera)
    {
        pose=camera;
        // Correct scale for any authored plate dimensions.
        var factor=canvas/floor.Texture.GetSize();
        var registration=new Transform2D(new(factor.X,0),new(0,factor.Y),Vector2.Zero);
        floor.Transform=camera*registration;
    }

    internal void DrawMiddle(CanvasItem canvasItem)
    {
        canvasItem.DrawSetTransformMatrix(Plane(pose,canvas,profile.Middle,.018f));
        // Render the left/right parts at the wall junction, not floating over
        // the fighting floor. Both remain independently authored alpha cutouts.
        var ratio=middle.GetSize()/new Vector2(1672,941);
        if(grotto)
        {
            canvasItem.DrawTextureRectRegion(middle,new Rect2(-170,10,365,376),
                new Rect2(new Vector2(0,20)*ratio,new Vector2(510,525)*ratio));
            canvasItem.DrawTextureRectRegion(middle,new Rect2(1490,183,240,199),
                new Rect2(new Vector2(1280,200)*ratio,new Vector2(392,325)*ratio));
        }
        else
        {
            // The authored Folie clusters are registered to the two margins;
            // both are seated behind the actors near the wall/floor junction.
            canvasItem.DrawTextureRectRegion(middle,new Rect2(-140,42,333.9f,365.4f),
                new Rect2(new Vector2(0,35)*ratio,new Vector2(530,580)*ratio));
            canvasItem.DrawTextureRectRegion(middle,new Rect2(1485,143,326.3f,266.5f),
                new Rect2(new Vector2(1170,210)*ratio,new Vector2(502,410)*ratio));
        }
        canvasItem.DrawSetTransformMatrix(pose);
    }

    internal Transform2D MoteTransform(int index)=>Plane(pose,canvas,index%2==0?profile.Far:profile.Middle);
    internal Vector2 MoteGroundPosition(int index,Vector2 position)
        =>pose.AffineInverse()*(MoteTransform(index)*position);

    internal void DrawForeground(CanvasItem canvasItem,float clock,bool reduced)
    {
        // Near-air motes sit in their own plane, not in the sprite or spell
        // space. Floating particles receive their own depth; lantern stays
        // tied to the actor in the main battle pass.
        canvasItem.DrawSetTransformMatrix(Plane(pose,canvas,profile.Air,.035f));
        if(!reduced)
            for(int i=0;i<18;i++)
            {
                float seed=i*2.39996f;
                var position=new Vector2(canvas.X*(.04f+.92f*(i*0.618034f%1f))+Mathf.Sin(clock*.33f+seed)*40,
                    canvas.Y*(.12f+.55f*(i*.3473f%1f))+Mathf.Cos(clock*.31f+seed)*24);
                float pulse=.14f+.10f*Mathf.Sin(clock*.85f+seed);
                var radius=Vector2.One*(3.5f+i%3);
                canvasItem.DrawTextureRect(dust,new(position-radius,radius*2),false,(grotto?new Color(1,.31f,.21f,pulse):new Color(.38f,.76f,1,pulse)));
                canvasItem.DrawCircle(position,0.9f,(grotto?new Color(1,.56f,.40f,pulse+.08f):new Color(.65f,.90f,1,pulse+.08f)));
            }
        canvasItem.DrawSetTransformMatrix(Plane(pose,canvas,profile.Near,.11f));
        canvasItem.DrawTextureRect(foreground,new(Vector2.Zero,canvas),false);
        canvasItem.DrawSetTransformMatrix(pose);
    }

    internal static void Verify()
    {
        Vector2 extent=new(1672,941);
        foreach(var key in new[]{"A","B","C"})
        {
            var profile=For(key);
            for(int i=0;i<=100;i++)
            {
                float z=1.04f+i*.0012f;
                var center=extent*.5f+new Vector2(82*Mathf.Sin(i*.17f),9*Mathf.Cos(i*.22f));
                var origin=(extent*.5f-center*z).Clamp(extent*(1-z),Vector2.Zero);
                var camera=new Transform2D(new(z,0),new(0,z),origin);
                var far=Plane(camera,extent,profile.Far);
                var worldPoint=new Vector2(510,410);
                var projected=Plane(camera,extent,profile.Middle)*worldPoint;
                var ground=camera.AffineInverse()*projected;
                if((camera*ground).DistanceTo(projected)>.01f)throw new Exception("Éclairage : repère de particule incorrect.");
                var mid=Plane(camera,extent,profile.Middle,.018f);
                var near=Plane(camera,extent,profile.Near,.11f);
                foreach(var plane in new[]{far,mid,near})
                {
                    if(plane.Origin.X>.01f||plane.Origin.Y>.01f||
                        (plane*extent).X<extent.X-.01f||(plane*extent).Y<extent.Y-.01f)
                        throw new Exception("Le travelling expose le bord d'un plan.");
                    if(Math.Abs(plane.Scale.X-plane.Scale.Y)>.001f)
                        throw new Exception("Déformation d'un plan de peinture.");
                }
            }
        }
        var c=BattleCamera.Waiting(extent,4,false);
        var a=Plane(c,extent,For("A").Far); var b=Plane(c,extent,For("C").Far);
        if(a.Origin.DistanceTo(b.Origin)<4)throw new Exception("La profondeur doit différencier le travelling.");
        GD.Print("BATTLE_DEPTH_PROTOTYPE_OK : peinture rigide, plans alpha indépendants, repères lumineux, aucune bordure ou déformation.");
    }
}
