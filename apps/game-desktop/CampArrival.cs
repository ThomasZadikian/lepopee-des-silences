using Godot;
using System.Linq;

// The three arrival beats use the ordinary Camp dialogue and the real HUD.
public partial class Camp
{
    const int ArrivalPending=1, ArrivalCompleted=2;
    const string ArrivalGreeting="Tu étais où [[PLAYER]] ? Le maître d’œuvre Basile t’attend depuis ! Ton équipe est déjà prête et t’attend dans le camp.";
    const string ObjectiveLesson="Vos objectifs s’affichent en bas à droite de l’écran. Le journal des quêtes se trouve dans le Carnet.";
    const string NotificationLesson="Lorsqu’un événement se produit, une notification vous prévient une fois le contrôle du personnage rendu.";
    const string BasileObjective="Allez voir le maître d’œuvre Basile";
    const string QuestNotification="Mise à jour du suivi de quête principal";
    int arrivalStage;
    bool arrivalInputLocked;
    float arrivalClock,arrivalSettle,anselmeStride;
    Vector2 arrivalFocus;
    Vector2 anselmeFacing=Vector2.Down;
    Vector2? arrivalAnselmeFoot;
    readonly Queue<Vector2> anselmeRoute=new();
    bool anselmeWalking,arrivalCalled;
    Vector2 AnselmeFoot=>arrivalAnselmeFoot??sites["anselme"].At;
    ColorRect? arrivalVeil;
    const float ArrivalZoom=1.48f, WalkStart=5.25f;
    static readonly Vector2 ArrivalWalkEnd=new(296,800), AnselmeWalkEnd=new(240,824);
    readonly bool reducedTutorialMotion=PlayerPreferences.Current.Reduced;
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
        arrivalInputLocked=true;arrivalClock=arrivalSettle=anselmeStride=0;
        arrivalCalled=anselmeWalking=false;arrivalAnselmeFoot=null;anselmeFacing=Vector2.Down;
        arrivalFocus=pos;follow=false;zoomSince=-1;
        zoom=reducedTutorialMotion?1:ArrivalZoom;
        var path=grid.Path(pos,ArrivalWalkEnd);
        if(path.Length==0)throw new InvalidOperationException("Parcours d’accueil du Camp impraticable.");
        route.Clear();foreach(var pt in path)route.Enqueue(pt);
        var approach=grid.Path(AnselmeFoot,AnselmeWalkEnd);
        if(approach.Length==0)throw new InvalidOperationException("Parcours d’Anselme impraticable.");
        anselmeRoute.Clear();foreach(var pt in approach)anselmeRoute.Enqueue(pt);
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
            float outT=Mathf.SmoothStep(0,1,(arrivalClock-.65f)/2.10f);
            float inT=Mathf.SmoothStep(0,1,(arrivalClock-3.90f)/1.35f);
            zoom=Mathf.Lerp(Mathf.Lerp(ArrivalZoom,1,outT),ArrivalZoom,inT);
            arrivalFocus=pos.Lerp(extent*.5f,outT*(1-inT));
        }
        else if(arrivalClock>=start)
        {
            WalkQueued(dt);
            arrivalFocus=pos;
            // Anselme notices the arriving explorer and walks after him using
            // the same collision-aware grid, with his own existing step poses.
            if(arrivalClock>=start+.65f&&anselmeRoute.Count>0)
            {
                var old=AnselmeFoot;
                arrivalAnselmeFoot=WalkPath(old,anselmeRoute,WalkSpeed*.87f*dt);
                float travelled=old.DistanceTo(AnselmeFoot);anselmeStride+=travelled;
                if(travelled>.01f)anselmeFacing=(AnselmeFoot-old).Normalized();
                anselmeWalking=travelled>.01f&&anselmeRoute.Count>0;
            }
            if(route.Count==0&&anselmeRoute.Count==0)
            {
                arrivalSettle+=dt;
                if(!arrivalCalled&&arrivalSettle>=.20f)
                {
                    arrivalCalled=true;
                    Face(AnselmeFoot-pos);
                    anselmeFacing=(pos-AnselmeFoot).Normalized();
                }
                // A short reaction beat after the head turns, then the
                // original greeting. Never release movement in between.
                if(arrivalSettle>=.70f)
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
        route.Clear();pending=null;Face(AnselmeFoot-pos);anselmeFacing=(pos-AnselmeFoot).Normalized();notice="";noticeTime=0;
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
                Say(QuestNotification,3);NativeProfile.QuestNotices.Inform(QuestNotification);Save(showNotice:false);hud.QueueRedraw();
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
        bool walked=false,presented=false,approached=false,turned=false;
        var guardPost=AnselmeFoot;var npcCells=new HashSet<float>();
        // Real held movement key (polled by _Process), plus direct click and
        // interaction attempts, must never override the scripted trajectories.
        var held=new InputEventKey{Keycode=Key.Right,PhysicalKeycode=Key.Right,Pressed=true};
        Input.ParseInputEvent(held);Input.FlushBufferedEvents();
        try
        {
            if(!Input.IsKeyPressed(Key.Right))throw new Exception("La touche de déplacement n’est pas maintenue pendant le test.");
            for(int i=0;i<260&&arrivalInputLocked;i++)
            {
                _Input(new InputEventKey{Keycode=Key.V,Pressed=true});
                _Input(new InputEventKey{Keycode=Key.E,Pressed=true});
                _Input(new InputEventKey{Keycode=Key.C,Pressed=true});
                _Input(new InputEventKey{Keycode=Key.Escape,Pressed=true});
                _Input(new InputEventMouseButton{ButtonIndex=MouseButton.Left,Pressed=true,Position=new(900,480)});
                _Process(.05);
                if(!grid.Can(pos)||!grid.Can(AnselmeFoot)||follow||notebook.IsOpen||pickups.Values.Any(p=>p.Sprite.Visible))
                    throw new Exception("Déplacement d’arrivée invalide ou trouvaille dévoilée.");
                if(zoom<=1.001f&&pos==spawn)presented=true;
                if(arrivalClock<(reducedTutorialMotion?.65f:WalkStart)&&pos!=spawn)
                    throw new Exception("Le joueur a pu bouger pendant le travelling.");
                if(pos!=spawn){if(!presented)throw new Exception("La marche précède la vue d’ensemble.");walked=true;}
                if(AnselmeFoot!=guardPost)approached=true;
                if(anselmeWalking)npcCells.Add(((AtlasTexture)actors.Single(a=>a.Id=="anselme").Art.Sprite.Texture).Region.Position.X);
                if(arrivalInputLocked&&arrivalCalled&&flip&&pos==ArrivalWalkEnd&&AnselmeFoot==AnselmeWalkEnd)turned=true;
                if(arrivalInputLocked&&dialog!="")throw new Exception("Anselme parle avant la fin de la présentation.");
            }
        }
        finally{Input.ParseInputEvent(new InputEventKey{Keycode=Key.Right,PhysicalKeycode=Key.Right,Pressed=false});Input.FlushBufferedEvents();}
        if(arrivalInputLocked||!walked||!presented||!approached||!turned||npcCells.Count<2||
            pos!=ArrivalWalkEnd||AnselmeFoot!=AnselmeWalkEnd||!notebookButton.Visible||spawn.DistanceTo(pos)<100||
            (!reducedTutorialMotion&&arrivalClock<7))
            throw new Exception("La vue d’ensemble doit précéder les premiers pas puis le dialogue.");
        GD.Print("CAMP_ARRIVAL_CAMERA_OK : vue entière, marche du Porteur et d’Anselme, retournement, contrôle verrouillé.");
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
