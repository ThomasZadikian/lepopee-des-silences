using Godot;
using Survey=NoOoluthProgress.Survey;

public partial class NoOoluth
{
    internal const string SurveyPlate="res://assets/notebook/arpenteurs.webp";
    internal const string SurveyQuote="Tu as raison, le plateau n’a pas bougé. En revanche, ta forêt vient de se gratter l’oreille.";
    static readonly Vector2 PlateauMark=new(9080,920),GroveMark=new(17090,3925),FossilMark=new(6370,2560);
    static readonly (Survey Mark,Vector2 At,string Verb)[] SurveySites=[
        (Survey.Plateau,PlateauMark,"Comparer les silhouettes du Dos blanc"),
        (Survey.Grove,GroveMark,"Examiner les bois rouges"),
        (Survey.Fossil,FossilMark,"Relever l’empreinte dans la craie")];
    Node2D surveyInk=null!;
    Texture2D? surveyArt;
    bool surveyOpen,showComparison;
    int sight,firstSight=-1;
    bool falseSight;
    bool SurveyAvailable=>SeasonGuidanceUnlocked&&horizon!=null&&BelvedereNear?.Id=="crags-2";
    bool SurveyOutside=>SeasonGuidanceUnlocked&&!LabActive&&!HotelActive&&Foot.Y<5050;
    bool SurveyNear(Vector2 at)=>Height==NoOoluthTerrain.Ground&&Foot.DistanceTo(at)<98&&terrain.Segment(pose,at,out _,2);
    void DrawSurveyHint()
    {
        if(!CanExplore||!SurveyOutside||pendingClimate!=null||basinNoticeTimer>0||ShelterNear()!=null)return;
        foreach(var site in SurveySites)
            if(SurveyNear(site.At))
            {
                NativeUi.DrawBubble(hud,new((hud.Size.X-486)/2,hud.Size.Y-128),486,"E · "+site.Verb);
                return;
            }
    }
    bool ReadSurvey(Vector2? click=null)
    {
        if(!CanExplore||!SurveyOutside||pendingClimate!=null||ShelterNear()!=null)return false;
        if(click is {} point&&BelvedereNear is {Id:"crags-2",Belvedere:{} table} s&&
            point.DistanceTo(s.Origin+table)<94){ToggleContemplation();return true;}
        foreach(var (mark,at,_) in SurveySites)
        {
            if(click is {} hit&&hit.DistanceTo(at)>86||!SurveyNear(at))continue;
            var p=NativeProfile.NoOoluth;
            bool solved=p.ForestExplained;
            string line=mark switch
            {
                Survey.Plateau when currentClimate==NoOoluthWeather.Climate.Transition=>
                    "Dans le limon, toutes les foulées s’arrêtent sur une ligne. Mais les Vélocères sont trop bas pour former cette lisière.",
                Survey.Plateau=>"Sur le piquet, le dos des Vélocères tient sous la première encoche. La lisière des arpenteurs monte à la cinquième.",
                Survey.Grove=>"Une branche tombée ? Regarde à sa base. C’est un bois de Ramure rouge. À plusieurs, leurs têtes dessinent une lisière.",
                _=>"Une veine de craie traverse cette empreinte et la coquille à côté. Il faudrait chercher ces mêmes stries au Bassin suspendu."
            };
            if(p.SurveySite(mark))Checkpoint();
            StopMovement();arts.CancelContext();basinNoticeTimer=0;
            bool reveal=!solved&&p.ForestExplained;
            storyBarrierMessage!.Present(reveal?NativeProfile.DisplayName:mark==Survey.Grove?"Mina":"Satyr",
                NativeUi.Paginate(reveal?SurveyQuote:line).First(),"",null,true);
            storyBarrierMessage.Show();
            return true;
        }
        return false;
    }

    void BuildSurveySites()
    {
        surveyInk=new Node2D{Name="RelevesDesArpenteurs",ZIndex=-3300,Visible=false};
        world.AddChild(surveyInk);surveyInk.Draw+=PaintSurveySites;
    }
    NoOoluthWeather.Climate surveyWeather;
    void RefreshSurveySites()
    {
        if(surveyInk==null)return;
        if(SurveyOutside&&(!surveyInk.Visible||surveyWeather!=currentClimate))
        {
            surveyWeather=currentClimate;surveyInk.QueueRedraw();
        }
        surveyInk.Visible=SurveyOutside;
    }
    void PaintSurveySites()
    {
        var c=surveyInk;
        var chalk=new Color(surveyWeather==NoOoluthWeather.Climate.Darkness?"b8f2d9":"ffe0a2");
        void Stroke(Vector2 a,Vector2 b,Color color,float width)
        {
            c.DrawLine(a,b,new Color("332133cd"),width+4,true);c.DrawLine(a,b,color,width,true);
        }
        var table=terrain.PlayableById["crags-2"];
        var origin=table.Origin+table.Belvedere!.Value;
        c.DrawSetTransform(origin,0,new(1,.57f));
        c.DrawCircle(Vector2.Zero,49,new Color("382a2a"));c.DrawCircle(Vector2.Zero,44,new Color("885935"));
        c.DrawArc(Vector2.Zero,39,0,Mathf.Tau,48,chalk,2,true);
        for(int i=-1;i<=1;i++)
        {
            Vector2 a=new(18*i,9);
            Stroke(a,a+new Vector2(11*i,-30),chalk,2);
            c.DrawCircle(a,5,new Color("362536"));c.DrawCircle(a,3,chalk);
        }
        if(surveyWeather==NoOoluthWeather.Climate.Storm)
            for(int i=1;i<=3;i++)c.DrawLine(new(-76,48+9*i),new(92,30+9*i),new Color("aadaddbb"),3,true);
        c.DrawSetTransform(PlateauMark);
        Stroke(new(0,5),new(-8,-68),new Color("a96d37"),9);
        for(int i=1;i<=5;i++)c.DrawLine(new(-6-i,-i*11),new(4-i,-i*11),chalk,3);
        Stroke(new(0,5),new(42,1),chalk,2);
        c.DrawSetTransform(GroveMark,-.38f);
        var red=new Color("ed8159");
        Stroke(new(-38,10),new(10,-11),red,7);Stroke(new(10,-11),new(46,-8),red,4);
        for(int i=0;i<3;i++)
        {
            Vector2 a=new(-24+18*i,4-7*i);
            Stroke(a,a+new Vector2(4,-17),red,4);Stroke(a+new Vector2(4,-17),a+new Vector2(18,-23),red,2);
        }
        if(surveyWeather==NoOoluthWeather.Climate.Frost)
        {
            // Warm seams in the fossil ice. The wisps stay on the ground layer.
            foreach(int offset in new[]{-128,164})
            {
                c.DrawSetTransform(FossilMark+new Vector2(offset,-48));
                c.DrawPolyline([new(-23,3),new(-2,-4),new(9,1),new(25,-3)],new Color("533e37"),5,true);
                for(int i=1;i<=8;i++)
                    c.DrawCircle(new(4*Mathf.Sin(i*.8f)+i,-8*i),8+i*2,new Color(1,.98f,.85f,.18f-.017f*i));
            }
        }
        c.DrawSetTransform(FossilMark,.2f,new(1,.62f));
        c.DrawCircle(Vector2.Zero,63,new Color("39262199"));
        c.DrawArc(Vector2.Zero,64,.1f,3.8f,32,chalk,4,true);
        if(surveyWeather==NoOoluthWeather.Climate.Drought)
            for(int i=1;i<=4;i++)c.DrawArc(new(0,i*76),49-i*6,.3f,2.7f,21,new Color(chalk,.82f-i*.13f),5,true);
        for(int i=-1;i<=1;i++)
        {
            Vector2 a=new(i*44,-70+Mathf.Abs(i)*12);
            c.DrawCircle(a,19,new Color("392621aa"));c.DrawArc(a,19,-2,.2f,14,chalk,2,true);
        }
        for(int i=0;i<3;i++)c.DrawLine(new(-85,26+i*7),new(123,-27+i*7),new Color(chalk,.75f),2,true);
        for(int i=1;i<=45;i++)
            c.DrawLine(new Vector2(96,-10)+Vector2.FromAngle((i-1)*.34f)*(i-1)*.67f,
                new Vector2(96,-10)+Vector2.FromAngle(i*.34f)*i*.67f,chalk,3,true);
    }

    // Sight coordinates belong to the painted panorama, not to the world map.
    static readonly Vector2[] Sights=[new(.266f,.398f),new(.661f,.283f),new(.477f,.415f)];
    static readonly string[] SightNames=["Éperon de craie","Tours de la capitale","Cime isolée"];
    Vector2 OnPlate(Vector2 uv)=>panorama!.Position+panorama.Size*uv;
    Rect2 SurveyButton(int side)=>new(cinematicUi!.Size.X*.5f+(side==0?-434:12),cinematicUi.Size.Y-80,422,48);
    void Inscribe(Survey mark)
    {
        if(NativeProfile.NoOoluth.SurveySite(mark)&&connected)TryCheckpoint();
    }
    void ToggleSurvey()
    {
        surveyOpen=!surveyOpen;showComparison=false;
        firstSight=-1;sight=0;falseSight=false;
        horizon!.Visible=!surveyOpen;
        cinematicUi!.QueueRedraw();
    }
    bool SurveyInput(InputEvent e)
    {
        var key=e is InputEventKey{Pressed:true,Echo:false} k?k.Keycode:Key.None;
        Vector2? click=e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left} mouse?mouse.Position:null;
        if(key==Key.Tab||click is {} tab&&SurveyButton(0).HasPoint(tab)){ToggleSurvey();return true;}
        if(click is {} exit&&SurveyButton(1).HasPoint(exit)){ToggleContemplation();return true;}
        if(!surveyOpen)return false;
        if(key==Key.Escape){ToggleSurvey();return true;}
        var p=NativeProfile.NoOoluth;
        bool confirm=key is Key.E or Key.Enter or Key.KpEnter;
        if(p.SurveyMarks.HasFlag(Survey.Alignment))
        {
            if(confirm||click is {} at&&SurveyAction.HasPoint(at))
            {
                if(p.ForestExplained&&!showComparison)showComparison=true;
                else if(!p.ForestExplained&&!p.SurveyMarks.HasFlag(Survey.Antlers))Inscribe(Survey.Antlers);
                else ToggleSurvey();
            }
            return true;
        }
        if(key is Key.Left or Key.Right or Key.Up or Key.Down)
        {
            sight=Mathf.PosMod(sight+(key is Key.Right or Key.Down?1:-1),3);falseSight=false;
            return true;
        }
        if(click is {} pos)
        {
            int index=Array.FindIndex(Sights,uv=>OnPlate(uv).DistanceTo(pos)<68);
            if(index<0)index=Enumerable.Range(0,3).FirstOrDefault(i=>SightLabel(i).HasPoint(pos),-1);
            if(index<0)return true;
            sight=index;
        }
        else if(!confirm)return true;
        falseSight=sight==2;
        if(falseSight)return true;
        // A click sights along the line to the other fixed landmark.
        if(click!=null||firstSight>=0&&firstSight!=sight)Inscribe(Survey.Alignment);
        else{firstSight=sight;sight=1-sight;}
        return true;
    }
    Rect2 SightLabel(int i)=>new(OnPlate(Sights[i])+new Vector2(-108,45),new(216,42));
    Rect2 SurveyAction=>new((cinematicUi!.Size.X-496)/2,cinematicUi.Size.Y-151,496,45);
    void DrawSurvey()
    {
        var c=cinematicUi!;var size=c.Size;
        void Line(string text,Rect2 box,int fontSize,Color color,bool title=false)
        {
            var font=title?Veilles.Title:ThemeDB.FallbackFont;
            c.DrawString(font,box.Position+new Vector2(0,(box.Size.Y+font.GetAscent(fontSize)-font.GetDescent(fontSize))*.5f),
                text,HorizontalAlignment.Center,box.Size.X,fontSize,color);
        }
        void Button(Rect2 box,string caption)
        {
            NativeUi.DrawPanel(c,box);Line(caption,box,19,NativeUi.Gold);
        }
        Button(SurveyButton(0),surveyOpen?"Tab · Revoir le panorama":"Tab · Table des arpenteurs");
        Button(SurveyButton(1),surveyOpen?"Reprendre l’exploration":"E / Échap · Reprendre l’exploration");
        if(!surveyOpen)return;
        var p=NativeProfile.NoOoluth;
        bool aligned=p.SurveyMarks.HasFlag(Survey.Alignment),done=p.ForestExplained&&showComparison;
        var gold=NativeUi.Gold;var ivory=NativeUi.Text;
        Rect2 header=new((size.X-930)/2,32,930,105);
        NativeUi.DrawPanel(c,header);
        Line("La ligne qui marchait",new(header.Position,new(930,62)),42,ivory,true);
        Line(done?"Planche des arpenteurs  ·  Crêtes de craie":aligned?"À six heures d’écart, les deux lisières ne coïncident plus.":
            "Choisis deux repères fixes.     ←  →   Parcourir      E   Viser      Clic   Aligner",new(header.Position+new Vector2(0,53),new(930,41)),19,gold);
        if(done)
        {
            var art=surveyArt??=GD.Load<Texture2D>(SurveyPlate);
            float w=Mathf.Min(1020,Mathf.Min(size.X*.82f,(size.Y-392)*2));
            var sheet=new Rect2((size.X-w)/2,148,w,w*.5f);
            NativeUi.DrawPanel(c,sheet.Grow(9));c.DrawTextureRect(art,sheet,false);
            string bearings="Depuis les Vigies     ·     Dos blanc à l’est";
            if(p.SurveyMarks.HasFlag(Survey.Fossil))bearings+="     ·     Fossiles au sud";
            if(p.SurveyMarks.HasFlag(Survey.Grove))bearings+="     ·     Clairière écarlate à l’est-sud-est";
            Rect2 note=new((size.X-1020)/2,size.Y-240,1020,78);
            NativeUi.DrawPanel(c,note);
            Line(SurveyQuote,new(note.Position,new(1020,41)),19,ivory);
            Line(bearings,new(note.Position+new Vector2(0,37),new(1020,36)),17,gold);
            Button(SurveyAction,"E · Revoir le panorama");
            return;
        }
        if(aligned)
        {
            var a=OnPlate(new(.365f,.445f));var b=OnPlate(new(.648f,.413f));
            var delta=new Vector2(0,panorama!.Size.Y*.045f);
            c.DrawColoredPolygon([a,b,b+delta,a+delta],new Color("ffc97355"));
            c.DrawLine(a,b,new Color("ffe6a5"),3,true);
            c.DrawDashedLine(a+delta,b+delta,new Color("fff7db"),3,10,true,true);
        }
        for(int i=0;i<(aligned?2:3);i++)
        {
            var at=OnPlate(Sights[i]);
            bool active=!aligned&&sight==i;
            var color=active?Colors.White:gold;
            c.DrawArc(at,26,0,Mathf.Tau,48,NativeUi.Ink,6,true);
            c.DrawArc(at,26,0,Mathf.Tau,48,color,active?4:2,true);
            if(active)for(int j=0;j<4;j++)
            {
                var dir=Vector2.FromAngle(j*Mathf.Pi*.5f);
                c.DrawLine(at+dir*20,at+dir*37,color,3,true);
            }
            var box=SightLabel(i);NativeUi.DrawPanel(c,box);
            Line((firstSight==i||aligned?"◆  ":"")+SightNames[i],box,18,color);
        }
        bool carved=p.SurveyMarks.HasFlag(Survey.Antlers);
        if(aligned&&carved&&!p.ForestExplained)
        {
            // The scratched detail is legible even when the grove is deserted.
            var art=surveyArt??=GD.Load<Texture2D>(SurveyPlate);
            Rect2 inset=new((size.X-266)/2,size.Y-441,266,197);
            NativeUi.DrawPanel(c,inset.Grow(6));
            c.DrawTextureRectRegion(art,inset,new Rect2(art.GetSize()*new Vector2(.222f,.095f),art.GetSize()*new Vector2(.207f,.306f)));
        }
        string hint=p.ForestExplained?"Au Dos blanc, les Vélocères formaient une ligne bien plus basse. Les bois rouges atteignent le trait du haut.":
            aligned?carved?"Sous la table, un animal gravé porte des branches. Comparons sa taille au piquet du Dos blanc.":
            "« Le plateau a bougé. »   Une autre main a rayé la phrase et gravé quelque chose sous la table.":
            falseSight?"Cette cime manque sur le second relevé. La roche et les tours, elles, sont restées en place.":
            firstSight<0?"Trois ombres sur la table. Un arpenteur a corrigé la même visée cinq fois en une journée.":"Premier repère fixé. Vise le second.";
        var info=new Rect2((size.X-1020)/2,size.Y-230,1020,58);
        NativeUi.DrawPanel(c,info);Line(hint,info,19,ivory);
        if(aligned)Button(SurveyAction,p.ForestExplained?"E · Comparer les deux espèces":carved?"E · Revoir le panorama":"E · Regarder sous la table");
    }
}
