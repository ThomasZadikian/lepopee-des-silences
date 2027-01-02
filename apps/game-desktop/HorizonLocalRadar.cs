using Godot;

// Local, player-centred navigation map. The actual collision mask supplies
// every tile; changing room geometry or a closed passage changes the radar
// without authored screenshots or a separate map data set.
internal sealed partial class HorizonLocalRadar:Control
{
    readonly Func<CampGrid?> readGrid;
    readonly Func<Vector2> readFoot;
    readonly Func<bool> show;
    readonly Func<float>? elapsed;
    readonly Func<Vector2,bool>? additionalGround;
    CampGrid? current;
    Vector2 lastFoot=new(float.PositiveInfinity,float.PositiveInfinity);
    Vector2 facing=Vector2.Up;
    ImageTexture? map;
    double nextRefresh;
    int lastMinute=-1;
    bool dockLeft;
    const int Resolution=96;
    const float RadiusWorld=440f;
    internal HorizonLocalRadar(Func<CampGrid?> grid,Func<Vector2> foot,Func<bool> show,Func<float>? elapsed=null,Func<Vector2,bool>? additionalGround=null)
    {
        Name="HorizonMinicarteLocale";readGrid=grid;readFoot=foot;this.show=show;this.elapsed=elapsed;this.additionalGround=additionalGround;
        Size=new(1672,941);MouseFilter=MouseFilterEnum.Ignore;Hide();
    }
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
            if(float.IsFinite(lastFoot.X)&&moved)facing=(foot-lastFoot).Normalized();
            current=grid;lastFoot=foot;nextRefresh=moved?.25:1.0;
            using var image=Image.CreateEmpty(Resolution,Resolution,false,Image.Format.Rgba8);
            for(int y=0;y<Resolution;y++)for(int x=0;x<Resolution;x++)
            {
                var uv=(new Vector2(x+.5f,y+.5f)/Resolution-new Vector2(.5f,.5f))*2;
                if(uv.LengthSquared()>1)continue;
                var cell=foot+uv*RadiusWorld;
                int gx=Mathf.RoundToInt(cell.X/grid.Unit),gy=Mathf.RoundToInt(cell.Y/grid.Unit);
                bool walk=grid.Can(gx,gy)&&(additionalGround?.Invoke(cell)??true);
                bool edge=walk&&(!grid.Can(gx-1,gy)||!grid.Can(gx+1,gy)||!grid.Can(gx,gy-1)||!grid.Can(gx,gy+1));
                var color=walk?new Color(edge?"938774":"5a6576"):new Color("1e2738");
                image.SetPixel(x,y,color.Lerp(new Color("131a2a"),Mathf.Clamp((uv.Length()-.70f)/.30f,0,1)*.52f));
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
        DrawArc(center,r.Size.X*.5f-1,0,Mathf.Tau,96,NativeUi.Gold,2,true);
        DrawArc(center,r.Size.X*.5f-5,0,Mathf.Tau,96,new Color("111525c9"),3,true);
        var heading=facing.LengthSquared()>.01f?facing:Vector2.Up;var side=heading.Orthogonal();
        DrawColoredPolygon([center+heading*10,center-heading*8+side*7,center-heading*3,center-heading*8-side*7],NativeUi.Gold);
        var north=new Rect2(center.X-13,r.Position.Y+8,26,21);NativeUi.DrawPanel(this,north,.90f);
        DrawString(ThemeDB.FallbackFont,north.Position+new Vector2(0,15),"N",HorizontalAlignment.Center,north.Size.X,12,NativeUi.Gold);
        if(elapsed!=null)HorizonExplorationLayout.DrawClock(this,elapsed());
    }
}
