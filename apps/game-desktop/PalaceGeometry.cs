using Godot;
using Leds.GameEngine.Domain.Runs.Spatial;
using Leds.GameEngine.Infrastructure.Generation.Spatial;

/// <summary>Painted-map transform only. Paths and collision always use the C# domain grid.</summary>
internal sealed class PalaceGeometry
{
    internal static readonly Vector2 Frame = new(1672,941);
    internal SpatialHallProfile Profile { get; }
    readonly float width,depth,center;
    internal bool IsPalier { get; }

    internal PalaceGeometry(bool palier)
    {
        IsPalier=palier;
        Profile=palier?SpatialHallProfile.Load("InfiniteWay.PalierSpatial.v1","palier.spatial.1"):SpatialHallProfile.Load();
        float scale=(float)(Profile.Grid.Width*Profile.CellSize/24);
        width=24*scale/.91f;
        float top=palier?.31f:.285f;
        depth=20*scale/(.925f-top);
        center=depth*(.5f-(top+.925f)/2);
    }

    internal Vector2 WorldToPixels(double x,double z)=>
        new((float)(.5+x/width)*Frame.X,(float)(.5+(z-center)/depth)*Frame.Y);
    internal Vector2 CellToPixels(SpatialCell cell)=>WorldToPixels(
        Profile.OriginX+(cell.Column+.5)*Profile.CellSize,
        Profile.OriginZ+(cell.Row+.5)*Profile.CellSize);
    internal SpatialCell PixelToCell(Vector2 pixel)
    {
        double x=(pixel.X/Frame.X-.5)*width;
        double z=(pixel.Y/Frame.Y-.5)*depth+center;
        return new((int)Math.Floor((x-Profile.OriginX)/Profile.CellSize),
                   (int)Math.Floor((z-Profile.OriginZ)/Profile.CellSize));
    }

    internal static void Smoke()
    {
        foreach(bool palier in new[]{false,true})
        {
            var g=new PalaceGeometry(palier);
            var p=g.Profile;
            if(p.Grid.Width!=96||p.Grid.Height!=80||g.PixelToCell(g.CellToPixels(p.Entry))!=p.Entry)
                throw new InvalidDataException("Géométrie du Palais");
            foreach(var a in p.Anchors)
                if(g.PixelToCell(g.CellToPixels(a.Value))!=a.Value||!p.Grid.IsWalkable(a.Value))
                    throw new InvalidDataException("Ancre invalide : "+a.Key);
            var target=p.Anchors[palier?"tome":"gate-post"];
            var path=p.Grid.FindPath(p.Entry,target);
            if(path is null||path.Count<2||path[0]!=p.Entry||path[^1]!=target||
               !path.Zip(path.Skip(1),(a,b)=>p.Grid.CanStep(a,b)).All(v=>v))
                throw new InvalidDataException("Trajet natif impossible : "+p.Key);
        }
    }
}
