using Godot;

internal static class NoOoluthMotionProof
{
    internal static void Verify()
    {
        var root=new Node2D();
        try
        {
            var rig=new NoOoluthOreane(root,GD.Load<Texture2D>("res://assets/noooluth-ecology/species/oreanes.webp"),
                GD.Load<Texture2D>(NoOoluthOreane.Views));
            string[] names=["Postérieure","Antérieure","PostérieureLointaine","AntérieureLointaine"];
            var legs=names.Select(n=>root.GetNode<Polygon2D>(n)).ToArray();
            var gait=new NoOoluthStride();
            var previous=new Vector2[4];
            var held=new bool[4];
            float drift=0;
            int samples=0;
            for(int view=0;view<8;view++)
            {
                var direction=Vector2.FromAngle(view*Mathf.Pi/4);
                gait.Reset(new(800,500),view);
                Array.Clear(held);
                var lifted=new bool[4];
                for(int tick=0;tick<390;tick++)
                {
                    var speed=tick<210?direction*34:Vector2.Zero;
                    gait.Advance(gait.Center+speed/60,speed,480,(tick-210)/60f,1f/60);
                    rig.Pose(new(gait.Center,direction,480,1,view,0,"travel",0,gait));
                    for(int i=0;i<4;i++)
                    {
                        var sole=gait.Center+legs[i].Polygon[^1];
                        if(!sole.IsFinite())throw new InvalidOperationException("Appui non fini.");
                        bool planting=!gait.Feet[i].Swing;
                        if(held[i]&&planting)
                        {
                            drift=Mathf.Max(drift,previous[i].DistanceTo(sole));
                            samples++;
                        }
                        if(tick<210&&gait.Feet[i].Lift>1)lifted[i]=true;
                        held[i]=planting;
                        previous[i]=sole;
                    }
                    if(held.Count(v=>v)<2)throw new InvalidOperationException("Appuis simultanés insuffisants.");
                }
                if(lifted.Contains(false)||held.Contains(false))throw new InvalidOperationException("Pas ou halte incomplet.");
            }
            if(drift>.002f)throw new InvalidOperationException("Dérive des pattes au sol "+drift);
            foreach(bool aquatic in new[]{false,true})
            {
                var riglet=new NoOoluthFlutter();
                root.AddChild(riglet);
                riglet.Setup(GD.Load<Texture2D>(NoOoluthEcologyView.AtlasPath),aquatic);
                var mesh=riglet.GetChild<Polygon2D>(0);
                Vector2 Point(float t,bool reduced)
                {
                    riglet.Call("Animate",45f,t,reduced);
                    return mesh.Polygon[0];
                }
                if(Point(0,true)!=Point(2,true)||Point(0,false)==Point(2,false))
                    throw new InvalidOperationException("Articulation nocturne.");
            }
            GD.Print($"NOOOLUTH_MOTION_OK 8 directions, {samples} appuis consécutifs, dérive maximale {drift:F6} px.");
        }
        finally {root.Free();}
    }
}
