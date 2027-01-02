using Godot;

// Exploration-only resource. A frame's budget is planned before collision and
// charged only for actual movement. Releasing Maj exits exhaustion; no jitter
// from restarting for one frame every time a fraction of stamina regenerates.
internal sealed class ExplorationEndurance
{
    internal const int BaseCapacity=100;
    internal const double SprintCostPerSecond=10,RecoveryPerSecond=15;
    internal const float SprintSpeed=1.5f;
    internal double Current{get;private set;}=BaseCapacity;
    internal bool Exhausted{get;private set;}
    internal readonly record struct Frame(float Budget,float NormalBudget,float Seconds,double SprintSeconds,bool Held);
    internal Frame Plan(float dt,float budget,bool moving,bool held,int maximum)
    {
        if(!float.IsFinite(dt)||dt<0||!float.IsFinite(budget)||budget<0)throw new ArgumentOutOfRangeException(nameof(dt));
        Clamp(maximum);
        if(!held)Exhausted=false;
        double runSeconds=moving&&held&&!Exhausted&&budget>0&&dt>0?Math.Min(dt,Current/SprintCostPerSecond):0;
        float speed=dt>0?budget/dt:0;
        return new(budget+speed*(SprintSpeed-1)*(float)runSeconds,budget,dt,runSeconds,held);
    }
    internal void Complete(Frame frame,float traveled,int maximum)
    {
        if(!float.IsFinite(traveled)||traveled<0)throw new ArgumentOutOfRangeException(nameof(traveled));
        if(frame.Seconds<=0)return;
        if(frame.SprintSeconds>0&&traveled>.0001f)
        {
            double speed=frame.NormalBudget/frame.Seconds;
            double seconds=Math.Min(frame.SprintSeconds,traveled/(speed*SprintSpeed));
            Current=Math.Max(0,Current-seconds*SprintCostPerSecond);
            if(Current<.0001){Current=0;Exhausted=true;}
        }
        else Current=Math.Min(maximum,Current+frame.Seconds*RecoveryPerSecond);
        Clamp(maximum);
    }
    internal void Clamp(int maximum)=>Current=Math.Clamp(Current,0,maximum);
    internal void Restore(double? value,bool exhausted,int maximum)
    {Current=Math.Clamp(value??maximum,0,maximum);Exhausted=exhausted;}
    internal void Fill(int maximum){Current=maximum;Exhausted=false;}
    internal double? SaveValue(int maximum)=>Current>=maximum-.0001?null:Current;
    internal static void Verify()
    {
        var s=new ExplorationEndurance();
        for(int i=0;i<100;i++){var f=s.Plan(.1f,10,true,true,100);s.Complete(f,f.Budget,100);}
        if(s.Current>.001||!s.Exhausted)throw new Exception("Dix secondes de course doivent épuiser 100 points.");
        var tired=s.Plan(.1f,10,true,true,100);
        if(Math.Abs(tired.Budget-10)>.001)throw new Exception("La marche ne doit pas être ralentie par l’épuisement.");
        s.Complete(tired,tired.Budget,100);
        if(s.Plan(.1f,10,true,true,100).SprintSeconds!=0)throw new Exception("Maintenir Maj ne doit pas créer de sprints alternés.");
        var release=s.Plan(1,100,false,false,100);s.Complete(release,0,100);
        if(s.Exhausted||Math.Abs(s.Current-16.5)>.01)throw new Exception("Régénération attendue à 15 points/s.");
        double before=s.Current;
        var blocked=s.Plan(.1f,10,true,true,100);s.Complete(blocked,0,100);
        if(s.Current<before)throw new Exception("Courir contre un mur ne doit pas consommer l’endurance.");
        s.Fill(120);if(s.SaveValue(120)!=null||s.Current!=120)throw new Exception("Capacité extensible.");
        GD.Print("EXPLORATION_ENDURANCE_RULES_OK");
    }
}

/// <summary>One screen-space small gauge, anchored to the real head rather
/// than a tile, with shared rounded resource styling and no input surface.</summary>
internal sealed partial class ExplorationEnduranceGauge:Control
{
    readonly Func<Sprite2D?> hero;
    readonly Func<NativePrologueInventory?> inventory;
    readonly Func<bool> free;
    internal ExplorationEnduranceGauge(Func<Sprite2D?> hero,Func<NativePrologueInventory?> inventory,Func<bool> free)
    {this.hero=hero;this.inventory=inventory;this.free=free;MouseFilter=MouseFilterEnum.Ignore;Size=new(48,6);Hide();}
    internal static void Attach(Node owner,Func<Sprite2D?> hero,Func<NativePrologueInventory?> inventory,Func<bool> free)
    {
        var layer=new CanvasLayer{Name="EnduranceHUD",Layer=8};owner.AddChild(layer);
        layer.AddChild(new ExplorationEnduranceGauge(hero,inventory,free){Name="JaugeEndurance"});
    }
    public override void _Process(double delta)
    {
        var bag=inventory();var figure=hero();
        if(bag==null||figure==null||!GodotObject.IsInstanceValid(figure)||figure.Texture==null||!figure.IsVisibleInTree()||!free()||bag.Endurance>=bag.MaxEnduranceFor("porteur")-.0001)
        {Hide();return;}
        var anchor=figure.GetGlobalTransformWithCanvas()*new Vector2(figure.Texture.GetWidth()*.5f,0);
        Position=anchor-new Vector2(Size.X*.5f,Size.Y+5);
        Show();QueueRedraw();
    }
    public override void _Draw()
    {
        var bag=inventory();if(bag==null)return;
        HealthGauge.PaintResource(this,new Rect2(Vector2.Zero,Size),(float)bag.Endurance,bag.MaxEnduranceFor("porteur"));
    }
}
