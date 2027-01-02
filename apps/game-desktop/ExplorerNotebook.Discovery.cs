using Godot;
using Leds.GameEngine.Application.Runs;

internal sealed partial class ExplorerNotebook
{
    readonly Control discovery=new(){Name="DiscoveryXP",Size=new(562,108),ZIndex=70,Visible=false,MouseFilter=MouseFilterEnum.Ignore};
    NativePrologueInventory.DiscoveryNotice? observed;
    string? pointOwner;
    float remaining,burstDuration;
    Func<Vector2>? xpFoot;
    Func<Vector2,Vector2>? xpToCanvas;
    internal bool ExplorationXpVisible=>xpFoot!=null&&discovery.Visible&&observed?.Gains.Count>0;
    internal void BindExplorationXp(Func<Vector2> playerFoot,Func<Vector2,Vector2> toCanvas)
    {xpFoot=playerFoot;xpToCanvas=toCanvas;}


    public override void _Ready()
    {
        // Restoring a checkpoint or entering another scene must not replay old discoveries.
        observed=inventory().LatestDiscovery is {Title:"Explorer le temple"}?null:inventory().LatestDiscovery;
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
            remaining=notice==null?0:pointOwner==null?3.2f:5.0f;burstDuration=remaining;
            discovery.QueueRedraw();
        }
        if(remaining<=0){discovery.Hide();return;}
        if(!NotificationsAllowed){discovery.Hide();return;}
        if(xpFoot!=null&&xpToCanvas!=null)
        {
            discovery.Position=-launcher.Position;
            discovery.Size=GetViewportRect().Size;
            discovery.QueueRedraw();
        }
        else discovery.Position=new Vector2(1084,readTrails!=null?216:88)-launcher.Position;
        discovery.Show();
        var opacity=PlayerPreferences.Current.Reduced?1:Mathf.SmoothStep(0,.45f,remaining);
        discovery.Modulate=new Color(1,1,1,opacity);
        remaining-=(float)delta;
    }

    void DrawDiscovery()
    {
        if(observed==null)return;
        if(xpFoot!=null&&xpToCanvas!=null){DrawExplorationXp();return;}
        var c=discovery;
        var gains=observed.Gains;
        var award=gains.FirstOrDefault(g=>g.Owner==pointOwner);
        var target=gains.Count==1?"":"Groupe   ";
        var value=observed.Percent is decimal percent?$"+{ObservationMarker.FormatPercent(percent)} %":$"+{gains[0].Amount} XP";
        Veilles.ArchivePanel(c,new(0,0,562,award==null?65:108),new Color("100c20ee"),new Color("eabf71b0"));
        ExperienceInk.Star(c,new(29,32),9,Gold);
        void DrawText(string text,Font font,int x,int y,int width,int size,Color color,bool right=false)
        {
            size=NativeTypography.FromLegacy(size);
            while(size>NativeTypography.Shortcut&&font.GetStringSize(text,fontSize:size).X>width)size=size>NativeTypography.Compact?NativeTypography.Compact:NativeTypography.Shortcut;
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
    void DrawExplorationXp()
    {
        if(observed==null||observed.Gains.Count==0||xpFoot==null||xpToCanvas==null)return;
        var c=discovery;
        var gain=observed.Gains.FirstOrDefault(g=>g.Owner==CharacterArts.CanonicalOwner("porteur"))??observed.Gains[0];
        var worldFoot=xpFoot();
        var foot=xpToCanvas(worldFoot);
        var bounds=GetViewportRect().Size;
        const float width=146;
        var bar=new Vector2(Mathf.Clamp(foot.X-width/2,16,bounds.X-width-16),Mathf.Clamp(foot.Y-126,106,bounds.Y-100));
        var origin=xpToCanvas(observed.WorldOrigin??worldFoot+new Vector2(38,-12));
        float age=Math.Max(0,burstDuration-remaining);
        bool reduced=PlayerPreferences.Current.Reduced;
        float phase=reduced?1:Mathf.SmoothStep(0,1,Mathf.Clamp((age-.35f)/1.38f,0,1));
        float from=gain.PreviousCost is int cost?(float)gain.Before.Remainder/cost:1;
        float to=gain.NextCost is int next?(float)gain.After.Remainder/next:1;
        int points=gain.After.Completed-gain.Before.Completed;
        float fill=points>0?(phase<.67f?Mathf.Lerp(from,1,phase/.67f):Mathf.Lerp(0,to,(phase-.67f)/.33f)):Mathf.Lerp(from,to,phase);
        var panel=new Rect2(bar-new Vector2(7,25),new Vector2(width+14,43));
        c.DrawRect(panel,new Color(.05f,.04f,.09f,.76f));
        c.DrawRect(panel,new Color(Gold,.65f),false,1,true);
        c.DrawRect(new Rect2(bar,new Vector2(width,8)),new Color(.14f,.10f,.13f,.96f));
        c.DrawRect(new Rect2(bar,new Vector2(width*Mathf.Clamp(fill,0,1),8)),new Color("eabf77"));
        c.DrawLine(bar,bar+new Vector2(width,0),new Color(Gold,.8f),1,true);
        var value=observed.Percent is decimal percent?$"+{ObservationMarker.FormatPercent(percent)} % XP":$"+{gain.Amount} XP";
        if(observed.Gains.Count>1)value+=" · Groupe";
        c.DrawString(ThemeDB.FallbackFont,bar+new Vector2(0,-7),value,HorizontalAlignment.Center,width,NativeTypography.Compact,Light);
        if(!reduced)
        {
            for(int i=0;i<7;i++)
            {
                float t=Mathf.Clamp((age-i*.12f)/1.0f,0,1);
                if(t<=0||t>=1)continue;
                var star=origin.Lerp(bar+new Vector2(width*Mathf.Clamp(fill,0,1),4),Mathf.SmoothStep(0,1,t))+Vector2.Up*(16+5*i)*Mathf.Sin(Mathf.Pi*t);
                ExperienceInk.Star(c,star,3+i%3,new Color(Gold,Mathf.Sin(Mathf.Pi*t)));
            }
        }
        if(pointOwner!=null&&phase>.95f)
            c.DrawStringOutline(ThemeDB.FallbackFont,bar+new Vector2(0,31),"✦ Point de talent",HorizontalAlignment.Center,width,15,3,new Color("171421"));
        if(pointOwner!=null&&phase>.95f)c.DrawString(ThemeDB.FallbackFont,bar+new Vector2(0,31),"✦ Point de talent",HorizontalAlignment.Center,width,NativeTypography.Compact,Light);
    }
}
