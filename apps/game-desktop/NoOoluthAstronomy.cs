/// <summary>
/// A bounded gameplay calibration of a specific equal-mass, near figure-eight
/// three-body initial condition. Velocity Verlet advances the interacting suns;
/// irradiation and thermal memory map that trajectory to the six authored
/// climate states. This is a fictional weather proxy, not a general solution
/// of the three-body problem or a real meteorological forecast.
/// </summary>
internal sealed class NoOoluthAstronomy
{
    // Legacy advancement units for the astronomical integrator; the real
    // 24-hour exploration day is defined in NoOoluthSeasonClock.
    internal const float SecondsPerHour=90;
    internal const int ForecastHours=7*24,MaxHour=100000;
    readonly record struct D(double X,double Y)
    {
        public static D operator +(D a,D b)=>new(a.X+b.X,a.Y+b.Y);
        public static D operator -(D a,D b)=>new(a.X-b.X,a.Y-b.Y);
        public static D operator *(D a,double b)=>new(a.X*b,a.Y*b);
        internal double Norm2=>X*X+Y*Y;
    }
    readonly D[] positions=[new(-.97000436,.24308753),new(.97000436,-.24308753),new(0,0)];
    readonly D[] velocities=[new(.466203685,.43236573),new(.466303685,.43216573),new(-.93250737,-.86453146)];
    readonly List<NoOoluthWeather.Climate> modeled=[];
    NoOoluthWeather.Climate state=NoOoluthWeather.Climate.Calm;
    double thermal=1.2,lastFlux;int dwell;
    internal int Hour {get;private set;}
    internal float Seconds {get;private set;}
    internal NoOoluthAstronomy(int hour=0,float seconds=0)
    {
        if(!Valid(hour,seconds))throw new InvalidDataException("Horloge des trois astres invalide.");
        Hour=hour;Seconds=seconds;lastFlux=Flux();
    }
    internal static bool Valid(int hour,float seconds)=>hour is >=0 and <=MaxHour&&float.IsFinite(seconds)&&seconds>=0&&seconds<SecondsPerHour;
    static D Acceleration(D[] positions,int i)
    {
        D a=new(0,0);
        for(int j=0;j<3;j++)
        {
            if(i==j)continue;var d=positions[j]-positions[i];
            double softened=d.Norm2+.0001;
            a+=d*(1/(softened*Math.Sqrt(softened)));
        }
        return a;
    }
    void Step()
    {
        const double dt=.008;
        var a=new D[3];var next=new D[3];
        for(int i=0;i<3;i++){a[i]=Acceleration(positions,i);next[i]=positions[i]+velocities[i]*dt+a[i]*(.5*dt*dt);}
        for(int i=0;i<3;i++)velocities[i]+=(a[i]+Acceleration(next,i))*(.5*dt);
        Array.Copy(next,positions,3);
    }
    double Flux()
    {
        D viewer=new(.18,.25);double flux=0;
        foreach(var p in positions)
        {
            // A finite horizon/atmosphere smooths occultation. Unit-less
            // irradiation drives the fictional forest's thermal inertia.
            double exposure=Math.Clamp((p.Y+.03)/.58,0,1);
            flux+=exposure/(.18+(p-viewer).Norm2);
        }
        return flux;
    }
    void Ensure(int hour)
    {
        while(modeled.Count<=hour)
        {
            for(int i=0;i<20;i++)Step();
            double flux=Flux(),change=Math.Abs(flux-lastFlux);
            thermal=.68*thermal+.32*flux;lastFlux=flux;
            var target=flux<.38?NoOoluthWeather.Climate.Darkness:
                thermal>1.55?NoOoluthWeather.Climate.Drought:
                change>.50&&flux>1?NoOoluthWeather.Climate.Storm:
                thermal<1.02?NoOoluthWeather.Climate.Frost:
                change>.25?NoOoluthWeather.Climate.Transition:NoOoluthWeather.Climate.Calm;
            // Keep the arrival in calm and give a phase time to breathe.
            if(modeled.Count>=3&&dwell>=2&&target!=state){state=target;dwell=0;}
            dwell++;modeled.Add(state);
        }
    }
    internal NoOoluthWeather.Climate Current{get{Ensure(Hour);return modeled[Hour];}}
    internal NoOoluthWeather.Climate Next{get{Ensure(Hour+1);return modeled[Hour+1];}}
    internal bool Advance(float dt)
    {
        if(!float.IsFinite(dt)||dt<0)throw new ArgumentOutOfRangeException(nameof(dt));
        float total=Seconds+dt;int before=Hour;
        while(total>=SecondsPerHour&&Hour<MaxHour){total-=SecondsPerHour;Hour++;}
        Seconds=Hour==MaxHour?Math.Min(total,SecondsPerHour-.01f):total;
        return before!=Hour;
    }
    internal readonly record struct ForecastPeriod(int StartHour,int EndHour,NoOoluthWeather.Climate Climate);
    internal ForecastPeriod[] Forecast()
    {
        int end=Hour+ForecastHours;Ensure(end-1);
        List<ForecastPeriod> result=[];int start=Hour;
        for(int h=Hour+1;h<=end;h++)
            if(h==end||modeled[h]!=modeled[start]){result.Add(new(start,h,modeled[start]));start=h;}
        return result.ToArray();
    }
    // Each entry is one distinct upcoming climatic phase, not an hourly cell.
    int calendarAt=-1;
    ForecastPeriod[] calendar=[];
    internal ForecastPeriod[] ForecastSeasons()
    {
        if(calendarAt!=Hour){calendar=Forecast().Skip(1).Take(7).ToArray();calendarAt=Hour;}
        return calendar;
    }
    internal static void Verify()
    {
        var clock=new NoOoluthAstronomy();
        if(clock.Current!=NoOoluthWeather.Climate.Calm)throw new InvalidOperationException("Arrivée astronomique non calme.");
        var preview=clock.Forecast();
        if(preview.Sum(p=>p.EndHour-p.StartHour)!=ForecastHours||preview.Select(p=>p.Climate).Distinct().Count()!=6)
            throw new InvalidOperationException("Prévision des sept jours incomplète.");
        // Check the playable calibration for ten consecutive weeks. The
        // scientific service exposes at most the next 168 hours to the player.
        for(int week=0;week<10;week++)
        {
            var forecast=clock.Forecast();
            var seasons=clock.ForecastSeasons();
            if(seasons.Length!=7||seasons[0].Climate==clock.Current||!seasons.SequenceEqual(forecast.Skip(1).Take(7))||seasons.Zip(seasons.Skip(1)).Any(pair=>pair.First.Climate==pair.Second.Climate))
                throw new InvalidOperationException("Calendrier : sept prochaines phases, distinctes et calculées par les astres.");
            if(forecast.Select(p=>p.Climate).Distinct().Count()!=6)throw new InvalidOperationException("Climat absent : semaine "+week);
            clock.Advance(SecondsPerHour*ForecastHours);
        }
        var resumed=new NoOoluthAstronomy(clock.Hour,clock.Seconds);
        if(resumed.Current!=clock.Current||!resumed.Forecast().SequenceEqual(clock.Forecast())||!resumed.ForecastSeasons().SequenceEqual(clock.ForecastSeasons()))throw new InvalidOperationException("Prévision astronomique incohérente après reprise.");
        Godot.GD.Print("NOOOLUTH_THREE_SUNS_OK : intégration trois corps, six états chaque semaine (10 semaines), prévision sept jours et reprise déterministe.");
    }
}
