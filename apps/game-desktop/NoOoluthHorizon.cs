using Godot;
using static Godot.Mathf;

// A distant projection of the basin animal. The painting supplies a lens
// and a depth plane, not a metric scale for the traversable jungle.
internal partial class NoOoluthHorizon : Node2D
{
    internal const string Vista="res://assets/noooluth/panoramas/crags.webp";
    const string Parts="res://assets/noooluth-ecology/passage/";
    const float SpanMetres=1000,DistanceMetres=2600,Fov=60,DriftMetresPerSecond=39;
    static readonly Vector2 Plate=new(1672,941);
    static readonly float MetresToPixels=Plate.X/(2*DistanceMetres*Tan(DegToRad(Fov/2)));
    internal static float Span=>MetresToPixels*SpanMetres;
    internal Vector2 Center=>animal.Position;
    readonly Node2D animal=new(){Name="Colosse"};
    readonly List<NoOoluthSkin> arms=[];
    readonly record struct Limb(int Row,float X,float Y,float Length,float Angle,float Curl);
    static readonly Limb[] Roots=[
        new(2,1040,427,995,2.38f,.54f),new(1,1510,420,669,1.63f,1.45f),
        new(3,1890,390,524,1.19f,1.88f),new(0,1280,517,693,1.88f,.95f),
        new(3,952,475,704,2.04f,.84f),new(1,1800,444,630,1.61f,1.47f),
        new(2,832,419,996,2.79f,.39f),new(1,1595,552,508,1.45f,1.1f)];
    const int Links=32;
    readonly List<NoOoluthSkin> birds=[];
    NoOoluthSkin lid=null!;
    Sprite2D shadow=null!;
    internal void Mount(TextureRect panel)
    {
        Name="SurvolHorizon";
        panel.StretchMode=TextureRect.StretchModeEnum.Scale;
        panel.AddChild(this);
        shadow=new(){Name="OmbreVallee",Texture=new GradientTexture2D{
            Width=128,Height=128,Fill=GradientTexture2D.FillEnum.Radial,FillFrom=Vector2.One*.5f,FillTo=new(1,.5f),
            Gradient=new Gradient{Offsets=[0,.55f,1],Colors=[Colors.White,new Color(1,1,1,.55f),Colors.Transparent]}},
            Modulate=new(.11f,.12f,.25f,.42f),Scale=new(5.5f,1.15f),Rotation=-.07f};
        AddChild(shadow);
        AddChild(animal);
        animal.Scale=Vector2.One*(Span/2172);
        animal.TextureFilter=TextureFilterEnum.LinearWithMipmaps;
        animal.Modulate=new(1.06f,.99f,1.12f,.83f);
        var limbs=GD.Load<Texture2D>(Parts+"bras.webp");
        (int y,int height)[] rows=[(0,323),(334,198),(538,260),(800,224)];
        foreach(var root in Roots)
        {
            var strip=new NoOoluthSkin(animal,"Filament"+arms.Count);
            arms.Add(strip);
            var (y,h)=rows[root.Row];
            Vector2[] uv=new Vector2[2*(Links+1)];
            for(int j=0;j<=Links;j++)
            {
                float x=j*1536f/Links;
                uv[2*j]=new(x,y+1);uv[2*j+1]=new(x,y+h-1);
            }
            strip.Bind(limbs,uv);
        }
        animal.AddChild(new Sprite2D{Name="Carapace",Texture=GD.Load<Texture2D>(Parts+"carapace.webp")});
        lid=new NoOoluthSkin(animal,"Regard");
        var glass=GD.Load<Texture2D>(Parts+"iris.webp");
        Vector2[] lens=new Vector2[2*(Links+1)];
        for(int i=0;i<=Links;i++)
        {
            float u=i*2f/Links-1;
            var center=new Vector2(.5f+.246f*u,.5f);
            var half=new Vector2(0,.41f*(1-u*u)+.002f);
            lens[i*2]=(center-half)*glass.GetSize();
            lens[i*2+1]=(center+half)*glass.GetSize();
        }
        lid.Bind(glass,lens);
        lid.Mesh.Modulate=new(.98f,.85f,.88f,.86f);
        // A nearer flock crosses in the opposite direction. Its faster
        // angular motion makes the scale of the slow silhouette legible.
        using var dot=Image.CreateEmpty(2,2,false,Image.Format.Rgba8);
        dot.Fill(Colors.White);
        var white=ImageTexture.CreateFromImage(dot);
        for(int i=0;i<9;i++)
        {
            var bird=new NoOoluthSkin(this,"Vol"+i);
            bird.Bind(white,Enumerable.Repeat(Vector2.One,10).ToArray());
            bird.Mesh.Modulate=new(.105f,.088f,.148f,.88f);
            birds.Add(bird);
        }
    }
    internal void Project(TextureRect panel,Vector2 viewport,float time,float zoom,bool reduced)
    {
        float fit=Max(viewport.X/Plate.X,viewport.Y/Plate.Y)*zoom;
        panel.Size=Plate*fit;
        // Anchor high in extra-wide windows to retain the crest and palace.
        panel.Position=(viewport-panel.Size)*new Vector2(.5f,.19f);
        Scale=Vector2.One*fit;
        float t=reduced?3.8f:time;
        animal.Position=new(628+(t-3.8f)*DriftMetresPerSecond*MetresToPixels,185+7*Sin(.64f*t));
        animal.Rotation=.021f*Sin(t*.42f-.8f);
        shadow.Position=new(Center.X+95,446+4*Sin(.64f*t));
        for(int i=0;i<arms.Count;i++)
        {
            var strip=arms[i];var arm=Roots[i];
            var pt=new Vector2(arm.X-1086,arm.Y-362);
            for(int j=0;j<=Links;j++)
            {
                float u=j/(float)Links;
                float angle=arm.Angle+arm.Curl*u+(.14f+.53f*u)*Sin(.97f*t+i*2.35f-u*5.7f)+.12f*u*Sin(t*1.6f-u*11+i);
                var dir=Vector2.FromAngle(angle);
                if(j>0)pt+=dir*arm.Length/Links;
                var normal=new Vector2(-dir.Y,dir.X)*arm.Length*(strip.Rest[1].Y-strip.Rest[0].Y)/3072;
                strip.Points[j*2]=pt-normal;strip.Points[j*2+1]=pt+normal;
            }
            strip.Apply();
        }
        float open=.26f+.6f*SmoothStep(1.4f,3.8f,t)*(1-SmoothStep(5,7.3f,t));
        for(int j=0;j<=Links;j++)
        {
            float u=j*2f/Links-1;
            var at=new Vector2(592+131*u,99-22*u);
            float radius=53*(1-u*u)*open+.2f;
            lid.Points[2*j]=at-Vector2.Down*radius;
            lid.Points[2*j+1]=at+Vector2.Down*radius;
        }
        lid.Apply();
        for(int i=0;i<birds.Count;i++)
        {
            var bird=birds[i];
            float phase=t*(5.6f+.21f*i)+i*1.72f;
            float beat=Sin(phase)*SmoothStep(-.9f,.2f,Cos(t*1.42f+i));
            float size=6+3*Sin(i*13.8f);
            bird.Mesh.Position=new(1040+i*22-t*(73+i*2),296-13*Sin(t*.95f+i)+i*6+28*Sin(i*9.6f)-t*5);
            for(int j=0;j<5;j++)
            {
                float u=(j-2)*.5f;
                float y=-.23f*Sin(Abs(u)*Pi)+beat*u*u*.74f+.22f*u;
                bird.Points[2*j]=new Vector2(u,y)*size;
                bird.Points[2*j+1]=new Vector2(u,y+.025f+.23f*(1-u*u))*size;
            }
            bird.Apply();
        }
    }
    internal void ProjectDream(TextureRect panel,float time,bool reduced)
    {
        float t=reduced?3.8f:time;
        Project(panel,Plate,t,1,reduced);
        animal.Position=new(820+240*Sin(t*.065f-.55f),120+12*Sin(t*.28f));
        animal.Scale=Vector2.One*.33f;
        animal.Modulate=new Color(.91f,.82f,1,.78f);
        shadow.Hide();foreach(var bird in birds)bird.Mesh.Hide();
    }
}
