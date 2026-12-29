using Godot;
using Station=NoOoluthProgress.Station;
using Sky=NoOoluthWeather.Climate;

public partial class NoOoluth
{
    internal const string StationPlate="res://assets/notebook/poste.webp";
    static readonly (Station Mark,Vector2 At,string Verb)[] WindSites=[
        (Station.Plate,new(9147,5238),"Lire la plaque de cuivre"),
        (Station.Fissure,new(6645,5388),"Examiner la fissure"),
        (Station.Lift,new(11044,5183),"Chercher le point d’envol"),
        (Station.Repaired,new(11850,5272),"Examiner le poste"),
        (Station.Breath,new(12090,5120),"Guetter le souffle des pierres")];
    static Station WindNotes=>NativeProfile.NoOoluth.Draft;
    static bool StationFixed=>WindNotes.HasFlag(Station.Repaired);
    static bool StationReported=>WindNotes.HasFlag(Station.Reported);
    bool stationReport;
    int stationFacing;
    static void RememberFlank(string id)
    {
        if((WindNotes&(Station.WestFirst|Station.EastFirst))==0)
            NativeProfile.NoOoluth.ReadStation(id=="massif"?Station.WestFirst:Station.EastFirst);
    }
    Vector2 StationView(Vector2 span)=>stationFacing==0||reduced?Vector2.Zero:new(span.X*.19f*stationFacing,-span.Y*.04f);
    static string[] StationDebrief()=>[
        WindNotes.HasFlag(Station.WestFirst)?
            "Vous êtes arrivés par l’ouest ? Cette poudre blanche sur le relevé… On la retrouvait jusque dans nos poches, au retour de la faille.":
            "Vous êtes arrivés par l’est ? Les Écorchebrumes savaient déjà où l’air ressortait. Nous, il nous a fallu trois hivers pour le comprendre.",
        "Cette encoche en biais, c’est la mienne. Soria avait taillé la pièce trop large. On l’a limée à deux, sous l’orage, à la lueur d’une seule lampe.",
        "Quand les tours perdaient le ciel, on écoutait le sol pour rentrer. Je garderai votre relevé avec les nôtres. Mes sept jours de prévisions ne disent jamais si une galerie respire encore."];
    internal static string StationClue(Station s)=>
        s.HasFlag(Station.Reported)?"Relevé confié à Moteno. L’abri du Flanc est reste relié au poste.":
        s.HasFlag(Station.Repaired)?"Lire les passages à l’abri du Flanc est ou porter le relevé à Moteno.":
        !s.HasFlag(Station.Plate)?"Examiner les trois tuyaux au pied des marches du massif.":
        !NoOoluthProgress.CanTune(s)?"Suivre le cuivre vers l’ouest ou les traces d’envol à l’est.":
        "Replacer la lamelle au poste, juste à l’ouest de l’abri du Flanc est.";
    bool AtWindSite(Vector2 at)=>Height==NoOoluthTerrain.Ground&&Foot.DistanceSquaredTo(at)<98*98&&
        terrain.Segment(pose,at,out _,2);
    void DrawStationHint()
    {
        if(!SeasonGuidanceUnlocked||!CanExplore||pendingClimate!=null||basinNoticeTimer>0)return;
        foreach(var (mark,at,verb) in WindSites)
        {
            if(!AtWindSite(at))continue;
            string label=mark==Station.Repaired&&StationFixed?"Écouter le poste":verb;
            NativeUi.DrawBubble(hud,new((hud.Size.X-478)/2,hud.Size.Y-128),478,"E · "+label);
            return;
        }
    }
    void FaceFlank(int side)
    {
        GroveTalk("Mina",side<0?"Le ruban pointe vers l’ouest. Regarde la poussière, là où le tuyau s’enfonce dans la paroi.":
            "À l’est, les griffes ont rayé la pierre. Comment font-ils pour s’envoler sans battre des ailes ?");
        stationFacing=side;
    }
    void TuneStation()
    {
        if(StationFixed)
        {
            SoundPost(true);
            GroveTalk("Satyr","Un souffle régulier. L’autre extrémité de la conduite donne sur l’abri du Flanc est.");
            return;
        }
        if(!NoOoluthProgress.CanTune(WindNotes))
        {
            GroveTalk("Mina","Une lamelle est tombée dans le coffret. Deux fentes ont la même largeur. "+StationClue(WindNotes));
            return;
        }
        GroveTalk("Mina","La lamelle doit vibrer là où le souffle entre. Dans quelle fente la glisser ?",
            ("En haut",()=>
            {
                SoundPost(false);
                GroveTalk("Mina","Elle se plaque contre le bois. L’air sort par ici. Cherchons plutôt où il entre.",
                    ("Réessayer",TuneStation),("Plus tard",CloseGrove));
            }),
            ("En bas",()=>
            {
                if(!NativeProfile.NoOoluth.ReadStation(Station.Repaired)){CloseGrove();return;}
                SoundPost(true);Checkpoint();
                GroveTalk(NativeProfile.DisplayName,"Je cherchais un chemin vers le haut. Eux, ils cherchaient comment rentrer.",
                    ("Relever la marque",()=>GroveTalk("Satyr","Un S, puis un M entaillé de travers. L’abri à l’est reçoit le signal. Montrons ce relevé à Moteno.")));
            }),("Plus tard",CloseGrove));
    }
    bool InspectStation(Vector2? click=null)
    {
        if(!CanExplore||!SeasonGuidanceUnlocked||pendingClimate!=null)return false;
        foreach(var (mark,at,_) in WindSites)
        {
            if(click is {} point&&point.DistanceTo(at)>109||!AtWindSite(at))continue;
            StopMovement();arts.CancelContext();basinNoticeTimer=0;
            if(mark==Station.Repaired){TuneStation();return true;}
            bool reveal=mark==Station.Fissure&&veil.Active&&ExplorationVeil.Contains(Foot,at);
            bool changed=NativeProfile.NoOoluth.ReadStation(mark);
            if(reveal)changed|=NativeProfile.NoOoluth.ReadStation(Station.Veil);
            if(changed)Checkpoint();
            if(mark==Station.Plate)
                GroveTalk("Satyr",NativeProfile.NoOoluth.GalleryNotes!=0?
                    "Une autre flèche, sous la plaque ! À la hauteur des pilotis. Elle pointe vers le bureau de Moteno, en ville.":
                    "« Ciel couvert. » La flèche est horizontale. Les trois tuyaux regardent le sol. Le Palais a disparu derrière la falaise.",
                    ("Vers l’ouest",()=>FaceFlank(-1)),("Vers l’est",()=>FaceFlank(1)),("Rester ici",CloseGrove));
            else if(mark==Station.Breath)
                GroveTalk("Mina",currentClimate is Sky.Calm or Sky.Drought or Sky.Transition?
                    "Les cailloux se soulèvent ensemble. Des Cuirassés de tuf ! Passons au large de leur museau.":
                    "Des empreintes de plaques dans le tuf. Au milieu, deux petits cratères de la taille de mes poings.");
            else
            {
                string detail=mark==Station.Fissure?
                    "Au ras du sol, la fissure aspire la poudre blanche. Le froid me mord les doigts.":
                    "Les griffes s’arrêtent au bord. L’air entre au pied de la roche et ressort en haut, assez fort pour porter un planeur.";
                if(mark==Station.Fissure&&currentClimate==Sky.Drought)detail+=" Une veine de craie remonte la faille vers les fossiles.";
                if(reveal)detail+=" Le Voile révèle une conduite sous l’écorce de pierre.";
                GroveTalk(NativeProfile.DisplayName,detail+" "+StationClue(WindNotes));
            }
            return true;
        }
        return false;
    }

    // Only reuse the journal's observed, currently resolved crossings. A reading
    // must not reveal a new route, move a pin or advance the season clock.
    string[] LocalReadings()
    {
        static bool Local(string id)=>id is "massif" or "massif-2" or "massif-3" or "t9";
        return (from p in regionalRegistry.Traversals.Passages
                where Local(p.From)||Local(p.To)
                join t in trails on p.RouteId equals t.Id
                where t.Kind==TrailKind.Crossing
                orderby t.Title
                select t.Title+" · "+t.Status).ToArray();
    }
    void ReadLocalPassages()
    {
        var lines=LocalReadings();
        if(lines.Length==0){GroveTalk("Flanc est","Le souffle arrive au foyer. Aucun passage du massif n’est encore noté dans le carnet.");return;}
        void Page(int i)
        {
            if(i+1==lines.Length){GroveTalk("Flanc est",lines[i]);return;}
            GroveTalk("Flanc est",lines[i],("Passage suivant",()=>Page(i+1)),("Fermer",CloseGrove));
        }
        Page(0);
    }
}
