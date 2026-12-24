using Godot;

public partial class TempleGallery
{
    readonly ExplorationVeil galleryVeil=new(()=>NativeProfile.ArtsIntroduced);
    float elapsed;
    Sprite2D blessingAura=null!,veilGround=null!;
    ColorRect veilTint=null!;
    ShaderMaterial groundMaterial=null!,tintMaterial=null!;
    static Vector2 VeilSize=>ExplorationVeil.GroundRadius*2.24f;

    void BuildGalleryEffects()
    {
        blessingAura=NativeBlessingAura.Create(world);
        var flat=Image.CreateEmpty(2,2,false,Image.Format.Rgba8);flat.Fill(Colors.White);
        groundMaterial=ExplorationVeilMaterials.Ground();
        veilGround=new Sprite2D{Texture=ImageTexture.CreateFromImage(flat),Centered=false,Scale=VeilSize/2,
            ZIndex=-1998,Material=groundMaterial,Visible=false};
        world.AddChild(veilGround);
        var layer=new CanvasLayer{Layer=1};AddChild(layer);
        tintMaterial=ExplorationVeilMaterials.Overlay();
        veilTint=new ColorRect{Material=tintMaterial,MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false};
        layer.AddChild(veilTint);veilTint.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    void LayoutGalleryEffects()
    {
        if(blessingAura==null)return;
        NativeBlessingAura.Place(blessingAura,hero,elapsed,reduced);
        bool show=galleryVeil.Active&&!notebook.IsOpen&&!dialog.Visible&&!transitioning&&quickGalleryArts?.IsOpen!=true;
        veilGround.Visible=veilTint.Visible=show;
        if(!show)return;
        veilGround.Position=foot-VeilSize*.5f;
        groundMaterial.SetShaderParameter("pulse",reduced?.78f:.79f+.13f*Mathf.Sin(elapsed*3.2f));
        tintMaterial.SetShaderParameter("foot",world.GetGlobalTransformWithCanvas()*foot/viewport);
        tintMaterial.SetShaderParameter("radius",ExplorationVeil.GroundRadius*world.Scale/viewport);
        // No hidden object has been authored in this map yet. The Art remains
        // usable when learned, and never shows a fictional target.
        tintMaterial.SetShaderParameter("revealed",Enumerable.Repeat(new Vector2(-10,-10),5).ToArray());
        tintMaterial.SetShaderParameter("pulse",reduced?.65f:.65f+.22f*Mathf.Sin(elapsed*3.2f));
    }
}
