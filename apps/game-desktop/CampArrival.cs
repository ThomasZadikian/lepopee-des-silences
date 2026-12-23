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
    readonly bool reducedTutorialMotion=OS.GetCmdlineUserArgs().Contains("--reduced-motion");
    bool ArrivalDialog=>dialog is "arrival-anselme" or "arrival-objective" or "arrival-notification";
    bool ObjectiveHighlight=>dialog=="arrival-objective";
    bool NotificationHighlight=>dialog=="arrival-notification";
    bool NotificationVisible=>noticeTime>0||NotificationHighlight;
    float TutorialPulse=>reducedTutorialMotion?1:.5f+.5f*Mathf.Sin(elapsed*5.2f);
    string ObjectiveText=>phase==0&&(arrivalStage==ArrivalCompleted||NotificationHighlight)
        ? BasileObjective : Str(data.GetProperty("objectives"),phases[phase]);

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
        if(dialog!="arrival-anselme"||pages[0].Name!="Anselme"||pages[0].Portrait==null||
            TextOfPages()!=NativeProfile.Dialogue(ArrivalGreeting)||phase!=0||arrivalStage!=ArrivalPending||!notebookButton.Disabled)
            throw new Exception("Anselme doit interrompre le Porteur avec son prénom et son portrait, dès l’arrivée.");
        var entry=pos;_Input(new InputEventKey{Keycode=Key.Escape,Pressed=true});
        if(dialog!="arrival-anselme"||pos!=entry||notebook.IsOpen)throw new Exception("Le dialogue d’arrivée ne doit pas être contourné.");
        FinishPage("arrival-anselme");
        if(dialog!="arrival-objective"||!ObjectiveHighlight||NotificationHighlight||TextOfPages()!=ObjectiveLesson||ObjectiveText==BasileObjective)
            throw new Exception("Le premier rappel doit surligner l’objectif existant jusqu’à validation.");
        _Input(new InputEventKey{Keycode=Key.V,Pressed=true});
        if(follow||dialog!="arrival-objective")throw new Exception("Le contrôle de la carte doit rester suspendu.");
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
