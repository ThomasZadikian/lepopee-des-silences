using Godot;

// Cross sections of a painted body part. UVs, winding and connectivity are
// fixed for one view. Only joint positions are updated during animation.
internal sealed class NoOoluthSkin(Node2D parent,string name)
{
    internal readonly Polygon2D Mesh=Create(parent,name);
    internal Vector2[] Rest=[],Points=[];
    static Polygon2D Create(Node2D owner,string label)
    {
        Polygon2D mesh=new(){Name=label,UseParentMaterial=true,TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps};
        owner.AddChild(mesh);
        return mesh;
    }
    internal void Bind(Texture2D texture,Vector2[] uv)
    {
        Mesh.Texture=texture;
        Rest=uv;
        Points=new Vector2[uv.Length];
        Godot.Collections.Array strips=[];
        for(int i=0;i<uv.Length-2;i+=2)strips.Add(new int[]{i,i+1,i+3,i+2});
        Mesh.UV=uv;Mesh.Polygons=strips;
    }
    internal void Apply()=>Mesh.Polygon=Points;
}
