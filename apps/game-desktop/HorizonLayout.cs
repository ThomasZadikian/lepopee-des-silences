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
    internal static int Font(float size)=>NativeTypography.FromLegacy(Mathf.RoundToInt(size*Logical.Y/Design.Y));
    internal const float SideWidth=292,SideHeight=282,Bottom=1066, Margin=25;
    internal static Rect2 SideDock(bool ally)=>R(ally?1920-Margin-SideWidth:Margin,Bottom-SideHeight,SideWidth,SideHeight);
    internal static Rect2 Command(int index,int count=7)
    {
        float gap=3,h=(SideHeight-(count-1)*gap)/Math.Max(1,count);
        return R(Margin,Bottom-SideHeight+index*(h+gap),SideWidth,h);
    }
    internal static Rect2 Party(int index,int count)
    {
        float gap=3,h=Math.Min(92,(SideHeight-(count-1)*gap)/Math.Max(1,count));
        float y=Bottom-count*h-(count-1)*gap;
        return R(1920-Margin-SideWidth,y+index*(h+gap),SideWidth,h);
    }
    // Shared ink glass, like the action bars. Contrast mode intentionally
    // restores an opaque surface without changing the layout.
    internal static Color Glass=>PlayerPreferences.Current.Contrast?new("101426"):new("101426c7");
    internal static Color GlassBorder=>new(Gold,.44f);
    internal static Rect2 Action=>TargetPanel(2,5);
    internal static float TargetDescriptionY(int magnitudeLines)=>95+19*magnitudeLines+(magnitudeLines>0?5:0);
    internal static float TargetRecipientY(int magnitudeLines,int descriptionLines)=>
        TargetDescriptionY(magnitudeLines)+Math.Max(0,descriptionLines-1)*19+24;
    internal static Rect2 TargetPanel(int magnitudeLines,int descriptionLines)
    {
        float height=TargetRecipientY(magnitudeLines,descriptionLines)+78;
        return R(Margin,Bottom-height,412,height);
    }
    internal static Rect2 FleeButton=>R(226,610,135,42);
    internal static Rect2 TurnBanner=>R(690,117,540,62);
    internal static Rect2 TurnFigure=>R(703,87,116,122);
    internal static float TurnDuration(bool reduced)=>reduced?.55f:1.02f;
    internal static Rect2 List(int count)=>R(Margin,Bottom-Math.Min(count,7)*48-54,360,Math.Min(count,7)*48+54);
    internal static Rect2 ListRow(int index,int count)=>new(List(count).Position+P(12,40+index*48),P(336,44));
    internal static Rect2 ActionBack=>R(Margin+12,Bottom-48,388,36);
    internal static float IdleBreath(float clock,int slot)=>1f+.018f*Mathf.Sin(clock*2.35f+slot*.73f);
    internal static Rect2 Modal=>R(1213,77,672,963);
    internal static float RankX(int rank,bool ally)=>ally?rank switch{2=>420,1=>535,_=>665}:rank switch{2=>1640,1=>1430,_=>1220};
    internal static float DepthX(float x,float y)=>x+(960-x)*(762-y)*.0004f;
    internal static Color RankColor(int rank)=>rank switch{2=>Back,1=>Middle,_=>Front};
    internal static float RankTop(int rank,bool ally)=>ally?rank switch{2=>530,1=>480,_=>456}:rank switch{2=>540,1=>455,_=>470};
    internal static Vector2 RankPoint(int rank,bool ally,float y)=>P(DepthX(RankX(rank,ally),y),y);
    internal static string Name(int rank)=>rank switch{2=>"Arrière",1=>"Milieu",_=>"Avant"};
    internal static Dictionary<Guid,BattleProjection.Frame> Project(BattleProjection.Seat[] all,Vector2 size,float visualScale,BattleProjection.FloorProfile floor)
    {
        var source=BattleProjection.Project(all,size,visualScale,floor);
        var result=new Dictionary<Guid,BattleProjection.Frame>();
        foreach(var seat in all)
        {
            var old=source[seat.Id];
            if(!seat.Ally)
            {
                // Slots are persistent formation identities, not the current living count.
                // All enemies retain their scale and ground anchor after a summon or KO.
                float yEnemy=seat.Boss?680:seat.Slot switch{0=>seat.Rank switch{2=>705,1=>488,_=>606},1=>480,2=>735,_=>540};
                if(seat.Slot==1&&seat.Rank==1)yEnemy=610;
                if(seat.Slot==2&&seat.Rank==2)yEnemy=590;
                var anchor=RankPoint(seat.Rank,false,yEnemy);
                float h=seat.Figure switch{"prologue-veilleur"=>103,"prologue-particule"=>82,"prologue-salamandre"=>228,"wolf"=>105,
                    _=>Math.Clamp(BattleProjection.ReferenceHeight(seat.Figure)*72,seat.Boss?155:62,seat.Boss?300:140)};
                var dimensions=P(h*BattleProjection.Aspect(seat.Figure),h);
                result[seat.Id]=new(anchor,new Rect2(anchor-new Vector2(dimensions.X/2,dimensions.Y),dimensions));
                continue;
            }
            // Same rank/slot source for sprite, hit mask, shadows, animation paths and lane lines.
            var group=all.Where(u=>u.Ally==seat.Ally&&u.Rank==seat.Rank&&!u.Dead).OrderBy(u=>u.Slot).ThenBy(u=>u.Id).ToArray();
            int n=group.Length,index=Math.Max(0,Array.IndexOf(group,seat));
            float y=seat.Ally?seat.Rank switch{2=>548,1=>615,_=>580}:seat.Rank switch{2=>705,1=>488,_=>606};
            if(n>1)y=520+185f*index/Math.Max(1,n-1);
            if(seat.Boss&&n<=1)y=680;
            if(seat.Dead)y=Math.Clamp(y+18,480,725);
            var foot=RankPoint(seat.Rank,seat.Ally,y);
            float height=seat.Figure switch{ "porteur"=>91,"thomas"=>102,"mina"=>77,"mane-canon"=>88,"prologue-veilleur"=>103,"prologue-particule"=>82,"prologue-salamandre"=>228,"wolf"=>105,"mina-earth-golem"=>132,_=>Math.Clamp(old.Bounds.Size.Y*Design.Y/size.Y*.74f,seat.Boss?155:62,seat.Boss?300:140)};
            // Existing frame aspect from the atlas stays intact, including poses and feet.
            float factor=P(0,height).Y/Math.Max(1,old.Bounds.Size.Y);
            var bounds=old.Bounds.Size*factor;
            var rect=new Rect2(foot+(old.Bounds.Position-old.Foot)*factor,bounds);
            result[seat.Id]=new(foot,rect);
        }
        return result;
    }
    internal static void Verify()
    {
        HealthGauge.Verify();
        if(Math.Abs(P(1920,1080).X-Logical.X)>.01f||Math.Abs(P(1920,1080).Y-Logical.Y)>.01f)throw new Exception("Horizon : conversion Full HD incorrecte.");
        if(Command(6).End.Y>Logical.Y||Party(3,4).End.Y>Logical.Y||Modal.End.X>Logical.X||SideDock(true).Size!=SideDock(false).Size||Math.Abs(Command(6).End.Y-Party(3,4).End.Y)>.01f||RankX(0,false)-RankX(0,true)<500)throw new Exception("Horizon : dépassement du cadre.");
        var ss=new[]{new BattleProjection.Seat(Guid.NewGuid(),true,"porteur",0,0,false,false),new BattleProjection.Seat(Guid.NewGuid(),false,"prologue-veilleur",0,0,false,false)};
        var f=Project(ss,Logical,1.5f,BattleProjection.FloorProfile.PrologueUnderground);
        if(Math.Abs(f[ss[0].Id].Bounds.Size.Y-P(0,91).Y)>.02f||f[ss[0].Id].Foot.DistanceTo(RankPoint(0,true,580))>.02f)throw new Exception("Horizon : projection incohérente.");
        var boss=ss[1] with {Figure="prologue-salamandre",Boss=true};var big=Project([ss[0],boss],Logical,1.5f,BattleProjection.FloorProfile.PrologueUnderground)[boss.Id];
        if(big.Foot.DistanceTo(RankPoint(0,false,680))>.01f||Math.Abs(big.Bounds.Size.Y-P(0,228).Y)>.02f)throw new Exception("Horizon : le boss doit rester sur son rang à sa taille de référence.");
        var second=new BattleProjection.Seat(Guid.NewGuid(),false,"fantome-guerres",0,1,false,true);
        var third=new BattleProjection.Seat(Guid.NewGuid(),false,"allie-tombe",0,2,false,false);
        var expanded=Project([ss[0],ss[1],second,third],Logical,1.5f,BattleProjection.FloorProfile.PrologueUnderground);
        var fallen=Project([ss[0],ss[1],second with {Dead=true},third],Logical,1.5f,BattleProjection.FloorProfile.PrologueUnderground);
        if(f[ss[1].Id]!=expanded[ss[1].Id]||expanded[third.Id]!=fallen[third.Id]||
            expanded[ss[1].Id].Foot.DistanceTo(expanded[third.Id].Foot)<100)
            throw new Exception("Formation ennemie instable.");
        GD.Print("HORIZON_ENEMY_ANCHORS_STABLE_OK");
        if(TargetPanel(0,1).Size.Y>=P(0,250).Y||TargetPanel(2,5).End.Y>Logical.Y||
            !TurnBanner.Intersects(TurnFigure)||TurnFigure.Position.Y>=TurnBanner.Position.Y||
            TurnFigure.End.Y<=TurnBanner.End.Y||TurnFigure.Position.Y<P(0,82).Y||
            TurnBanner.Size.Y>P(0,70).Y||TurnDuration(false)<=.48f||TurnDuration(true)<=.2f)
            throw new Exception("Horizon : le bandeau de tour et le ciblage compact ne respectent pas les dimensions.");
        GD.Print("HORIZON_LAYOUT_OK");
    }
}
