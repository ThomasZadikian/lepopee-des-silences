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
    bool RestModal=>restUi?.Visible==true||forecastUi?.Visible==true;
    NoOoluthShelters.Shelter? ShelterNear()=>NoOoluthShelters.All
        .Where(s=>Height==NoOoluthTerrain.Ground&&Foot.DistanceTo(NoOoluthShelters.At(s,terrain))<88&&
            terrain.Segment(pose,NoOoluthShelters.At(s,terrain),out _,3))
        .OrderBy(s=>Foot.DistanceSquaredTo(NoOoluthShelters.At(s,terrain))).FirstOrDefault();
    void BuildRestUi()
    {
        forecastChoice=menu.AddChoice("Prévisions",OpenForecast);menu.Choices.MoveChild(forecastChoice,0);forecastChoice.Hide();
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
        if(Foot.DistanceTo(at)>38){Go(at);return;}
        StopMovement();arts.CancelContext();
        restUi!.Present("Abri · "+h.Name,"Vous pouvez laisser passer du temps dans cet endroit protégé.","",null,true);
        restUi.Show();
    }
    void RestHours(int hours)
    {
        if(restUi?.Visible!=true)return;restUi.Hide();
        if(ShelterNear() is not {} h||Foot.DistanceTo(NoOoluthShelters.At(h,terrain))>38)return;
        var stable=NoOoluthRegionalClimate.States.All(state=>regionalRegistry.Load(state).Can(Foot,Height));
        if(!stable){Go(NoOoluthShelters.At(h,terrain));return;}
        astronomy.Advance(NoOoluthAstronomy.SecondsPerHour*hours);
        NativeProfile.NoOoluth.RememberAstronomy(astronomy.Hour,astronomy.Seconds);
        if(astronomy.Current!=currentClimate)ApplyClimate(astronomy.Current);
        Checkpoint();
        GD.Print($"NOOOLUTH_REST_OK {h.Id} {hours}h day={astronomy.Hour/24+1}");
    }
    void OpenForecast()
    {
        if(!NativeProfile.NoOoluth.DiscoveredRegions.Contains("city"))return;
        menu.Hide();forecastUi!.Show();forecastUi.Size=GetViewportRect().Size;
        Vector2 start=forecastUi.Size*.5f-new Vector2(550,340);
        forecastClose!.Position=start+new Vector2(1100-180,680-65);forecastClose.GrabFocus();forecastUi.QueueRedraw();
    }
    void DrawForecast()
    {
        if(forecastUi is not {} canvas)return;
        Vector2 start=canvas.Size*.5f-new Vector2(550,340);
        NativeUi.DrawPanel(canvas,new Rect2(start,new Vector2(1100,680)),.96f);
        var font=ThemeDB.FallbackFont;
        canvas.DrawString(Veilles.Title,start+new Vector2(48,64),"Les trois astres · Prévisions",HorizontalAlignment.Left,-1,38,NativeUi.Gold);
        canvas.DrawString(font,start+new Vector2(50,103),$"Jour {astronomy.Hour/24+1} · {astronomy.Hour%24:D2} h    |    Estimation des sept prochains jours",HorizontalAlignment.Left,-1,22,NativeUi.Text);
        var period=astronomy.Forecast();float barWidth=840;float x0=180;
        Color Tone(NoOoluthWeather.Climate c)=>c switch
        {NoOoluthWeather.Climate.Frost=>new(.43f,.68f,.84f),NoOoluthWeather.Climate.Drought=>new(.80f,.48f,.19f),NoOoluthWeather.Climate.Storm=>new(.36f,.42f,.57f),
        NoOoluthWeather.Climate.Darkness=>new(.22f,.28f,.42f),NoOoluthWeather.Climate.Transition=>new(.64f,.48f,.60f),_=>new(.48f,.65f,.43f)};
        string Label(NoOoluthWeather.Climate c)=>c switch
        {NoOoluthWeather.Climate.Frost=>"Gel",NoOoluthWeather.Climate.Drought=>"Sécheresse",NoOoluthWeather.Climate.Storm=>"Crue / orage",NoOoluthWeather.Climate.Darkness=>"Obscurité",NoOoluthWeather.Climate.Transition=>"Transition",_=>"Accalmie"};
        for(int tick=0;tick<=24;tick+=6)
            canvas.DrawString(font,start+new Vector2(x0+barWidth*tick/24-9,143),tick+"h",HorizontalAlignment.Left,-1,15,NativeUi.Gold);
        for(int d=0;d<7;d++)
        {
            float y=158+d*56;int first=astronomy.Hour+d*24;
            canvas.DrawString(font,start+new Vector2(48,y+26),d==0?"Aujourd’hui":"J + "+d,HorizontalAlignment.Left,-1,20,NativeUi.Text);
            foreach(var segment in period)
            {
                int a=Math.Max(first,segment.StartHour),b=Math.Min(first+24,segment.EndHour);
                if(b<=a)continue;
                var box=new Rect2(start+new Vector2(x0+barWidth*(a-first)/24,y),new Vector2(barWidth*(b-a)/24-2,34));
                canvas.DrawRect(box,Tone(segment.Climate));if(box.Size.X>90)canvas.DrawString(font,box.Position+new Vector2(7,22),Label(segment.Climate),HorizontalAlignment.Left,box.Size.X-12,14,NativeUi.Text);
            }
        }
        int i=0;
        foreach(var state in Enum.GetValues<NoOoluthWeather.Climate>())
        {
            Vector2 at=start+new Vector2(48+(i%3)*315,565+(i/3)*32);canvas.DrawRect(new Rect2(at,new Vector2(19,15)),Tone(state));
            canvas.DrawString(font,at+new Vector2(27,14),Label(state),HorizontalAlignment.Left,-1,18,NativeUi.Text);i++;
        }
        canvas.DrawString(font,start+new Vector2(50,651),"Au-delà de sept jours, les incertitudes s’accumulent.",HorizontalAlignment.Left,-1,17,NativeUi.Gold);
    }
    void VerifyRestSystems()
    {
        try
        {
            NoOoluthShelters.Verify(regionalRegistry);
            var site=NoOoluthShelters.All.First(s=>s.Sector=="canopy-4");
            pose=GroundAt(NoOoluthShelters.At(site,terrain));focus=Foot;Layout(0,0);
            _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.E,PhysicalKeycode=Key.E});
            CheckClimate(restUi!.Visible&&!BaseFree,"Repos via la vraie touche E.");
            var before=Foot;
            ((Button)restUi.Choices.GetChild(1)).EmitSignal(Button.SignalName.Pressed);
            CheckClimate(astronomy.Hour==6&&Foot==before&&!restUi.Visible&&terrain.Can(Foot,Height),"Six heures de repos sans téléportation.");
            CheckClimate(NativeProfile.NoOoluth.Export().AstralHour==6&&NoOoluthProgress.Restore(NativeProfile.NoOoluth.Export()).AstralHour==6,"Horloge persistée.");
            OpenMenu();CheckClimate(!forecastChoice!.Visible,"Prévisions cachées avant la cité.");menu.Hide();
            NativeProfile.NoOoluth.EnterRegion("city",NoOoluthTerrain.Ground);OpenMenu();CheckClimate(forecastChoice.Visible,"Prévisions accessibles après découverte de la cité.");
            forecastChoice.EmitSignal(Button.SignalName.Pressed);
            CheckClimate(forecastUi!.Visible&&!BaseFree,"Consultation de l'estimation des astres.");
            _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.Escape,PhysicalKeycode=Key.Escape});
            CheckClimate(!forecastUi.Visible&&BaseFree,"Retour à l'exploration.");
            GD.Print("NOOOLUTH_REST_UI_OK : abri, attente, reprise d'horloge, prévision après cité, clavier.");
            GetTree().Quit();
        }
        catch(Exception ex){GD.PushError("Repos et prévisions : "+ex);GetTree().Quit(1);}
    }

}
