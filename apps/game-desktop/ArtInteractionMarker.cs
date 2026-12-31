using Godot;
using Leds.GameEngine.Application.Runs;

/// <summary>A common explicit affordance for visible objects which accept a
/// contextual Art. The scene still owns reach, eligibility and mana debit.
/// Never mount a marker on a find whose visibility is revealed only by Voile.</summary>
internal static class ArtInteractionMarker
{
    internal static Button Create(string owner,Action approach)
    {
        var marker=new Button{Name="PointArt-"+owner,Size=new(156,32),CustomMinimumSize=new(156,32),
            Visible=false,FocusMode=Control.FocusModeEnum.All,MouseDefaultCursorShape=Control.CursorShape.PointingHand};
        marker.AddThemeFontSizeOverride("font_size",15);
        marker.AddThemeColorOverride("font_color",new Color("edf6ff"));
        marker.AddThemeColorOverride("font_hover_color",new Color("fff3cf"));
        marker.AddThemeColorOverride("font_pressed_color",Colors.White);
        foreach(var state in new[]{"normal","hover","pressed","focus"})
        {
            bool bright=state!="normal";
            marker.AddThemeStyleboxOverride(state,new StyleBoxFlat{BgColor=new Color("182c40f5"),
                BorderColor=bright?new Color("ffe2aa"):new Color("a6cfee"),
                BorderWidthLeft=1,BorderWidthRight=1,BorderWidthTop=1,BorderWidthBottom=1,
                CornerRadiusTopLeft=6,CornerRadiusTopRight=6,CornerRadiusBottomLeft=6,CornerRadiusBottomRight=6,
                ShadowColor=new Color("090e17cf"),ShadowSize=2});
        }
        marker.Pressed+=approach;
        return marker;
    }
    internal static string Caption(string owner)=>CharacterArts.For(owner).Single().Name;
    internal static void Place(Button marker,string owner,Transform2D transform,Vector2 anchor,
        Vector2 viewport,bool available,bool learned,string beforeLearning="À déchiffrer",float offset=12)
    {
        if(!available){marker.Hide();return;}
        string caption=learned?"✧ Art · "+Caption(owner):"✧ "+beforeLearning;
        if(marker.Text!=caption){marker.Text=caption;marker.TooltipText=caption;marker.AccessibilityName=caption;}
        ObservationMarker.Place(marker,transform,anchor,viewport,available,offset:offset);
    }
}
