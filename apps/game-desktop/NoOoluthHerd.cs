using Godot;
using static NoOoluthEcology;

// One persistent set of feet per visible herd. Positions are local to the sector.
// Animations advance in metres travelled, independently of camera detail.
internal sealed class NoOoluthHerd
{
    sealed class Animal
    {
        internal Vector2 Foot,Velocity;
        internal float Distance,Rest,Turn;
        internal int Heading;
        internal NoOoluthStride? Stride;
        internal bool Valid,Moving;
    }
    readonly Animal[] members;
    readonly float[] lengths;
    readonly Habitat h;
    readonly bool swift;
    readonly float seed;
    float clock,alarm,avoid,protection;
    Vector2 previousViewer;
    internal bool Protecting=>protection>.5f;
    bool alerted;
    Vector2 escape,lastThreat;
    double lastTime=double.NegativeInfinity;
    internal NoOoluthHerd(Habitat habitat,float phase)
    {
        h=habitat;seed=phase;swift=h.Species.Id=="veloceres";
        members=Enumerable.Range(0,h.Count).Select(_=>new Animal()).ToArray();
        lengths=new float[h.Waypoints.Length+1];
        for(int i=1;i<lengths.Length;i++)
            lengths[i]=lengths[i-1]+h.Waypoints[i-1].DistanceTo(h.Waypoints[i%h.Waypoints.Length]);
    }

    Vector2 OnTrail(float fraction)
    {
        float at=Mathf.PosMod(fraction,1)*lengths[^1];
        int i=Array.BinarySearch(lengths,at);
        if(i>=0)return h.Waypoints[i%h.Waypoints.Length];
        i=~i-1;
        return h.Waypoints[i].Lerp(h.Waypoints[(i+1)%h.Waypoints.Length],
            (at-lengths[i])/Mathf.Max(.001f,lengths[i+1]-lengths[i]));
    }
    // A loose grazing cluster around a shared route, with young inside the arc.
    Vector2 Meadow(int i,float u)
    {
        float angle=i*2.399963f+seed*3;
        float radius=Mathf.Sqrt((i+.5f)/h.Count)*(i%3==0?.65f:.86f);
        var center=(OnTrail(u)-h.Center)*.27f;
        return h.Center+center+h.Radius*Vector2.FromAngle(angle)*radius;
    }
    static bool PathClear(Vector2 p,Vector2 q,Func<Vector2,bool> support)
    {
        int n=Math.Max(1,Mathf.CeilToInt(p.DistanceTo(q)/4));
        for(int k=1;k<=n;k++)if(!support(p.Lerp(q,k/(float)n)))return false;
        return true;
    }
    internal void Update(double now,Vector2 viewer,bool near,bool reduced,float warning,Func<Vector2,bool> support)
    {
        if(lastTime==now)return;
        bool spawn=now-lastTime>1;
        float dt=spawn||reduced?0:Mathf.Min(.1f,(float)(now-lastTime));
        lastTime=now;
        if(spawn)
        {
            clock=reduced?0:(float)(now%h.Period);
            alarm=avoid=protection=0;escape=Vector2.Zero;
        }
        float cycle=Mathf.PosMod(clock/h.Period+seed,1);
        // Three quiet intervals per circuit. The travel parameter is constant during each stop.
        float section=cycle*3,leg=Mathf.Floor(section),f=section-leg;
        float u=(leg+Mathf.Min(1,f/.82f))/3;
        float closest=float.MaxValue;
        Vector2 source=Vector2.Zero;
        foreach(var m in members)
        {
            if(!m.Valid)continue;
            float d=m.Foot.DistanceTo(viewer);
            if(d<closest){closest=d;source=m.Foot;}
        }
        if(viewer.DistanceTo(lastThreat)>h.Species.ReactRadius*1.35f)alerted=false;
        // At the ford two calves walk in the adults' footsteps. Tighten only
        // on a fast approach, never for a stationary observer or a camera cut.
        bool family=h.Id=="oreanes-gue";
        if(family&&near&&!reduced&&!spawn&&!alerted&&dt>0&&closest<h.Species.ReactRadius&&
           previousViewer.DistanceTo(source)-closest>dt*65&&viewer.DistanceTo(previousViewer)<dt*600)
        {
            alerted=true;lastThreat=viewer;alarm=6;
        }
        previousViewer=viewer;
        if(family)protection=Mathf.MoveToward(protection,alarm>0?1:0,dt*.35f);
        if(swift&&near&&!reduced&&!alerted&&closest<h.Species.ReactRadius&&avoid<=0)
        {
            alerted=true;lastThreat=viewer;alarm=2.3f;avoid=5;
            escape=(source-viewer).Normalized();
            if(escape==Vector2.Zero)escape=Vector2.Right;
        }
        alarm=Mathf.Max(0,alarm-dt);avoid=Mathf.Max(0,avoid-dt);
        clock+=dt;
        for(int i=0;i<members.Length;i++)
        {
            var a=members[i];
            float phase=u-i*(swift?.002f:h.Count==5?.141f:.109f);
            if(family)
            {
                // Both adults flanking a young one close toward it along the
                // same safe arc. Never pull a foot across the inside of a bend.
                float spacing=430;
                float inward=i switch{0=>115,2=>-115,3=>95,_=>0};
                phase=u-(i*spacing+inward*protection)/lengths[^1];
            }
            var target=swift?Meadow(i,phase):OnTrail(phase);
            if(spawn||!a.Valid||!support(a.Foot))
            {
                a.Foot=target;
                if(!support(target))
                {
                    float best=float.MaxValue;
                    foreach(var p in h.Waypoints)
                    {
                        float d=target.DistanceSquaredTo(p);
                        if(d<best&&support(p)){best=d;a.Foot=p;}
                    }
                }
                a.Valid=support(a.Foot);
                a.Velocity=Vector2.Zero;
                a.Heading=Compass(OnTrail(phase+.008f)-OnTrail(phase-.008f));
                if(!swift)(a.Stride??=new()).Reset(a.Foot,i);
                a.Rest=0;a.Turn=0;a.Moving=false;
            }
            if(!a.Valid||dt<=0)continue;
            bool startled=swift&&alarm>0&&alarm<2.31f-i%6*.06f;
            if(swift&&h.Refuge is {} refuge)target+=(refuge-h.Center)*(.55f*warning);
            Vector2 diff=target-a.Foot;
            if(swift)
            {
                if(startled)
                {
                    Vector2 toEdge=(a.Foot-h.Center)/h.Radius;
                    // Fan away from the contact. A shared component keeps the flock
                    // together without funnelling everyone onto two identical rays.
                    var away=(a.Foot-lastThreat).Normalized();
                    float urgency=.52f+.34f*(i%5)/4;
                    diff=(escape*.67f+away*urgency-toEdge*1.18f)*151+(target-a.Foot)*.38f;
                }
                foreach(var other in members)
                {
                    if(a==other||!other.Valid)continue;
                    var delta=(a.Foot-other.Foot)*new Vector2(1,1.9f);
                    float d=delta.Length();
                    float gap=h.BodyWidth*.98f;
                    if(d<gap)diff+=delta.Normalized()*(gap-d)*1.75f;
                }
                // Keep a gap around a stationary walker as the group reforms.
                var offset=(a.Foot-viewer)*new Vector2(1,1.42f);
                float comfort=110+7*(i%5)-offset.Length();
                if(near&&comfort>0)
                {
                    var normal=offset==Vector2.Zero?escape:offset.Normalized();
                    diff+=normal*(comfort*1.8f-Mathf.Min(0,diff.Dot(normal)));
                }
            }
            // Let foragers browse until the next patch is worth a few strides.
            // Separate thresholds prevent constant shuffling around a grazing spot.
            if(swift)
            {
                a.Moving=startled||diff.Length()>(a.Moving?10:43+5*(i%4));
                if(!a.Moving)diff=Vector2.Zero;
            }
            float speed=swift?(startled?161:62):lengths[^1]/(h.Period*.82f)*1.12f;
            if(family&&protection>0)speed+=36*protection;
            // The first sentinel watches the ridge before the line stops.
            // A real threat still takes precedence over this quiet signal.
            if(Lookout(i,reduced))
            {
                a.Heading=4;a.Turn=0;a.Moving=false;a.Velocity=Vector2.Zero;
                a.Rest+=dt;continue;
            }
            var desired=(diff*(swift?2.4f:3.4f)).LimitLength(speed);
            if(desired.Length()<2.6f)desired=Vector2.Zero;
            a.Velocity=a.Velocity.MoveToward(desired,dt*(startled?335:swift?216:98));
            var step=a.Velocity*dt;
            // Keep the feet on the authored support, even when crossing a bend.
            if(!PathClear(a.Foot,a.Foot+step,support))
            {
                var x=new Vector2(step.X,0);var y=new Vector2(0,step.Y);
                step=PathClear(a.Foot,a.Foot+x,support)&&x.LengthSquared()>.0001f?x:
                    PathClear(a.Foot,a.Foot+y,support)?y:Vector2.Zero;
                a.Velocity=step/dt;
            }
            a.Foot+=step;
            if(step.Length()<dt*2)a.Rest+=dt;
            else {a.Distance+=step.Length();a.Rest=0;}
            // Keep the last bearing at a halt. A dead band protects the
            // boundaries between neighbouring authored angles on curving paths.
            var heading=a.Velocity*new Vector2(1,1.14f);
            int candidate=Compass(heading);
            bool turning=heading.Length()>3&&Mathf.Abs(Mathf.AngleDifference(a.Heading*PiOver4,heading.Angle()))>PiOver4*.63f;
            a.Turn=turning?a.Turn+dt:0;
            if(a.Turn>=(swift?.055f:.095f)){a.Heading=candidate;a.Turn=0;}
            a.Stride?.Advance(a.Foot,a.Velocity,Width(i),a.Rest,dt);
        }
    }
    internal bool Lookout(int i,bool reduced)
    {
        if(h.Id!="veloceres-plateau"||reduced||alarm>0||avoid>0)return false;
        float phase=Mathf.PosMod(clock,12);
        return phase>=(i==0?4:4.7f+.035f*(i%5))&&phase<6.3f;
    }
    const float PiOver4=Mathf.Pi*.25f;
    static int Compass(Vector2 dir)=>Mathf.PosMod(Mathf.RoundToInt(dir.Angle()/PiOver4),8);
    float Width(int i)=>h.BodyWidth*(swift?(i%3==0?.76f:1f):(i%3==1?.76f:1.43f))*(1+.04f*Mathf.Sin(7.31f*i));
    internal Sample Pose(int i,float alpha,bool reduced)
    {
        var a=members[i];
        float width=Width(i);
        bool moving=a.Velocity.Length()>2&&a.Rest==0;
        bool flight=swift&&alarm>0&&a.Velocity.Length()>80;
        bool sentinel=swift&&i%4==0;
        string action=reduced||Lookout(i,reduced)?"idle":moving?(flight?"flight":"travel"):a.Rest>.52f&&!sentinel?"special":"idle";
        float animation=action=="special"?a.Rest-.52f+i*.29f:a.Distance/(width*(swift?.89f:.19f))+i*.231f;
        return new(a.Foot,Vector2.FromAngle(a.Heading*PiOver4),width,a.Valid?alpha:0,a.Heading,i,action,animation,a.Stride);
    }
}
