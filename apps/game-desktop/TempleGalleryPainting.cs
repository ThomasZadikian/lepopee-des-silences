using Godot;
using System.Text.Json;

public partial class TempleGallery
{
    Vector2 paintingStand;
    Vector2[] paintingSurface=[];
    Texture2D paintingTexture=null!;
    string paintingCaption="";
    Button paintingBubble=null!;
    Control paintingBackdrop=null!;
    const float PaintingReach=90;

    void BuildPainting(JsonElement data)
    {
        paintingStand=Point(data.GetProperty("stand"));
        paintingCaption=NativeUi.Paginate(data.GetProperty("caption").GetString()!).Single();
        var source=GD.Load<Texture2D>(data.GetProperty("texture").GetString()!)
            ??throw new InvalidDataException("Le tableau validé est absent.");
        // One texture for the small mural and the full-screen observation.
        // Mipmaps prevent noise on the map without smoothing the close-up.
        using var image=source.GetImage();
        if(image.IsCompressed())image.Decompress();
        if(!image.HasMipmaps())image.GenerateMipmaps();
        paintingTexture=ImageTexture.CreateFromImage(image);
        paintingSurface=data.GetProperty("surface").EnumerateArray().Select(p=>Point(p)*extent).ToArray();
        // Keep the actual stone surround intact. The approved painting is
        // another surface in the wall, not a second map or a movable prop.
        var min=new Vector2(paintingSurface.Min(p=>p.X),paintingSurface.Min(p=>p.Y));
        var max=new Vector2(paintingSurface.Max(p=>p.X),paintingSurface.Max(p=>p.Y));
        var size=max-min;
        var textureSize=paintingTexture.GetSize();
        var cropWidth=textureSize.Y*size.X/size.Y;
        var mural=new Polygon2D{
            Name="TemplePainting",Polygon=paintingSurface,Texture=paintingTexture,
            UV=paintingSurface.Select(p=>{
                var uv=(p-min)/size;
                return new Vector2((textureSize.X-cropWidth)*.5f+uv.X*cropWidth,uv.Y*textureSize.Y);
            }).ToArray(),
            ZIndex=-1999,Color=new Color(.91f,.80f,.84f),
            TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps
        };
        world.AddChild(mural);
        if(!Grid.Can(paintingStand)||Grid.Path(entrance,paintingStand).Length==0)
            throw new InvalidDataException("Le point d’observation du tableau n’est pas accessible.");
    }

    void BuildPaintingUi()
    {
        paintingBubble=ObservationMarker.Create("Observer le tableau · E à proximité",()=>Go(paintingStand,RouteEnd.Painting));
        hud.AddChild(paintingBubble);
        paintingBackdrop=new Control{Name="PaintingBackdrop",Size=viewport,
            MouseFilter=Control.MouseFilterEnum.Ignore,ZIndex=79,Visible=false};
        // Copy the live scene only while this observation is open, then
        // sample the screen mip chain for strong, inexpensive defocus.
        // Art and caption are later draw layers, so neither is blurred.
        paintingBackdrop.AddChild(new BackBufferCopy{Name="SceneCopy",CopyMode=BackBufferCopy.CopyModeEnum.Viewport});
        var blurShader=new Shader{Code="""
            shader_type canvas_item;
            render_mode unshaded;
            uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_linear_mipmap;
            void fragment() {
                COLOR = vec4(textureLod(screen, SCREEN_UV, 4.1).rgb, 1.0);
            }
            """};
        paintingBackdrop.AddChild(new ColorRect{Name="SceneBlur",Size=viewport,
            MouseFilter=Control.MouseFilterEnum.Ignore,Material=new ShaderMaterial{Shader=blurShader}});
        var artwork=new Control{Name="Artwork",Size=viewport,MouseFilter=Control.MouseFilterEnum.Ignore};
        paintingBackdrop.AddChild(artwork);
        artwork.Draw+=()=>{
            var area=new Rect2(68,22,viewport.X-136,NativeUi.ConversationFrame.Position.Y-48);
            var size=paintingTexture.GetSize();
            size*=Mathf.Min(area.Size.X/size.X,area.Size.Y/size.Y);
            var frame=new Rect2(area.Position+(area.Size-size)*.5f,size);
            NativeUi.DrawPanel(artwork,frame.Grow(9),1);
            artwork.DrawTextureRect(paintingTexture,frame,false);
        };
        hud.AddChild(paintingBackdrop);
    }

    bool NearPainting()=>foot.DistanceTo(paintingStand)<PaintingReach;
    void LayoutPaintingMarker(bool free)
    {
        // Anchor to the lower centre of the actual mural, not the player stand.
        var markerAt=new Vector2(paintingSurface.Average(p=>p.X),paintingSurface.Max(p=>p.Y));
        ObservationMarker.Place(paintingBubble,world.Transform,markerAt,viewport,free,
            NativeProfile.Inventory.Experience.HasDiscovery(NativePrologueInventory.PaintingObservationId),offset:0);
    }
    void CompletePaintingObservation()
    {
        if(!paintingBackdrop.Visible)return;
        var bag=NativeProfile.Inventory;
        if(bag.RecordObservation(NativePrologueInventory.PaintingObservationId,"Le tableau de la falaise"))
        {
            bag.AnchorDiscovery(NativePrologueInventory.PaintingObservationId,paintingStand);
            SaveCheckpoint();
        }
    }
    void InspectPainting()
    {
        if(!NearPainting()||dialog.Visible||notebook.IsOpen||transitioning)return;
        paintingBackdrop.Show();
        Present("Tableau",paintingCaption,false);
    }
}
