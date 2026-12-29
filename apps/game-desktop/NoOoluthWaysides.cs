using Godot;
using Study=NoOoluthProgress.FieldStudy;
using Sky=NoOoluthWeather.Climate;

public partial class NoOoluth
{
    enum Wayside { Slab, Pump, Chalk, Leaf }
    static readonly Vector2 SlabAt=new(6494,8220),PumpAt=new(3610,5315),
        ChalkAt=new(10864,787),LeafAt=new(13915,2440);
    // The fossil is painted above the walkable lip. Its silhouette and the dust
    // below it both accept a click, but always check the party's footing first.
    static readonly (Wayside Site,Vector2 Footing,Vector2 Detail)[] Waysides=[
        (Wayside.Slab,SlabAt,new(0,-12)),(Wayside.Pump,PumpAt,new(0,-48)),
        (Wayside.Chalk,ChalkAt,new(0,-204)),(Wayside.Leaf,LeafAt,new(0,-52))];
    bool pumpLeverDown;
    bool FieldOpen=>SeasonGuidanceUnlocked&&!LabActive&&!HotelActive;
    bool CacheEmpty=>inventory.Collected(NativePrologueInventory.LamplighterCache);
    bool GaugeRead=>NativeProfile.NoOoluth.Studies.HasFlag(Study.Gauge);
    bool CanHoldFloat=>FieldOpen&&arts.ContextOwner=="mina"&&!GaugeRead;
    bool LiftFloat=>CanHoldFloat&&arts.Contains(Foot,PumpAt);
    bool SlabLit=>veil.Active&&ExplorationVeil.Contains(Foot,SlabAt);
    bool AtSlabEdge=>Foot.Y<=SlabAt.Y-25||Mathf.Abs(Foot.X-SlabAt.X)>=42;
    bool SideView=>Mathf.Abs(Foot.X-ChalkAt.X)>=38;
    bool AtWayside(Wayside site,Vector2 at)=>Height==NoOoluthTerrain.Ground&&
        (Foot.DistanceSquaredTo(at)<110*110||site==Wayside.Pump&&LiftFloat||site==Wayside.Slab&&SlabLit)&&
        terrain.Segment(pose,at,out var hit,2)&&hit.Height==Height;
    void DrawWaysideHint()
    {
        if(!CanExplore||!FieldOpen||pendingClimate!=null||basinNoticeTimer>0)return;
        foreach(var (site,at,_) in Waysides)
        {
            if(!AtWayside(site,at))continue;
            string label=site switch
            {
                Wayside.Slab when CacheEmpty=>"Relire le signe du veilleur",
                Wayside.Slab when SlabLit=>"Lire les coches au Voile",
                Wayside.Slab=>"Examiner la dalle sèche",
                Wayside.Pump when GaugeRead=>"Relire les graduations",
                Wayside.Pump when LiftFloat=>"Tenir le flotteur · Télékinésie",
                Wayside.Pump=>"Actionner la pompe",
                Wayside.Chalk=>"Observer la craie",
                _=>"Retourner la feuille"
            };
            NativeUi.DrawBubble(hud,new((hud.Size.X-486)/2,hud.Size.Y-128),486,"E · "+label);
            return;
        }
    }
    bool InspectWayside(Vector2? click=null)
    {
        if(!CanExplore||!FieldOpen||pendingClimate!=null)return false;
        foreach(var (site,at,offset) in Waysides)
        {
            if(click is {} point&&point.DistanceTo(at)>66&&point.DistanceTo(at+offset)>80)continue;
            if(!AtWayside(site,at))continue;
            bool lift=site==Wayside.Pump&&LiftFloat;
            bool lit=site==Wayside.Slab&&SlabLit;
            StopMovement();arts.CancelContext();basinNoticeTimer=0;
            switch(site)
            {
                case Wayside.Slab:InspectSlab(lit);break;
                case Wayside.Pump:InspectPump(lift);break;
                case Wayside.Chalk when !SideView:
                    GroveTalk("Satyr","De face, la poudre cache le creux. Fais un pas le long de la paroi, vers la droite ou la gauche.");break;
                default:SketchLeaf(site==Wayside.Chalk?Study.Chalk:Study.Leaf);break;
            }
            return true;
        }
        return false;
    }
    void InspectSlab(bool lit)
    {
        if(CacheEmpty)
        {
            GroveTalk("Mina","Le dessin est à l’envers. En repartant vers la forêt, on reconnaît le Premier toit, à l’ouest.");return;
        }
        if(!lit&&!AtSlabEdge)
        {
            GroveTalk("Mina","Celle-ci est sèche. Quelque chose dépasse sous le rebord… Décalons-nous vers le muret, ou essaie le Voile.");return;
        }
        GroveTalk("Satyr",(lit?"Le Voile révèle":"La lumière rasante révèle")+" les coches de l’allumeur. Une par lanterne. Sous la dernière, une réserve pour les longues rondes.",
            ("Ouvrir la niche",()=>
            {
                if(inventory.Collect(NativePrologueInventory.LamplighterCache)==null){CloseGrove();return;}
                Checkpoint();
                GroveTalk("Mina","Une herbe médicinale ! Et sous le couvercle, le dessin du Premier toit. Il fallait tourner le dos à la ville pour le reconnaître.");
            }),("La laisser",CloseGrove));
    }
    void InspectPump(bool lift)
    {
        if(inventory.Quests.Discover("pump"))Checkpoint();
        if(GaugeRead){ReadGauge();return;}
        if(lift&&inventory.TryApplyContextualArt("mina","move-heavy-object",()=>NativeProfile.NoOoluth.RecordStudy(Study.Gauge)))
        {
            Checkpoint();ReadGauge();return;
        }
        GroveTalk("Mina",(lift?"Je manque de mana. Essayons à la main. ":"")+"Le tuyau s’arrête dans la flaque. Le flotteur frotte le bois. Une seule des encoches est polie par la corde.",
            ("Abaisser le levier",LowerLever),("Partir",CloseGrove));
    }
    void LowerLever()
    {
        GroveTalk("Mina","L’eau descend. En haut, la corde est sèche. Au milieu, le bois luit. En bas, il reste de la vase. Où caler le flotteur ?",
            ("En haut",Slip),("Au milieu",()=>
            {
                if(NativeProfile.NoOoluth.RecordStudy(Study.Gauge))Checkpoint();
                ReadGauge();
            }),("En bas",Slip));
        pumpLeverDown=true;
        void Slip()=>GroveTalk("Mina","La corde glisse et la flaque se remplit. Le levier est revenu en place.",
            ("Réessayer",LowerLever),("Plus tard",CloseGrove));
    }
    void ReadGauge()
    {
        GroveTalk("Satyr","Trois mains sur la règle. La plus petite atteint à peine le premier trait. « Quand l’eau rend la marche, à toi de prendre la relève. »",
            ("Regarder la flaque",()=>GroveTalk("Mina",currentClimate==Sky.Transition?
                "La marche se reflète dans l’eau. Regarde au nord, vers le Lit des ammonites !":
                "La marche dessinée ici est au nord. Revenons à la Transition, quand l’eau se retire. Je la recopie dans le carnet.")));
    }
    void SketchLeaf(Study mark)
    {
        var p=NativeProfile.NoOoluth;
        if(p.RecordStudy(mark))Checkpoint();
        GroveTalk("Satyr",p.Studies.HasFlag(NoOoluthProgress.LeafPair)?
            "Voilà la même échancrure, jusque dans la nervure brisée. Sur la craie, la feuille n’a laissé que du vide. Regarde les deux dessins dans le carnet.":
            mark==Study.Chalk?"La poudre rouge laisse une forme blanche au pied de la coquille. Je trace son contour. Cherchons ce qui manque parmi les membranes du Bosquet.":
            "Une feuille fendue en son milieu. Je dessine le revers. Le pollen emporté vers les Crêtes pourrait en avoir gardé l’empreinte.");
    }
}
