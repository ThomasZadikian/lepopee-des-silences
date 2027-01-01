using Godot;
using Leds.GameEngine.Application.Combats.Dtos;

/// <summary>One visual contract for all actual resource restorations, regardless of technique or item.</summary>
internal static class ResourceRestorationVisuals
{
    internal const string Health="recovery-stars-health", Mana="recovery-stars-mana", Damage="recovery-stars-damage";
    internal const int Cell=160, Columns=4, Frames=16, Fps=12, StillFrame=6;
    internal static string TexturePath(string module)=>$"res://assets/combat-fx/png/{module}.png";
    internal static bool HealthGain(TacticalImpactDto i)=>!i.VitalityCapacityOnly
        &&(i.VitalityRestored>0||i.VitalityDelta<0&&!i.Missed&&!i.Dodged);
    internal static bool ManaGain(TacticalImpactDto i)=>i.ManaRestored>0;
    internal static Rect2 Frame(int index)=>new(new Vector2(index%Columns,index/Columns)*Cell,new Vector2(Cell,Cell));
}

/// <summary>Exploration and inventory restoration use the exact same painted frames as battle.</summary>
internal sealed partial class FieldRecoveryBurst : Control
{
    readonly bool health,mana;
    internal bool Health=>health;
    internal bool Mana=>mana;
    readonly Texture2D green,blue;
    readonly bool still=PlayerPreferences.Current.Reduced;
    float clock;
    internal FieldRecoveryBurst(Vector2 center,bool health,bool mana,string? recipient=null)
    {
        this.health=health;this.mana=mana;
        green=GD.Load<Texture2D>(ResourceRestorationVisuals.TexturePath(ResourceRestorationVisuals.Health));
        blue=GD.Load<Texture2D>(ResourceRestorationVisuals.TexturePath(ResourceRestorationVisuals.Mana));
        Position=center-new Vector2(70,70);Size=new Vector2(140,140);MouseFilter=MouseFilterEnum.Ignore;ZIndex=4;ProcessMode=ProcessModeEnum.Always;
        if(recipient!=null)
        {
            var label=new Label{Text=recipient,HorizontalAlignment=HorizontalAlignment.Center,Position=new Vector2(-60,105),Size=new Vector2(260,30),MouseFilter=MouseFilterEnum.Ignore};
            label.AddThemeColorOverride("font_color",new Color("e5efdc"));label.AddThemeColorOverride("font_outline_color",new Color("171522"));label.AddThemeConstantOverride("outline_size",4);label.AddThemeFontSizeOverride("font_size",20);AddChild(label);
        }
    }
    public override void _Process(double delta)
    {
        clock+=(float)delta;
        if(clock>ResourceRestorationVisuals.Frames/(float)ResourceRestorationVisuals.Fps){QueueFree();return;}
        QueueRedraw();
    }
    public override void _Draw()
    {
        int f=still?ResourceRestorationVisuals.StillFrame:Math.Clamp((int)(clock*ResourceRestorationVisuals.Fps),0,ResourceRestorationVisuals.Frames-1);
        var modulate=new Color(1,1,1,still?Mathf.Clamp(1-clock*.6f,0,1):1);
        if(health)DrawTextureRectRegion(green,new Rect2(new Vector2(mana?-18:0,0),Size),ResourceRestorationVisuals.Frame(f),modulate);
        if(mana)DrawTextureRectRegion(blue,new Rect2(new Vector2(health?18:0,0),Size),ResourceRestorationVisuals.Frame(f),modulate);
    }
}
