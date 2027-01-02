using Godot;

// A single root-owned player survives map transfers but never a title reset.
// Only the combat presentation selects battle tracks; the domain owns verdicts.
public partial class CampaignMusic : Node
{
    internal enum Track { Silence, Exploration, Combat, Victory, Defeat, MiniBossEmber }
    const string RootPath="res://assets/audio/music/";
    const string AutoloadName="CampaignMusic";
    static readonly Dictionary<Track,(string File,bool Loop,float Volume)> Scores=new()
    {
        [Track.Exploration]=("dans-la-lumiere-des-ombres.ogg",true,.28f),
        [Track.Combat]=("au-dela-de-la-peur.ogg",true,.35f),
        [Track.MiniBossEmber]=("le-coeur-de-braise.ogg",true,.35f),
        [Track.Victory]=("le-triomphe-des-veilleurs.ogg",false,.35f),
        [Track.Defeat]=("quand-le-monde-se-tait.ogg",false,.35f)
    };
    AudioStreamPlayer player=null!;
    Track current;
    Node? battle;
    bool verdict;
    float explorationPosition;
    bool proof;
    bool Enabled=>proof||!ExplorationSoundscape.TestMode;
    internal static CampaignMusic? From(Node owner)=>owner.GetTree().Root.GetNodeOrNull<CampaignMusic>(AutoloadName);

    public override void _Ready()
    {
        PlayerPreferences.Current.ApplyVolume();
        ProcessMode=ProcessModeEnum.Always;
        player=new AudioStreamPlayer{Name="LecteurMusical",Bus=GameAudio.Music};
        AddChild(player);
        GetTree().SceneChanged+=OnSceneChanged;
    }
    public override void _ExitTree()=>GetTree().SceneChanged-=OnSceneChanged;

    internal static bool IsPrologueScore(string? path)=>path is NativeProfile.ClearingScene or NativeProfile.CampScene or
        NativeProfile.TempleScene or NativeProfile.GalleryScene or NativeProfile.LentillesScene or
        NativeProfile.FolieScene or NativeProfile.GrottoScene||TempleAnnexLinks.FromPath(path) is {CountsTowardsTemple:true};
    internal static Track VerdictTrack(BattleStage stage,string status)=>
        stage is BattleStage.MinaDream or BattleStage.Training or BattleStage.ProloguePreview or BattleStage.GrottoPreview
            ?Track.Silence:status switch{"Completed"=>Track.Victory,"Failed"=>Track.Defeat,_=>Track.Silence};

    void OnSceneChanged()=>EnterScene(GetTree().CurrentScene?.SceneFilePath, GetTree().CurrentScene is SideBattle);
    void EnterScene(string? path,bool isBattle=false)
    {
        if(!Enabled||isBattle||battle!=null)return;
        if(IsPrologueScore(path))Switch(Track.Exploration,explorationPosition);
        else ResetCampaign();
    }
    internal void ResetCampaign()
    {
        battle=null;verdict=false;explorationPosition=0;
        Switch(Track.Silence);
    }
    internal void BeginBattle(Node owner,string status,Track theme=Track.Combat)
    {
        if(!Enabled)return;
        if(current==Track.Exploration&&player.Playing)
            explorationPosition=player.GetPlaybackPosition();
        battle=owner;verdict=false;
        Switch(Track.Silence);
        if(status=="Active")Switch(theme);
    }
    internal void ResolveBattle(Node owner,BattleStage stage,string status)
    {
        if(!Enabled||battle!=owner||verdict)return;
        verdict=true;
        Switch(VerdictTrack(stage,status));
    }
    internal void EndBattle(Node owner)
    {
        if(battle!=owner)return;
        battle=null;verdict=false;
        Switch(Track.Silence);
        // Embedded battles can return to their existing exploration scene.
        // Top-level battles instead wait for SceneChanged, after scene readiness.
        var scene=GetTree().CurrentScene;
        if(scene!=null&&scene!=owner&&scene.IsAncestorOf(owner))
            EnterScene(scene.SceneFilePath);
    }
    void Switch(Track next,float position=0)
    {
        if(next==current)return; // Includes a naturally ended one-shot.
        player.Stop();player.Stream=null;current=Track.Silence;
        if(next==Track.Silence)return;
        var score=Scores[next];
        var source=GD.Load<AudioStreamOggVorbis>(RootPath+score.File);
        if(source==null){GD.PushWarning("Musique absente : "+score.File);return;}
        var copy=(AudioStreamOggVorbis)source.Duplicate();
        copy.Loop=score.Loop;
        player.Stream=copy;player.VolumeDb=Mathf.LinearToDb(score.Volume);
        current=next;
        player.Play(Mathf.Clamp(position,0,Math.Max(0,(float)copy.GetLength()-.02f)));
    }

    internal static async Task VerifyRuntime(Node host)
    {
        var music=From(host)??throw new Exception("Le lecteur musical global est absent.");
        var fighter=new Node{Name="MusicBattleProof"};host.GetTree().Root.AddChild(fighter);
        music.proof=true;
        try
        {
            void Check(Track expected,bool loop,double min,double max)
            {
                if(music.current!=expected||music.player.Bus!=GameAudio.Music||
                    music.player.Stream is not AudioStreamOggVorbis ogg||ogg.Loop!=loop||ogg.GetLength()<min||ogg.GetLength()>max||!music.player.Playing)
                    throw new Exception("État ou ressource musicale incorrecte : "+expected);
            }
            AudioStream? firstExploration=null;
            foreach(string path in new[]{NativeProfile.ClearingScene,NativeProfile.CampScene,NativeProfile.TempleScene,
                NativeProfile.GalleryScene,NativeProfile.LentillesScene,NativeProfile.FolieScene,NativeProfile.GrottoScene}.Concat(TempleAnnexLinks.All.Where(l=>l.CountsTowardsTemple).Select(l=>l.ScenePath)))
            {
                music.EnterScene(path);Check(Track.Exploration,true,137,139);
                firstExploration??=music.player.Stream;
                if(music.player.Stream!=firstExploration)throw new Exception("Le passage de carte redémarre la piste.");
            }
            // Audio mixing is asynchronous, even in a headless runtime. Wait
            // for the audio thread to confirm the seek instead of guessing its latency.
            async Task<float> AwaitPosition(float expected)
            {
                for(int i=0;i<50;i++)
                {
                    float actual=music.player.GetPlaybackPosition();
                    if(actual>=expected-.2f&&actual<=expected+1.5f)return actual;
                    await Task.Delay(20);
                }
                throw new Exception($"Position sonore non atteinte : {expected} / {music.player.GetPlaybackPosition()}");
            }
            music.player.Seek(22);
            var position=await AwaitPosition(22);
            music.BeginBattle(fighter,"Active");Check(Track.Combat,true,70.3,70.5);
            if(Math.Abs(music.explorationPosition-position)>1)throw new Exception("Le point de reprise n'est pas conservé.");
            music.ResolveBattle(fighter,BattleStage.Clearing,"Completed");Check(Track.Victory,false,60,62);
            var won=music.player.Stream;music.ResolveBattle(fighter,BattleStage.Clearing,"Completed");
            if(music.player.Stream!=won)throw new Exception("Le butin redémarre la victoire.");
            music.EndBattle(fighter);music.EnterScene(NativeProfile.GrottoScene);Check(Track.Exploration,true,137,139);
            await AwaitPosition(music.explorationPosition);
            var theme=CampaignEncounters.Salamander.BattleTheme;
            if(theme!=Track.MiniBossEmber||CampaignEncounters.All.Where(x=>x!=CampaignEncounters.Salamander).Any(x=>x.BattleTheme!=Track.Combat))
                throw new Exception("Le thème de mini-boss ne doit être attribué qu’à la Salamandre pour le moment.");
            music.BeginBattle(fighter,"Active",theme);Check(Track.MiniBossEmber,true,179.9,180.1);
            music.player.Seek(179.5f);await AwaitPosition(179.5f);await AwaitPosition(0);
            music.ResolveBattle(fighter,BattleStage.GrottoEncounter,"Completed");Check(Track.Victory,false,60,62);
            music.EndBattle(fighter);music.EnterScene(NativeProfile.GrottoScene);Check(Track.Exploration,true,137,139);
            music.BeginBattle(fighter,"Active",theme);Check(Track.MiniBossEmber,true,179.9,180.1);
            music.ResolveBattle(fighter,BattleStage.GrottoEncounter,"Failed");Check(Track.Defeat,false,38,40);
            music.EndBattle(fighter);music.EnterScene(NativeProfile.GrottoScene);Check(Track.Exploration,true,137,139);
            GD.Print("SALAMANDER_MUSIC_OK : thème de 180 secondes, boucle, victoire, défaite et reprise.");
            music.EnterScene(NativeProfile.FernScene);
            if(music.current!=Track.Silence||music.player.Playing||music.explorationPosition!=0)throw new Exception("Le thème doit s'arrêter après la grotte.");
            music.BeginBattle(fighter,"Active");Check(Track.Combat,true,70.3,70.5);
            music.ResolveBattle(fighter,BattleStage.Marsh,"Failed");Check(Track.Defeat,false,38,40);
            var lost=music.player.Stream;music.ResolveBattle(fighter,BattleStage.Marsh,"Failed");
            if(music.player.Stream!=lost)throw new Exception("Le verdict répété relance la défaite.");
            music.EndBattle(fighter);
            music.BeginBattle(fighter,"Active");Check(Track.Combat,true,70.3,70.5);
            foreach(var status in new[]{"ScriptedDefeat","Escaped"})
            {
                music.ResolveBattle(fighter,BattleStage.MinaDream,status);
                if(music.current!=Track.Silence)throw new Exception("Un verdict narratif ou une fuite doit rester sans fanfare.");
                music.EndBattle(fighter);music.BeginBattle(fighter,"Active");
            }
            if(VerdictTrack(BattleStage.PrologueEncounter,"ScriptedDefeat")!=Track.Silence||
                VerdictTrack(BattleStage.Marsh,"Escaped")!=Track.Silence||
                VerdictTrack(BattleStage.MinaDream,"Failed")!=Track.Silence)throw new Exception("Mauvaise classification des verdicts.");
            music.ResetCampaign();
            if(music.current!=Track.Silence||music.player.Playing||music.player.Stream!=null||
                music.GetChildren().OfType<AudioStreamPlayer>().Count()!=1)throw new Exception("Le lecteur musical global doit rester unique et silencieux au titre.");
        }
        finally
        {
            music.ResetCampaign();music.proof=false;host.GetTree().Root.RemoveChild(fighter);fighter.QueueFree();
            await Task.Delay(450);
            await host.ToSignal(host.GetTree(),SceneTree.SignalName.ProcessFrame);
        }
        GD.Print("BATTLE_DEFEAT_MUSIC_OK");
        GD.Print("CAMPAIGN_MUSIC_OK : cinq pistes, boucle, reprise, frontière de la grotte, verdict, fuite, rêve et titre.");
    }
}
