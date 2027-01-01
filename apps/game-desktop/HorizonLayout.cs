using Godot;

// Horizon is authored in Full HD. CanvasItems renders in the output viewport;
// translate to the historical logical canvas once, so exploration, travel and
// existing scripted overlays keep their coordinates and inverse hit transforms.
internal static class HorizonLayout
{
    internal static readonly Vector2 Design=new(1920,1080), Logical=new(1672,941);
    internal static readonly Color Ink=new("f2e7d2"), Gold=new("ecc78c"), Muted=new("aeb5c6"),
        Hp=new("8edab5"), Mp=new("96bee9"), Debuff=new("f1a59b"), Buff=new("94d9b4");
    internal static readonly Color Back=new("86badf"),Middle=new("77cea9"),Front=new("e5b075");
    internal static Vector2 P(float x,float y)=>new(x*Logical.X/Design.X,y*Logical.Y/Design.Y);
    internal static Rect2 R(float x,float y,float w,float h)=>new(P(x,y),P(w,h));
    internal static float X(float x)=>P(x,0).X;
    internal static int Font(float size)=>Math.Max(9,Mathf.RoundToInt(size*Logical.Y/Design.Y));
    internal static Rect2 Command(int index)=>R(42,707+index*46,248,43);
    internal static Rect2 Party(int index,int count)
    {
        float h=Math.Min(110,455f/Math.Max(1,count)-5),y=1050-count*(h+5)+5;
        return R(1552,y+index*(h+5),340,h);
    }
    internal static Rect2 Action=>R(40,772,423,267);
    internal static Rect2 List(int count)=>R(40,1038-Math.Min(count,7)*55-82,438,Math.Min(count,7)*55+82);
    internal static Rect2 Modal=>R(1213,77,672,963);
    internal static bool SoloBoss(BattleProjection.Seat[] all)=>all.Count(s=>!s.Ally&&!s.Dead)==1&&all.Any(s=>!s.Ally&&!s.Dead&&s.Boss);
    internal static float RankX(int rank,bool ally,bool soloBoss=false)=>ally?rank switch{2=>505,1=>608,_=>738}:soloBoss?rank switch{2=>1470,1=>1370,_=>1260}:rank switch{2=>1400,1=>1260,_=>1080};
    internal static float DepthX(float x,float y)=>x+(960-x)*(842-y)*.0004f;
    internal static Color RankColor(int rank)=>rank switch{2=>Back,1=>Middle,_=>Front};
    internal static float RankTop(int rank,bool ally)=>ally?rank switch{2=>610,1=>560,_=>536}:rank switch{2=>620,1=>535,_=>550};
    internal static Vector2 RankPoint(int rank,bool ally,float y,bool soloBoss=false)=>P(DepthX(RankX(rank,ally,soloBoss),y),y);
    internal static string Name(int rank)=>rank switch{2=>"Arrière",1=>"Milieu",_=>"Avant"};
    internal static Dictionary<Guid,BattleProjection.Frame> Project(BattleProjection.Seat[] all,Vector2 size,float visualScale,BattleProjection.FloorProfile floor)
    {
        var source=BattleProjection.Project(all,size,visualScale,floor);
        var result=new Dictionary<Guid,BattleProjection.Frame>();
        foreach(var seat in all)
        {
            var old=source[seat.Id];
            // Same rank/slot source for sprite, hit mask, shadows, animation paths and lane lines.
            var group=all.Where(u=>u.Ally==seat.Ally&&u.Rank==seat.Rank&&!u.Dead).OrderBy(u=>u.Slot).ThenBy(u=>u.Id).ToArray();
            int n=group.Length,index=Math.Max(0,Array.IndexOf(group,seat));
            float y=seat.Ally?seat.Rank switch{2=>628,1=>695,_=>660}:seat.Rank switch{2=>785,1=>568,_=>686};
            if(n>1)y=600+185f*index/Math.Max(1,n-1);
            if(seat.Boss&&n<=1)y=760;
            if(seat.Dead)y=Math.Clamp(y+18,560,805);
            var foot=RankPoint(seat.Rank,seat.Ally,y,SoloBoss(all));
            float height=seat.Figure switch{ "porteur"=>91,"thomas"=>102,"mina"=>77,"mane-canon"=>88,"prologue-veilleur"=>103,"prologue-particule"=>82,"prologue-salamandre"=>304,"wolf"=>105,"mina-earth-golem"=>132,_=>Math.Clamp(old.Bounds.Size.Y*Design.Y/size.Y*.74f,seat.Boss?155:62,seat.Boss?300:140)};
            // Existing frame aspect from the atlas stays intact, including poses and feet.
            float factor=P(0,height).Y/Math.Max(1,old.Bounds.Size.Y);
            var bounds=old.Bounds.Size*factor;
            // A solo boss uses a wider, dedicated enemy-side rank board. The
            // common lane helper keeps all its stance points on their own rank.
            var rect=new Rect2(foot+(old.Bounds.Position-old.Foot)*factor,bounds);
            result[seat.Id]=new(foot,rect);
        }
        return result;
    }
    internal static void Verify()
    {
        if(Math.Abs(P(1920,1080).X-Logical.X)>.01f||Math.Abs(P(1920,1080).Y-Logical.Y)>.01f)throw new Exception("Horizon : conversion Full HD incorrecte.");
        if(Command(6).End.Y>Logical.Y||Party(3,4).End.Y>Logical.Y||Modal.End.X>Logical.X)throw new Exception("Horizon : dépassement du cadre.");
        var ss=new[]{new BattleProjection.Seat(Guid.NewGuid(),true,"porteur",0,0,false,false),new BattleProjection.Seat(Guid.NewGuid(),false,"prologue-veilleur",0,0,false,false)};
        var f=Project(ss,Logical,1.5f,BattleProjection.FloorProfile.PrologueUnderground);
        if(Math.Abs(f[ss[0].Id].Bounds.Size.Y-P(0,91).Y)>.02f||f[ss[0].Id].Foot.DistanceTo(RankPoint(0,true,660))>.02f)throw new Exception("Horizon : projection incohérente.");
        var boss=ss[1] with {Figure="prologue-salamandre",Boss=true};var big=Project([ss[0],boss],Logical,1.5f,BattleProjection.FloorProfile.PrologueUnderground)[boss.Id];
        if(big.Foot.DistanceTo(RankPoint(0,false,760,true))>.01f||Math.Abs(big.Bounds.Size.Y-P(0,304).Y)>.02f)throw new Exception("Horizon : le boss doit rester sur son rang à sa taille de référence.");
        GD.Print("HORIZON_LAYOUT_OK");
    }
}
