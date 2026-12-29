using Godot;

/// <summary>The book sketch is available at its original resolution, with
/// optional zoom and scrolling, in the scene and in persistent discoveries.</summary>
public sealed partial class EstrimViewer : CanvasLayer
{
    internal const string ArtPath="res://assets/temple/annexes/bibliotheque/estrim.webp";
    Action? closed;
    TextureRect map=null!;
    ScrollContainer scroll=null!;
    float zoom=1;
    Vector2 fit;
    internal static void Open(Node parent,Action? closed=null)
    {
        var viewer=new EstrimViewer{Layer=95,Name="EstrimViewer",closed=closed,ProcessMode=ProcessModeEnum.Always};
        parent.AddChild(viewer);
        viewer.Build();
    }
    void Build()
    {
        var size=GetViewport().GetVisibleRect().Size;
        var host=new Control{Size=size,MouseFilter=Control.MouseFilterEnum.Stop};AddChild(host);
        host.AddChild(new BackBufferCopy{CopyMode=BackBufferCopy.CopyModeEnum.Viewport});
        var blur=new Shader{Code="""
            shader_type canvas_item;
            render_mode unshaded;
            uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_linear_mipmap;
            void fragment(){COLOR=vec4(textureLod(screen,SCREEN_UV,4.2).rgb*.67,1.0);}
            """};
        host.AddChild(new ColorRect{Size=size,MouseFilter=Control.MouseFilterEnum.Ignore,Material=new ShaderMaterial{Shader=blur}});
        var tex=GD.Load<Texture2D>(ArtPath)??throw new InvalidDataException("Esquisse d’Estrim absente.");
        var area=new Vector2(size.X-160,size.Y-90);
        fit=tex.GetSize()*Mathf.Min(area.X/tex.GetWidth(),area.Y/tex.GetHeight());
        scroll=new ScrollContainer{Position=new(80,10),Size=area,HorizontalScrollMode=ScrollContainer.ScrollMode.Auto,VerticalScrollMode=ScrollContainer.ScrollMode.Auto};
        host.AddChild(scroll);
        var center=new CenterContainer{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill,SizeFlagsVertical=Control.SizeFlags.ExpandFill};
        scroll.AddChild(center);
        map=new TextureRect{Texture=tex,ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,CustomMinimumSize=fit};
        center.AddChild(map);
        void Button(string text,float x,Action action)
        {host.AddChild(NativeUi.ExplorationButton(text,new Rect2(x,size.Y-66,180,48),action,20));}
        Button("− Zoom",size.X/2-285,()=>SetZoom(zoom/1.35f));
        Button("+ Zoom",size.X/2-90,()=>SetZoom(zoom*1.35f));
        Button("Fermer · Échap",size.X/2+105,Close);
    }
    void SetZoom(float factor){zoom=Mathf.Clamp(factor,1,3);map.CustomMinimumSize=fit*zoom;map.Size=fit*zoom;}
    public override void _Input(InputEvent e)
    {
        if(e is InputEventKey{Pressed:true,Echo:false} k)
        {
            if(k.Keycode==Key.Escape){GetViewport().SetInputAsHandled();Close();}
            else if(k.Keycode is Key.Plus or Key.KpAdd){GetViewport().SetInputAsHandled();SetZoom(zoom*1.35f);}
            else if(k.Keycode is Key.Minus or Key.KpSubtract){GetViewport().SetInputAsHandled();SetZoom(zoom/1.35f);}
        }
    }
    void Close(){SetProcessInput(false);QueueFree();closed?.Invoke();}
}
