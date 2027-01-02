using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Approved 01A rempart. All dimensions use the actual battle formation;
/// the painter never chooses targets, changes ranks or resolves damage.</summary>
public partial class SideBattle
{
    internal static Vector2[] EarthWallAnchors(IReadOnlyCollection<Rect2> allies,IReadOnlyCollection<Rect2> enemies)
    {
        if(allies.Count==0||enemies.Count==0)return [];
        var left=allies.Max(a=>a.End.X);
        var right=enemies.Min(a=>a.Position.X);
        float x=(left+right)*.5f;
        float y0=Math.Min(allies.Min(a=>a.End.Y),enemies.Min(a=>a.End.Y))-20;
        float y1=Math.Max(allies.Max(a=>a.End.Y),enemies.Max(a=>a.End.Y))+12;
        float step=Math.Max(30,(y1-y0)/5);
        // diagonal path matching depth lanes, centered between both fronts
        return Enumerable.Range(0,6).Select(i=>new Vector2(x+(2.5f-i)*step*.56f,y0+i*step)).ToArray();
    }
    private void EarthRock(int index,Vector2 foot,float width,float height,float reveal=1,float alpha=1)
    {
        reveal=Mathf.Clamp(reveal,0,1);
        if(reveal<=0||alpha<=0)return;
        var region=new Rect2((index%4)*160,(index/4%2)*200,160,200*reveal);
        DrawTextureRectRegion(Tex("combat-fx/earth-rocks.png"),
            new Rect2(foot-new Vector2(width*.5f,height*reveal),new Vector2(width,height*reveal)),
            region,new Color(1,1,1,alpha));
    }
    private void DrawEarthAction(TacticalCombatEventDto e,Vector2 origin,float sourceHeight)
    {
        float p=Mathf.Clamp(ActionClock/Math.Max(.01f,ActionContact),0,1);
        if(e.SkillKey==PorteurEarthTalents.Wall)
        {
            var friend=seats.Where(s=>s.Ally&&frames.ContainsKey(s.Id)).Select(s=>frames[s.Id].Bounds).ToArray();
            var foes=seats.Where(s=>!s.Ally&&frames.ContainsKey(s.Id)).Select(s=>frames[s.Id].Bounds).ToArray();
            var wall=EarthWallAnchors(friend,foes);
            bool burst=e.Visual==PorteurEarthTalents.WallBlastVisual;
            float age=ActionClock-ActionContact;
            if(wall.Length>0)
            {
                for(int i=0;i<wall.Length;i++)
                {
                    float rise=reduced?1:Mathf.SmoothStep(0,1,(p-.08f-i*.045f)/.48f);
                    if(burst&&!reduced)rise*=1-Mathf.SmoothStep(.70f,.89f,p);
                    else if(hit)rise*=1-Mathf.SmoothStep(.22f,.65f,age);
                    if(reduced&&hit&&burst)rise=0;
                    var size=sourceHeight*(.60f+i*.055f);
                    EarthRock(i,wall[i],size,size*1.12f,rise);
                    if(!reduced&&!hit&&p>.1f+i*.045f&&p<.65f)
                        paint.DrawModule(this,"status-weakness-earth",wall[i],sourceHeight*.65f,ActionClock,reduced,true,Tex,alpha:.40f,aspectY:.28f);
                }
                if(burst&&!reduced&&!hit&&p>=.70f)
                {
                    float q=Mathf.Clamp((p-.70f)/.30f,0,1);
                    var recipients=seats.Where(s=>!s.Ally&&frames.ContainsKey(s.Id)).ToArray();
                    for(int i=0;i<recipients.Length;i++)
                    {
                        var f=frames[recipients[i].Id];var end=f.Bounds.GetCenter()+Offset(recipients[i].Id);
                        var start=wall[Math.Min(wall.Length-1,i*wall.Length/Math.Max(1,recipients.Length))]-Vector2.Down*sourceHeight*.32f;
                        for(int j=0;j<4;j++)
                        {
                            float t=Mathf.Clamp(q-j*.035f,0,1);
                            var at=FireArc(start,start.Lerp(end,.5f)+new Vector2(0,-sourceHeight*.78f+j*7),end,t).Point;
                            EarthRock((i+j)%6,at,sourceHeight*(.20f-j*.025f),sourceHeight*(.22f-j*.025f),1,.92f);
                        }
                    }
                }
                if(burst&&hit)
                    foreach(var i in e.Impacts.Where(i=>!i.Missed&&!i.Dodged&&i.Effectiveness!="Immune"&&(i.VitalityDelta>0||i.GuardAbsorbed>0)))
                        if(seats.Any(s=>s.Id==i.CombatantId&&!s.Ally)&&frames.TryGetValue(i.CombatantId,out var f))
                            paint.DrawModule(this,"porteur-earth-impact",f.Foot+Offset(i.CombatantId),BattleFxReadability.MediumHeight*1.65f,Math.Max(0,age),reduced,false,Tex);
            }
        }
        else if(e.SkillKey==PorteurEarthTalents.Crust)
        {
            foreach(var id in (e.ThreatenedTargetIds??e.Impacts.Select(i=>i.CombatantId).ToArray()).Distinct())
                if(frames.TryGetValue(id,out var f)&&seats.Any(s=>s.Id==id&&s.Ally))
                {
                    float q=reduced?1:Mathf.SmoothStep(0,.35f,p)*(hit?1-Mathf.SmoothStep(.15f,.7f,ActionClock-ActionContact):1);
                    var mid=f.Bounds.GetCenter()+Offset(id);
                    for(int j=0;j<4;j++)
                    {
                        float a=j*Mathf.Tau/4+(reduced?0:ActionClock*1.25f);
                        var pos=mid+new Vector2(Mathf.Cos(a)*f.Bounds.Size.Y*.48f,Mathf.Sin(a)*f.Bounds.Size.Y*.115f);
                        paint.DrawModule(this,"porteur-earth-crust",pos,BattleFxReadability.MediumHeight*.76f,ActionClock,reduced,true,Tex,alpha:q*.9f);
                    }
                }
        }
        // Only the authoritative burst cue triggers the extra contact art.
        if(hit)
            foreach(var i in e.Impacts.Where(i=>i.EarthMarkBurst))
                if(frames.TryGetValue(i.CombatantId,out var f))
                {
                    float age=ActionClock-ActionContact;
                    var foot=f.Foot+Offset(i.CombatantId);
                    if(age>=0&&age<1.1f)
                    {
                        paint.DrawModule(this,"porteur-earth-impact",foot,BattleFxReadability.MediumHeight*2.15f,age,reduced,false,Tex);
                        if(!reduced)for(int j=0;j<10;j++)
                        {
                            float a=j*2.39996f, q=age/1.1f;
                            var at=foot+new Vector2(Mathf.Cos(a)*q*f.Bounds.Size.Y,Mathf.Sin(a)*q*22-Mathf.Sin(q*Mathf.Pi)*f.Bounds.Size.Y);
                            EarthRock(j%6,at,f.Bounds.Size.Y*.23f,f.Bounds.Size.Y*.21f,1,1-q);
                        }
                    }
                }
    }
    private void DrawEarthProtection(Rect2 bounds)
    {
        float pulse=reduced?.7f:.72f+.19f*Mathf.Sin(visualClock*5);
        foreach(var side in new[]{-1,1})
            paint.DrawModule(this,"status-protection-earth",bounds.GetCenter()+new Vector2(side*bounds.Size.X*.38f,0),
                bounds.Size.Y,visualClock+(side<0?0:.27f),reduced,true,Tex,angle:-.18f*side,camera:cameraPose,alpha:pulse);
    }
    private void DrawEarthMark(Rect2 bounds)
    {
        // The talent's ground signature is not another status animation or a
        // floating counter. The shared HUD owns the exact charge number.
        var foot=new Vector2(bounds.GetCenter().X,bounds.End.Y-3);
        paint.DrawModule(this,"status-weakness-earth",foot,bounds.Size.Y,visualClock,reduced,true,Tex,alpha:.55f,aspectY:.35f);
    }
    internal static void VerifyPorteurEarthPaint()
    {
        var ally=new[]{new Rect2(280,300,95,100),new Rect2(370,420,95,100)};
        var enemy=new[]{new Rect2(970,300,90,90),new Rect2(1050,430,90,100)};
        var anchors=EarthWallAnchors(ally,enemy);
        if(anchors.Length!=6||anchors.Any(a=>a.X<=ally.Max(f=>f.End.X)||a.X>=enemy.Min(f=>f.Position.X))||
           anchors.Zip(anchors.Skip(1)).Any(pair=>pair.First.Y>=pair.Second.Y)||
           !Godot.ResourceLoader.Exists("res://assets/combat-fx/earth-rocks.png"))
            throw new Exception("Mur de terre : rempart 01A et ancrages de profondeur incorrects.");
        GD.Print("PORTEUR_EARTH_PAINT_OK");
    }
}
