using Godot;
using System.Linq;

// The three arrival beats use the ordinary Camp dialogue and the real HUD.
public partial class Camp
{
    const int ArrivalPending=1, ArrivalCompleted=2;
    const string ArrivalGreeting="Tu étais où [[PLAYER]] ? Le maître d’œuvre Basile t’attend depuis ! Ton équipe est déjà prête et t’attend dans le camp.";
    const string ObjectiveLesson="Vous pouvez suivre vos objectifs en regardant en bas à droite de l’écran.";
    const string NotificationLesson="Lorsqu’un événement se produit, une notification apparaît et vous prévient.";
    const string BasileObjective="Allez voir le maître d’œuvre Basile";
    const string QuestNotification="Mise à jour du suivi de quête principal";
    int arrivalStage;
    bool arrivalInputLocked;
    float arrivalClock,arrivalSettle;
    Vector2 arrivalFocus;
    ColorRect? arrivalVeil;
    const float ArrivalZoom=1.48f, WalkStart=3.65f;
    static readonly Vector2 ArrivalWalkEnd=new(240,824);
    readonly bool reducedTutorialMotion=OS.GetCmdlineUserArgs().Contains("--reduced-motion");
    bool ArrivalDialog=>dialog is "arrival-anselme" or "arrival-objective" or "arrival-notification";
    bool ObjectiveHighlight=>dialog=="arrival-objective";
    bool NotificationHighlight=>dialog=="arrival-notification";
    bool NotificationVisible=>noticeTime>0||NotificationHighlight;
    float TutorialPulse=>reducedTutorialMotion?1:.5f+.5f*Mathf.Sin(elapsed*5.2f);
    string ObjectiveText=>phase==0&&(arrivalStage==ArrivalCompleted||NotificationHighlight)
        ? BasileObjective : Str(data.GetProperty("objectives"),phases[phase]);

    // A brief camera move over the live map, followed by the normal walking
    // cycle and the existing greeting. No separate scene or recorded film.
    void PresentArrival(CanvasLayer ui)
    {
        arrivalInputLocked=true;arrivalClock=arrivalSettle=0;
        arrivalFocus=pos;follow=false;zoomSince=-1;
        zoom=reducedTutorialMotion?1:ArrivalZoom;
        var path=grid.Path(pos,ArrivalWalkEnd);
        if(path.Length==0)throw new InvalidOperationException("Parcours d’accueil du Camp impraticable.");
        route.Clear();foreach(var pt in path)route.Enqueue(pt);
        pending=null;notebookButton.Disabled=true;notebookButton.Hide();
        arrivalVeil=new ColorRect{Color=Colors.Black,Size=extent,MouseFilter=Control.MouseFilterEnum.Ignore};
        ui.AddChild(arrivalVeil);
        if(demo)GD.Print($"Film {Engine.GetProcessFrames()} Camp overview");
    }

    void TickArrivalPresentation(float dt)
    {
        arrivalClock+=dt;
        float start=reducedTutorialMotion?.65f:WalkStart;
        if(!reducedTutorialMotion&&arrivalClock<start)
        {
            // From the western gate, pull back to reveal the entire painting;
            // hold the vista, then smoothly return to the Porteur.
            float outT=Mathf.SmoothStep(0,1,(arrivalClock-.65f)/1.50f);
            float inT=Mathf.SmoothStep(0,1,(arrivalClock-2.85f)/.80f);
            zoom=Mathf.Lerp(Mathf.Lerp(ArrivalZoom,1,outT),ArrivalZoom,inT);
            arrivalFocus=pos.Lerp(extent*.5f,outT*(1-inT));
        }
        else if(arrivalClock>=start)
        {
            WalkQueued(dt);
            arrivalFocus=pos;
            if(route.Count==0)
            {
                arrivalSettle+=dt;
                if(arrivalSettle>=.30f)
                {
                    arrivalInputLocked=false;
                    notebookButton.Show();
                    BeginArrival();
                }
            }
        }
        if(arrivalVeil!=null)
        {
            arrivalVeil.Modulate=new Color(1,1,1,1-Mathf.SmoothStep(0,.65f,arrivalClock));
            if(arrivalClock>=.65f){arrivalVeil.QueueFree();arrivalVeil=null;}
        }
    }

    void BeginArrival()
    {
        if(demo)GD.Print($"Film {Engine.GetProcessFrames()} Camp");
        route.Clear();pending=null;row=2;flip=true;notice="";noticeTime=0;
        var portrait=data.GetProperty("residents").EnumerateArray().Where(a=>Str(a,"id")=="anselme")
            .Select(a=>Str(a,"portrait")).Single();
        StartArrivalPage("arrival-anselme",sites["anselme"].Name,ArrivalGreeting,portrait);
    }

    void StartArrivalPage(string stage,string speaker,string text,string? portrait=null)
    {
        pages.Clear();Add(speaker,text,portrait);page=0;pageTime=0;dialog=stage;notebookButton.Disabled=true;
        hud.QueueRedraw();
    }

    void AdvanceArrival()
    {
        switch(dialog)
        {
            case "arrival-anselme":
                // Resume the player's default full-map view for the HUD lesson.
                if(zoom>1){zoomFrom=zoom;zoomSince=elapsed;}
                StartArrivalPage("arrival-objective","Objectif principal",ObjectiveLesson);
                break;
            case "arrival-objective":
                Say(QuestNotification,3);
                StartArrivalPage("arrival-notification","Notifications",NotificationLesson);
                break;
            case "arrival-notification":
                arrivalStage=ArrivalCompleted;dialog="";pages.Clear();notebookButton.Disabled=false;
                Say(QuestNotification,3);Save(showNotice:false);hud.QueueRedraw();
                break;
        }
    }

    void VerifyArrivalTutorial()
    {
        string TextOfPages()=>string.Join(" ",pages.Select(p=>p.Text.Replace('\n',' ')));
        void FinishPage(string expected)
        {
            int safety=0;
            while(dialog==expected&&safety++<10)
            {pageTime=0;Advance();if(dialog!=expected)throw new Exception("Le texte doit être révélé avant validation.");Advance();}
            if(dialog==expected)throw new Exception("Le tutoriel ne peut pas progresser.");
        }
        var spawn=pos;
        if(!arrivalInputLocked||dialog!=""||!notebookButton.Disabled||notebookButton.Visible)
            throw new Exception("Le Camp doit être présenté avant l’interpellation d’Anselme.");
        bool walked=false,presented=false;
        for(int i=0;i<180&&arrivalInputLocked;i++)
        {
            _Input(new InputEventKey{Keycode=Key.V,Pressed=true});
            _Input(new InputEventKey{Keycode=Key.E,Pressed=true});
            _Input(new InputEventKey{Keycode=Key.Escape,Pressed=true});
            _Process(.05);
            if(!grid.Can(pos)||follow||notebook.IsOpen||pickups.Values.Any(p=>p.Sprite.Visible))
                throw new Exception("Déplacement d’arrivée invalide ou trouvaille dévoilée.");
            if(zoom<=1.001f&&pos==spawn)presented=true;
            if(pos!=spawn){if(!presented)throw new Exception("La marche précède la vue d’ensemble.");walked=true;}
            if(arrivalInputLocked&&dialog!="")throw new Exception("Anselme parle avant la fin de la présentation.");
        }
        if(arrivalInputLocked||!walked||!presented||pos!=ArrivalWalkEnd||!notebookButton.Visible)
            throw new Exception("La vue d’ensemble doit précéder les premiers pas puis le dialogue.");
        GD.Print("CAMP_ARRIVAL_CAMERA_OK");
        if(dialog!="arrival-anselme"||pages[0].Name!="Anselme"||pages[0].Portrait==null||
            TextOfPages()!=NativeProfile.Dialogue(ArrivalGreeting)||phase!=0||arrivalStage!=ArrivalPending||!notebookButton.Disabled)
            throw new Exception("Anselme doit interrompre le Porteur avec son prénom et son portrait, dès l’arrivée.");
        var entry=pos;_Input(new InputEventKey{Keycode=Key.Escape,Pressed=true});
        if(dialog!="arrival-anselme"||pos!=entry||notebook.IsOpen)throw new Exception("Le dialogue d’arrivée ne doit pas être contourné.");
        FinishPage("arrival-anselme");
        if(dialog!="arrival-objective"||!ObjectiveHighlight||NotificationHighlight||TextOfPages()!=ObjectiveLesson||ObjectiveText==BasileObjective)
            throw new Exception("Le premier rappel doit surligner l’objectif existant jusqu’à validation.");
        _Input(new InputEventKey{Keycode=Key.V,Pressed=true});
        for(int i=0;i<10;i++)_Process(.05);
        if(zoom!=1||follow||dialog!="arrival-objective")throw new Exception("Le contrôle de la carte doit rester suspendu.");
        FinishPage("arrival-objective");
        if(dialog!="arrival-notification"||ObjectiveHighlight||!NotificationHighlight||notice!=QuestNotification||
            ObjectiveText!=BasileObjective||TextOfPages()!=NotificationLesson)
            throw new Exception("La notification doit annoncer la mise à jour et l’objectif réel doit changer.");
        noticeTime=-99;
        if(!NotificationVisible||!NotificationHighlight)throw new Exception("Le surlignage ne doit pas expirer pendant la leçon.");
        FinishPage("arrival-notification");
        if(dialog!=""||ObjectiveHighlight||NotificationHighlight||arrivalStage!=ArrivalCompleted||ObjectiveText!=BasileObjective||phase!=0||pos!=entry||notebookButton.Disabled)
            throw new Exception("La dernière validation doit libérer le joueur sans recruter les compagnons ni lui parler à la place de Basile.");
        // A pending checkpoint restarts the introduction; a completed checkpoint restores the objective without repetition.
        var bag=NativeProfile.Inventory.Export();
        Restore(entry.X,entry.Y,0,false,NativeProfile.Name,ArrivalPending,bag);
        if(dialog!="arrival-anselme")throw new Exception("La reprise d’une introduction interrompue est absente.");
        FinishPage("arrival-anselme");FinishPage("arrival-objective");FinishPage("arrival-notification");
        Restore(entry.X,entry.Y,0,false,NativeProfile.Name,ArrivalCompleted,bag);
        if(dialog!=""||ObjectiveText!=BasileObjective)throw new Exception("La reprise d’une introduction terminée doit conserver le suivi.");
        GD.Print("CAMP_ARRIVAL_TUTORIAL_OK : Anselme, objectifs, notification, validations, reprise et objectif Basile.");
    }
}
