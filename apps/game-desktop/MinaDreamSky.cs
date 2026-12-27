using Godot;

// Reuses the real No'Ooluth model, including its deforming filaments and iris.
// A transparent subviewport makes it an independent moving depth plane.
internal sealed class MinaDreamSky
{
    readonly SubViewport viewport;
    readonly TextureRect plane;
    readonly NoOoluthHorizon horizon;
    internal MinaDreamSky(Node owner)
    {
        viewport=new SubViewport{Name="DreamColossus",Size=new(1672,941),TransparentBg=true,
            RenderTargetUpdateMode=SubViewport.UpdateMode.Always,Disable3D=true};
        owner.AddChild(viewport);
        plane=new TextureRect{Size=new(1672,941),MouseFilter=Control.MouseFilterEnum.Ignore};
        viewport.AddChild(plane);horizon=new();horizon.Mount(plane);
        Tick(0,false);
    }
    internal Texture2D Texture=>viewport.GetTexture();
    internal void Tick(float time,bool reduced)=>horizon.ProjectDream(plane,time,reduced);
}
