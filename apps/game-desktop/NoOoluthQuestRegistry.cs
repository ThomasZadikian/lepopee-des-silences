using Godot;
using Progress=NoOoluthProgress;
using Track=NoOoluthProgress.Track;
using Trace=NoOoluthProgress.Trace;
using Survey=NoOoluthProgress.Survey;
using Grove=NoOoluthProgress.Grove;
using Bell=NoOoluthProgress.Bell;
using Station=NoOoluthProgress.Station;
using Sea=NoOoluthProgress.Sea;
using Gallery=NoOoluthProgress.Gallery;
using Convoy=NoOoluthProgress.Convoy;
using Study=NoOoluthProgress.FieldStudy;

public partial class NoOoluth
{
    // One world marker/route projection is refreshed by the existing
    // checkpoint, season, selection and map-open pathways. Drawing reads
    // the same entry as the atlas, not every quest on every frame.
    QuestEntry? mapQuestTarget;
    List<QuestEntry> ReadQuests()
    {
        var p=NativeProfile.NoOoluth;
        var q=inventory.Quests;
        string objective=OpeningTutorial?OpeningObjective:(!p.OpeningComplete)?"Rejoindre le belvédère d’arrivée":
            p.CityLabBriefed?"Chercher Hizumi en découvrant la Jungle":LabActive?"Parler à Moteno":CurrentCityObjective;
        Vector2? mainAt=p.MinaDreamWakeFinished&&!p.CityLabBriefed&&!LabActive?NoOoluthLabLocation.DoorFoot:null;
        List<QuestEntry> result=[CampaignQuestCatalog.Require(p.OpeningComplete?CampaignQuestCatalog.Hizumi:NativePrologueInventory.DepthsStoryQuest).Project(
            QuestState.InProgress,objective,!p.OpeningComplete?[..QuestRegistry.DepthsSteps(inventory),"Rejoindre No’Ooluth"]:
            p.CityLabBriefed?["Trouver un abri","Rencontrer les habitants","Apprendre à lire le calendrier des saisons"]:
            p.MinaDreamWakeFinished?["Trouver un abri","Rencontrer les habitants"]:[],
            Destination:mainAt,PlaceOverride:mainAt!=null?"Capitale · Laboratoire":null,EntryId:QuestTracking.Main)];
        QuestRegistry.AppendPrologueHistory(result,inventory,"No’Ooluth",depthsComplete:p.OpeningComplete);
        if(!p.CityLabBriefed){q.Synchronize(result);return result;}
        // Exact positions are the authored interaction anchors. The cartographic
        // overlay will never display them until their atlas cell is observed.
        void Add(string id,bool done,string next,Vector2? at,string[] completed,
            string? required=null,bool ready=false,string? reward=null)
        {
            bool waiting=!done&&required!=null&&p.Climate!=required;
            string? condition=required==null?null:"Saison requise : "+SeasonLabel(NoOoluthWeather.FromKey(required));
            result.Add(CampaignQuestCatalog.Require(id).Project(CampaignQuestCatalog.State(done,waiting:waiting,ready:ready),
                done?"Enquête terminée.":next,completed,Condition:condition,RewardText:reward,Destination:at));
        }
        string[] Done<T>(T flags,IEnumerable<(T Mark,string Label)> steps) where T:Enum
            =>steps.Where(s=>flags.HasFlag(s.Mark)).Select(s=>s.Label).ToArray();
        if(p.Tracks!=0)
        {
            var next=CalfSites.FirstOrDefault(x=>x.Mark!=Track.Thorns&&!p.Tracks.HasFlag(x.Mark));
            Add("calf",p.DrawingRead,
                next.Mark==0?"Revenez à la lanterne du Premier toit et dépliez le dessin.":next.Verb+".",
                next.Mark==0?RoofTracks:next.At,Done(p.Tracks,CalfSites.Select(x=>(x.Mark,x.Verb))));
        }
        if(p.Shore!=0)
        {
            var next=ShoreSites.FirstOrDefault(x=>!x.Loose&&!p.Shore.HasFlag(x.Mark));
            Add("shore",p.ShoreKnown,
                next.Mark==0?"Comparez les relevés de l’ancien rivage.":next.Label+".",next.Mark==0?null:next.At,
                Done(p.Shore,ShoreSites.Where(x=>!x.Loose).Select(x=>(x.Mark,x.Label))),reward:p.ShoreKnown?"Broche isolante.":null);
        }
        if(p.SurveyMarks!=0)
        {
            var next=SurveySites.FirstOrDefault(x=>!p.SurveyMarks.HasFlag(x.Mark));
            Add("survey",p.ForestExplained,
                !p.SurveyMarks.HasFlag(Survey.Alignment)?"Examinez la table d’observation du belvédère des Crêtes.":next.Mark==0?"Comparez les observations dans le carnet.":next.Verb+".",
                p.SurveyMarks.HasFlag(Survey.Alignment)&&next.Mark!=0?next.At:null,Done(p.SurveyMarks,SurveySites.Select(x=>(x.Mark,x.Verb))));
        }
        if(p.Folds!=0)
        {
            var next=GroveSites.FirstOrDefault(x=>!p.Folds.HasFlag(x.Mark));
            Add("grove",p.Folds.HasFlag(Progress.Harvest),
                next.Mark==0?"Comparer les observations.":next.Verb+" dans le Bosquet.",next.Mark==0?null:next.At,
                Done(p.Folds,GroveSites.Select(x=>(x.Mark,x.Verb))));
        }
        if(p.Knocks!=0)
        {
            var required=BellSites.FirstOrDefault(x=>Progress.Answer.HasFlag(x.Mark)&&!p.Knocks.HasFlag(x.Mark));
            bool done=inventory.Collected(NativePrologueInventory.MaintenanceSite);
            Add("bell",done,
                required.Mark==0?"Revenez au treuil pour examiner le mécanisme.":required.Verb+".",required.Mark==0?WinchAt:required.At,
                Done(p.Knocks,BellSites.Select(x=>(x.Mark,x.Verb))));
        }
        if((p.Draft&(Station.Plate|Station.Fissure|Station.Lift|Station.Breath))!=0)
        {
            bool repaired=p.Draft.HasFlag(Station.Repaired);
            var next=WindSites.FirstOrDefault(x=>x.Mark!=Station.Repaired&&!p.Draft.HasFlag(x.Mark));
            Add("station",p.Draft.HasFlag(Station.Reported),
                repaired?"Présentez vos relevés à Moteno au laboratoire.":Progress.CanTune(p.Draft)?"Retournez au poste et restaurez son mécanisme.":next.Verb+".",
                repaired?NoOoluthLabLocation.DoorFoot:Progress.CanTune(p.Draft)?WindSites.Single(x=>x.Mark==Station.Repaired).At:next.Mark==0?null:next.At,
                Done(p.Draft,WindSites.Select(x=>(x.Mark,x.Verb))),ready:repaired);
        }
        if(p.Rubbings!=0||p.SurveyMarks.HasFlag(Survey.Fossil)||p.Draft.HasFlag(Station.Fissure)||(p.Shore&(Trace.Scale|Trace.Spiral))!=0)
        {
            var next=SeaSites.FirstOrDefault(x=>!p.Rubbings.HasFlag(x.Mark));
            Add("sea",p.SeaMatched,
                p.CanCompareSea?"Comparez les relevés dans le carnet.":next.Mark!=0?next.Label+".":"Complétez les relevés de fossiles et du rivage.",
                next.Mark==0?null:next.At,Done(p.Rubbings,SeaSites.Select(x=>(x.Mark,x.Label))));
        }
        if(p.GalleryNotes!=0)
        {
            var next=GallerySites.FirstOrDefault(x=>!p.GalleryNotes.HasFlag(x.Mark));
            bool compare=p.CanTraceGalleries;
            Add("galleries",p.GalleryNotes.HasFlag(Gallery.Compared),
                compare?"Comparez les traces des galeries dans le carnet.":next.Mark==0?"Complétez les relevés près de la ville.":next.Verb+".",
                compare||next.Mark==0?null:next.At,Done(p.GalleryNotes,GallerySites.Select(x=>(x.Mark,x.Verb))),
                !compare&&next.Mark==Gallery.Drift?"storm":null);
        }
        if(p.ConvoyNotes!=0||p.NurserySeen)
        {
            var next=ConvoySites.FirstOrDefault(x=>!p.ConvoyNotes.HasFlag(x.Mark));
            Add("convoy",p.RecognizedYoung,
                next.Mark==Convoy.Cleft?"Revenez près de la fissure pendant l’Obscurité.":next.Mark!=0?next.Verb+" pendant l’Obscurité.":"Observez les jeunes salamandres dans les bassins.",
                next.Mark==0?null:next.At,Done(p.ConvoyNotes,ConvoySites.Select(x=>(x.Mark,x.Verb))),"dark");
        }
        if(q.Knows("pump")||p.Studies.HasFlag(Study.Gauge))
            Add("pump",p.Studies.HasFlag(Study.Gauge),
                "Examinez les encoches de la règle près du levier.",PumpAt,p.Studies.HasFlag(Study.Gauge)?["Comprendre la pompe"]:["Repérer l’ancienne pompe"]);
        if((p.Studies&Progress.LeafPair)!=0)
            Add("studies",p.Studies.HasFlag(Progress.LeafPair),
                p.Studies.HasFlag(Study.Chalk)?"Examinez une feuille fendue dans le Bosquet.":"Relevez l’empreinte sur la craie des Crêtes.",
                p.Studies.HasFlag(Study.Chalk)?LeafAt:ChalkAt,Done(p.Studies,new[]{(Study.Chalk,"Relever la craie"),(Study.Leaf,"Observer la feuille")}));
        if(p.HunterGone)
            Add("hunter",true,"Le Guette-vase a été vaincu.",null,["Vaincre le Guette-vase"]);
        q.Synchronize(result);return result;
    }

    void SelectQuestFromMap(string id)
    {inventory.Quests.Select(id,ReadQuests());Checkpoint();}
    Vector2[] QuestRoute()
    {
        if(HotelActive||LabActive||pendingClimate!=null)return [];
        var target=mapQuestTarget;
        if(target?.Destination is not {} point||!cartography.IsObserved(point)||Foot.DistanceTo(point)>1800)return [];
        var plan=terrain.Path(pose,point);
        return plan.Length==0?[]:[Foot,..plan.Select(p=>p.Foot)];
    }
    void DrawQuestWorldMarker()
    {
        if(!CanExplore||!SeasonGuidanceUnlocked||pendingClimate!=null||cartography.IsOpen)return;
        var target=mapQuestTarget;
        if(target?.Destination is not {} point||!cartography.IsObserved(point)||Foot.DistanceTo(point)>1100)return;
        var screen=world.GetGlobalTransformWithCanvas()*point-new Vector2(0,83);
        if(!new Rect2(25,110,1620,650).HasPoint(screen))return;
        Vector2[] diamond=[screen+new Vector2(0,-17),screen+new Vector2(17,0),screen+new Vector2(0,17),screen+new Vector2(-17,0)];
        hud.DrawColoredPolygon(diamond,new Color("171527"));hud.DrawPolyline([..diamond,diamond[0]],new Color("ffe6a3"),2.8f,true);
        hud.DrawCircle(screen,4,new Color("ffe6a3"));
    }
    void RefreshQuestMarkers()
    {
        if(cartography==null)return;
        var entries=ReadQuests();
        var active=inventory.Quests.EffectiveActive(entries);
        mapQuestTarget=entries.FirstOrDefault(q=>q.Id==active&&q.Open&&q.State!=QuestState.Waiting);
        var markers=entries.Where(q=>q.Open&&q.Destination.HasValue)
            .Select(q=>new NoOoluthCartography.EventMarker("quest-"+q.Id,q.Title,q.Destination!.Value,true,
                terrain.Region(q.Destination.Value).RegionId,
                q.State==QuestState.Waiting?NoOoluthCartography.Access.Closed:NoOoluthCartography.Access.Open,
                q.State==QuestState.Ready?"?":q.State==QuestState.Waiting?"…":q.Id==active?"◆":"◇",
                inventory.Quests.IsFollowed(q.Id))).ToList();
        if(NativeProfile.NoOoluth.CityLabBriefed)
        {
            void Available(string id,Vector2 at)
            {
                if(entries.All(q=>q.Id!=id)&&cartography.IsObserved(at)&&terrain.Can(at))
                    markers.Add(new("quest-available-"+id,CampaignQuestCatalog.Require(id).Title,at,true,terrain.Region(at).RegionId,
                        NoOoluthCartography.Access.Open,"!"));
            }
            Available("pump",PumpAt);
            Available("calf",RoofTracks);
            Available("bell",PostAt);
            Available("shore",ShoreSites[0].At);
            Available("grove",PollenAt);
            Available("station",WindSites[0].At);
            if(currentClimate==NoOoluthWeather.Climate.Darkness)Available("convoy",WakeAt);
        }
        cartography.QuestRouteProvider=QuestRoute;cartography.QuestSelectedFromMap=SelectQuestFromMap;
        cartography.SetQuestEvents(markers,"quest-"+active,entries);
    }
}
