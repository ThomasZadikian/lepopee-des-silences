using Godot;

// Coordinates are in the original 1672 × 941 painted plates. The two floor
// masks have independent footprints, not climate-specific copies.
internal static class NoOoluthHotelLayout
{
    internal static readonly Vector2 Extent=new(1672,941);
    internal static readonly Vector2 Entry=new(829,709),GroundStairs=new(1442,530),UpperStairs=new(1442,330),Exit=new(829,837);
    internal static readonly Vector2 CityDoor=new(8700,8150);
    static Rect2 R(float x,float y,float w,float h)=>new(x,y,w,h);
    static readonly Rect2[] Ground=[R(244,280,1090,442),R(174,340,1350,382),R(748,660,165,221),R(310,282,975,443),R(1280,501,244,208)];
    static readonly Rect2[] GroundSolid=[R(0,320,236,287),R(1340,280,188,230),R(493,768,208,112),R(955,768,216,115),R(1515,523,123,176)];
    static readonly Rect2[] Upper=[R(1380,318,130,38),R(98,346,1464,134),R(420,232,92,124),R(245,233,435,99),R(1030,245,88,108),R(800,248,405,85),R(235,464,80,148),R(115,538,283,232),R(621,464,80,148),R(530,538,282,232),R(1169,464,86,148),R(945,540,601,226)];
    static readonly Rect2[] UpperSolid=[R(449,479,59,335),R(857,479,70,335)];
    internal static bool Can(int floor,Vector2 p)
    {
        if(floor is <0 or >1||!float.IsFinite(p.X)||!float.IsFinite(p.Y))return false;
        return (floor==0?Ground:Upper).Any(r=>r.HasPoint(p))&&!(floor==0?GroundSolid:UpperSolid).Any(r=>r.Grow(9).HasPoint(p))&&!NoOoluthHotelProps.Blocks(floor,p);
    }
    internal static CampGrid Grid(int floor)
    {
        const int unit=10,cols=168,rows=95;
        return new(cols,rows,unit,Enumerable.Range(0,cols*rows).Select(i=>Can(floor,new(i%cols*unit,i/cols*unit))).ToArray(),p=>Can(floor,p));
    }
    internal static void Verify()
    {
        foreach(var (f,from,targets) in new[]{(0,Entry,new[]{GroundStairs,Exit,new Vector2(415,350),new Vector2(835,450)}),(1,UpperStairs,new[]{new Vector2(456,260),new Vector2(1070,280),new Vector2(275,590),new Vector2(660,590),new Vector2(1210,590)})})
        {
            var grid=Grid(f);
            foreach(var target in targets)if(!Can(f,target)||grid.Path(from,target).Length==0)throw new InvalidOperationException($"Hôtel: chemin {f} {from} -> {target} impossible.");
        }
        foreach(var climate in NoOoluthRegionalClimate.States)
        {
            var terrain=new NoOoluthRegionalClimate().Load(climate);
            if(!terrain.Can(CityDoor)||!terrain.Can(CityDoor+new Vector2(0,40)))throw new InvalidOperationException("Hôtel inaccessible en "+climate);
        }
        GD.Print("NOOOLUTH_HOTEL_LAYOUT_OK : deux étages, cinq chambres, six climats.");
    }
}
