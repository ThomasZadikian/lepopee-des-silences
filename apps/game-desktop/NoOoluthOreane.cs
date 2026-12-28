using Godot;

// A whole painted cel for each orientation, never a mesh across the neck.
// Compass order matches the persistent herd's bearing (east, southeast, south...).
// Atlas cells keep their registered pelvis/ground anchor while the herd moves.
internal static class NoOoluthOreane
{
    internal const string Views="res://assets/noooluth-ecology/species/oreanes-marche-v2.webp";
    static readonly int[] Rows=[0,250,490,775,1024];
    // Match the projected height of the validated profile and old directional
    // art; the new cell sheet has narrower framing, not smaller animals.
    static readonly float[] ViewScale=[1.15f,1.22f,1.15f,1.18f];
    // In the rear view the tail extends below the feet; use the feet, not the silhouette box.
    static readonly Vector2[][] Feet=[
        [new(265,242),new(245,242),new(242,242)],
        [new(270,228),new(250,228),new(239,225)],
        [new(265,245),new(245,245),new(241,245)],
        [new(262,226),new(245,229),new(231,227)]];
    static readonly int[] Walk=[0,1,0,2];
    internal static Rect2 DirectionalCell(int row,int column)=>new(column*512,Rows[row],512,Rows[row+1]-Rows[row]);
    internal static void Pose(NoOoluthEcology.Sample a,NoOoluthEcology.Atlas atlas,AtlasTexture cell,Sprite2D sprite,
        Texture2D profile,Texture2D views,bool reduced)
    {
        bool walking=!reduced&&a.Action=="travel";
        int row=a.Frame switch{2=>0,1 or 3=>1,6=>2,5 or 7=>3,_=>-1};
        bool flip=a.Frame is 0 or 1 or 7;
        Rect2 rect;Vector2 foot;
        if(row<0)
        {
            var sequence=atlas.Clips[walking?"travel":!reduced&&a.Action=="special"?"special":"idle"];
            int index=walking?Mathf.PosMod(Mathf.FloorToInt((a.Stride?.Phase??a.AnimationTime)*sequence.Frames.Length),sequence.Frames.Length):
                !reduced&&a.Action=="special"?Mathf.PosMod(Mathf.FloorToInt(a.AnimationTime*sequence.Fps),sequence.Frames.Length):0;
            var frame=sequence.Frames[index];rect=frame.Rect;foot=frame.Pivot;
            if(cell.Atlas!=profile)cell.Atlas=profile;
        }
        else
        {
            int col=walking?Walk[Mathf.PosMod(Mathf.FloorToInt((a.Stride?.Phase??a.AnimationTime)*Walk.Length),Walk.Length)]:0;
            rect=DirectionalCell(row,col);foot=Feet[row][col];
            if(cell.Atlas!=views)cell.Atlas=views;
        }
        cell.Region=rect;cell.FilterClip=true;
        sprite.Texture=cell;sprite.Centered=false;sprite.FlipH=flip;
        sprite.Offset=new(-(flip?rect.Size.X-foot.X:foot.X),-foot.Y);
        sprite.Scale=Vector2.One*(a.Width/atlas.ReferenceWidth)*(row<0?1:ViewScale[row]);
        sprite.Rotation=0;
    }
}
