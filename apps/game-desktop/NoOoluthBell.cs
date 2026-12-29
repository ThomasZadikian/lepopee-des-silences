using Godot;
using Bell=NoOoluthProgress.Bell;

public partial class NoOoluth
{
    internal const string BellPlate="res://assets/notebook/pilotis.webp";
    internal static AtlasTexture BasketIcon()
    {
        var art=GD.Load<Texture2D>(BellPlate);
        return new(){Atlas=art,Region=new Rect2(art.GetSize()*new Vector2(.45f,.491f),art.GetSize()*new Vector2(.1f,.2f))};
    }
    static readonly Vector2 PostAt=new(11820,8167),WinchAt=new(11800,7220);
    static readonly (Bell Mark,Vector2 At,string Level,string Verb)[] BellSites=[
        (Bell.Striker,PostAt,NoOoluthTerrain.Ground,"Actionner le battant"),
        (Bell.Terrace,new(14389,8166),NoOoluthTerrain.Ground,"Suivre la ride sur l’eau"),
        (Bell.Below,new(16813,8545),NoOoluthTerrain.Ground,"Écouter sous l’arche"),
        (Bell.Above,new(16813,7802),NoOoluthTerrain.Upper,"Suivre les gouttes"),
        (Bell.Ravine,new(17024,7033),NoOoluthTerrain.Ground,"Examiner l’attache"),
        (Bell.Weaver,WinchAt,NoOoluthTerrain.Ground,"Observer le treuil")];
    Bell Heard=>NativeProfile.NoOoluth.Knocks;
    bool HasPin=>inventory.Collected(NativePrologueInventory.MaintenanceSite);
    bool ReadyBasket=>!HasPin&&Heard.HasFlag(NoOoluthProgress.Answer);
    bool CanHoldBell=>SeasonGuidanceUnlocked&&!HotelActive&&!LabActive&&arts.ContextOwner=="mina"&&!HasPin&&!Heard.HasFlag(Bell.Held);
    bool LiftStriker=>CanHoldBell&&arts.Contains(Foot,WinchAt);
    bool AtBell(Bell mark,Vector2 at,string level)=>Height==level&&
        (Foot.DistanceSquaredTo(at)<98*98||mark==Bell.Weaver&&LiftStriker)&&terrain.Segment(pose,at,out var end,2)&&end.Height==level;
    internal static string BellClue(Bell marks)=>
        !marks.HasFlag(Bell.Striker)?"Actionner le battant à l’ouest de l’abri des Pilotis.":
        !marks.HasFlag(Bell.Below)?"À l’est des Terrasses, chercher le fil sous l’arche.":
        !marks.HasFlag(Bell.Above)?"Revenir par la rampe et regarder du haut de l’arche.":
        !marks.HasFlag(Bell.Weaver)?"Remonter la corde au nord des Pilotis, sous la Voûte.":
        marks.HasFlag(Bell.Held)?"Battant calé · Descendre le panier à la Voûte ou aux Pilotis.":
        "Panier facultatif · Manivelle des Pilotis ou Télékinésie sous la Voûte.";
    bool NoteBell(Bell mark)
    {
        bool solved=Heard.HasFlag(NoOoluthProgress.Answer);
        if(!NativeProfile.NoOoluth.Hear(mark))return false;
        Checkpoint();
        return !solved&&ReadyBasket;
    }
    void OfferBasket()
    {
        GroveTalk("Satyr","La corde du panier est prise dans le fil. On peut libérer le contrepoids sans défaire la toile.",
            ("Descendre le panier",()=>
            {
                if(!ReadyBasket||inventory.Collect(NativePrologueInventory.MaintenanceSite)==null){CloseGrove();return;}
                basketStart=clock;Checkpoint();
                GroveTalk("Mina","Une goupille de rechange ! Le papier qui l’entoure, c’est le dessin de la plateforme. J’en garde une copie dans le carnet.");
            }),("Le laisser",CloseGrove));
    }
    void ShowAnswer()
    {
        GroveTalk("Satyr","C’était un appel de chantier. Et dire que les ouvriers ont peut-être attendu une réponse humaine pendant des années…",
            ("Continuer",()=>
            {
                if(Heard.HasFlag(Bell.Held)&&arts.Contains(Foot,WinchAt)||Foot.DistanceTo(PostAt)<100)OfferBasket();
                else GroveTalk("Mina",BellClue(Heard));
            }));
    }
    void InspectWinch(bool hold)
    {
        void Watch(bool flee,bool held)
        {
            PlayBell(Bell.Weaver,flee,held,()=>
            {
                bool gone=Heard.HasFlag(Bell.Fled);
                bool solved=NoteBell(flee?Bell.Fled:held?Bell.Weaver|Bell.Held:Bell.Weaver);
                string words=flee?"Il a filé ! Un brin est resté sur le treuil. On peut encore l’examiner.":
                    held?"Je tiens le battant. Il ne bouge pas… et pourtant, trois coups ! ":"La plateforme est déserte. ";
                if(!flee)words+=gone?"Le fil abandonné est de la soie de Tisseur. Chaque traction fait cogner le bois.":
                    "Un Tisseur retend sa toile. À chaque geste, la corde heurte un pieu.";
                if(!flee&&!Heard.HasFlag(NoOoluthProgress.Answer))words+=" "+BellClue(Heard);
                GroveTalk("Mina",words,("Continuer",solved?ShowAnswer:held&&ReadyBasket?OfferBasket:CloseGrove));
            });
        }
        if(hold&&inventory.TryApplyContextualArt("mina","move-heavy-object",()=>true)){Watch(false,true);return;}
        if(Heard.HasFlag(Bell.Held)&&ReadyBasket){OfferBasket();return;}
        if(Heard.HasFlag(Bell.Fled)||Heard.HasFlag(Bell.Weaver)){Watch(false,false);return;}
        GroveTalk("Mina",hold?"Il me manque du mana. On peut observer d’ici et tourner la manivelle aux Pilotis.":
            "Le battant tremble. Si je le bloque par Télékinésie, est-ce que les coups vont cesser ?",
            ("Observer",()=>Watch(false,false)),("Approcher",()=>Watch(true,false)),("Partir",CloseGrove));
    }
    bool ReadBell(Vector2? click=null)
    {
        if(!CanExplore||!SeasonGuidanceUnlocked||pendingClimate!=null)return false;
        foreach(var (mark,at,level,_) in BellSites)
        {
            if(click is {} point&&point.DistanceTo(at)>110||!AtBell(mark,at,level))continue;
            bool lift=mark==Bell.Weaver&&LiftStriker;
            StopMovement();arts.CancelContext();basinNoticeTimer=0;
            if(mark==Bell.Weaver){InspectWinch(lift);return true;}
            if(mark==Bell.Striker&&ReadyBasket){OfferBasket();return true;}
            bool fibres=mark is Bell.Above or Bell.Below or Bell.Ravine&&veil.Active&&ExplorationVeil.Contains(Foot,at);
            PlayBell(mark,false,false,()=>
            {
                bool solved=NoteBell(fibres?mark|Bell.Fibres:mark);
                if(mark==Bell.Striker&&!Heard.HasFlag(NoOoluthProgress.Answer))
                {
                    GroveTalk("Satyr","« Si le dessous répond, restez en haut. » Trois coups. La vieille corde des ouvriers se divise au pied du poteau.",
                        ("Suivre l’onde",()=>GroveTalk("Mina","À l’est, une ride traverse la flaque des Terrasses. Elle file vers les Arches.")),
                        ("Suivre la corde",()=>GroveTalk("Satyr","L’autre bout remonte plein nord, sous la Voûte vivante.")));
                    return;
                }
                string words=mark switch
                {
                    Bell.Terrace=>"Trois rides, trois secousses. Le fil argenté continue vers les Arches, à l’est.",
                    Bell.Below=>"Les coups viennent de derrière nous. Ce nœud à trois tours est mouillé juste au milieu.",
                    Bell.Above=>"Les gouttes tombent sur le nœud à trois tours. La corde reliait les deux étages du chantier.",
                    Bell.Ravine=>currentClimate==NoOoluthWeather.Climate.Drought?"Le ravin à sec laisse voir une agrafe de cuivre sous la racine.":
                        "Un reflet de cuivre. L’attache du fil plonge sous la racine.",
                    _=>"La corde rejoint l’abri des Pilotis, à l’est."
                };
                if(fibres)words+=" Sous l’écorce, le Voile révèle des fibres de soie.";
                if(!Heard.HasFlag(NoOoluthProgress.Answer))words+=" "+BellClue(Heard);
                GroveTalk("Satyr",words,("Continuer",solved?ShowAnswer:CloseGrove));
            });
            return true;
        }
        return false;
    }
}
