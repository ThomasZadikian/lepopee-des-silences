using Godot;
using static Godot.Mathf;

// The ground contact is held in sector space. A foot moves only in its
// swing phase, never by advancing a looping texture over a moving origin.
internal sealed class NoOoluthStride
{
    internal sealed class Step
    {
        internal Vector2 Ground,From,To;
        internal float Lift,Age,Duration;
        internal bool Swing=>Age<Duration;
    }
    internal readonly Step[] Feet=[new(),new(),new(),new()];
    internal Vector2 Center;
    internal float Phase,Effort,Grazing,Time;
    int next;
    float untilNext;
    // Lateral sequence, with the opposite pair half a cycle behind.
    internal void Reset(Vector2 center,int member)
    {
        Time=member*1.73f;Phase=Effort=Grazing=0;Center=center;
        next=member%4;untilNext=0;
        foreach(var f in Feet){f.Ground=center;f.Age=f.Duration=f.Lift=0;}
    }
    internal void Advance(Vector2 center,Vector2 velocity,float width,float rest,float dt)
    {
        Time+=dt;Center=center;
        float speed=velocity.Length();
        bool walking=speed>2;
        float period=Clamp(.119f*width/Max(speed,1),1.05f,2.24f);
        Effort=MoveToward(Effort,walking?1:0,dt*3);
        Grazing=MoveToward(Grazing,rest>1?1:0,dt*(walking?1.6f:.48f));
        if(walking)Phase=PosMod(Phase+dt/period,1);
        untilNext-=dt;
        if(untilNext<=0)
        {
            for(int j=0;j<4;j++)
            {
                var f=Feet[next];next=(next+1)%4;
                if(f.Swing||!walking&&f.Ground.DistanceTo(center)<.05f)continue;
                f.From=f.Ground;
                f.Duration=walking?period*.30f:.26f;
                f.To=center+(walking?velocity*(period*.65f):Vector2.Zero);
                f.Age=0;
                untilNext=walking?period*.25f:.19f;
                break;
            }
        }
        foreach(var f in Feet)
        {
            if(!f.Swing)continue;
            f.Age=Min(f.Age+dt,f.Duration);
            float u=f.Age/f.Duration;
            f.Ground=f.From.Lerp(f.To,SmoothStep(0,1,u));
            float arc=4*u*(1-u);
            f.Lift=arc*arc*Min(.026f*width,f.From.DistanceTo(f.To)*.28f);
        }
    }
    internal Vector2 Offset(int leg)=>Feet[leg].Ground-Center-Vector2.Down*Feet[leg].Lift;
}
