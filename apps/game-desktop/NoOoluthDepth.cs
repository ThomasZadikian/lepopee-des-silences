using Godot;
using Climate=NoOoluthWeather.Climate;

internal sealed partial class NoOoluthScenery
{
    readonly bool parallax;
    static readonly StringName CanopyShift=new("canopy_shift"), TipOffset=new("tip_offset"), Torso=new("torso");

    // Diagnostic views keep the painted ground and actor as landmarks.
    // They never touch world geometry, input or the stored game.
    void ConfigureDepthPreview()
    {
        var args=OS.GetCmdlineUserArgs();
        if(!args.Contains("--noooluth-preview"))return;
        const string prefix="--noooluth-depth-view=";
        var view=args.FirstOrDefault(a=>a.StartsWith(prefix,StringComparison.Ordinal))?[prefix.Length..];
        if(view is not ("sol" or "troncs" or "premier-plan" or "brume"))return;
        for(int i=0;i<groups.Length;i++)
            groups[i].Visible=i is 0 or 2 or 3 or 11||(view switch
            {
                "troncs"=>i is 7 or 10,
                "premier-plan"=>i is 9 or 12 or 13,
                "brume"=>i is 1 or 14,
                _=>false
            });
    }

    // Rebuild from the resting transform each time. The root stays at its
    // authored contact, including the inverted pivot of hanging foliage.
    sealed class Leaf(Sprite2D sprite,NoOoluthTerrain.Prop prop)
    {
        internal readonly Sprite2D Sprite=sprite;
        internal readonly Transform2D Rest=sprite.Transform;
        internal readonly bool Hanging=prop.Texture.EndsWith("hanging.webp",StringComparison.Ordinal);
        readonly float gain=prop.Layer switch {13=>.038f,12=>.021f,_=>.009f};
        readonly float limit=Mathf.Min(24,prop.Size.X*.12f);
        float last;
        internal void Place(Vector2 camera)
        {
            float shift=Mathf.Clamp((prop.Foot.X-camera.X)*gain,-limit,limit);
            if(Mathf.IsEqualApprox(last,shift))return;
            last=shift;
            var t=Rest;
            t.Y.X=(Hanging?shift:-shift)*Rest.Y.Y/prop.Size.Y;
            if(!Hanging)t.Origin.X+=shift;
            Sprite.Transform=t;
            ((ShaderMaterial)Sprite.Material).SetShaderParameter(TipOffset,shift);
        }
    }

    void AddAtmosphere(Chunk c)
    {
        var s=c.Sector;
        if(s.Decorative||s.Technical||s.TechnicalOverlay||s.RegionId=="city")return;
        var mist=c.Mist=new Node2D{Name="Brume",ZIndex=-3540,Visible=false};
        var sun=c.Sun=new Node2D{Name="Percée",ZIndex=-3210,Visible=false};
        Node(c,1).AddChild(mist);
        Node(c,14).AddChild(sun);
        void Wash(Node2D parent,Vector2 at,Vector2 size,float alpha,float angle=0)
        {
            parent.AddChild(new Sprite2D{Texture=brush,Material=parent==sun?glow:flat,
                Position=at,Scale=size/brush.GetSize(),Rotation=angle,SelfModulate=new(1,1,1,alpha)});
        }
        // Keep the soft edges inside the streaming margin, including drift.
        float side=.36f+.28f*Mathf.PosMod(s.Order*.618034f,1);
        Wash(mist,s.Size*new Vector2(side,.23f),s.Size*new Vector2(.84f,.26f),.13f,-.08f);
        Wash(mist,s.Size*new Vector2(1-side,.64f),s.Size*new Vector2(.71f,.15f),.075f,.045f);
        var shaft=s.Size*new Vector2(1-side,.37f);
        Wash(sun,shaft,new(246,1080),.09f,-.54f);
        Wash(sun,shaft+new Vector2(48,0),new(46,970),.062f,-.54f);
        Wash(sun,shaft-new Vector2(87,0),new(78,930),.047f,-.54f);
        Wash(sun,shaft+new Vector2(174,280),new(450,136),.12f);
    }

    void UpdateDepth(Chunk c,Vector2 focus,Vector2 foot,int actorZ,float dt,float night,float dawn,float dusk)
    {
        var s=c.Sector;
        if(c.Mist is {} mist&&c.Sun is {} sun)
        {
            var drift=parallax?(focus-s.Bounds.GetCenter()).LimitLength(1550):Vector2.Zero;
            mist.Position=drift*.066f;
            sun.Position=drift*.022f;
            var state=NoOoluthWeather.FromKey(s.ClimateKey);
            float light=state switch
            {
                Climate.Storm or Climate.Darkness=>0,Climate.Transition=>.46f,
                Climate.Frost=>.65f,Climate.Drought=>1.15f,_=>1
            };
            var haze=state switch
            {
                Climate.Frost=>new Color(.78f,.88f,1),Climate.Drought=>new Color(.92f,.72f,.45f,.48f),
                Climate.Darkness=>new Color(.32f,.38f,.62f),Climate.Storm=>new Color(.44f,.56f,.62f),
                _=>new Color(.69f,.84f,.78f,s.RegionId=="marsh"?1.25f:.84f)
            };
            mist.Visible=true;
            mist.Modulate=haze.Lerp(new(.23f,.31f,.52f,.65f),night);
            sun.Visible=light>0&&night<1;
            sun.Modulate=new Color(1,.87f,.56f).Lerp(new(1,.58f,.29f),Mathf.Max(dawn,dusk))
                *new Color(1,1,1,light*(1-night));
        }
        // The distant cuts occupy the upper edge. Keep movement relative
        // to that edge so it stays perceptible even at the sector boundary.
        foreach(var canopy in c.Canopies)
        {
            var delta=focus-s.Origin-s.Size*new Vector2(.25f,.18f);
            canopy.SetShaderParameter(CanopyShift,(delta*.021f).LimitLength(17));
        }
        foreach(var leaf in c.Leaves)leaf.Place(focus-s.Origin);
        var chest=foot-Vector2.Down*46;
        var local=chest-s.Origin;
        bool plateSet=false;
        foreach(var (item,bounds) in c.Screens)
        {
            // Broad phase only. Polygon coverage and painted transparency
            // are resolved per pixel in the original climate shaders.
            bool inFront=item.ZIndex>actorZ&&bounds.Grow(item is Sprite2D?72:48).HasPoint(local);
            float alpha=item.SelfModulate.A;
            if(!inFront&&alpha==1)continue;
            float target=inFront?.22f:1;
            if(alpha!=target)item.SelfModulate=new Color(1,1,1,reduced||dt<=0?target:Mathf.MoveToward(alpha,target,dt*5));
            if(item is Polygon2D&&plateSet)continue;
            ((ShaderMaterial)item.Material).SetShaderParameter(Torso,chest);
            if(item is Polygon2D)plateSet=true;
        }
    }
}
