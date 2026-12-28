using Godot;
using Leds.GameEngine.Application.Runs;

internal sealed partial class ExplorerNotebook
{
    readonly Control discovery=new(){Name="DiscoveryXP",Size=new(562,108),ZIndex=70,Visible=false,MouseFilter=MouseFilterEnum.Ignore};
    NativePrologueInventory.DiscoveryNotice? observed;
    string? pointOwner;
    float remaining;

    public override void _Ready()
    {
        // Restoring a checkpoint or entering another scene must not replay old discoveries.
        observed=inventory().LatestDiscovery;
        launcher.AddChild(discovery);
        discovery.Draw+=DrawDiscovery;
    }

    public override void _Process(double delta)
    {
        var notice=inventory().LatestDiscovery;
        if(!ReferenceEquals(notice,observed))
        {
            observed=notice;
            pointOwner=notice?.Gains.FirstOrDefault(g=>g.After.Completed>g.Before.Completed)?.Owner;
            remaining=notice==null?0:pointOwner==null?3.5f:6;
            discovery.QueueRedraw();
        }
        if(remaining<=0){discovery.Hide();return;}
        if(IsOpen||!launcher.IsVisibleInTree()||launcher.Disabled){discovery.Hide();return;}
        discovery.Position=new Vector2(1084,readTrails!=null?216:88)-launcher.Position;
        discovery.Show();
        var opacity=PlayerPreferences.Current.Reduced?1:Mathf.SmoothStep(0,.45f,remaining);
        discovery.Modulate=new Color(1,1,1,opacity);
        remaining-=(float)delta;
    }

    void DrawDiscovery()
    {
        if(observed==null)return;
        var c=discovery;
        var gains=observed.Gains;
        var award=gains.FirstOrDefault(g=>g.Owner==pointOwner);
        var target=gains.Count==1?"":"Groupe   ";
        var value=observed.Percent is int percent?$"+{percent} %":$"+{gains[0].Amount} XP";
        Veilles.ArchivePanel(c,new(0,0,562,award==null?65:108),new Color("100c20ee"),new Color("eabf71b0"));
        ExperienceInk.Star(c,new(29,32),9,Gold);
        void DrawText(string text,Font font,int x,int y,int width,int size,Color color,bool right=false)
        {
            while(size>14&&font.GetStringSize(text,fontSize:size).X>width)size--;
            c.DrawString(font,new(x,y),text,right?HorizontalAlignment.Right:HorizontalAlignment.Left,width,size,color);
        }
        DrawText(observed.Title,headings,57,41,330,28,Light);
        DrawText(target+value,ThemeDB.FallbackFont,390,39,153,17,Gold,true);
        if(award==null)return;
        var member=entries().FirstOrDefault(e=>CharacterArts.CanonicalOwner(e.Key)==award.Owner);
        var name=member?.Name.Split(' ')[0]??"";
        var more=gains.Count(g=>g.After.Completed>g.Before.Completed)-1;
        if(more>0)name+=$" +{more}";
        c.DrawLine(new(28,57),new(536,57),new Color(Gold,.52f));
        DrawText(name,headings,22,88,125,23,Gold);
        DrawText(Available(award.After.Available),ThemeDB.FallbackFont,154,86,233,17,Light);
        DrawText($"[ {GameControls.Label(GameControls.Book)} ]  Carnet",ThemeDB.FallbackFont,391,86,152,17,Gold,true);
    }
}
