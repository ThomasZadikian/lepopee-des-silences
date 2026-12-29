using Godot;
using Grove=NoOoluthProgress.Grove;

public partial class NoOoluth
{
    internal const string GrovePlate="res://assets/notebook/bosquet.webp";
    internal static AtlasTexture HuskIcon()
    {
        var art=GD.Load<Texture2D>(GrovePlate);
        return new(){Atlas=art,Region=new Rect2(art.GetSize()*new Vector2(.568f,.421f),art.GetSize()*new Vector2(.09f,.23f))};
    }
    static readonly Vector2 PollenAt=new(14170,1040),BranchAt=new(14080,2135),
        ThicketAt=new(14370,3720),HuskAt=new(17290,3898);
    static readonly (Grove Mark,Vector2 At,string Verb)[] GroveSites=[
        (Grove.Pollen,PollenAt,"Observer le pollen"),
        (Grove.Wave,BranchAt,"Écouter les membranes"),
        (Grove.Thicket,ThicketAt,"Observer les corolles"),
        (Grove.Clearing,HuskAt,"Épier les branches")];
    const string Pattern="Cœur, pointe, éventail";
    static readonly string[] Petals=["Éventail","Cœur","Pointe"];
    static readonly int[] WaveOrder=[1,2,0];
    internal static string NextGroveClue(Grove marks)=>
        !marks.HasFlag(Grove.Pollen)?"À la lisière nord, cherche le pli près de l’empreinte.":
        !marks.HasFlag(Grove.Wave)?"Au sud de la lisière, suis la vague sur les trois supports.":
        !marks.HasFlag(Grove.Thicket)?"Dans le sous-bois au sud, observe les corolles.":
        !marks.HasFlag(Grove.Clearing)?"À l’est du sous-bois, regarde les branches de la clairière.":
        "L’enveloppe est tombée au pied du support de la clairière.";
    NativeConversationOverlay? groveDialog;
    Action[] groveChoices=[];
    Action? afterWave;
    float waveElapsed,waveBeat;
    int waveStep=-1;
    bool nearApproach;
    Grove waveSite;
    bool Performing=>afterWave!=null;
    bool GroveBusy=>afterBell!=null||Performing||groveDialog!=null;
    bool InGrove=>SeasonGuidanceUnlocked&&!HotelActive&&!LabActive&&Foot.X>11900&&Foot.Y<5500;
    bool HasBranchArt=>arts.ContextOwner=="mina"&&arts.Contains(Foot,BranchAt)&&
        !NativeProfile.NoOoluth.Folds.HasFlag(Grove.Wave);
    bool ReadyHusk=>NativeProfile.NoOoluth.Folds==NoOoluthProgress.Harvest&&!inventory.Collected(NativePrologueInventory.HuskSite);
    bool GroveNear(Grove mark,Vector2 at)=>Height==NoOoluthTerrain.Ground&&
        (Foot.DistanceTo(at)<98||mark==Grove.Wave&&HasBranchArt)&&terrain.Segment(pose,at,out _,2);
    IEnumerable<Vector2>? ForestArtTargets()
    {
        if(CanHoldFloat&&Foot.DistanceSquaredTo(PumpAt)<1300*1300)return [PumpAt];
        if(CanHoldBell&&Foot.DistanceSquaredTo(WinchAt)<1300*1300)return [WinchAt];
        if(InGrove&&arts.ContextOwner=="mina"&&!NativeProfile.NoOoluth.Folds.HasFlag(Grove.Wave)&&
            Foot.DistanceSquaredTo(BranchAt)<1300*1300)return [BranchAt];
        return ShoreArtTargets();
    }

    void CloseGrove()
    {
        stationFacing=0;
        pumpLeverDown=false;
        groveDialog?.Hide();groveDialog?.QueueFree();groveDialog=null;groveChoices=[];
    }
    void GroveTalk(string speaker,string text,params (string Label,Action Act)[] options)
    {
        CloseGrove();
        var pages=NativeUi.Paginate(text).ToArray();
        if(pages.Length>1)
        {
            GroveTalk(speaker,pages[0],("Continuer",()=>GroveTalk(speaker,string.Join(" ",pages.Skip(1)),options)));
            return;
        }
        if(options.Length==0)options=[("Continuer",CloseGrove)];
        groveDialog=new NativeConversationOverlay(GetViewportRect().Size);hud.AddChild(groveDialog);
        groveChoices=options.Select(o=>o.Act).ToArray();
        foreach(var option in options)groveDialog.AddChoice(option.Label,option.Act);
        groveDialog.Present(speaker,pages[0],"",null,true);
        groveDialog.Choices.GetChild<Button>(0).GrabFocus();
    }
    void GroveInput(InputEvent e)
    {
        if(afterBell!=null)
        {
            if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left}||
                e is InputEventKey{Pressed:true,Echo:false} key&&(key.Keycode==Key.Escape||GameControls.Advance(key)))FinishBell();
            return;
        }
        if(Performing&&e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left}){FinishWave();return;}
        if(e is not InputEventKey{Pressed:true,Echo:false} k)return;
        if(Performing)
        {
            if(k.Keycode==Key.Escape||GameControls.Advance(k))FinishWave();
            return;
        }
        var buttons=groveDialog!.Choices;
        int selected=Enumerable.Range(0,groveChoices.Length).FirstOrDefault(i=>buttons.GetChild<Button>(i).HasFocus());
        if(k.Keycode==Key.Escape)CloseGrove();
        else if(k.Keycode is Key.Left or Key.Right)
            buttons.GetChild<Button>(Mathf.PosMod(selected+(k.Keycode==Key.Left?-1:1),groveChoices.Length)).GrabFocus();
        else if(GameControls.Advance(k))groveChoices[selected]();
    }
    void RecordFold(Grove mark)
    {
        if(NativeProfile.NoOoluth.ObserveGrove(mark))Checkpoint();
    }
    void PlayWave(Grove mark,bool approach,Action complete)
    {
        CloseGrove();
        flightStart=scenery.Ecology.GroveFlight;waveSite=mark;nearApproach=approach;waveElapsed=0;waveStep=-1;
        waveBeat=currentClimate==NoOoluthWeather.Climate.Storm?1.12f:.77f;
        afterWave=complete;AdvanceWave(0);
    }
    void AdvanceWave(float dt)
    {
        if(!Performing)return;
        waveElapsed+=dt;
        int phase=(int)(waveElapsed/waveBeat);
        if(phase>=4){FinishWave();return;}
        if(phase==waveStep)return;
        waveStep=phase;
        if(phase<3)
        {
            rustle.PitchScale=new[]{1f,1.22f,.81f}[phase];
            rustle.Play();
        }
    }
    void FinishWave()
    {
        var finish=afterWave;afterWave=null;waveStep=-1;
        finish?.Invoke();
    }
    void Imitate(int index)
    {
        void Touch(int choice)
        {
            if(choice!=WaveOrder[index])
            {
                PlayWave(Grove.Wave,false,()=>GroveTalk("Mina","Tout s’est refermé. Regarde les entailles. "+Pattern+".",
                    ("Réessayer",()=>Imitate(0)),("Revenir plus tard",CloseGrove)));
                return;
            }
            if(index<2){Imitate(index+1);return;}
            RecordFold(Grove.Wave);
            PlayWave(Grove.Wave,false,()=>GroveTalk("Mina","La poche s’ouvre au dernier pli. "+NextGroveClue(NativeProfile.NoOoluth.Folds)));
        }
        GroveTalk("Mina",index==0?"Les supports sont entaillés. Quelle feuille s’est pliée la première ?":
            index==1?"Le cœur s’est refermé. Laquelle a suivi ?":"Le cœur, puis la pointe. Il en reste une.",
            (Petals[0],()=>Touch(0)),(Petals[1],()=>Touch(1)),(Petals[2],()=>Touch(2)));
    }
    void WatchGrove(Grove site,bool approach)
    {
        PlayWave(site,approach,()=>
        {
            RecordFold(site);
            string detail=site==Grove.Clearing?
                approach?"Les branches ont fui. Une empreinte et une peau vide sont restées.":
                "Une oreille a bougé ! Les bois ont soulevé l’enveloppe sans la déchirer.":
                currentClimate==NoOoluthWeather.Climate.Darkness?"Quatre yeux dans le noir… Ils reculent devant les corolles.":
                "Les corolles se ferment avant les pas. Les plantes se préviennent.";
            GroveTalk("Mina",detail+" "+(inventory.Collected(NativePrologueInventory.HuskSite)?
                "La plante a gardé toutes ses nervures.":NextGroveClue(NativeProfile.NoOoluth.Folds)));
        });
    }
    bool ReadGrove(Vector2? click=null)
    {
        if(!InGrove||!CanExplore||pendingClimate!=null)return false;
        foreach(var (mark,at,_) in GroveSites)
        {
            if(click is {} point&&point.DistanceTo(at)>105||!GroveNear(mark,at))continue;
            bool lift=mark==Grove.Wave&&HasBranchArt;liftedBranch=false;
            StopMovement();arts.CancelContext();basinNoticeTimer=0;
            if(mark==Grove.Pollen)
            {
                RecordFold(mark);
                GroveTalk("Mina","Le pollen part vers le sud. Près de l’empreinte, une nervure garde son pli. Les entailles disent dans quel ordre les toucher.");
            }
            else if(mark==Grove.Wave)
            {
                if(lift&&inventory.TryApplyContextualArt("mina","move-heavy-object",()=>true))
                {
                    liftedBranch=true;RecordFold(mark);
                    PlayWave(mark,false,()=>GroveTalk("Mina","La branche a effleuré le cœur. Le pli a couru jusqu’à la poche ! "+NextGroveClue(NativeProfile.NoOoluth.Folds)));
                }
                else GroveTalk("Mina",lift?"Je n’ai plus assez de mana. La vague revient toute seule.":
                    "La branche touche presque la première feuille. On peut suivre la vague ou l’incliner par Télékinésie.",
                    ("Suivre la vague",()=>PlayWave(mark,false,()=>GroveTalk("Mina",Pattern+". À toi de reproduire les trois gestes, à ton rythme.",
                        ("Imiter",()=>Imitate(0)),("Plus tard",CloseGrove)))),
                    ("Imiter",()=>Imitate(0)),("Quitter",CloseGrove));
            }
            else if(mark==Grove.Clearing&&ReadyHusk)
            {
                if(inventory.Collect(NativePrologueInventory.HuskSite)!=null)Checkpoint();
                GroveTalk("Satyr","Enveloppe intacte. Une ouvrière a gravé ces mots sur le support. « Laisse passer les bois. Range ta lame. » Montrons-la à Arthur.");
            }
            else GroveTalk("Mina","Ne bouge plus. Je veux savoir combien d’arbres nous regardent.",
                ("Rester en retrait",()=>WatchGrove(mark,false)),("Approcher",()=>WatchGrove(mark,true)),("Partir",CloseGrove));
            return true;
        }
        return false;
    }
    void OfferHusk()
    {
        GroveTalk("Arthur","Les voiliers coupaient la plante. Une ouvrière a compris qu’elle se dépouillait seule. Je peux en doubler une paire de bottes.",
            ("Garder l’enveloppe",CloseGrove),("Confier à Arthur",()=>
            {
                if(!inventory.LineBoots()){CloseGrove();return;}
                Checkpoint();
                GroveTalk("Arthur","J’ai cousu dans le sens des nervures. Tu peux plier le pied sans froisser la doublure. Les bottes sont dans ton sac.");
            }));
    }
}
