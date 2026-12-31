using Godot;

public partial class TempleAnnex
{
    bool IsLibrary=>RoomId=="bibliotheque";
    bool LibraryDialogueOpen=>libraryMode!=LibraryMode.None;
    enum LibraryMode { None, Prompt, Reading, Sketch, Find }
    LibraryMode libraryMode;
    NativeConversationOverlay? libraryDialog;
    Label? libraryMarker;
    Button? libraryArtMarker;
    Button[] libraryRereadMarkers=[];
    TempleAtriumScenery.Piece[] libraryBooks=[];
    Vector2[] libraryStands=[];
    readonly DialogueCursor<string> librarySpeech=new(t=>t,t=>[t]);
    int libraryBook,libraryPending;
    bool libraryFresh;
    NativePrologueInventory LibraryBag=>NativeProfile.Inventory;
    int NextLibraryBook=>Math.Max(1,LibraryBag.LibraryBooksRead+1);

    void BuildLibraryUi()
    {
        if(!IsLibrary)return;
        libraryBooks=Enumerable.Range(1,CampaignQuestGoals.Library.Target).Select(i=>scenery.Pieces.Single(p=>p.Id=="livre-ancien-"+i)).ToArray();
        libraryStands=libraryBooks.Select(p=>Grid.Recover(p.Foot+new Vector2(0,24),link.Entry)).ToArray();
        if(libraryStands.Any(p=>Grid.Path(link.Entry,p).Length==0))throw new InvalidDataException("Livre inaccessible.");
        libraryMarker=new Label{Name="LibraryQuestMarker",Text="! 1",Size=new(36,32),MouseFilter=Control.MouseFilterEnum.Ignore,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        QuestUi.StyleMarker(libraryMarker,22);hud.AddChild(libraryMarker);
        libraryArtMarker=ArtInteractionMarker.Create("thomas",()=>
        {
            int n=NextLibraryBook;
            if(!CanExplore||!AvailableLibraryBook(n))return;
            if(LibraryNear(n)||LibraryArtReady(n))OpenLibraryBook(n);
            else{Go(libraryStands[n-1]);libraryPending=n;}
        });
        hud.AddChild(libraryArtMarker);
        libraryRereadMarkers=Enumerable.Range(1,CampaignQuestGoals.Library.Target)
            .Select(n=>ObservationMarker.Create("Relire le livre "+n,()=>
            {
                if(!CanExplore||n>LibraryBag.LibraryBooksRead)return;
                if(LibraryNear(n))OpenLibraryBook(n);
                else{Go(libraryStands[n-1]);libraryPending=n;}
            })).ToArray();
        foreach(var marker in libraryRereadMarkers)hud.AddChild(marker);
        libraryDialog=new NativeConversationOverlay(GetViewportRect().Size);hud.AddChild(libraryDialog);libraryDialog.Hide();
        libraryDialog.GuiInput+=e=>
        {
            if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left}&&libraryMode==LibraryMode.Reading)
            {AdvanceLibrary();libraryDialog.AcceptEvent();}
        };
    }
    bool AvailableLibraryBook(int number)=>IsLibrary&&number>=1&&number<=CampaignQuestGoals.Library.Target&&(number<=LibraryBag.LibraryBooksRead||number==NextLibraryBook);
    bool LibraryNear(int number)=>scenery.ReachPiece(foot,libraryBooks[number-1],Grid);
    bool LibraryArtReady(int number)=>AvailableLibraryBook(number)&&arts.ContextOwner=="thomas"&&arts.Contains(foot,libraryBooks[number-1].Foot);
    IEnumerable<Vector2> LibraryArtTargets()=>IsLibrary&&NextLibraryBook<=CampaignQuestGoals.Library.Target&&arts.ContextOwner=="thomas"?[libraryBooks[NextLibraryBook-1].Foot]:[];
    void LayoutLibrary()
    {
        if(libraryMarker==null)return;
        var next=NextLibraryBook;
        for(int i=0;i<libraryRereadMarkers.Length;i++)
            ObservationMarker.Place(libraryRereadMarkers[i],world.Transform,libraryBooks[i].Foot,GetViewportRect().Size,
                CanExplore&&!arts.IsOpen&&i<LibraryBag.LibraryBooksRead,true,offset:0);
        libraryMarker.Visible=next<=CampaignQuestGoals.Library.Target&&CanExplore&&!arts.IsOpen;
        if(libraryArtMarker!=null)
        {
            if(next<=CampaignQuestGoals.Library.Target)
                ArtInteractionMarker.Place(libraryArtMarker,"thomas",world.Transform,libraryBooks[next-1].Foot,GetViewportRect().Size,
                    libraryMarker.Visible,LibraryBag.ArtsIntroduced,offset:-5);
            else libraryArtMarker.Hide();
        }
        if(!libraryMarker.Visible)return;
        libraryMarker.Text=(LibraryBag.LibraryBooksRead==0?"!":"")+next;
        var point=world.Transform*libraryBooks[next-1].Foot;
        libraryMarker.Position=point-new Vector2(18,68);
    }
    bool LibraryInput(InputEvent e)
    {
        if(!IsLibrary)return false;
        if(LibraryDialogueOpen)
        {
            if(e is InputEventKey{Pressed:true,Echo:false} k)
            {
                if(k.IsActionPressed(GameControls.Cancel)){if(libraryMode!=LibraryMode.Sketch)CloseLibraryDialogue();return true;}
                if(GameControls.Advance(k)&&libraryMode==LibraryMode.Reading){AdvanceLibrary();return true;}
            }
            return true;
        }
        if(!CanExplore)return false;
        if(e is InputEventKey{Pressed:true,Echo:false} key&&GameControls.Interact(key))
        {
            int target=Enumerable.Range(1,CampaignQuestGoals.Library.Target).Where(AvailableLibraryBook)
                .Where(n=>LibraryNear(n)||LibraryArtReady(n))
                .OrderBy(n=>LibraryArtReady(n)&&n==NextLibraryBook?0:1).ThenBy(n=>foot.DistanceTo(libraryStands[n-1])).FirstOrDefault();
            if(target>0){OpenLibraryBook(target);return true;}
        }
        if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left} mouse)
        {
            var at=world.GetGlobalTransformWithCanvas().AffineInverse()*mouse.Position;
            int target=Enumerable.Range(1,CampaignQuestGoals.Library.Target).Where(AvailableLibraryBook)
                .FirstOrDefault(n=>new Rect2(libraryBooks[n-1].Sprite.Position,libraryBooks[n-1].Size).Grow(28).HasPoint(at));
            if(target>0)
            {
                if(LibraryNear(target)||LibraryArtReady(target))OpenLibraryBook(target);
                else{Go(libraryStands[target-1]);libraryPending=target;}
                return true;
            }
            libraryPending=0;
        }
        return false;
    }
    void TickLibrary()
    {
        if(libraryPending>0&&path.Count==0&&LibraryNear(libraryPending))
        {
            int n=libraryPending;libraryPending=0;OpenLibraryBook(n);
        }
    }
    void OpenLibraryBook(int number)
    {
        if(!CanExplore||!AvailableLibraryBook(number))return;
        path.Clear();libraryPending=0;libraryBook=number;
        bool direct=LibraryArtReady(number);
        arts.CancelContext();if(veil.Active)veil.Toggle();
        if(number==1&&LibraryBag.ObserveLibraryBook())Save();
        if(number<=LibraryBag.LibraryBooksRead){libraryFresh=false;ReadLibraryPages();return;}
        if(direct&&TryTranslateLibrary())return;
        libraryMode=LibraryMode.Prompt;libraryDialog!.Show();ClearLibraryChoices();
        if(!LibraryBag.ArtsIntroduced)
        {
            libraryDialog.AddChoice("Repartir",CloseLibraryDialogue);
            libraryDialog.Present("Livre "+number,"Ce livre est rédigé dans une langue inconnue. Il faudra trouver un moyen de le déchiffrer.","",null,true);
            return;
        }
        libraryDialog.AddChoice("Repartir",CloseLibraryDialogue);
        var analyse=libraryDialog.AddChoice("Analyse · 10 PM",()=>TryTranslateLibrary());
        analyse.Disabled=LibraryBag.ManaFor("thomas")<10||LibraryBag.VitalityFor("thomas")<=0;
        libraryDialog.Present("Livre "+number,"Une écriture ancienne recouvre les pages. Souhaitez-vous utiliser l’Analyse de Satyr ?","",null,true);
    }
    bool TryTranslateLibrary()
    {
        if(!LibraryBag.ReadLibraryBook(libraryBook))return false;
        libraryFresh=true;LibraryBag.AnchorDiscovery(NativePrologueInventory.LibraryQuest,libraryBooks[libraryBook-1].Foot);ExplorationSoundscape.Cue(this,"rune",libraryBooks[libraryBook-1].Foot,-15);
        Save();ReadLibraryPages();return true;
    }
    void ReadLibraryPages()
    {
        libraryMode=LibraryMode.Reading;
        var pages=NativeUi.Paginate(TempleLibraryTexts.Books[libraryBook-1]).ToArray();
        if(libraryBook==2)pages=[..pages,TempleLibraryTexts.Sketch];
        librarySpeech.Start(pages);
        libraryDialog!.Show();RefreshLibraryPage();
    }
    void RefreshLibraryPage()
    {
        ClearLibraryChoices();libraryDialog!.AddChoice(librarySpeech.IsLastPage?
            libraryBook==2?"Examiner l’esquisse":libraryBook==CampaignQuestGoals.Library.Target&&libraryFresh?"Continuer":"Fermer":"Continuer",AdvanceLibrary);
        libraryDialog.Present("Livre "+libraryBook,librarySpeech.Page,"",null,true);
    }
    void AdvanceLibrary()
    {
        if(libraryMode!=LibraryMode.Reading)return;
        var move=librarySpeech.Advance();
        if(move is DialogueCursor<string>.Move.Page or DialogueCursor<string>.Move.Line){RefreshLibraryPage();return;}
        if(move!=DialogueCursor<string>.Move.Completed)return;
        if(libraryBook==2)
        {
            libraryMode=LibraryMode.Sketch;libraryDialog!.Hide();
            EstrimViewer.Open(this,CloseLibraryDialogue);return;
        }
        if(libraryBook==CampaignQuestGoals.Library.Target&&libraryFresh)
        {
            libraryMode=LibraryMode.Find;ClearLibraryChoices();
            libraryDialog!.AddChoice("Fermer",CloseLibraryDialogue);
            libraryDialog.Present("Découverte",TempleLibraryTexts.Find+"\nFeuilles de ciguë obtenues.","",null,true);
            return;
        }
        CloseLibraryDialogue();
    }
    void ClearLibraryChoices()
    {
        if(libraryDialog==null)return;
        foreach(var child in libraryDialog.Choices.GetChildren()){libraryDialog.Choices.RemoveChild(child);child.QueueFree();}
        libraryDialog.Choices.Hide();
    }
    void CloseLibraryDialogue()
    {
        libraryMode=LibraryMode.None;librarySpeech.Clear();libraryPending=0;ClearLibraryChoices();libraryDialog?.Hide();
        GetViewport().GuiGetFocusOwner()?.ReleaseFocus();Layout(0,0);
    }
    // Native proof: exercise the same interaction, mana debit, confirmation,
    // pages and map viewer as the player's E/click actions.
    async void VerifyLibraryFlow()
    {
        try
        {
            void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
            var old=NativeProfile.Inventory;
            NativeProfile.Inventory=new NativePrologueInventory();
            var bag=LibraryBag;
            var args=OS.GetCmdlineUserArgs();int capture=Array.IndexOf(args,"--library-capture");
            string? directory=capture<0?null:args.ElementAtOrDefault(capture+1);
            async Task Capture(string name)
            {
                if(directory==null)return;
                System.IO.Directory.CreateDirectory(directory);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(directory,name+".png"));
            }
            void Press(string title)
            {
                var button=libraryDialog!.Choices.GetChildren().OfType<Button>().Single(b=>b.Text==title);
                Check(!button.Disabled,"Bouton indisponible : "+title);button.EmitSignal(Button.SignalName.Pressed);
            }
            void ApproachBook(int n)
            {
                foot=libraryStands[n-1];Layout(0,0);
                if(!LibraryInput(new InputEventKey{Pressed=true,Keycode=Key.E}))throw new InvalidOperationException("Interaction livre indisponible.");
            }
            Layout(0,0);
            Check(libraryArtMarker is {Visible:true}&&libraryArtMarker.Text.Contains("À déchiffrer")&&!libraryArtMarker.Text.Contains("Érudition"),
                "Indice de livre visible sans révéler le nom de l’Art avant acquisition.");
            ApproachBook(1);Check(libraryMode==LibraryMode.Prompt&&bag.LibraryBooksRead==0&&!bag.ArtsIntroduced,"Quête visible avant les Arts, lecture verrouillée.");
            Press("Repartir");bag.IntroduceArtsFromStory();Layout(0,0);
            Check(libraryArtMarker is {Visible:true}&&libraryArtMarker.Text.Contains("Érudition"),"Le nom de l’Art apparaît après déverrouillage.");
            int mana=bag.ManaFor("thomas");
            // Real quick selector and key press.
            foot=libraryStands[0];Layout(0,0);arts.VerifyKeyboardPalette("thomas");Layout(0,0);
            Check(LibraryArtReady(1),"Analyse dans la zone du livre.");
            ApproachBook(1);Check(libraryMode==LibraryMode.Reading&&bag.LibraryBooksRead==1,"Lecture par palette rapide.");
            await Capture("livre-1");
            while(libraryMode==LibraryMode.Reading)AdvanceLibrary();
            ApproachBook(2);Check(libraryMode==LibraryMode.Prompt,"Deuxième livre seul disponible.");Press("Analyse · 10 PM");
            while(libraryMode==LibraryMode.Reading)AdvanceLibrary();
            Check(libraryMode==LibraryMode.Sketch&&GetNodeOrNull<EstrimViewer>("EstrimViewer")!=null,"Esquisse ouverte à la fin du second livre.");
            await Capture("estrim-en-jeu");
            GetNode<EstrimViewer>("EstrimViewer")._Input(new InputEventKey{Pressed=true,Keycode=Key.Escape});
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            Check(!LibraryDialogueOpen,"Retour libre après esquisse.");
            ApproachBook(3);Press("Analyse · 10 PM");while(libraryMode==LibraryMode.Reading)AdvanceLibrary();
            Check(libraryMode==LibraryMode.Find&&bag.LibraryBooksRead==3&&bag.ManaFor("thomas")==mana-30,"Récompense après troisième livre.");
            await Capture("cigue-obtenue");Press("Fermer");
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            Check(notebook.ExplorationXpVisible&&CanExplore,"Le gain est ancré au joueur et ne bloque pas l’exploration.");
            if(directory!=null){await ToSignal(GetTree().CreateTimer(.75),SceneTreeTimer.SignalName.Timeout);await Capture("xp-en-exploration");}
            notebook.VerifyLibraryJournal();
            foot=libraryStands[0];Layout(0,0);
            var rereads=hud.GetChildren().OfType<ObservationButton>().Where(b=>b.Visible&&b.TooltipText.Contains("livre")).ToArray();
            Check(rereads.Length==3,"Les trois livres lus gardent leurs loupes.");
            var libraryComplete=bag.Export();
            rereads[0].EmitSignal(Button.SignalName.Pressed);
            Check(libraryMode==LibraryMode.Reading&&!libraryFresh,"Relecture libre par la loupe.");
            while(libraryMode==LibraryMode.Reading)AdvanceLibrary();
            Check(NativePrologueInventory.Equivalent(libraryComplete,bag.Export()),"Relecture sans nouveau gain ni débit de mana.");
            NativeProfile.Inventory=old;
            GD.Print("TEMPLE_LIBRARY_NATIVE_OK : trois livres ordonnés, Analyse, esquisse et journal, récompense, animation XP et retour libre.");
            GetTree().Quit();
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
}
