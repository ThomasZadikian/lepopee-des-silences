using Godot;
using System.Text.Json;

/// <summary>Developer-only diagnostics using the actual running scene and its
/// live movement mask. Exports a painted view plus collision overlay and
/// depth/texture inventory. No normal gameplay changes or saves.</summary>
internal static class ExplorationMapAudit
{
    internal static bool Requested=>OS.GetCmdlineUserArgs().Contains("--map-audit");
    internal static bool Start(Node owner,Node2D world,CampGrid grid,Vector2 extent,Vector2 spawn,string name,params Vector2[] goals)
    {
        if(!Requested)return false;
        int i=Array.IndexOf(OS.GetCmdlineUserArgs(),"--map-audit");
        string directory=OS.GetCmdlineUserArgs().ElementAtOrDefault(i+1)??System.IO.Path.GetTempPath();
        Run(owner,world,grid,extent,spawn,name,directory,goals);
        return true;
    }
    static async void Run(Node owner,Node2D world,CampGrid grid,Vector2 extent,Vector2 spawn,string name,string directory,Vector2[] goals)
    {
        try
        {
            owner.ProcessMode=Node.ProcessModeEnum.Disabled;
            var tree=owner.GetTree();
            var size=owner.GetViewport().GetVisibleRect().Size;
            float scale=Math.Min(size.X/extent.X,size.Y/extent.Y);
            world.Scale=Vector2.One*scale;world.Position=(size-extent*scale)*.5f;
            foreach(var layer in owner.GetChildren().OfType<CanvasLayer>())layer.Hide();
            System.IO.Directory.CreateDirectory(directory);
            // Count every walkable lattice cell and each accessible component
            // under the actual precise mask. Isolated terrain is visible in
            // magenta, not silently connected by a fabricated passage.
            var seen=new HashSet<(int x,int y)>();
            var components=new List<int>();
            var image=Image.CreateEmpty(grid.Columns,grid.Rows,false,Image.Format.Rgba8);
            for(int y=0;y<grid.Rows;y++)for(int x=0;x<grid.Columns;x++)
            {
                if(!grid.Can(x,y)||seen.Contains((x,y)))continue;
                int count=0;var queue=new Queue<(int x,int y)>();queue.Enqueue((x,y));seen.Add((x,y));
                var nodes=new List<(int x,int y)>();
                while(queue.TryDequeue(out var a))
                {
                    nodes.Add(a);count++;
                    foreach(var (dx,dy) in new[]{(1,0),(-1,0),(0,1),(0,-1)})
                    {
                        var b=(a.x+dx,a.y+dy);
                        if(!grid.Can(b.Item1,b.Item2)||seen.Contains(b)||
                            !ExplorationMovement.Clear(new(a.x*grid.Unit,a.y*grid.Unit),new(b.Item1*grid.Unit,b.Item2*grid.Unit),grid.Can))continue;
                        seen.Add(b);queue.Enqueue(b);
                    }
                }
                components.Add(count);
                bool main=nodes.Any(n=>new Vector2(n.x*grid.Unit,n.y*grid.Unit).DistanceTo(spawn)<grid.Unit*1.5f);
                foreach(var n in nodes)image.SetPixel(n.x,n.y,main?new Color(.14f,.90f,.44f,.24f):new Color(.96f,.15f,.78f,.38f));
            }
            int boundary=0;
            for(int y=0;y<grid.Rows;y++)for(int x=0;x<grid.Columns;x++)
            {
                if(grid.Can(x,y))continue;
                if(grid.Can(x-1,y)||grid.Can(x+1,y)||grid.Can(x,y-1)||grid.Can(x,y+1))
                {image.SetPixel(x,y,new Color(1,.18f,.12f,.72f));boundary++;}
            }
            // Drive the same movement code toward every required landmark,
            // through genuinely accessible nodes and swept solid boundaries.
            var routes=new List<object>();int reachable=0;
            // Input.ParseInputEvent exercises the real Godot key state used
            // by each scene's regular _Process, including diagonal combinations.
            Vector2 held=Vector2.Zero;
            void Hold(Vector2 direction)
            {
                if(direction==held)return;
                foreach(var (key,axis) in new[]{(Key.Left,Vector2.Left),(Key.Right,Vector2.Right),(Key.Up,Vector2.Up),(Key.Down,Vector2.Down)})
                {
                    bool previous=held.Dot(axis)>0,next=direction.Dot(axis)>0;
                    if(previous!=next)Input.ParseInputEvent(new InputEventKey{Keycode=key,PhysicalKeycode=key,Pressed=next});
                }
                Input.FlushBufferedEvents();held=direction;
            }
            foreach(var goal in goals)
            {
                var route=grid.Path(spawn,goal);int nodes=route.Length;
                if(nodes==0&&spawn.DistanceTo(goal)>1)
                {routes.Add(new{goal=new[]{goal.X,goal.Y},nodes,result="unreachable"});continue;}
                Vector2 foot=spawn;int iterations=0;bool ok=true;
                foreach(var waypoint in route)
                {
                    for(int step=0;foot.DistanceTo(waypoint)>2&&step<100;step++)
                    {
                        var diff=waypoint-foot;
                        // Discrete eight-way keyboard direction, never a mouse
                        // interpolation or teleport. Shorten the final step.
                        var direction=new Vector2(Math.Abs(diff.X)<1?0:Math.Sign(diff.X),Math.Abs(diff.Y)<1?0:Math.Sign(diff.Y));
                        var previous=foot;
                        Hold(direction);
                        var actual=ExplorationMovement.Direction();
                        if(actual!=direction)throw new InvalidOperationException("L’état clavier réel ne correspond pas au mouvement demandé.");
                        foot=ExplorationMovement.Move(foot,actual,Math.Min(2,foot.DistanceTo(waypoint)),grid.Can);
                        iterations++;
                        if(!grid.Can(foot)||foot.DistanceTo(previous)<.001f){ok=false;break;}
                    }
                    if(!ok||foot.DistanceTo(waypoint)>2.01f){ok=false;break;}
                }
                Hold(Vector2.Zero);
                if(ok&&foot.DistanceTo(goal)<3.1f)reachable++;
                else ok=false;
                routes.Add(new{goal=new[]{goal.X,goal.Y},nodes,iterations,result=ok?"keyboard-ok":"keyboard-blocked",last=new[]{foot.X,foot.Y}});
            }
            var elements=new List<object>();
            void Inspect(Node node)
            {
                if(node is Sprite2D s&&s.Texture!=null)elements.Add(new{
                    name=s.Name.ToString(),texture=s.Texture.ResourcePath,atlas=(s.Texture as AtlasTexture)?.Atlas?.ResourcePath,
                    depth=s.ZIndex,visible=s.Visible,position=new[]{s.Position.X,s.Position.Y},size=new[]{s.Texture.GetWidth()*s.Scale.X,s.Texture.GetHeight()*s.Scale.Y}});
                else if(node is Polygon2D p)elements.Add(new{name=p.Name.ToString(),texture=p.Texture?.ResourcePath,depth=p.ZIndex,visible=p.Visible,polygon=p.Polygon.Select(v=>new[]{v.X,v.Y}).ToArray()});
                foreach(var child in node.GetChildren())Inspect(child);
            }
            Inspect(world);
            var report=new{name,unit=grid.Unit,walkable=seen.Count,boundary,components=components.OrderDescending().ToArray(),goals=goals.Length,reachable,textureElements=elements.Count,routes,elements};
            System.IO.File.WriteAllText(System.IO.Path.Combine(directory,name+".json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
            await owner.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            await owner.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            var viewport=owner.GetViewport();
            viewport.GetTexture().GetImage().SavePng(System.IO.Path.Combine(directory,name+"-paint.png"));
            var overlay=new Sprite2D{Texture=ImageTexture.CreateFromImage(image),Centered=false,Position=new Vector2(-grid.Unit*.5f,-grid.Unit*.5f),
                Scale=Vector2.One*grid.Unit,ZIndex=4000,TextureFilter=CanvasItem.TextureFilterEnum.Nearest,Material=new CanvasItemMaterial{LightMode=CanvasItemMaterial.LightModeEnum.Unshaded}};
            world.AddChild(overlay);
            await owner.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            await owner.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            var status=viewport.GetTexture().GetImage().SavePng(System.IO.Path.Combine(directory,name+"-mask.png"));
            GD.Print($"MAP_AUDIT {name}: {seen.Count} cellules, {boundary} bords, {elements.Count} textures et découpes, routes clavier {reachable}/{goals.Length}.");
            tree.Quit(status==Error.Ok&&reachable==goals.Length?0:1);
        }
        catch(Exception ex){GD.PushError(ex.ToString());owner.GetTree().Quit(1);}
    }
}
