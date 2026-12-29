using Piece=FieldPiece;
using Godot;
using Trace = NoOoluthProgress.Trace;

public partial class NoOoluth
{
    readonly record struct ShoreSite(Trace Mark,Vector2 At,string Label,string Speaker,string Line,bool Loose=false);
    static readonly ShoreSite[] ShoreSites=[
        new(Trace.Scale,BasinAt(1028,88),"Lire le pilier","Satyr","Trois écritures. La dernière est celle d’un enfant. Ils lui ont laissé faire le dernier trait."),
        new(Trace.Scale,BasinAt(1050,617.5f),"Examiner la règle","Mina","Regarde le revers ! Pour tracer le trait le plus haut, il fallait monter sur la côte.",true),
        new(Trace.Bark,new(1340,4680),"Relever la ligne blanche","Satyr","L’écorce est blanche jusqu’au grand trait. Chaque petite entaille marque un retrait de l’eau."),
        new(Trace.Reed,new(2280,3310),"Comparer les entailles","Mina","La ligne file vers l’est. Tu vois la spirale, là où le bois touche la pierre ?"),
        new(Trace.Spiral,new(2850,3250),"Décalquer la spirale","Satyr","Le burin s’arrête ici. La coquille poursuit la courbe. Et là, sur les marches ?")
    ];
    internal static IEnumerable<(Vector2,Vector2)> SurveyedShore(NoOoluthCartography map)
    {
        var p=NativeProfile.NoOoluth;
        if(p.SeaMatched)
            foreach(var segment in ShoreDashes(map,[ShoreSites[0].At,new(6580,4844),RiftAt,FossilMark,
                new(5600,2390),new(4890,2260),new(3970,2240),StairAt,new(3560,3710),ShoreSites[4].At]))
                yield return segment;
        if(!p.ShoreKnown)yield break;
        Vector2[] rim=[BasinAt(1400,320),ShoreSites[0].At,new(3200,5690),new(2460,5550),
            new(1600,5130),ShoreSites[2].At,new(1190,4050),new(1720,3520),ShoreSites[3].At,
            ShoreSites[4].At,new(3350,3450),new(3710,3800)];
        foreach(var segment in ShoreDashes(map,rim))yield return segment;
    }
    static IEnumerable<(Vector2,Vector2)> ShoreDashes(NoOoluthCartography map,Vector2[] rim)
    {
        for(int i=1;i<rim.Length;i++)
        {
            var a=rim[i-1];var b=rim[i];
            int count=Mathf.CeilToInt(a.DistanceTo(b)/90);
            for(int j=0;j<count;j++)
            {
                var start=a.Lerp(b,(float)j/count);var end=a.Lerp(b,(j+.75f)/count);
                if(map.SameObservedCell(start,end))yield return (start,end);
            }
        }
    }
    bool ShoreVisible(ShoreSite site)=>NativeProfile.NoOoluth.CityLabBriefed&&!HotelActive&&!LabActive&&
        (!site.Loose||currentClimate==NoOoluthWeather.Climate.Drought)&&Foot.DistanceSquaredTo(site.At)<1400*1400;
    bool InReach(ShoreSite site)=>ShoreVisible(site)&&Height==NoOoluthTerrain.Ground&&
        Foot.DistanceTo(site.At)<96&&terrain.Segment(pose,site.At,out _,2);
    IEnumerable<Vector2>? ShoreArtTargets()=>arts.ContextOwner=="mina"&&!NativeProfile.NoOoluth.Shore.HasFlag(Trace.Scale)
        ?ShoreSites.Where(s=>s.Loose&&ShoreVisible(s)).Select(s=>s.At):null;
    bool Lift(ShoreSite site)=>site.Loose&&arts.ContextOwner=="mina"&&arts.Contains(Foot,site.At);
    const string ShoreReward=" Dans la niche, une broche isolante ! Calque ajouté à l’atlas.";
    const string ShoreCopy="  ·  Relevé copié dans le carnet, sous Pistes.";
    const string ShoreBlocked="Elle est coincée. Je peux la soulever par Télékinésie. Sinon, les mêmes traits sont gravés sur le pilier de la rive nord.";
    bool ObserveShore(Vector2? click=null)
    {
        if(!NativeProfile.NoOoluth.CityLabBriefed||!CanExplore||pendingClimate!=null||BasinObservation!=null)return false;
        foreach(var site in ShoreSites)
        {
            if(click is {} point&&point.DistanceTo(site.At)>48||!InReach(site))continue;
            var progress=NativeProfile.NoOoluth;
            bool known=progress.Shore.HasFlag(site.Mark);
            bool read=!site.Loose||known||Lift(site)&&inventory.TryApplyContextualArt("mina","move-heavy-object",()=>true);
            StopMovement();CancelBasinClick();arts.CancelContext();basinNoticeTimer=0;
            string line=read?site.Line:ShoreBlocked;
            if(read&&!known)
            {
                bool found=progress.CopyShore(site.Mark,inventory);
                line+=found?ShoreReward:progress.CanCompareSea&&!progress.SeaMatched?
                    " Raccorder les feuillets dans Pistes · Expéditions.":ShoreCopy;
                Checkpoint();
            }
            storyBarrierMessage!.Present(site.Speaker,NativeUi.Paginate(line).First(),"",null,true);
            storyBarrierMessage.Show();
            return true;
        }
        return false;
    }

    readonly Dictionary<ShoreSite,Node2D> shoreArt=[];
    void BuildShore()
    {
        foreach(var site in ShoreSites)
        {
            var c=new Node2D{TextureFilter=TextureFilterEnum.LinearWithMipmaps,Name=site.Loose?"ShoreRule":"Shore"+site.Mark,Position=site.At,Visible=false,
                ZIndex=site.Loose?-3300:NoOoluthScenery.ActorDepth(GroundAt(site.At))-1};
            shoreArt.Add(site,c);world.AddChild(c);
            c.Draw+=()=>
            {
                if(site.Loose)FieldArt.Paint(c,Piece.Ruler,Vector2.Zero,106,47,angle:-.27f);
                else switch(site.Mark)
                {
                    case Trace.Scale:FieldArt.Paint(c,Piece.Tuff,Vector2.Zero,96,124,.9f);break;
                    case Trace.Bark:FieldArt.Paint(c,Piece.Stump,Vector2.Zero,117,112,.9f);break;
                    case Trace.Reed:FieldArt.Paint(c,Piece.Staff,Vector2.Zero,81,106,.87f);break;
                    case Trace.Spiral:FieldArt.Paint(c,Piece.Ammonite,Vector2.Zero,99,96,.86f);break;
                }
            };
        }
    }
    void RefreshShore()
    {
        foreach(var (site,node) in shoreArt)
        {
            node.Visible=ShoreVisible(site);
            if(node.Visible)node.Modulate=NativeProfile.NoOoluth.Shore.HasFlag(site.Mark)?new Color("d8c8b9"):Colors.White;
        }
    }
    void DrawShore()
    {
        if(!CanExplore||!NativeProfile.NoOoluth.CityLabBriefed)return;
        foreach(var s in ShoreSites)
        {
            if(!ShoreVisible(s))continue;
            bool known=NativeProfile.NoOoluth.Shore.HasFlag(s.Mark);
            if(pendingClimate!=null||basinNoticeTimer>0||BasinObservation!=null||!InReach(s))continue;
            var label=known?"Relire le relevé":Lift(s)?"Soulever la règle · 10 PM":s.Label;
            NativeUi.DrawBubble(hud,new((hud.Size.X-420)/2,hud.Size.Y-128),420,"E · "+label);
        }
    }
}
