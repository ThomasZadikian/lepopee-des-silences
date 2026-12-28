using Godot;
using Survey=NoOoluthProgress.Survey;

internal sealed partial class ExplorerNotebook
{
    internal void VerifySurveyNotes(bool solved)
    {
        Open();((Button)chapters.GetChild(TrailsPage)).EmitSignal(Button.SignalName.Pressed);
        journal.GetNode<Button>("SurveyNotes").EmitSignal(Button.SignalName.Pressed);
        if(fieldNote!=FieldNote.Survey||(journal.GetNodeOrNull<TextureRect>("SurveySketch")?.Texture!=null)!=solved)
            throw new Exception("Le carnet révèle la planche au mauvais moment.");
        journal.GetNode<Button>("SurveyNotes").EmitSignal(Button.SignalName.Pressed);
        if(solved)
        {
            float right=0;
            foreach(string name in new[]{"CalfNotes","ShoreNotes","SurveyNotes"})
            {
                var button=journal.GetNode<Button>(name);
                if(button.Position.X<right||button.GetCombinedMinimumSize().X>168)
                    throw new Exception("Les trois enquêtes se chevauchent.");
                right=button.Position.X+button.Size.X;
                button.EmitSignal(Button.SignalName.Pressed);
            }
            journal.GetNode<Button>("SurveyNotes").EmitSignal(Button.SignalName.Pressed);
        }
        motion?.Kill();FinishClose();
    }
}

public partial class NoOoluth
{
    internal static void VerifySurveyGround(NoOoluthTerrain map,string state)
    {
        foreach(var site in SurveySites)CheckClimate(map.Can(site.At),"Relevé inaccessible "+site.Mark+" / "+state);
        var s=map.PlayableById["crags-2"];
        CheckClimate(s.Belvedere is {} point&&s.Panorama==NoOoluthHorizon.Vista&&map.Can(s.Origin+point,s.BelvedereHeight),
            "Table inaccessible "+state);
    }

    async Task VerifySurvey()
    {
        var before=NativeProfile.NoOoluth.Export();var origin=pose;
        var s=terrain.PlayableById["crags-2"];var anchor=s.Origin+s.Belvedere!.Value;
        void Visit(Vector2 at){pose=GroundAt(at);focus=at;UpdateProgress(false);Layout(0,0);}
        void Press(Key key)=>_UnhandledInput(new InputEventKey{Keycode=key,Pressed=true});
        void Click(Vector2 at)=>_UnhandledInput(new InputEventMouseButton{ButtonIndex=MouseButton.Left,Pressed=true,Position=at});
        void Examine(Vector2 at)
        {
            Visit(at);Press(Key.E);CheckClimate(StoryBarrierMessageVisible,"Relevé inaccessible "+at);
            Press(Key.Enter);
        }
        CheckClimate(!new NoOoluthProgress().SurveySite(Survey.Fossil),"Table avant Moteno");
        Visit(anchor);Press(Key.E);
        CheckClimate(contemplation&&SurveyAvailable&&horizon!.Visible,"Panorama des Vigies perdu");
        int revision=cartography.RevealRevision;
        Press(Key.Tab);Press(Key.Left);Press(Key.Enter);
        CheckClimate(surveyOpen&&falseSight&&NativeProfile.NoOoluth.SurveyMarks==0,"Cime acceptée");
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        Press(Key.Right);Press(Key.Enter);Press(Key.Enter);
        CheckClimate(NativeProfile.NoOoluth.SurveyMarks==Survey.Alignment,"Visée clavier impossible");
        Press(Key.Enter);Press(Key.Escape);Press(Key.Escape);
        CheckClimate(!contemplation&&Foot==anchor&&NativeProfile.NoOoluth.SurveyMarks.HasFlag(Survey.Antlers)&&
            cartography.RevealRevision==revision,"La table déplace le marcheur ou modifie la carte");
        notebook.VerifySurveyNotes(false);
        var tmp=Directory.CreateTempSubdirectory("iw-survey-");
        try
        {
            var archive=new NativeSaveArchive(tmp.FullName);
            var entry=archive.CreateManual(NativePrologueTravel.DestinationNoOoluth(Foot,campArrival),74)
                ??throw new Exception("Impossible d’enregistrer la table");
            var snapshot=new NativeSaveArchive(tmp.FullName).Manual(entry.Id).Entry?.Snapshot.NoOoluth;
            NativeProfile.NoOoluth=NoOoluthProgress.Restore(snapshot);
            CheckClimate(NativeProfile.NoOoluth.SurveyMarks==(Survey.Alignment|Survey.Antlers),"Gravure perdue");
        }
        finally{tmp.Delete(true);}
        CheckClimate(ApplyClimate(NoOoluthWeather.Climate.Calm),"Reprise des Vigies");
        TestWalk(PlateauMark);Examine(PlateauMark);
        CheckClimate(NativeProfile.NoOoluth.ForestExplained,"Solution sans Bosquet inaccessible");
        NativeProfile.NoOoluth.TraceCalf(NoOoluthProgress.Track.Roof);
        NativeProfile.NoOoluth.CopyShore(NoOoluthProgress.Trace.Bark,inventory);
        notebook.VerifySurveyNotes(true);
        NativeProfile.NoOoluth=NoOoluthProgress.Restore(before);
        Examine(FossilMark);
        CheckClimate(NativeProfile.NoOoluth.SurveyMarks==Survey.Fossil&&!NativeProfile.NoOoluth.ForestExplained,
            "Attribution prématurée de l’empreinte");
        Examine(GroveMark);Examine(PlateauMark);
        Visit(anchor);Click(world.GetGlobalTransformWithCanvas()*anchor);
        CheckClimate(SurveyAvailable,"Clic sur les Vigies");
        Click(SurveyButton(0).GetCenter());Click(OnPlate(Sights[1]));
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        Click(SurveyAction.GetCenter());
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        var p=NativeProfile.NoOoluth;
        CheckClimate(showComparison&&p.ForestExplained&&!p.SurveyMarks.HasFlag(Survey.Antlers)&&!p.SurveySite(Survey.Alignment)&&
            NoOoluthProgress.Restore(p.Export()).ForestExplained,"Visée souris ou retour du Bosquet");
        Click(SurveyButton(1).GetCenter());
        CheckClimate(CanExplore&&Foot==anchor,"Retour souris de la table");
        NativeProfile.NoOoluth=NoOoluthProgress.Restore(before);pose=origin;focus=Foot;
        CheckClimate(ApplyClimate(NoOoluthWeather.Climate.Drought),"Retour du Dos blanc");
        GD.Print("NOOOLUTH_SURVEY_OK");
    }
}
