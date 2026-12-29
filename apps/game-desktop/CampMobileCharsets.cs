using Godot;

// Camp residents share the exploration cell, anchor and nearest-neighbour
// renderer. Only the two residents with existing authored movement have
// directional walking sheets; the others retain their four authored poses.
internal static class CampMobileCharsets
{
    internal const int Width=ExplorationCharsets.Cell,Height=ExplorationCharsets.Cell,StaticColumns=4;
    internal static bool IsMobile(string id)=>id is "anselme" or "silas";
    internal static string Path(string id)=>$"res://assets/{id}-camp-walk.png";
    internal static int StaticFrame(string id,bool staged,bool speaking=false)
        =>id=="basile"?(staged?1:0):speaking?0:1;
    // Keep the existing Camp stride length (36 world units), not the direction
    // or speed of patrols. Sixteen sample slots share eight authored drawings.
    internal static int Frame(float stride,bool moving)=>ExplorationCharsets.Frame(stride*(ExplorationCharsets.DistancePerPose*16f/36f),moving);
    internal static void Place(Sprite2D sprite,string id,Vector2 foot,float size,int row,int frame,bool flip)
      =>ExplorationCharsets.Place(sprite,foot,size,IsMobile(id)?row:0,frame,flip);
    internal static void Verify(string id,Texture2D texture)
    {
        if(IsMobile(id))
        {
            if(texture.GetSize()!=new Vector2(ExplorationCharsets.AtlasWidth,ExplorationCharsets.AtlasHeight))
                throw new Exception("Planche de marche Camp invalide : "+id);
            ExplorationCharsets.VerifyWalkingSheet(id,Path(id));
        }
        else
        {
            if(id is "iria" or "nora"&&(StaticFrame(id,false,true)!=0||StaticFrame(id,false)!=1))
                throw new Exception("La pose de travail doit reprendre après le dialogue.");
            if(texture.GetSize()!=new Vector2(Width*StaticColumns,Height))throw new Exception("Planche PNJ Camp invalide : "+id);
            using var image=texture.GetImage();if(image.IsCompressed())image.Decompress();image.Convert(Image.Format.Rgba8);var bytes=image.GetData();
            var hashes=new HashSet<string>();
            for(int f=0;f<StaticColumns;f++)
            {
                var b=ExplorationCharsets.Coverage(bytes,Width*StaticColumns,f*Width,0,Width,Height);
                if(b.Opaque<100||b.Top<2||b.Left<1||b.Right>Width-1||Math.Abs(b.Bottom-ExplorationCharsets.FootY)>2)
                    throw new Exception($"Appui ou détourage de {id} : {f} {b}");
                hashes.Add(ExplorationCharsets.CellHash(bytes,Width*StaticColumns,f*Width,0,Width,Height));
            }
            if(hashes.Count!=StaticColumns)throw new Exception("Poses Camp insuffisantes : "+id);
        }
        if(Frame(0,false)!=0||Frame(0,true)!=1||Frame(2.25f*15,true)!=16||Frame(36,true)!=1)
            throw new Exception("Boucle de marche Camp invalide.");
    }
}
