using Godot;

// The two authored whole silhouettes are discrete animation cels. No
// deforming mesh, artificial perspective turn or wing/neck sliced in two.
internal partial class NoOoluthFlutter : Node2D
{
    Sprite2D sprite=null!;
    AtlasTexture cell=null!;
    bool aquatic;
    int smallRow;
    static readonly Rect2[] Moth=[new(36,101,636,484),new(794,48,294,553)];
    static readonly Vector2[] MothPivot=[new(316,168),new(146,219)];
    static readonly Rect2[] Newt=[new(25,815,582,278),new(675,724,501,398)];
    static readonly Vector2[] NewtPivot=[new(330,145),new(261,248)];
    internal void Setup(Texture2D atlas,bool swims,int row=-1)
    {
        aquatic=swims;smallRow=row;
        cell=new AtlasTexture{Atlas=atlas,FilterClip=true};
        sprite=new Sprite2D{Name="Silhouette",Texture=cell,Centered=false,TextureFilter=TextureFilterEnum.LinearWithMipmaps};
        AddChild(sprite);
        Animate(40,0,true);
    }
    // The nursery and the two groups in transit share a light pattern, not a path.
    internal static float Pulse(float seconds)
    {
        float t=Mathf.PosMod(seconds,3.8f);
        if(t<.42f)return Mathf.Sin(Mathf.Pi*t/.42f);
        if(t>=.7f&&t<1.12f)return Mathf.Sin(Mathf.Pi*(t-.7f)/.42f);
        return t>=1.45f&&t<2.85f?Mathf.Sin(Mathf.Pi*(t-1.45f)/1.4f):0;
    }
    public void LightSpots(float seconds,bool still)
    {
        float glow=still?.45f:Pulse(seconds);
        sprite.SelfModulate=new Color(1,1+glow*.85f,1+glow*.9f);
    }
    public void Animate(float width,float phase,bool still)
    {
        int i=still?0:Mathf.PosMod(Mathf.FloorToInt(phase* (aquatic?.43f:.37f)),4);
        if(smallRow>=0)
        {
            // Validated 128 px cells of the existing ambient atlas.
            cell.Region=new Rect2(i*128,smallRow*128,128,128);
            sprite.Offset=new Vector2(-64,-64);sprite.Scale=Vector2.One*(width/128);
            return;
        }
        int frame=i is 1 or 3?1:0;
        cell.Region=(aquatic?Newt:Moth)[frame];
        sprite.Offset=-(aquatic?NewtPivot:MothPivot)[frame];
        sprite.Scale=Vector2.One*(width/(aquatic?582:636));
        sprite.FlipV=aquatic&&i==3;
        if(sprite.FlipV)sprite.Offset=new(sprite.Offset.X,-(cell.Region.Size.Y-NewtPivot[frame].Y));
    }
}
