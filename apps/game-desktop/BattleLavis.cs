using Godot;

// Paint each atlas once, before the optional in-between poses are generated.
// All sampling uses cell-local coordinates. Pigment never leaks into the next pose.
internal static class BattleLavis
{
    private static readonly byte[] Grain = MakeGrain();
    private static byte[] MakeGrain()
    {
        var grain = new byte[256 * 256];
        uint seed = 147;
        for (int i = 0; i < grain.Length; i++)
        {
            seed = unchecked(seed * 1664525 + 1013904223);
            grain[i] = (byte)(seed >> 24);
        }
        return grain;
    }

    private static int Paper(int x, int y) => Grain[(x & 255) + ((y & 255) << 8)] - 128;
    private static byte Byte(int value) => (byte)Math.Clamp(value, 0, 255);

    internal static Texture2D Paint(Texture2D atlas,int w,int h,int columns,int count,bool readable=false)
    {
        using var image=PaintImage(atlas,w,h,columns,count,readable);
        return ImageTexture.CreateFromImage(image);
    }

    // Test the same CPU pixels that we upload to the renderer. ImageTexture
    // readback is not guaranteed by the headless dummy rendering backend.
    internal static Image PaintImage(Texture2D atlas,int w,int h,int columns,int count,bool readable=false)
    {
        using var source = atlas.GetImage();
        if (source.IsCompressed()) source.Decompress();
        source.Convert(Image.Format.Rgba8);
        int width = source.GetWidth(), height = source.GetHeight();
        if (width < columns * w || height < (count + columns - 1) / columns * h)
            throw new InvalidDataException($"Planche de combat incomplète : {atlas.ResourcePath}");
        var pixels = source.GetData();
        var result = new byte[pixels.Length];
        // Reuse a single sheet of paper for every pose, even for long sequences.
        var paper = new sbyte[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
            paper[y*w+x] = (sbyte)((Paper(x,y)*2+Paper(x>>1,y>>1)+Paper(x>>2,y>>2)+Paper(x>>3,y>>3))/5);

        Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, frame =>
        {
            int offset = (frame / columns * h * width + frame % columns * w) * 4;
            int stride = width * 4;
            for (int y = 0; y < h; y++)
            for (int x = 0, i = offset + y * stride; x < w; x++, i += 4)
            {
                int alpha = pixels[i+3];
                int n = paper[y*w+x];
                int spread = n > 24 ? 3 : 2;
                int left = x >= spread ? i-4*spread : i;
                int right = x+spread < w ? i+4*spread : i;
                int up = y >= spread ? i-stride*spread : i;
                int down = y+spread < h ? i+stride*spread : i;
                int wet = (pixels[left+3]+pixels[right+3]+pixels[up+3]+pixels[down+3]) >> 2;
                if ((alpha | wet) == 0) continue;
                int r = pixels[i], g = pixels[i+1], b = pixels[i+2];
                int luma = (82*r+138*g+36*b) >> 8;
                int pool = Math.Max(0,alpha-wet);
                int tone = Byte((luma*3 >> 1)-40+n/2-pool/2);
                int light = Byte((luma-151)*3)*alpha >> 8;
                bool cool = b > r || g*100 > r*118;
                int bleed = wet*(255-alpha) >> 9;
                int opacity = Byte(alpha + (alpha*n >> 10) + bleed);
                if(readable)opacity=Byte(opacity+(opacity*28>>8));
                for (int c = 0; c < 3; c++)
                {
                    int ink = c == 0 ? 27 : c == 1 ? 22 : 50;
                    int ivory = c == 0 ? (cool ? 233 : 255) : c == 1 ? (cool ? 245 : 230) : (cool ? 226 : 173);
                    int pigment = (pixels[i+c]*193+luma*63) >> 8;
                    int shade = ink + (((pigment-ink)*(72+tone*4/5+n/3)) >> 8);
                    shade += (ivory-shade)*light*3 >> 10;
                    // The original lavis treatment pools dark pigment well,
                    // but made a brief red claw or amber hit vanish against
                    // the temple floor. Lift the opaque centre, never the
                    // transparent outside or the cell boundary.
                    if(readable)shade+=(ivory-shade)*alpha*60/32768;
                    result[i+c] = Byte((shade*alpha+ink*bleed)/Math.Max(1,alpha+bleed));
                }
                result[i+3] = (byte)opacity;
            }
        });
        return Image.CreateFromData(width,height,false,Image.Format.Rgba8,result);
    }
}
