using Godot;

public partial class TempleGrotto
{
    readonly Queue<Vector2>[] aftermathTrails=Enumerable.Range(0,4).Select(_=>new Queue<Vector2>()).ToArray();
    readonly float[] aftermathSteps=new float[4];
    readonly bool[] aftermathMoving=new bool[4];
    readonly Vector2[] aftermathRetreat=new Vector2[4];
    readonly Vector2[] aftermathCircle=new Vector2[4];
    Vector2 aftermathEye,aftermathEyeStart,aftermathOrbitStart;
    float aftermathEyeOpacity;
    int aftermathLine;
    bool aftermathFilm=>OS.GetCmdlineUserArgs().Contains("--grotte-aftermath-film");
    (int Actor,string Text)[] AftermathLines =>
    [
        (0,"Qu’est-ce que c’était, au juste ? L’un de vous reconnaît-il cette entité ?"),
        (1,"Il existe une vieille légende qui se transmet parmi les prêtresses de mon temple. Elle parle d’une ancienne croyance dont le symbole était un œil."),
        (1,"On disait qu’apercevoir cet œil était le signe d’un malheur, voire d’un cataclysme imminent."),
        (1,"Pourtant, les vieux parchemins de mon temple recueillent de nombreux témoignages de personnes qui affirmaient l’avoir vu. Rien ne s’était produit par la suite."),
        (1,"Et de toute manière... cet œil ne ressemble à rien de ce qui existe."),
        (3,"Moi non plus, je n’ai jamais rien vu de pareil. Mais ça me rappelle un livre que tu m’avais donné, Satyr. Il y était question d’un regard capable de transpercer les âmes."),
        (2,"Mina, ce livre n’est qu’un roman écrit pour effrayer les enfants qui s’amusent à espionner les adultes. Comme tu le faisais lorsque nos parents discutaient.")
    ];
    string NameForActor(int index)=>index switch
    {
        0=>connected?NativeProfile.DisplayName:"Porteur",1=>"Hizumi Mastore",2=>"Satyr Omoncul",_=>"Mina Omoncul"
    };
    Vector2 AftermathCenter()=>actorFeet.Aggregate(Vector2.Zero,(a,b)=>a+b)/4;

    void StartAftermath()
    {
        if(!inventory.Grotto.AftermathPending||StoryBusy)return;
        StopArts();dialog.Hide();ClearChoices();little.Hide();large.Hide();fade.Hide();
        scenery.SetRed(1);scenery.SetGas(0);scenery.SetDoorOpen(0);
        Vector2[] start=[new(1280,770),new(1230,742),new(1240,798),new(1340,745)];
        Vector2[] retreat=[new(1220,826),new(1150,838),new(1070,864),new(1280,808)];
        Vector2[] circle=[new(1190,797),new(1140,775),new(1090,821),new(1220,838)];
        for(int i=0;i<4;i++)
        {
            actorFeet[i]=NearestWalkable(start[i],actorFeet.Take(i).ToArray());
            aftermathRetreat[i]=NearestWalkable(retreat[i],aftermathRetreat.Take(i).ToArray());
            aftermathCircle[i]=NearestWalkable(circle[i],aftermathCircle.Take(i).ToArray());
            if(scenery.Grid.Path(actorFeet[i],aftermathRetreat[i]).Length==0||
               scenery.Grid.Path(aftermathRetreat[i],aftermathCircle[i]).Length==0)
                throw new InvalidDataException("La fuite et le regroupement doivent suivre des cases praticables.");
            actors[i].Show();aftermathTrails[i].Clear();aftermathSteps[i]=0;aftermathMoving[i]=false;
        }
        foot=actorFeet[0];
        aftermathEye=aftermathEyeStart=new(1010,675);aftermathEyeOpacity=1;
        eye.Show();LookAtCreature(aftermathEye);
        aftermathLine=0;PhaseTo(StoryPhase.AftermathObserve);
    }

    void RouteAftermath(Vector2[] destinations)
    {
        for(int i=0;i<4;i++)
        {
            aftermathTrails[i].Clear();
            foreach(var p in scenery.Grid.Path(actorFeet[i],destinations[i]))aftermathTrails[i].Enqueue(p);
        }
    }
    bool MoveAftermathParty(float dt,float speed,bool faceEye)
    {
        for(int i=0;i<4;i++)
        {
            var start=actorFeet[i];float remaining=speed*dt;
            while(remaining>0&&aftermathTrails[i].TryPeek(out var candidate))
            {
                var old=actorFeet[i];float distance=old.DistanceTo(candidate);
                Vector2 next=old.MoveToward(candidate,remaining);
                if(!scenery.Grid.Can(next)||scenery.IsWater(next))throw new InvalidDataException("Un personnage quitte le sol durant la scène.");
                actorFeet[i]=next;remaining-=Math.Min(distance,remaining);
                if(next.DistanceTo(candidate)<.01f)aftermathTrails[i].Dequeue();
            }
            var motion=actorFeet[i]-start;aftermathSteps[i]+=motion.Length();aftermathMoving[i]=motion.LengthSquared()>.005f;
            ActorFace(i,faceEye?aftermathEye-actorFeet[i]:motion);
        }
        foot=actorFeet[0];
        return aftermathTrails.All(t=>t.Count==0);
    }
    void FaceOneAnother()
    {
        var center=AftermathCenter();
        for(int i=0;i<4;i++){aftermathMoving[i]=false;ActorFace(i,center-actorFeet[i]);}
    }
    void ShowAftermathLine()
    {
        var line=AftermathLines[aftermathLine];
        FaceOneAnother();SetText(NameForActor(line.Actor),line.Text);
        for(int i=0;i<4;i++)if(i!=line.Actor)ActorFace(i,actorFeet[line.Actor]-actorFeet[i]);
    }
    void AdvanceAftermathDialogue()
    {
        if(phase==StoryPhase.AftermathContinue)
        {dialog.Hide();fade.Show();PhaseTo(StoryPhase.AftermathReturn);return;}
        if(++aftermathLine<AftermathLines.Length){ShowAftermathLine();return;}
        dialog.Hide();
        // Mina turns away, the others allow a breath before the opening.
        ActorFace(3,new Vector2(1,1));PhaseTo(StoryPhase.AftermathPout);
    }

    void TickAftermath(float dt)
    {
        switch(phase)
        {
            case StoryPhase.AftermathObserve:
                scenery.SetGas(Mathf.SmoothStep(0,.92f,phaseTime/1.5f));
                if(phaseTime>=1.8f)
                {RouteAftermath(aftermathRetreat);PhaseTo(StoryPhase.AftermathRetreat);}
                break;
            case StoryPhase.AftermathRetreat:
            {
                bool atWall=MoveAftermathParty(dt,65,true);
                var center=AftermathCenter();
                // Stop just in front of the party before circling. The eye is
                // suspended above the floor; there is no second combat.
                var goal=center-new Vector2(71,38);
                aftermathEye=aftermathEye.MoveToward(goal,88*dt);
                LookAtCreature(aftermathEye);
                if(atWall&&aftermathEye.DistanceTo(goal)<2&&phaseTime>=2.4f)
                {aftermathOrbitStart=aftermathEye;PhaseTo(StoryPhase.AftermathOrbit);}
                break;
            }
            case StoryPhase.AftermathOrbit:
            {
                float p=Mathf.Clamp(phaseTime/3.5f,0,1);
                var center=AftermathCenter();
                float theta=-2.68f+p*Mathf.Tau;
                var circle=center+new Vector2(Mathf.Cos(theta)*97,Mathf.Sin(theta)*48);
                aftermathEye=aftermathOrbitStart.Lerp(circle,Mathf.SmoothStep(0,1,p/.14f));
                LookAtCreature(aftermathEye);
                if(p>=1)PhaseTo(StoryPhase.AftermathVanish);
                break;
            }
            case StoryPhase.AftermathVanish:
                // A single abrupt extinction, not a lingering slow dissolve.
                aftermathEyeOpacity=1-Mathf.SmoothStep(0,1,phaseTime/.19f);
                if(phaseTime>=.19f)eye.Hide();
                scenery.SetGas(Mathf.Lerp(.92f,.36f,Mathf.SmoothStep(0,1,phaseTime/1.3f)));
                if(phaseTime>=1.2f){RouteAftermath(aftermathCircle);PhaseTo(StoryPhase.AftermathGather);}
                break;
            case StoryPhase.AftermathGather:
                if(MoveAftermathParty(dt,82,false)&&phaseTime>=1.25f)
                {PhaseTo(StoryPhase.AftermathDialogue);aftermathLine=0;ShowAftermathLine();}
                break;
            case StoryPhase.AftermathDialogue:case StoryPhase.AftermathContinue:
                RefreshText();
                if(aftermathFilm&&dialog.Visible&&pages.Length>0&&NativeUi.VisibleCharacters(pages[pageIndex],letterTime)>=pages[pageIndex].Length
                    &&letterTime>=pages[pageIndex].Length/(float)NativeUi.CharacterRate+1.15f)
                    AdvanceText();
                break;
            case StoryPhase.AftermathPout:
                if(phaseTime>=1.2f)
                {for(int i=0;i<4;i++)ActorFace(i,scenery.DoorApproach-actorFeet[i]);PhaseTo(StoryPhase.AftermathDoor);}
                break;
            case StoryPhase.AftermathDoor:
                scenery.SetDoorOpen(Mathf.SmoothStep(.35f,1.42f,phaseTime));
                if(phaseTime>=2.2f)
                {
                    scenery.SetDoorOpen(1);PhaseTo(StoryPhase.AftermathContinue);
                    SetText(NameForActor(0),"La porte... Elle vient de s’ouvrir. Continuons l’expédition.");
                }
                break;
            case StoryPhase.AftermathReturn:
                fade.Modulate=new Color(1,1,1,Mathf.Sin(Mathf.Clamp(phaseTime/.65f,0,1)*Mathf.Pi)*.96f);
                if(phaseTime>=.33f)for(int i=1;i<4;i++)actors[i].Hide();
                if(phaseTime>=.65f)FinishAftermath();
                break;
        }
    }

    void FinishAftermath()
    {
        if(!inventory.Grotto.FinishAftermath())throw new InvalidOperationException("La scène de victoire ne peut être achevée qu’une fois.");
        eye.Hide();fade.Hide();dialog.Hide();scenery.SetGas(.36f);scenery.SetDoorOpen(1);
        for(int i=1;i<4;i++)actors[i].Hide();
        foot=actorFeet[0];row=actorRows[0];flip=actorFlips[0];PhaseTo(StoryPhase.None);
        if(connected&&!TryCheckpoint())checkFailed=true;
        Layout(0,0);
    }
    void LayoutAftermathActors()
    {
        for(int i=0;i<4;i++)
        {
            float lift=phase==StoryPhase.AftermathDoor&&phaseTime>.35f&&phaseTime<.85f&&!reduced
                ?Mathf.Sin((phaseTime-.35f)/.5f*Mathf.Pi)*7:0;
            ExplorationCharsets.Place(actors[i],actorFeet[i],Cell,actorRows[i],
                ExplorationCharsets.Frame(aftermathSteps[i],aftermathMoving[i]),actorFlips[i],lift);
            actors[i].ZIndex=TempleAtriumScenery.Depth(actorFeet[i].Y)+1;
        }
    }
    void LayoutAftermathEye()
    {
        float hover=reduced?0:Mathf.Sin(clock*3.1f)*5;
        PlaceCreature(eye,aftermathEye,BattleCharsets.Cell((int)(clock*5)%4),new(96,132),.82f,false,24+hover);
        eye.ZIndex=TempleAtriumScenery.Depth(aftermathEye.Y)+3;
        eye.Modulate=new Color(1,1,1,aftermathEyeOpacity);
    }
    void DrawAftermathEffects()
    {
        if(phase==StoryPhase.AftermathVanish&&!reduced&&phaseTime<.7f)
        {
            for(int i=0;i<15;i++)
            {
                float theta=i*2.399f;
                var pos=aftermathEye-new Vector2(0,61)+new Vector2(Mathf.Cos(theta),Mathf.Sin(theta))*(6+phaseTime*65);
                fx.DrawCircle(pos,1.2f+(i%3)*.65f,new Color(.72f,.42f,.66f,(1-phaseTime/.7f)*.55f));
            }
        }
        if(phase==StoryPhase.AftermathDoor&&!reduced&&phaseTime>.35f&&phaseTime<1.6f)
        {
            float age=phaseTime-.35f;
            for(int i=0;i<18;i++)
            {
                var p=scenery.DoorApproach+new Vector2(Mathf.Sin(i*2.39f)*(12+age*32),-28-i%5*11-age*36);
                fx.DrawCircle(p,1.2f,new Color(.85f,.55f,.42f,.36f*(1-age/1.25f)));
            }
        }
    }

    void VerifyAftermathProof()
    {
        if(!inventory.Grotto.AftermathPending||phase!=StoryPhase.AftermathObserve||!eye.Visible||!scenery.DoorClosed)
            throw new Exception("Après victoire : œil, porte encore fermée et contrôle verrouillé.");
        var state=inventory.Export();var restored=NativePrologueInventory.Restore(state);
        if(!restored.Grotto.AftermathPending||restored.Grotto.DoorUnlocked)
            throw new Exception("Une reprise après le combat doit rejouer la scène, sans rejouer le combat.");
        var forbidden=state with{Grotto=state.Grotto! with{Encounter=GrottoProgress.EncounterState.Unseen,AftermathComplete=true}};
        if(NativePrologueInventory.Valid(forbidden))throw new Exception("Une porte ne peut pas être ouverte avant victoire.");
        var initial=actorFeet.ToArray();bool sawOrbit=false,sawDialogue=false,sawDoor=false;
        var expectedPages=AftermathLines.SelectMany(l=>NativeUi.Paginate(l.Text).Select(page=>(NameForActor(l.Actor),page)))
            .Concat(NativeUi.Paginate("La porte... Elle vient de s’ouvrir. Continuons l’expédition.").Select(page=>(NameForActor(0),page))).ToArray();
        var shownPages=new List<(string,string)>();
        for(int i=0;i<1600&&StoryBusy;i++)
        {
            if(CanExplore)throw new Exception("Le joueur ne peut pas se déplacer pendant la scène.");
            if(phase==StoryPhase.AftermathOrbit)sawOrbit=true;
            if(phase==StoryPhase.AftermathDialogue)
            {
                if(eye.Visible||!scenery.DoorClosed||actors.Any(a=>!a.Visible))
                    throw new Exception("Le dialogue commence seulement après disparition de l’œil, avec le groupe réuni.");
                sawDialogue=true;
            }
            if(phase==StoryPhase.AftermathDoor&&scenery.DoorOpening>0)sawDoor=true;
            if(dialog.Visible)
            {
                if(NativeUi.VisibleCharacters(pages[pageIndex],letterTime)==pages[pageIndex].Length)
                    shownPages.Add((speaker,pages[pageIndex]));
                _UnhandledInput(new InputEventKey{Pressed=true,Keycode=Key.Enter});
            }
            else Tick(.05f,false);
            if(actorFeet.Any(p=>!scenery.Grid.Can(p)||scenery.IsWater(p)))
                throw new Exception("Le déplacement scénarisé doit rester sur le sol.");
        }
        if(StoryBusy||!sawOrbit||!sawDialogue||!sawDoor||eye.Visible||scenery.DoorClosed||!inventory.Grotto.AftermathComplete||
            inventory.Grotto.FinishAftermath()||actors.Skip(1).Any(a=>a.Visible)||!CanExplore||scenery.RedMix<.99f||scenery.GasMix<=0||
            initial.Zip(aftermathRetreat).Any(x=>x.First.DistanceTo(x.Second)<38))
            throw new Exception("Le déroulement, la disparition ou le retour à l’exploration est invalide.");
        var completed=inventory.Export();var final=NativePrologueInventory.Restore(completed);
        if(!final.Grotto.DoorUnlocked||final.Grotto.AftermathPending||!NativePrologueInventory.Equivalent(completed,final.Export()))
            throw new Exception("L’ouverture et la fin de la scène doivent être persistantes.");
        if(!shownPages.SequenceEqual(expectedPages))throw new Exception("Chaque page des huit répliques doit apparaître, dans l’ordre et avec le bon personnage.");
        GD.Print($"GROTTO_AFTERMATH_DIALOGUE_PAGES_OK : {AftermathLines.Length+1} répliques, {shownPages.Count} pages par Entrée.");
        GD.Print("GROTTO_AFTERMATH_OK : œil, retrait, orbite, disparition, dialogue, porte ouverte et sauvegarde unique.");
    }
}
