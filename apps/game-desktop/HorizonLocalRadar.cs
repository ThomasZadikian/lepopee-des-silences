using Godot;

// Local north-up atlas. A painted scene sheet supplies pigment; the live
// navigation mask still distinguishes open ground and blocked passages.
// Maps without an authored sheet keep the same compass and navigation logic.
internal sealed partial class HorizonLocalRadar:Control
{
    readonly Func<CampGrid?> readGrid;
    readonly Func<Vector2> readFoot;
    readonly Func<bool> show;
    readonly Func<float>? elapsed;
    readonly Func<Vector2,bool>? additionalGround;
    CampGrid? current;
    Vector2 lastFoot=new(float.PositiveInfinity,float.PositiveInfinity);
    readonly string? artPath;
    Image? paintedArt;
    ImageTexture? map;
    double nextRefresh;
    int lastMinute=-1;
    bool dockLeft;
    const int Resolution=160;
    const float RadiusWorld=440f;
    internal HorizonLocalRadar(Func<CampGrid?> grid,Func<Vector2> foot,Func<bool> show,Func<float>? elapsed=null,Func<Vector2,bool>? additionalGround=null,string? artPath=null)
    {
        Name="HorizonMinicarteLocale";readGrid=grid;readFoot=foot;this.show=show;this.elapsed=elapsed;this.additionalGround=additionalGround;this.artPath=artPath;
        Size=new(1672,941);MouseFilter=MouseFilterEnum.Ignore;Hide();
    }
    public override void _Ready()
    {
        if(artPath==null)return;
        var texture=GD.Load<Texture2D>(artPath)??throw new InvalidDataException("Minicarte peinte absente : "+artPath);
        paintedArt=texture.GetImage();
        if(paintedArt.IsCompressed())paintedArt.Decompress();
    }
    public override void _ExitTree(){paintedArt?.Dispose();paintedArt=null;}
    public override void _Process(double delta)
    {
        bool visible=show();
        if(Visible!=visible)Visible=visible;
        if(!visible)return;
        bool left=HorizonExplorationLayout.IsLeft(this);
        if(left!=dockLeft){dockLeft=left;QueueRedraw();}
        var grid=readGrid();if(grid==null)return;
        var foot=readFoot();nextRefresh-=delta;
        bool moved=lastFoot.DistanceSquaredTo(foot)>100;
        if(grid!=current||map==null||nextRefresh<=0)
        {
            current=grid;lastFoot=foot;nextRefresh=moved?.25:1.0;
            using var image=Image.CreateEmpty(Resolution,Resolution,false,Image.Format.Rgba8);
            var extent=new Vector2(grid.Columns*grid.Unit,grid.Rows*grid.Unit);
            int artWidth=paintedArt?.GetWidth()??0,artHeight=paintedArt?.GetHeight()??0;
            var stone=new Color("938774");var floor=new Color("5a6576");var voidInk=new Color("1e2738");
            var ochre=new Color("dbbe8d");var blockedInk=new Color("131e2d");var nightInk=new Color("131a2a");
            for(int y=0;y<Resolution;y++)for(int x=0;x<Resolution;x++)
            {
                var uv=(new Vector2(x+.5f,y+.5f)/Resolution-new Vector2(.5f,.5f))*2;
                if(uv.LengthSquared()>1)continue;
                var cell=foot+uv*RadiusWorld;
                int gx=Mathf.RoundToInt(cell.X/grid.Unit),gy=Mathf.RoundToInt(cell.Y/grid.Unit);
                bool walk=grid.Can(gx,gy)&&(additionalGround?.Invoke(cell)??true);
                bool edge=walk&&(!grid.Can(gx-1,gy)||!grid.Can(gx+1,gy)||!grid.Can(gx,gy-1)||!grid.Can(gx,gy+1));
                Color color=walk?(edge?stone:floor):voidInk;
                if(paintedArt!=null)
                {
                    var at=cell/extent;
                    if(at.X>=0&&at.Y>=0&&at.X<1&&at.Y<1)
                    {
                        var pigment=paintedArt.GetPixel(Math.Min(artWidth-1,(int)(at.X*artWidth)),Math.Min(artHeight-1,(int)(at.Y*artHeight)));
                        // Preserve the artwork; a transparent ink wash marks
                        // impassable terrain, a narrow ochre edge marks its limit.
                        color=walk?pigment.Lerp(ochre,edge?.26f:.05f)
                            :pigment.Lerp(blockedInk,.54f);
                    }
                    else color=nightInk;
                }
                float vignette=Mathf.Clamp((uv.Length()-.58f)/.42f,0,1);
                image.SetPixel(x,y,color.Lerp(nightInk,vignette*.27f));
            }
            if(map==null)map=ImageTexture.CreateFromImage(image);else map.Update(image);QueueRedraw();
        }
        if(elapsed!=null)
        {
            int minute=(int)(elapsed()/WorldClock.DaySeconds*1440);
            if(lastMinute!=minute){lastMinute=minute;QueueRedraw();}
        }
    }
    public override void _Draw()
    {
        if(map==null)return;
        var r=HorizonExplorationLayout.Dock(this,HorizonExplorationLayout.MiniMap);var center=r.GetCenter();
        DrawCircle(center,r.Size.X*.5f,new Color("111525"));
        DrawTextureRect(map,r,false);
        HorizonMiniMapChrome.DrawPlayer(this,center);
        HorizonMiniMapChrome.DrawFrame(this,r,false);
        if(elapsed!=null)HorizonExplorationLayout.DrawClock(this,elapsed());
    }
}
