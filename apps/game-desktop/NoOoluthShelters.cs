using Godot;
using System.Text.Json;

internal static class NoOoluthShelters
{
    internal sealed record Shelter(string Id,string Sector,Vector2 Local,string Name);
    internal static readonly string[] Props=["res://assets/scene/art/ash.webp","res://assets/scene/art/pebble.webp","res://assets/scene/art/log.webp"];
    static Shelter[]? data;
    internal static Shelter[] All=>data??=Read();
    static Shelter[] Read()
    {
        using var doc=JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://assets/noooluth-ecology/shelters.json"));
        return doc.RootElement.EnumerateArray().Select(e=>new Shelter(e.GetProperty("id").GetString()!,e.GetProperty("sector").GetString()!,
            new(e.GetProperty("local")[0].GetSingle(),e.GetProperty("local")[1].GetSingle()),e.GetProperty("name").GetString()!)).ToArray();
    }
    internal static Vector2 At(Shelter shelter,NoOoluthTerrain terrain)=>terrain.PlayableSectors.Single(s=>s.Id==shelter.Sector).Origin+shelter.Local;
    internal static void Verify(NoOoluthRegionalClimate registry)
    {
        if(All.Length!=6||All.Select(s=>s.Id).Distinct().Count()!=6)throw new InvalidOperationException("Six abris distincts.");
        foreach(var state in NoOoluthRegionalClimate.States)
        {
            var t=registry.Load(state);
            foreach(var h in All)
            {
                var at=At(h,t);
                if(!t.Can(at)||!t.Can(at+new Vector2(30,-24)))throw new InvalidOperationException("Abri hors sol : "+h.Id+"/"+state);
            }
        }
        GD.Print("NOOOLUTH_SHELTERS_OK : six abris, six climats, appuis permanents.");
    }
}

public partial class NoOoluth
{
    NativeConversationOverlay? restUi;
    Control? forecastUi;
    Button? forecastChoice,forecastClose;
    NoOoluthShelters.Shelter? pendingShelter;
    bool RestModal=>restUi?.Visible==true||forecastUi?.Visible==true;
    NoOoluthShelters.Shelter? ShelterNear()=>NoOoluthShelters.All
        .Where(s=>ForestContact(NoOoluthShelters.At(s,terrain)))
        .OrderBy(s=>Foot.DistanceSquaredTo(NoOoluthShelters.At(s,terrain))).FirstOrDefault();
    void BuildRestUi()
    {
        forecastChoice=menu.AddChoice("Calendrier des saisons",OpenForecast);menu.Choices.MoveChild(forecastChoice,0);forecastChoice.Hide();
        restUi=new NativeConversationOverlay(GetViewportRect().Size);hud.AddChild(restUi);restUi.Hide();
        restUi.AddChoice("2 heures",()=>RestHours(2));restUi.AddChoice("6 heures",()=>RestHours(6));restUi.AddChoice("12 heures",()=>RestHours(12));restUi.AddChoice("Annuler",()=>restUi.Hide());
        forecastUi=new Control{Size=GetViewportRect().Size,ZIndex=90,MouseFilter=Control.MouseFilterEnum.Stop,Visible=false};
        hud.AddChild(forecastUi);forecastUi.Draw+=DrawForecast;
        forecastClose=NativeUi.ExplorationButton("Fermer",new Rect2(0,0,144,48),()=>forecastUi.Hide());forecastUi.AddChild(forecastClose);
    }
    void OpenRest(NoOoluthShelters.Shelter h)
    {
        if(!CanExplore||pendingClimate!=null||regionalPreparing!=null)return;
        // The campfire is a real persistent rest point, not permission to
        // advance weather from an unsafe nearby temporary floor.
        var at=NoOoluthShelters.At(h,terrain);
        if(Foot.DistanceTo(at)>38){if(Go(at))pendingShelter=h;return;}
        StopMovement();arts.CancelContext();
        if(h.Id=="abri-massif-3"&&StationFixed)
        {
            GroveTalk("Abri · "+h.Name,"Une lamelle de cuivre frémit au bord du foyer. Le poste répond.",
                ("Lire les passages",ReadLocalPassages),("Se reposer",()=>{CloseGrove();ShowRest(h);}),("Sortir",CloseGrove));
            return;
        }
        ShowRest(h);
    }
    void CheckShelterApproach()
    {
        if(pendingShelter is not {} h)return;
        if(!CanExplore||pendingClimate!=null||regionalPreparing!=null){pendingShelter=null;return;}
        if(ForestContact(NoOoluthShelters.At(h,terrain))&&Foot.DistanceTo(NoOoluthShelters.At(h,terrain))<=38)
        {pendingShelter=null;OpenRest(h);return;}
        if(path.Count==0)pendingShelter=null;
    }
    void ShowRest(NoOoluthShelters.Shelter h)
    {
        restUi!.Present("Abri · "+h.Name,"Vous pouvez laisser passer du temps dans cet endroit protégé.","",null,true);
        restUi.Show();
    }
    void RestHours(int hours)
    {
        if(restUi?.Visible!=true)return;restUi.Hide();
        if(ShelterNear() is not {} h||Foot.DistanceTo(NoOoluthShelters.At(h,terrain))>38)return;
        var stable=NoOoluthRegionalClimate.States.All(state=>regionalRegistry.Load(state).Can(Foot,Height));
        if(!stable){Go(NoOoluthShelters.At(h,terrain));return;}
        AdvanceSeasonTime(NoOoluthSeasonClock.HourSeconds*hours,true);
        Checkpoint();
        GD.Print($"NOOOLUTH_REST_OK {h.Id} {hours}h day={NativeProfile.NoOoluth.SeasonDay}");
    }
    bool SeasonGuidanceUnlocked=>NativeProfile.NoOoluth.CityLabBriefed;
    void OpenForecast()
    {
        if(!SeasonGuidanceUnlocked)return;
        menu.Hide();forecastUi!.Show();forecastUi.Size=GetViewportRect().Size;
        var (start,scale)=CalendarLayout(forecastUi.Size);
        forecastClose!.Position=start+new Vector2(1210,576)*scale;forecastClose.Scale=Vector2.One*scale;forecastClose.GrabFocus();forecastUi.QueueRedraw();
    }
    static (Vector2 Start,float Scale) CalendarLayout(Vector2 size)
    {
        float scale=Mathf.Min(size.X/1540,size.Y/790);
        return (size*.5f-new Vector2(720,340)*scale,scale);
    }
    Texture2D? calendarFrame;
    readonly Dictionary<NoOoluthWeather.Climate,Texture2D> calendarPaintings=[];
    Texture2D CalendarPainting(NoOoluthWeather.Climate climate)
    {
        if(!calendarPaintings.TryGetValue(climate,out var painting))
            calendarPaintings[climate]=painting=GD.Load<Texture2D>($"res://assets/noooluth-lab/calendar/{ClimateKey(climate)}.webp");
        return painting;
    }
    static string SeasonLabel(NoOoluthWeather.Climate c)=>c switch
    {
        NoOoluthWeather.Climate.Frost=>"Gel",NoOoluthWeather.Climate.Drought=>"Sécheresse",
        NoOoluthWeather.Climate.Storm=>"Orage",NoOoluthWeather.Climate.Darkness=>"Obscurité",
        NoOoluthWeather.Climate.Transition=>"Transition",_=>"Accalmie"
    };
    void DrawForecast()
    {
        if(forecastUi is not {} canvas)return;
        var (start,scale)=CalendarLayout(canvas.Size);
        canvas.DrawRect(new Rect2(Vector2.Zero,canvas.Size),new Color(.025f,.02f,.045f,.28f));
        canvas.DrawSetTransform(start,0,Vector2.One*scale);
        calendarFrame??=GD.Load<Texture2D>("res://assets/noooluth-lab/calendar/frame.webp");
        canvas.DrawTextureRect(calendarFrame,new Rect2(0,0,1440,680),false);
        var font=Veilles.Title;var gold=new Color("e8c98c");var ink=new Color("fff1d2");
        void Caption(string label,float x,float y,float width,int size,Color color)=>canvas.DrawString(font,new Vector2(x,y),label,HorizontalAlignment.Center,width,size,color);
        void Rule(float x1,float y,float x2)=>canvas.DrawLine(new Vector2(x1,y),new Vector2(x2,y),new Color(gold,.60f),1.5f,true);
        void Heading(string label,float x,float y,float w)
        {
            Rule(x+18,y+12,x+w-18);Caption(label,x,y,w,30,ink);
        }
        void Plaque(string label,float x,float y,float w,bool big=false)
        {
            float h=big?46:32;
            var box=new Rect2(x,y,w,h);
            Veilles.Panel(canvas,box,new Color("dec090"),new Color("8b6138"));
            Caption(label,x,y+h*.71f,w,big?32:21,new Color("291c20"));
        }
        Caption("Calendrier des saisons",260,181,920,52,ink);Rule(410,195,1030);
        Heading("Saison actuelle",64,254,300);Heading("Prochaines saisons",394,254,980);
        canvas.DrawLine(new Vector2(385,244),new Vector2(385,594),new Color(gold,.58f),1.6f,true);
        canvas.DrawTextureRect(CalendarPainting(currentClimate),new Rect2(76,282,268,328),false);
        Plaque(SeasonLabel(currentClimate),85,578,250,true);
        var seasons=UpcomingSeasons();
        for(int i=0;i<7;i++)
        {
            float x=396+i*140;
            if(i<6)canvas.DrawLine(new Vector2(x+65,303),new Vector2(x+205,303),new Color(gold,.65f),2,true);
            if(i<seasons.Length)
            {
                var c=seasons[i].Climate;
                canvas.DrawTextureRect(CalendarPainting(c),new Rect2(x+4,312,124,165),false);
                Plaque(SeasonLabel(c),x+9,474,116);
            }
            else Caption("…",x,408,134,42,gold);
            canvas.DrawCircle(new Vector2(x+67,303),17,new Color("241d33"));
            canvas.DrawArc(new Vector2(x+67,303),17,0,Mathf.Tau,40,gold,2,true);
            Caption((i+1).ToString(),x,311,134,23,ink);
        }
        Rule(496,555,1260);
        Caption("Les prévisions deviennent incertaines au-delà de la septième saison.",410,593,780,23,ink);
        canvas.DrawSetTransform(Vector2.Zero,0,Vector2.One);
    }
    void DrawSeasonClock()
    {
        // A small 24-hour dial; the next season uses the same live medallion
        // as the calendar. No forecast spoilers before discovery of the city.
        float elapsed=NativeProfile.NoOoluth.SeasonElapsed;
        if(!SeasonGuidanceUnlocked)return;
        bool forecastKnown=SeasonGuidanceUnlocked;
        var anchor=new Vector2(22,veil.Active?164:112);
        var panel=new Rect2(anchor,new Vector2(forecastKnown?368:185,102));
        NativeUi.DrawPanel(hud,panel,.86f);
        var center=anchor+new Vector2(52,51);var gold=new Color("e8c98c");
        hud.DrawCircle(center,34,new Color("31273a"));
        hud.DrawArc(center,28,-Mathf.Pi/2,Mathf.Pi/2,32,new Color("efbb71"),4,true);
        hud.DrawArc(center,28,Mathf.Pi/2,Mathf.Pi*1.5f,32,new Color("637ea9"),4,true);
        hud.DrawArc(center,34,0,Mathf.Tau,48,gold,1.8f,true);
        for(int i=0;i<24;i+=3){var d=Vector2.FromAngle(i/24f*Mathf.Tau-Mathf.Pi/2);hud.DrawLine(center+d*22,center+d*26,gold,1,true);}
        var hand=Vector2.FromAngle(elapsed/NoOoluthSeasonClock.DaySeconds*Mathf.Tau-Mathf.Pi/2);
        hud.DrawLine(center,center+hand*22,gold,2.7f,true);hud.DrawCircle(center,3,gold);
        hud.DrawString(Veilles.Title,anchor+new Vector2(91,41),NoOoluthSeasonClock.Clock(elapsed),HorizontalAlignment.Left,-1,26,NativeUi.Text);
        hud.DrawString(ThemeDB.FallbackFont,anchor+new Vector2(91,65),NoOoluthSeasonClock.Phase(elapsed),HorizontalAlignment.Left,-1,15,gold);
        if(forecastKnown&&UpcomingSeasons().FirstOrDefault() is {EndHour:>0} next)
        {
            var med=center+new Vector2(178,0);hud.DrawCircle(med,38,new Color("31273a"));
            hud.DrawArc(med,38,0,Mathf.Tau,48,gold,1.5f,true);
            hud.DrawTextureRect(CalendarPainting(next.Climate),new Rect2(med-new Vector2(25,33),new Vector2(50,66)),false);
            hud.DrawString(ThemeDB.FallbackFont,anchor+new Vector2(267,39),"Puis",HorizontalAlignment.Left,-1,14,gold);
            hud.DrawString(Veilles.Title,anchor+new Vector2(267,60),SeasonLabel(next.Climate),HorizontalAlignment.Left,-1,18,NativeUi.Text);
        }
    }
    async void VerifyRestSystems()
    {
        try
        {
            NoOoluthShelters.Verify(regionalRegistry);NoOoluthSeasonClock.Verify();
            var site=NoOoluthShelters.All.First(s=>s.Sector=="canopy-4");
            pose=GroundAt(NoOoluthShelters.At(site,terrain));focus=Foot;Layout(0,0);
            _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E,PhysicalKeycode=Key.E});
            CheckClimate(restUi!.Visible&&!BaseFree,"Repos via la vraie touche E.");
            var before=Foot;
            ((Button)restUi.Choices.GetChild(1)).EmitSignal(Button.SignalName.Pressed);
            CheckClimate(astronomy.Hour==0&&currentClimate==NoOoluthWeather.Climate.Calm&&Foot==before&&!restUi.Visible&&terrain.Can(Foot,Height),"Six heures de repos ne changent pas la saison.");
            CheckClimate(NativeProfile.NoOoluth.Export().AstralHour==0&&NoOoluthProgress.Restore(NativeProfile.NoOoluth.Export()).SeasonElapsed==NoOoluthSeasonClock.HourSeconds*6,"Horloge persistée.");
            var next=astronomy.ForecastSeasons()[0];
            AdvanceSeasonTime(NoOoluthSeasonClock.HalfDaySeconds-NoOoluthSeasonClock.HourSeconds*6,true);
            CheckClimate(NoOoluthSeasonClock.IsNight(NativeProfile.NoOoluth.SeasonElapsed)&&currentClimate==NoOoluthWeather.Climate.Calm,"La nuit ne change pas la géographie.");
            AdvanceSeasonTime(NoOoluthSeasonClock.HalfDaySeconds-1,true);
            CheckClimate(currentClimate==NoOoluthWeather.Climate.Calm&&NativeProfile.NoOoluth.SeasonDay==1,"Saison stable jusqu'à la dernière seconde.");
            AdvanceSeasonTime(1,true);
            CheckClimate(currentClimate==next.Climate&&astronomy.Hour==next.StartHour&&NativeProfile.NoOoluth.SeasonDay==2&&NativeProfile.NoOoluth.SeasonElapsed==0&&terrain.Can(Foot,Height),"Transition calculée après une journée de 75 minutes.");
            CheckClimate(NoOoluthProgress.Equivalent(NativeProfile.NoOoluth.Export(),NoOoluthProgress.Restore(NativeProfile.NoOoluth.Export()).Export()),"Le numéro de jour et l'état survivent à la reprise.");
            var legacy=System.Text.Json.Nodes.JsonNode.Parse(System.Text.Json.JsonSerializer.Serialize(NativeProfile.NoOoluth.Export()))!.AsObject();legacy.Remove("SeasonDay");legacy.Remove("SeasonElapsed");
            var legacySnapshot=System.Text.Json.JsonSerializer.Deserialize<NoOoluthProgress.Snapshot>(legacy.ToJsonString());
            CheckClimate(NoOoluthProgress.Valid(legacySnapshot)&&NoOoluthProgress.Restore(legacySnapshot).SeasonDay==1,"Migration des anciennes sauvegardes sans horloge visible.");
            OpenMenu();CheckClimate(!forecastChoice!.Visible,"Prévisions cachées avant la cité.");menu.Hide();
            NativeProfile.NoOoluth.EnterRegion("city",NoOoluthTerrain.Ground);OpenMenu();CheckClimate(!forecastChoice.Visible&&!SeasonGuidanceUnlocked,"La cité ne débloque pas les prévisions.");menu.Hide();
            OpenForecast();CheckClimate(!forecastUi!.Visible,"Prévisions inaccessibles avant Moteno.");
            NativeProfile.NoOoluth.FinishOpening();NativeProfile.NoOoluth.RememberCityArrival(2);NativeProfile.NoOoluth.RememberHotelNight(true);NativeProfile.NoOoluth.RememberMinaDreamDuel();NativeProfile.NoOoluth.RememberMinaDreamWake();NativeProfile.NoOoluth.RememberCityLabBriefing();OpenMenu();CheckClimate(forecastChoice.Visible&&SeasonGuidanceUnlocked,"Prévisions accessibles après Moteno.");
            forecastChoice.EmitSignal(Button.SignalName.Pressed);
            CheckClimate(forecastUi!.Visible&&!BaseFree,"Consultation de l'estimation des astres.");
            _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.Escape,PhysicalKeycode=Key.Escape});
            CheckClimate(!forecastUi.Visible&&BaseFree,"Retour à l'exploration.");
            var upcoming=astronomy.ForecastSeasons()[0];var previous=NativeProfile.NoOoluth.SeasonDay;
            AdvanceSeasonTime(NoOoluthSeasonClock.DaySeconds,false);
            for(int i=0;i<1200&&regionalPreparing!=null;i++){PollRegionalPrewarm();await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            CheckClimate(regionalPreparing==null&&currentClimate==upcoming.Climate&&NativeProfile.NoOoluth.SeasonDay==previous+1&&Foot==before,"Changement automatique préchauffé à l'aube, sans téléportation.");
            if(OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--noooluth-season-capture=")) is {} capture&&DisplayServer.GetName()!="headless")
            {
                SetProcess(false);string folder=capture.Split('=',2)[1];Directory.CreateDirectory(folder);
                NativeProfile.NoOoluth.FinishOpening();
                if(currentClimate!=NoOoluthWeather.Climate.Calm)ApplyClimate(NoOoluthWeather.Climate.Calm);
                astronomy=new NoOoluthAstronomy();NativeProfile.NoOoluth.RememberAstronomy(0,0);
                foreach(var (label,hour) in new[]{("aube",0f),("jour",6f),("crepuscule",11.5f),("nuit",17f)})
                {
                    NativeProfile.NoOoluth.RememberSeason(1,hour*NoOoluthSeasonClock.HourSeconds);Layout(0,0);
                    for(int i=0;i<5;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    using var image=GetViewport().GetTexture().GetImage();image.SavePng(Path.Combine(folder,label+".png"));
                }
                if(veil.Toggle())
                {
                    Layout(0,0);for(int i=0;i<5;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    using var image=GetViewport().GetTexture().GetImage();image.SavePng(Path.Combine(folder,"nuit-voile.png"));
                    veil.Toggle();
                }
            }
            GD.Print("NOOOLUTH_REST_UI_OK : abri, attente, reprise d'horloge, prévision après Moteno, clavier.");
            GetTree().Quit();
        }
        catch(Exception ex){GD.PushError("Repos et prévisions : "+ex);GetTree().Quit(1);}
    }

}
