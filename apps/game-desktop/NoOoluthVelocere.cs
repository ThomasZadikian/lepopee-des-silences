using Godot;

// Directional strips have uneven margins. Keep the pelvis over the trail
// and use the planted toes for vertical registration, not the cell centre.
internal static class NoOoluthVelocere
{
    internal const string Views="res://assets/noooluth-ecology/species/veloceres-vues.webp";
    static readonly int[] FootY=[296,289,295,288, 591,583,588,581, 901,890,901,887, 1221,1217,1229,1205];
    static readonly int[] HipX=[156,470,784,1099, 155,464,778,1092, 165,494,802,1113, 156,470,787,1097];
    static readonly int[] Edges=[4,307,617,936,1253];
    internal static void Pose(NoOoluthEcology.Sample a,AtlasTexture cell,Sprite2D sprite,Texture2D texture,float time,bool reduced)
    {
        int row=a.Frame switch{2=>0,1 or 3=>1,5 or 7=>2,_=>3};
        bool moving=a.Action is "travel" or "flight";
        int col=moving&&!reduced?Mathf.PosMod(Mathf.FloorToInt(a.AnimationTime*4),4):1;
        int n=row*4+col;
        int left=Edges[col],right=Edges[col+1];
        int top=row*314;
        if(cell.Atlas!=texture)cell.Atlas=texture;
        cell.Region=new Rect2(left,top,right-left,311);
        sprite.FlipH=a.Frame is 3 or 5;
        float rate=a.Action=="special"?2.9f:1.55f;
        float bob=reduced?0:moving?3*Mathf.Cos(a.AnimationTime*Mathf.Tau*2):4*Mathf.Sin(time*rate+a.Phase);
        sprite.Offset=new Vector2(sprite.FlipH?HipX[n]-right:left-HipX[n],top-FootY[n]+bob);
        sprite.Scale=Vector2.One*(a.Width/(row is 0 or 3?384:352));
    }
}
