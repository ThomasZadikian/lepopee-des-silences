using Godot;

// An opt-in native proof. All positions are fixtures; no campaign save is
// touched. The actual regional scene calls the same cartography component.
internal sealed partial class NoOoluthCartographyProof : Control
{
    static readonly Vector2 Extent=new(8000,4535);
    static readonly NoOoluthCartography.Region[] Regions=[
        new("canopy","Canopée des origines",new(1400,3745),new(.20f,.76f)),
        new("marsh","Marais de verre",new(1400,2260),new(.23f,.41f)),
        new("crags","Crêtes fossiles",new(1400,790),new(.33f,.16f)),
        new("northpass","",new(4000,790),new(.60f,.14f),false),
        new("red","Bosquet écarlate",new(6600,2260),new(.81f,.36f)),
        new("massif","Cercle du massif",new(4000,2260),new(.48f,.48f)),
        new("city","La Cité",new(4000,3745),new(.53f,.68f)),
        new("roots","Mer de racines",new(6600,3745),new(.78f,.78f))
    ];
    static readonly NoOoluthCartography.Route[] Routes=[
        new("south",[new(400,4300),new(1400,3745),new(2400,3650),new(4000,3745),new(6600,3745)]),
        new("west",[new(1400,3745),new(1400,2260),new(1400,790)],NoOoluthCartography.Access.Temporary),
        new("north",[new(1400,790),new(4000,790),new(6600,2260)],NoOoluthCartography.Access.Unknown),
        new("east",[new(6600,3745),new(6600,2260)],NoOoluthCartography.Access.Closed)
    ];
    static readonly NoOoluthCartography.EventMarker Known=new("proof-a","Événement remarqué",new(1700,3750),true,"canopy"),
        Unknown=new("proof-b","Inconnu",new(1500,3750),false,"canopy"),
        TooFar=new("proof-c","Lieu non observé",new(6600,2260),true,"red");
    public override async void _Ready()
    {
        try
        {
            var backdrop=new ColorRect{Color=new("1b2932"),MouseFilter=MouseFilterEnum.Ignore};
            AddChild(backdrop);backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            var map=new NoOoluthCartography();AddChild(map);
            map.Configure(Extent,Regions,Routes);
            var states=Enum.GetValues<NoOoluthCartography.Access>();
            var samples=states.Select(state=>string.Concat(Enumerable.Range(0,12)
                .Select(i=>NoOoluthCartography.DashVisible(state,i)?"1":"0"))).ToArray();
            Assert(samples.Distinct().Count()==states.Length&&samples.All(pattern=>pattern.Contains('1')),
                "La légende doit distinguer les accès sans dépendre de la couleur.");
            foreach(var region in Regions)
                Assert(map.Project(region.World).IsEqualApprox(region.AtlasUv!.Value),"Ancre de projection "+region.Id);
            var start=new Vector2(400,4300);
            map.UpdateLocation(start,"canopy");
            Assert(map.ExploredCells.Length is >=8 and <100,"Révélation locale initiale.");
            Assert(!map.IsObserved(TooFar.World),"Le bosquet ne doit pas être connu.");
            int prior=map.RevealRevision;
            map.UpdateLocation(start,"canopy");
            Assert(prior==map.RevealRevision,"Une position immobile ne doit pas recréer le masque.");
            for(int i=1;i<=35;i++)map.UpdateLocation(start.Lerp(new Vector2(1700,3750),i/35f),"canopy");
            int beforePin=map.RevealRevision;
            map.SetEvents([Known,Unknown,TooFar],TooFar.Id);
            Assert(map.PinnedMarker==null,"Une épingle ne doit pas révéler le brouillard.");
            map.SetEvents([Known,Unknown,TooFar],Known.Id);
            Assert(map.PinnedMarker==Known.Id&&map.RevealRevision==beforePin,"La piste doit reprendre le repère connu.");
            Assert(map.EventVisible(Known)&&!map.EventVisible(Unknown)&&!map.EventVisible(TooFar),"Les événements inconnus doivent rester cachés.");
            KeyPress(Key.M);Assert(map.IsOpen,"La touche M ouvre réellement l'atlas.");
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            Assert(map.SelectedMarker==null,"Atlas chargé sans texte d’événement permanent.");
            KeyPress(Key.Tab);Assert(map.SelectedMarker==Known.Id,"Tab doit révéler le repère connu.");
            KeyPress(Key.Tab);Assert(map.SelectedMarker==Known.Id,"Les repères secrets doivent rester invisibles.");
            map.HideForCinematic(true);Assert(!map.IsOpen,"Le belvédère ferme la carte.");
            map.OpenMap();Assert(!map.IsOpen,"La carte ne doit pas s'ouvrir pendant le belvédère.");
            map.HideForCinematic(false);
            map.OpenMap();Assert(map.IsOpen,"Retour de la contemplation.");
            KeyPress(Key.Escape);Assert(!map.IsOpen,"Échap ferme réellement la carte.");
            var savedCells=map.ExploredCells;var savedRegions=map.DiscoveredRegions;
            Assert(savedCells.Length>20&&savedRegions.SequenceEqual(new[]{"canopy"}),"État persistant de la découverte.");
            map.QueueFree();
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);

            map=new NoOoluthCartography();AddChild(map);
            map.Configure(Extent,Regions,Routes,savedCells,savedRegions);
            Assert(map.ExploredCells.SequenceEqual(savedCells)&&map.DiscoveredRegions.SequenceEqual(savedRegions),"Reprise du masque et des repères.");
            map.UpdateLocation(new Vector2(1700,3750),"canopy");map.SetEvents([Known,Unknown,TooFar]);
            // Reproduce a normal route from the arrival to the city.
            for(int i=0;i<=55;i++)map.UpdateLocation(new Vector2(1700,3750).Lerp(new Vector2(4000,3745),i/55f),i<40?"canopy":"city");
            map.OpenMap();
            Assert(map.DiscoveredRegions.SequenceEqual(new[]{"canopy","city"}),"La cité doit être découverte, pas le nord.");
            Assert(map.ExploredCells.All(i=>i>=0&&i<NoOoluthCartography.CellCount),"Cellules bornées.");
            Assert(!map.EventVisible(TooFar),"La carte n'est pas omnisciente.");
            var names=map.NamesForAtlas();
            Assert(names.Any(n=>n.Id=="canopy")&&names.All(n=>n.Id!="red")&&names.All(n=>n.Major),"Seules les régions visitées doivent être calligraphiées.");
            int maskBefore=map.RevealRevision;
            map.CycleNames();Assert(map.NameMode==1&&map.NamesForAtlas().All(n=>!n.Major),"Vue des lieux distincte des régions.");
            map.CycleNames();Assert(map.NameMode==2&&map.NamesForAtlas().Length==0,"Vue sans texte.");
            map.CycleNames();Assert(map.NameMode==0&&map.RevealRevision==maskBefore,"Le changement de noms ne révèle aucun secteur.");
            GD.Print("NOOOLUTH_ATLAS_NAMES_OK");
            Assert(map.IsOpen,"Carte complète ouverte.");
            var qMarker=Known with{Id="quest-pump",QuestGlyph=QuestUi.ObjectiveSymbol(true),QuestFollowed=true};
            var hidden=TooFar with{Id="quest-convoy",QuestGlyph=QuestUi.ObjectiveSymbol(true),QuestFollowed=true};
            int revision=map.RevealRevision;
            map.SetQuestEvents([qMarker,hidden],qMarker.Id);
            Assert(map.EventVisible(qMarker)&&!map.EventVisible(hidden)&&map.RevealRevision==revision,"Le registre ne doit révéler aucun secteur.");
            var quests=new QuestEntry[]{
                new(QuestTracking.Main,"Chercher Hizumi",QuestKind.Main,QuestState.InProgress,"","Explorer",[]),
                new("pump","La pompe",QuestKind.Secondary,QuestState.InProgress,"","Examiner les encoches",[]),
                new("convoy","Le convoi",QuestKind.Expedition,QuestState.Waiting,"","Revenir",[]),
                new("bell","La cloche",QuestKind.Mystery,QuestState.InProgress,"","Écouter",[])};
            // Legacy saves: retain the active selection and enrol additional
            // open quests without evicting an existing objective.
            var track=QuestTracking.Restore(new(["pump","convoy"],"convoy",false,["pump"]));
            track.Synchronize(quests);
            Assert(track.Visible(quests).Length==4&&track.IsFollowed("pump")&&track.IsFollowed("bell")&&
                track.EffectiveActive(quests)=="convoy"&&!track.Knows("bell"),"Suivi automatique sans limite ni changement de sélection.");
            track.Unfollow("bell");track.Synchronize(quests);
            Assert(track.Visible(quests).Length==3&&!track.IsFollowed("bell"),"Une quête désuivie ne doit pas revenir spontanément.");
            track.ToggleCollapsed();
            var restored=QuestTracking.Restore(track.Export());
            restored.Synchronize(quests);
            Assert(restored.Collapsed&&restored.IsFollowed("convoy")&&!restored.IsFollowed("bell")&&
                restored.EffectiveActive(quests)=="convoy","Persistance du désuivi et du registre.");
            restored.Select("bell",quests);
            Assert(restored.Visible(quests).Length==4&&restored.IsFollowed("pump")&&QuestTracking.Valid(restored.Export()),"Quatre quêtes suivies sont sauvegardables.");
            var saved=QuestTracking.Restore(restored.Export());
            Assert(saved.Visible(quests).SequenceEqual(restored.Visible(quests))&&saved.EffectiveActive(quests)=="bell","Reprise des suivis multiples.");
            var done=quests.Select(q=>q.Id=="bell"?q with{State=QuestState.Complete}:q).ToArray();
            Assert(saved.EffectiveActive(done)==QuestTracking.Main&&saved.Visible(done).Length==3,"Une quête terminée ne reste pas dans le HUD.");
            GD.Print("QUEST_AUTO_FOLLOW_OK : anciennes sauvegardes, tous les suivis, désuivi persistant, sélection inchangée.");
            GD.Print("QUEST_REGISTER_CARTOGRAPHY_OK");
            GD.Print($"NOOOLUTH_CARTOGRAPHY_OK : ancrages, découverte progressive, masque partagé, événements observés, reprise et contemplation ({map.ExploredCells.Length} cellules).");
            var arguments=OS.GetCmdlineUserArgs();
            if(arguments.Contains("--noooluth-cartography-smoke"))GetTree().Quit();
            else if(arguments.Contains("--noooluth-cartography-mini"))map.CloseMap();
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
    static void KeyPress(Key key)
    {
        Input.ParseInputEvent(new InputEventKey{Keycode=key,PhysicalKeycode=key,Pressed=true});
        Input.FlushBufferedEvents();
        Input.ParseInputEvent(new InputEventKey{Keycode=key,PhysicalKeycode=key,Pressed=false});
        Input.FlushBufferedEvents();
    }
    static void Assert(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
}
