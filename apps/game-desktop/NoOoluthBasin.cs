using Godot;

// The validated Basin demo is not a second game: native terrain is the sole
// authority for walking, map routes, discoveries and manual/automatic saves.
public partial class NoOoluth
{
    const string BasinId="basin";
    static readonly Vector2 BasinOrigin=new(2600,5920),BasinScale=new(2800f/1672,1575f/941);
    static Vector2 BasinAt(float x,float y)=>BasinOrigin+new Vector2(x,y)*BasinScale;
    static readonly Vector2[][] BasinEnds=[[BasinAt(360,464),BasinAt(860,740)],[BasinAt(996,224),BasinAt(1176,450)]];
    readonly float[] basinProgress=new float[2];
    readonly bool[] basinReverse=new bool[2],basinOpening=new bool[2];
    int basinMask,basinQueued=-1;
    Vector2 basinDestination;
    float basinClock,basinPhase;
    float basinNoticeTimer;
    NoOoluthTerrain.Pose[] basinRetreat=[];
    Vector2 basinRetreatStart;
    string basinNotice="";
    void RestoreBasinNight(int mask)
    {
        basinMask=mask;basinQueued=-1;basinClock=0;basinPhase=mask>0?1:0;basinRetreat=[];
        for(int i=0;i<2;i++)
        {
            basinProgress[i]=(mask&(1<<i))!=0?1:0;
            basinReverse[i]=basinOpening[i]=false;
        }
    }
    void CancelBasinClick()=>basinQueued=-1;
    bool QueueBasinClick(Vector2 at)
    {
        if(currentClimate!=NoOoluthWeather.Climate.Darkness||pendingClimate!=null||regionalPreparing!=null||terrain.Can(at)||
            !new Rect2(BasinOrigin,new Vector2(2800,1575)).HasPoint(at))return false;
        // At the western/northern collar both plates overlap; nearest-centre
        // ownership can still be T1/T4 even though the foot is physically on
        // the basin. Use its actual appui, not the cartographic owner ID.
        var basin=terrain.PlayableSectors.Single(s=>s.Id==BasinId);
        if(!basin.Bounds.HasPoint(Foot)||!basin.Can(Foot,Height))return false;
        for(int i=0;i<2;i++)
        {
            if((basinMask&(1<<i))!=0||!regionalRegistry.Load("dark",basinMask|(1<<i)).Can(at))continue;
            var route=BasinEnds[i].Select(end=>(end,route:terrain.Path(pose,end))).Where(p=>p.route.Length>0)
                .OrderBy(p=>p.route.Select((v,j)=>v.Foot.DistanceTo(j==0?Foot:p.route[j-1].Foot)).Sum()).FirstOrDefault();
            if(route.route==null)return false;
            StopMovement();basinDestination=at;basinQueued=i;routeDestination=route.end;
            foreach(var waypoint in route.route)path.Enqueue(waypoint);
            return true;
        }
        return false;
    }
    void AdvanceBasin(float dt)
    {
        basinNoticeTimer=Mathf.Max(0,basinNoticeTimer-dt);
        if(terrain.PlayableById[BasinId].ClimateKey!="dark")return;
        basinPhase=Mathf.Min(1,basinPhase+dt*1.7f);
        if(!reduced)basinClock+=dt;
        if(currentClimate!=NoOoluthWeather.Climate.Darkness||!CanExplore||pendingClimate!=null||terrain.Region(Foot).Id!=BasinId)return;
        int before=basinMask;
        for(int i=0;i<2;i++)
        {
            if((basinMask&(1<<i))!=0)continue;
            if(!basinOpening[i]&&pendingClimate==null&&regionalPreparing==null)
                for(int side=0;side<2;side++)
                {
                    var at=BasinEnds[i][side];
                    if(Foot.DistanceTo(at)<108*BasinScale.X&&terrain.Segment(pose,at,out _,2))
                    {basinReverse[i]=side==1;basinOpening[i]=true;break;}
                }
            if(!basinOpening[i])continue;
            basinProgress[i]=reduced?1:Mathf.Min(1,basinProgress[i]+dt/2.3f);
            if(basinProgress[i]>=1){basinMask|=1<<i;basinOpening[i]=false;}
        }
        if(basinMask==before)return;
        // Every newly opened lane is a superset of the occupied floor.
        var next=regionalRegistry.Load("dark",basinMask);
        if(!next.Can(Foot,Height))throw new InvalidOperationException("Ouverture nocturne sans appui");
        terrain=next;scenery.UpdateBasinTerrain(next);
        NativeProfile.NoOoluth.RememberBasinNight(basinMask);
        RefreshClimateMap();Checkpoint();
        GD.Print($"NOOOLUTH_BASIN_CHANNEL_OK {basinMask} {Foot}");
        if(basinQueued>=0&&(basinMask&(1<<basinQueued))!=0)
        {
            var dest=basinDestination;basinQueued=-1;Go(dest);
        }
    }
    NoOoluthTerrain.Discovery? BasinObservation=>terrain.Region(Foot).Id!=BasinId?null:terrain.PlayableSectors.FirstOrDefault(s=>s.Id==BasinId)?.Discoveries
        .Where(d=>d.Height==Height&&Foot.DistanceTo(d.At)<d.Radius&&terrain.Segment(pose,d.At,out _,2))
        .OrderBy(d=>Foot.DistanceSquaredTo(d.At)).FirstOrDefault();
    bool ObserveBasin()
    {
        if(!CanExplore||BasinObservation is not {} d)return false;
        StopMovement();CancelBasinClick();
        if(climateDiscoveries.Add(d.Id))
        {
            inventory.RecordBasinObservation(d.Id,Party().Select(e=>e.Key),d.Name);
            inventory.AnchorDiscovery(d.Id,d.At);
            NativeProfile.NoOoluth.RememberObservation(d.Id);
            RefreshClimateMap();Checkpoint();
        }
        basinNotice=d.Name+" · "+d.Note;
        if(d.Id=="basin-dry-observation"&&NativeProfile.NoOoluth.CityLabBriefed)
            basinNotice+=" Sous la deuxième côte, à l’est, dépasse une règle en os.";
        if(d.Id=="basin-frost-observation")basinNotice+=" Les Nacrelles passent sous la glace. Leur présence ne dit rien de son épaisseur.";
        if(d.Id=="basin-calm-observation"&&NativeProfile.NoOoluth.CityLabBriefed)
            basinNotice+=" La ligne rejoint le pilier au nord, bien au-dessus du sentier.";
        if(d.Id=="basin-night-nursery"&&NativeProfile.NoOoluth.CityLabBriefed)
            basinNotice=NativeProfile.NoOoluth.RecognizedYoung?
                "Mina · Deux éclats brefs, un long… Comme sous la Voûte ! Regarde les petits.":
                "La pouponnière · Deux éclats brefs, un long. Mina note le rythme des petits dans le carnet.";
        basinNoticeTimer=5;
        GD.Print("NOOOLUTH_BASIN_OBSERVATION_OK "+d.Id);return true;
    }
    void DrawBasinHint()
    {
        if(basinNoticeTimer<=0&&BasinObservation==null&&pendingClimate==null)return;
        string message=pendingClimate!=null?basinRetreat.Length>0?"Changement imminent : rejoignez un appui stable · E pour le repli":"Changement imminent : rejoignez un sol stable":
            basinNoticeTimer>0?basinNotice:"E · Observer "+BasinObservation!.Name;
        var font=ThemeDB.FallbackFont;
        var lines=new List<string>();string line="";
        foreach(var word in message.Split(' '))
        {
            string candidate=line.Length==0?word:line+" "+word;
            if(line.Length>0&&font.GetStringSize(candidate,HorizontalAlignment.Left,-1,18).X>730){lines.Add(line);line=word;}else line=candidate;
        }
        if(line.Length>0)lines.Add(line);
        var rect=new Rect2((hud.Size.X-770)/2,hud.Size.Y-128-22*(lines.Count-1),770,50+22*(lines.Count-1));
        if(pendingClimate!=null&&basinRetreat.Length>0)
        {
            Vector2 start=basinRetreatStart;
            foreach(var step in basinRetreat)
            {
                int count=Math.Max(1,Mathf.CeilToInt(start.DistanceTo(step.Foot)/45));
                for(int j=1;j<=count;j++)
                {
                    var spot=world.Transform*start.Lerp(step.Foot,j/(float)count);
                    if(new Rect2(Vector2.Zero,hud.Size).HasPoint(spot))hud.DrawCircle(spot,2.5f,new Color(1,.83f,.49f,.65f));
                }
                start=step.Foot;
            }
        }
        NativeUi.DrawPanel(hud,rect);
        for(int i=0;i<lines.Count;i++)hud.DrawString(font,rect.Position+new Vector2(16,31+i*22),lines[i],HorizontalAlignment.Center,738,18,NativeUi.Gold);
    }
    bool CanCommitBasinClimate(NoOoluthTerrain target)=>target.Can(Foot,Height)&&
        (terrain.Region(Foot).Id!=BasinId||regionalRegistry.Load("calm").Can(Foot,Height));
    void PrepareBasinRetreat(NoOoluthTerrain target)
    {
        basinRetreat=[];basinRetreatStart=Foot;
        if(terrain.Region(Foot).Id!=BasinId)
        {
            var candidates=terrain.PlayableSectors.Where(s=>heldClimateSectors.Contains(s.Id))
                .SelectMany(s=>s.Walkable.SelectMany(poly=>new[]{poly.Aggregate(Vector2.Zero,(a,b)=>a+b)/poly.Length}
                    .Concat(poly.Select((v,i)=>v.Lerp(poly[(i+1)%poly.Length],.5f)))).Select(p=>s.Origin+p))
                .Concat(terrain.Connections.Where(c=>heldClimateSectors.Contains(c.From)||heldClimateSectors.Contains(c.To)).SelectMany(c=>new[]{c.Start,c.End}))
                .Where(p=>target.Can(p)&&terrain.Can(p)).OrderBy(p=>p.DistanceSquaredTo(Foot)).Distinct().Take(14);
            foreach(var p in candidates)
            {
                var route=terrain.Path(pose,p);
                if(route.Length>0){basinRetreat=route;break;}
            }
            return;
        }
        float best=float.PositiveInfinity;
        var calm=regionalRegistry.Load("calm");
        foreach(var end in new[]{BasinAt(36,720),BasinAt(1028,55),BasinAt(1496,403),BasinEnds[0][0],BasinEnds[0][1],BasinEnds[1][0],BasinEnds[1][1]})
        {
            var candidate=terrain.Path(pose,end);float cost=0;var prior=pose;var steps=new List<NoOoluthTerrain.Pose>();
            foreach(var waypoint in candidate)
            {
                var len=prior.Foot.DistanceTo(waypoint.Foot);int n=Math.Max(1,Mathf.CeilToInt(len/8));
                bool done=false;
                for(int j=1;j<=n;j++)
                {
                    var q=prior.Foot.Lerp(waypoint.Foot,j/(float)n);
                    if(target.Can(q,waypoint.Height)&&calm.Can(q,waypoint.Height))
                    {
                        if(cost+prior.Foot.DistanceTo(q)<best){best=cost+prior.Foot.DistanceTo(q);basinRetreat=[..steps,new(q,waypoint.Height)];}
                        done=true;break;
                    }
                }
                if(done)break;
                cost+=len;steps.Add(waypoint);prior=waypoint;
            }
        }
    }
    bool RetreatBasin()
    {
        if(!CanExplore||pendingClimateTerrain==null)return false;
        PrepareBasinRetreat(pendingClimateTerrain);
        if(basinRetreat.Length==0)return false;
        return Go(basinRetreat[^1].Foot);
    }
    void LayoutBasin()
    {
        if(currentClimate!=NoOoluthWeather.Climate.Darkness)return;
        int notes=(climateDiscoveries.Contains("basin-night-nursery")?1:0)|(climateDiscoveries.Contains("basin-night-moths")?2:0);
        bool temporary=terrain.Region(Foot).Id==BasinId&&!regionalRegistry.Load("calm").Can(Foot,Height);
        scenery.UpdateBasinHabitat(Foot,basinClock,basinPhase,reduced,basinProgress,basinReverse,notes,temporary);
    }
}
