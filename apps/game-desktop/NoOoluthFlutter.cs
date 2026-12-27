using Godot;
using static Godot.Mathf;

// Same joints for the marsh colonies, the hanging basin and solitary butterflies.
// The two wings close independently around a fixed thorax. The newt's wave
// travels towards the tip of its tail, with the head leading the turn.
internal partial class NoOoluthFlutter : Node2D
{
    NoOoluthSkin skin=null!;
    bool aquatic;
    Rect2 crop;
    internal void Setup(Texture2D atlas,bool swims,int row=-1)
    {
        aquatic=swims;
        crop=row>=0?new(0,row*128,128,128):swims?new(25,815,582,278):new(36,101,636,484);
        skin=new(this,swims?"Nage":"Ailes");
        float[] joints=swims?[0,.08f,.16f,.24f,.32f,.4f,.48f,.56f,.64f,.74f,.85f,1]:
            [0,.16f,.32f,.46f,.5f,.54f,.68f,.84f,1];
        var uv=new Vector2[joints.Length*2];
        for(int i=0;i<joints.Length;i++)
        {
            uv[2*i]=crop.Position+new Vector2(joints[i]*crop.Size.X,0);
            uv[2*i+1]=uv[2*i]+new Vector2(0,crop.Size.Y);
        }
        skin.Bind(atlas,uv);
    }
    public void Animate(float width,float phase,bool still)
    {
        float glide=.5f+.5f*Sin(phase*.176f);
        for(int i=0;i<skin.Points.Length;i++)
        {
            var p=(skin.Rest[i]-crop.GetCenter())/crop.Size.X;
            if(aquatic)
            {
                float along=Clamp(.64f-p.X,0,1);
                if(!still)p.Y+=.135f*along*along*Sin(phase-5.3f*along);
            }
            else
            {
                float arm=Max(0,Abs(p.X)-.04f);
                float beat=still?0:(.5f+.5f*Sin(phase-arm*.85f-p.Y*.42f+Sign(p.X)*.08f))*(.64f+.36f*glide);
                float angle=1.27f*beat;
                p.X-=Sign(p.X)*arm*(1-Cos(angle));
                p.Y-=arm*Sin(angle)*.49f;
            }
            skin.Points[i]=p*width;
        }
        skin.Apply();
    }
}
