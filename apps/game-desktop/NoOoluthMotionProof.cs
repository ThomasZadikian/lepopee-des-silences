using Godot;

internal static class NoOoluthMotionProof
{
    static void Require(bool good,string message){if(!good)throw new InvalidOperationException(message);}
    static void CompleteCel(Image texture,Rect2 r)
    {
        Require(new Rect2(Vector2.Zero,texture.GetSize()).Encloses(r),"Cadre hors atlas Oréane.");
        int x=(int)r.Position.X,y=(int)r.Position.Y,w=(int)r.Size.X,h=(int)r.Size.Y;
        // A faint transparent fringe is normal. An opaque pixel on any cell
        // edge means a silhouette crosses the cell and may be truncated.
        for(int i=0;i<w;i++)Require(texture.GetPixel(x+i,y).A<.12f&&texture.GetPixel(x+i,y+h-1).A<.12f,"Oréane coupée verticalement.");
        for(int i=0;i<h;i++)Require(texture.GetPixel(x,y+i).A<.12f&&texture.GetPixel(x+w-1,y+i).A<.12f,"Oréane coupée horizontalement.");
        int opaque=0;
        for(int j=4;j<h-4;j+=4)for(int i=4;i<w-4;i+=4)if(texture.GetPixel(x+i,y+j).A>.5f)opaque++;
        Require(opaque>250,"Cellule Oréane vide ou fragmentaire.");
    }
    internal static void Verify()
    {
        var root=new Node2D();
        try
        {
            var catalog=NoOoluthEcology.Catalog.Load().Atlases["oreanes"];
            var profile=GD.Load<Texture2D>(catalog.Texture);var views=GD.Load<Texture2D>(NoOoluthOreane.Views);
            using var side=profile.GetImage();using var angled=views.GetImage();
            if(side.IsCompressed())side.Decompress();if(angled.IsCompressed())angled.Decompress();
            foreach(var frame in catalog.Clips.Values.SelectMany(c=>c.Frames).Distinct())CompleteCel(side,frame.Rect);
            for(int row=0;row<4;row++)for(int col=0;col<3;col++)CompleteCel(angled,NoOoluthOreane.DirectionalCell(row,col));
            var sprite=new Sprite2D();root.AddChild(sprite);var cell=new AtlasTexture{Atlas=profile,FilterClip=true};
            var gait=new NoOoluthStride();var previous=new Vector2[4];var held=new bool[4];
            float drift=0;int samples=0;
            for(int view=0;view<8;view++)
            {
                var direction=Vector2.FromAngle(view*Mathf.Pi/4);gait.Reset(new(800,500),view);Array.Clear(held);
                var lifted=new bool[4];HashSet<Rect2> cels=[];
                for(int tick=0;tick<390;tick++)
                {
                    var speed=tick<210?direction*34:Vector2.Zero;
                    gait.Advance(gait.Center+speed/60,speed,480,(tick-210)/60f,1f/60);
                    NoOoluthOreane.Pose(new(gait.Center,direction,480,1,view,0,tick<210?"travel":"idle",0,gait),catalog,cell,sprite,profile,views,false);
                    Require(sprite.Texture==cell&&sprite.GetChildCount()==0&&sprite.Rotation==0&&sprite.Offset.IsFinite(),"Une seule silhouette complète est requise.");
                    if(tick<210)cels.Add(cell.Region);
                    for(int i=0;i<4;i++)
                    {
                        var sole=gait.Center+gait.Offset(i);
                        Require(sole.IsFinite(),"Appui logique non fini.");
                        bool planting=!gait.Feet[i].Swing;
                        if(held[i]&&planting){drift=Mathf.Max(drift,previous[i].DistanceTo(sole));samples++;}
                        if(tick<210&&gait.Feet[i].Lift>1)lifted[i]=true;
                        held[i]=planting;previous[i]=sole;
                    }
                    Require(held.Count(v=>v)>=2,"Appuis logiques simultanés insuffisants.");
                }
                Require(!lifted.Contains(false)&&!held.Contains(false)&&cels.Count>=3,"Pas, halte ou cycle d'images incomplet.");
                NoOoluthOreane.Pose(new(gait.Center,direction,480,1,view,0,"travel",5,gait),catalog,cell,sprite,profile,views,true);
                var still=cell.Region;
                NoOoluthOreane.Pose(new(gait.Center,direction,480,1,view,0,"travel",17,gait),catalog,cell,sprite,profile,views,true);
                Require(cell.Region==still,"Mouvement réduit de l'Oréane.");
            }
            Require(drift<=.002f,"Dérive des appuis logiques "+drift);
            foreach(bool aquatic in new[]{false,true})
            {
                var riglet=new NoOoluthFlutter();root.AddChild(riglet);riglet.Setup(GD.Load<Texture2D>(NoOoluthEcologyView.AtlasPath),aquatic);
                var image=riglet.GetChild<Sprite2D>(0);var atlas=(AtlasTexture)image.Texture;
                Rect2 Cell(float t,bool reduced){riglet.Animate(45,t,reduced);return atlas.Region;}
                Require(Cell(0,true)==Cell(4,true)&&Cell(0,false)!=Cell(4,false),"Cycle discret de la faune nocturne.");
            }
            GD.Print($"NOOOLUTH_MOTION_OK 8 directions, 21 cels complets, {samples} appuis logiques, dérive {drift:F6} px.");
        }
        finally {root.Free();}
    }
}
