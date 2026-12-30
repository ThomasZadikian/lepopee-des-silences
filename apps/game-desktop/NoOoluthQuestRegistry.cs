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
    List<QuestEntry> ReadQuests()
    {
        var p=NativeProfile.NoOoluth;
        var q=inventory.Quests;
        string objective=(!p.OpeningComplete)?"Rejoindre le belvédère d’arrivée":
            p.CityLabBriefed?"Chercher Hizumi en découvrant la Jungle":LabActive?"Parler à Moteno":CurrentCityObjective;
        Vector2? mainAt=p.MinaDreamWakeFinished&&!p.CityLabBriefed&&!LabActive?NoOoluthLabLocation.DoorFoot:null;
        List<QuestEntry> result=[new(QuestTracking.Main,p.OpeningComplete?"Chercher Hizumi":QuestRegistry.DepthsTitle,QuestKind.Main,QuestState.InProgress,
            p.OpeningComplete?"L’œil a emporté Hizumi. Il nous faut comprendre ce monde et retrouver sa trace.":QuestRegistry.DepthsContext,
            objective,!p.OpeningComplete?[..QuestRegistry.DepthsSteps(inventory),"Rejoindre No’Ooluth"]:p.CityLabBriefed?["Trouver un abri","Rencontrer les habitants","Apprendre à lire le calendrier des saisons"]:p.MinaDreamWakeFinished?["Trouver un abri","Rencontrer les habitants"]:[],Reward:!p.OpeningComplete?CampaignRewards.DepthsChapter.Description:null,Destination:mainAt,Place:mainAt!=null?"Capitale · Laboratoire":null)];
        QuestRegistry.AppendPrologueHistory(result,inventory,"No’Ooluth",depthsComplete:p.OpeningComplete);
        if(!p.CityLabBriefed)return result;
        // Exact positions are the authored interaction anchors. The cartographic
        // overlay will never display them until their atlas cell is observed.
        void Add(string id,string title,QuestKind kind,bool done,string story,string next,Vector2? at,string[] completed,
            string? required=null,bool ready=false,string? reward=null)
        {
            bool waiting=!done&&required!=null&&p.Climate!=required;
            string? condition=required==null?null:"Saison requise : "+SeasonLabel(NoOoluthWeather.FromKey(required));
            result.Add(new(id,title,kind,done?QuestState.Complete:waiting?QuestState.Waiting:ready?QuestState.Ready:QuestState.InProgress,
                story,done?"Enquête terminée.":next,completed,condition,reward,at));
        }
        string[] Done<T>(T flags,IEnumerable<(T Mark,string Label)> steps) where T:Enum
            =>steps.Where(s=>flags.HasFlag(s.Mark)).Select(s=>s.Label).ToArray();
        if(p.Tracks!=0)
        {
            var next=CalfSites.FirstOrDefault(x=>x.Mark!=Track.Thorns&&!p.Tracks.HasFlag(x.Mark));
            Add("calf","Le sentier des petits",QuestKind.Secondary,p.DrawingRead,
                "De petites empreintes longent les grandes. Les anciennes lanternes portent aussi un dessin étrange.",
                next.Mark==0?"Revenez à la lanterne du Premier toit et dépliez le dessin.":next.Verb+".",
                next.Mark==0?RoofTracks:next.At,Done(p.Tracks,CalfSites.Select(x=>(x.Mark,x.Verb))));
        }
        if(p.Shore!=0)
        {
            var next=ShoreSites.FirstOrDefault(x=>!x.Loose&&!p.Shore.HasFlag(x.Mark));
            Add("shore","Le rivage absent",QuestKind.Secondary,p.ShoreKnown,
                "Des marques de hauteur et des gravures semblent dessiner l’ancien bord de la mer.",
                next.Mark==0?"Comparez les relevés de l’ancien rivage.":next.Label+".",next.Mark==0?null:next.At,
                Done(p.Shore,ShoreSites.Where(x=>!x.Loose).Select(x=>(x.Mark,x.Label))),reward:p.ShoreKnown?"Broche isolante.":null);
        }
        if(p.SurveyMarks!=0)
        {
            var next=SurveySites.FirstOrDefault(x=>!p.SurveyMarks.HasFlag(x.Mark));
            Add("survey","La ligne qui marchait",QuestKind.Secondary,p.ForestExplained,
                "Les silhouettes relevées par les arpenteurs ne coïncident pas toujours. Satyr veut comprendre ce qui s’est déplacé.",
                !p.SurveyMarks.HasFlag(Survey.Alignment)?"Examinez la table d’observation du belvédère des Crêtes.":next.Mark==0?"Comparez les observations dans le carnet.":next.Verb+".",
                p.SurveyMarks.HasFlag(Survey.Alignment)&&next.Mark!=0?next.At:null,Done(p.SurveyMarks,SurveySites.Select(x=>(x.Mark,x.Verb))));
        }
        if(p.Folds!=0)
        {
            var next=GroveSites.FirstOrDefault(x=>!p.Folds.HasFlag(x.Mark));
            Add("grove","Les arbres qui respirent",QuestKind.Mystery,p.Folds.HasFlag(Progress.Harvest),
                "Les membranes du Bosquet réagissent les unes aux autres. Leurs mouvements suivent peut-être un ordre.",
                next.Mark==0?"Comparer les observations.":next.Verb+" dans le Bosquet.",next.Mark==0?null:next.At,
                Done(p.Folds,GroveSites.Select(x=>(x.Mark,x.Verb))));
        }
        if(p.Knocks!=0)
        {
            var required=BellSites.FirstOrDefault(x=>Progress.Answer.HasFlag(x.Mark)&&!p.Knocks.HasFlag(x.Mark));
            bool done=inventory.Collected(NativePrologueInventory.MaintenanceSite);
            Add("bell","La cloche d’en dessous",QuestKind.Mystery,done,
                "La cloche des Pilotis a sonné sans personne près du battant. Des rides dans l’eau trahissent peut-être l’origine du bruit.",
                required.Mark==0?"Revenez au treuil pour examiner le mécanisme.":required.Verb+".",required.Mark==0?WinchAt:required.At,
                Done(p.Knocks,BellSites.Select(x=>(x.Mark,x.Verb))));
        }
        if((p.Draft&(Station.Plate|Station.Fissure|Station.Lift|Station.Breath))!=0)
        {
            bool repaired=p.Draft.HasFlag(Station.Repaired);
            var next=WindSites.FirstOrDefault(x=>x.Mark!=Station.Repaired&&!p.Draft.HasFlag(x.Mark));
            Add("station","Le poste sans sommet",QuestKind.Secondary,p.Draft.HasFlag(Station.Reported),
                "Un ancien poste d’observation est hors service. Les plaques et les relevés de vent aideront à le remettre en état.",
                repaired?"Présentez vos relevés à Moteno au laboratoire.":Progress.CanTune(p.Draft)?"Retournez au poste et restaurez son mécanisme.":next.Verb+".",
                repaired?NoOoluthLabLocation.DoorFoot:Progress.CanTune(p.Draft)?WindSites.Single(x=>x.Mark==Station.Repaired).At:next.Mark==0?null:next.At,
                Done(p.Draft,WindSites.Select(x=>(x.Mark,x.Verb))),ready:repaired);
        }
        if(p.Rubbings!=0||p.SurveyMarks.HasFlag(Survey.Fossil)||p.Draft.HasFlag(Station.Fissure)||(p.Shore&(Trace.Scale|Trace.Spiral))!=0)
        {
            var next=SeaSites.FirstOrDefault(x=>!p.Rubbings.HasFlag(x.Mark));
            Add("sea","La mer au-dessus des arbres",QuestKind.Expedition,p.SeaMatched,
                "Des fossiles et des relevés d’eau suggèrent qu’une mer occupait autrefois cette région.",
                p.CanCompareSea?"Comparez les relevés dans le carnet.":next.Mark!=0?next.Label+".":"Complétez les relevés de fossiles et du rivage.",
                next.Mark==0?null:next.At,Done(p.Rubbings,SeaSites.Select(x=>(x.Mark,x.Label))));
        }
        if(p.GalleryNotes!=0)
        {
            var next=GallerySites.FirstOrDefault(x=>!p.GalleryNotes.HasFlag(x.Mark));
            bool compare=p.CanTraceGalleries;
            Add("galleries","La ville vue d’en haut",QuestKind.Expedition,p.GalleryNotes.HasFlag(Gallery.Compared),
                "Les traces de l’ancienne ville ne sont visibles que depuis certains passages de la forêt.",
                compare?"Comparez les traces des galeries dans le carnet.":next.Mark==0?"Complétez les relevés près de la ville.":next.Verb+".",
                compare||next.Mark==0?null:next.At,Done(p.GalleryNotes,GallerySites.Select(x=>(x.Mark,x.Verb))),
                !compare&&next.Mark==Gallery.Drift?"storm":null);
        }
        if(p.ConvoyNotes!=0||p.NurserySeen)
        {
            var next=ConvoySites.FirstOrDefault(x=>!p.ConvoyNotes.HasFlag(x.Mark));
            Add("convoy","Le convoi des salamandres",QuestKind.Expedition,p.RecognizedYoung,
                "De petites lueurs suivent un chemin invisible aux autres heures. En suivant leurs traces, nous pourrions comprendre où elles vont.",
                next.Mark==Convoy.Cleft?"Revenez près de la fissure pendant l’Obscurité.":next.Mark!=0?next.Verb+" pendant l’Obscurité.":"Observez les jeunes salamandres dans les bassins.",
                next.Mark==0?null:next.At,Done(p.ConvoyNotes,ConvoySites.Select(x=>(x.Mark,x.Verb))),"dark");
        }
        if(q.Knows("pump")||p.Studies.HasFlag(Study.Gauge))
            Add("pump","La pompe des Vannes",QuestKind.Secondary,p.Studies.HasFlag(Study.Gauge),
                "Des marques sur la règle de la pompe pourraient indiquer comment les gardiens utilisaient le flotteur.",
                "Examinez les encoches de la règle près du levier.",PumpAt,p.Studies.HasFlag(Study.Gauge)?["Comprendre la pompe"]:["Repérer l’ancienne pompe"]);
        if((p.Studies&Progress.LeafPair)!=0)
            Add("studies","Les croquis des gardiens",QuestKind.Secondary,p.Studies.HasFlag(Progress.LeafPair),
                "Un dessin de feuille et une empreinte sur la craie se ressemblent. Comparons-les.",
                p.Studies.HasFlag(Study.Chalk)?"Examinez une feuille fendue dans le Bosquet.":"Relevez l’empreinte sur la craie des Crêtes.",
                p.Studies.HasFlag(Study.Chalk)?LeafAt:ChalkAt,Done(p.Studies,new[]{(Study.Chalk,"Relever la craie"),(Study.Leaf,"Observer la feuille")}));
        if(p.HunterGone)
            Add("hunter","Le Guette-vase",QuestKind.Hunt,true,"Une créature guette les voyageurs dans le marais.","Le Guette-vase a été vaincu.",null,["Vaincre le Guette-vase"]);
        return result;
    }

    void SelectQuestFromMap(string id)
    {inventory.Quests.Select(id,ReadQuests());Checkpoint();}
    Vector2[] QuestRoute()
    {
        if(HotelActive||LabActive||pendingClimate!=null)return [];
        var entries=ReadQuests();
        var target=entries.FirstOrDefault(q=>q.Id==inventory.Quests.EffectiveActive(entries)&&q.Open&&q.State!=QuestState.Waiting);
        if(target?.Destination is not {} point||!cartography.IsObserved(point)||Foot.DistanceTo(point)>1800)return [];
        var plan=terrain.Path(pose,point);
        return plan.Length==0?[]:[Foot,..plan.Select(p=>p.Foot)];
    }
    void DrawQuestWorldMarker()
    {
        if(!CanExplore||!SeasonGuidanceUnlocked||pendingClimate!=null||cartography.IsOpen)return;
        var entries=ReadQuests();
        var target=entries.FirstOrDefault(q=>q.Id==inventory.Quests.EffectiveActive(entries)&&q.Open&&q.State!=QuestState.Waiting);
        if(target?.Destination is not {} point||!cartography.IsObserved(point)||Foot.DistanceTo(point)>1100)return;
        var screen=world.GetGlobalTransformWithCanvas()*point-new Vector2(0,83);
        if(!new Rect2(25,110,1620,650).HasPoint(screen))return;
        Vector2[] diamond=[screen+new Vector2(0,-12),screen+new Vector2(12,0),screen+new Vector2(0,12),screen+new Vector2(-12,0)];
        hud.DrawColoredPolygon(diamond,new Color("1b1322"));hud.DrawPolyline([..diamond,diamond[0]],NativeUi.Gold,2,true);
    }
    void RefreshQuestMarkers()
    {
        if(cartography==null)return;
        var entries=ReadQuests();
        var active=inventory.Quests.EffectiveActive(entries);
        var markers=entries.Where(q=>q.Open&&q.Destination.HasValue)
            .Select(q=>new NoOoluthCartography.EventMarker("quest-"+q.Id,q.Title,q.Destination!.Value,true,
                terrain.Region(q.Destination.Value).RegionId,
                q.State==QuestState.Waiting?NoOoluthCartography.Access.Closed:NoOoluthCartography.Access.Open,
                q.State==QuestState.Ready?"?":q.State==QuestState.Waiting?"…":q.Id==active?"◆":"◇",
                inventory.Quests.IsFollowed(q.Id))).ToList();
        if(NativeProfile.NoOoluth.CityLabBriefed)
        {
            void Available(string id,string name,Vector2 at)
            {
                if(entries.All(q=>q.Id!=id)&&cartography.IsObserved(at)&&terrain.Can(at))
                    markers.Add(new("quest-available-"+id,name,at,true,terrain.Region(at).RegionId,
                        NoOoluthCartography.Access.Open,"!"));
            }
            Available("pump","La pompe des Vannes",PumpAt);
            Available("calf","Le sentier des petits",RoofTracks);
            Available("bell","La cloche d’en dessous",PostAt);
            Available("shore","Le rivage absent",ShoreSites[0].At);
            Available("grove","Les arbres qui respirent",PollenAt);
            Available("station","Le poste sans sommet",WindSites[0].At);
            if(currentClimate==NoOoluthWeather.Climate.Darkness)Available("convoy","Le convoi des salamandres",WakeAt);
        }
        cartography.QuestRouteProvider=QuestRoute;cartography.QuestSelectedFromMap=SelectQuestFromMap;
        cartography.SetQuestEvents(markers,"quest-"+active,entries);
    }
}
