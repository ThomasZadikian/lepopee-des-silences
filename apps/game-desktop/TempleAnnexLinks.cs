using Godot;

// Only room geometry and navigation: no discovery, quest or loot is registered here.
internal static class TempleAnnexLinks
{
    internal sealed record Link(string Id,string Title,string Parent,Vector2 Threshold,Vector2 Return,Vector2[] Aperture,int Layout)
    {
        internal string Key=>"annexe-"+Id;
        internal string ScenePath=>"res://TempleAnnex-"+Id+".tscn";
        internal string MapPath=>"temple/annexes/"+Id+".json";
        internal bool CountsTowardsTemple=>Parent!="faille";
        internal Vector2 RoomSize=>Id=="faille-nord"?new(1280,720):Id is "bibliotheque" or "quartiers"?new(1984,1120):new(2400,1350);
        internal Vector2 Entry=>Id=="faille-nord"?new(640,624):Id is "bibliotheque" or "quartiers"?new(992,992):Entrance;
        internal Vector2 Exit=>Id=="faille-nord"?new(640,704):Id is "bibliotheque" or "quartiers"?new(992,1088):Door;
        internal bool LegacyLayout(int layout)=>(Id=="bibliotheque"&&layout==8)||(Id=="quartiers"&&layout==9);
        internal Vector2 RestoreFoot(NativePrologueSave.Snapshot saved)=>new Vector2(saved.X,saved.Y)*
            (LegacyLayout(saved.TempleLayout)?RoomSize/new Vector2(2400,1350):Vector2.One);
    }
    internal static readonly Link[] All=[
        new("bibliotheque","Bibliothèque du temple","gallery",new(400,496),new(400,672),
            [new(332,440),new(332,305),new(344,265),new(367,237),new(400,216),new(435,237),new(457,266),new(470,305),new(470,440)],14),
        new("quartiers","Salle de prière des prêtresses","gallery",new(624,496),new(640,640),
            [new(565,440),new(565,303),new(577,265),new(603,238),new(625,218),new(653,239),new(682,269),new(691,305),new(691,440)],15),
        new("culte","Sanctuaire ancien","temple",new(2040,576),new(2040,696),
            [new(2001,526),new(2006,350),new(2013,298),new(2035,265),new(2056,296),new(2072,350),new(2071,552)],10),
        new("atelier","Atelier des sceaux","lentilles",new(800,544),new(800,664),
            [new(754,444),new(754,276),new(771,220),new(804,194),new(831,219),new(853,281),new(853,466)],11),
        new("reserves","Réserves souterraines","lentilles",new(1432,456),new(1488,608),
            [new(1354,415),new(1352,245),new(1372,186),new(1408,151),new(1441,184),new(1463,234),new(1466,417)],12),
        new("chambre-cachee","Chambre retirée","folie",new(1416,440),new(1456,576),
            [new(1300,406),new(1300,220),new(1316,153),new(1354,101),new(1403,65),new(1448,101),new(1481,154),new(1500,220),new(1500,400)],13),
        new("faille-nord","Grotte des lueurs","faille",new(872,304),new(880,408),
            [new(823,259),new(829,218),new(854,192),new(875,189),new(901,212),new(919,260),new(919,299),new(823,299)],16)
    ];
    internal static Link? Find(string? key)=>All.FirstOrDefault(l=>l.Key==key);
    internal static Link? FromPath(string? path)=>All.FirstOrDefault(l=>l.ScenePath==path);
    internal static IEnumerable<Link> From(string parent)=>All.Where(l=>l.Parent==parent);
    internal static readonly Vector2 Door=new(1200,1312),Entrance=new(1200,1192);
    internal static Link? At(string parent,Vector2 point)=>From(parent).FirstOrDefault(l=>Geometry2D.IsPointInPolygon(point,l.Aperture)||point.DistanceTo(l.Threshold)<=46);
    internal static Link? Near(string parent,Vector2 point,CampGrid grid)=>From(parent).Where(l=>InteractionApproach.Reaches(point,l.Threshold,grid)).OrderBy(l=>point.DistanceSquaredTo(l.Threshold)).FirstOrDefault();
    internal static Link? Reached(string parent,Vector2 previous,Vector2 point,CampGrid grid)=>From(parent).FirstOrDefault(l=>ExplorationPassageSequence.Reached(previous,point,l.Threshold,grid,46));
    internal static Vector2 ArrivalDoor(string parent,Vector2 at,Vector2 fallback)=>From(parent).FirstOrDefault(l=>at.DistanceTo(l.Return)<4)?.Threshold??fallback;
    internal static bool ValidSnapshot(NativePrologueSave.Snapshot s,Link l)=>
        (s.TempleLayout==l.Layout||l.LegacyLayout(s.TempleLayout))&&s.Phase==4&&(s.CampArrival is 0 or 2)&&s.Bag!=null&&!s.Observed&&!s.Open&&!s.Completed&&!s.Follow&&
        s.X>=0&&s.X<=(l.LegacyLayout(s.TempleLayout)?2400:l.RoomSize.X)&&s.Y>=0&&s.Y<=(l.LegacyLayout(s.TempleLayout)?1350:l.RoomSize.Y)&&
        (l.Parent!="lentilles"||s.Bag.ArtsIntroduced)&&
        (l.Parent!="folie"||(s.Bag.ArtsIntroduced&&s.Bag.LensRockMoved&&s.Bag.FolieEncounter is {Presented:true}))&&
        (l.Parent!="faille"||s.Bag is {ArtsIntroduced:true,LensRockMoved:true,Grotto.AftermathComplete:true,FernIntroComplete:true});

    // The existing temple painting has actual recessed arches. Draw the opening
    // inside each alcove using the texture of the original dark passage,
    // preserving the masonry, surrounding painting, props and collision grid.
    internal static ExplorationPassageMarker[] Mount(Node2D world,string parent,CampGrid grid,Vector2 from,bool reduced)
    {
        var markers=new List<ExplorationPassageMarker>();
        var cues=new Node2D{Name="ReperesAnnexes"};world.AddChild(cues);
        var tex=GD.Load<Texture2D>("res://assets/temple/atrium/atrium.webp");
        foreach(var l in From(parent))
        {
            if(!grid.Can(l.Threshold)||!grid.Can(l.Return)||grid.Path(from,l.Threshold).Length==0||
                grid.Path(l.Threshold,l.Return).Length==0||l.Return.DistanceTo(l.Threshold)<=80)
                throw new InvalidDataException("Raccord d’annexe impraticable : "+l.Id);
            float minX=l.Aperture.Min(p=>p.X),maxX=l.Aperture.Max(p=>p.X),minY=l.Aperture.Min(p=>p.Y),maxY=l.Aperture.Max(p=>p.Y);
            Vector2 uv(Vector2 p)=>new Vector2(Mathf.Lerp(.563f,.634f,(p.X-minX)/(maxX-minX)),Mathf.Lerp(.125f,.319f,(p.Y-minY)/(maxY-minY)))*tex.GetSize();
            if(parent!="faille")world.AddChild(new Polygon2D{Name="Ouverture_"+l.Id,Polygon=l.Aperture,Texture=tex,UV=l.Aperture.Select(uv).ToArray(),
                ZIndex=-1999,Color=new(.76f,.72f,.81f),TextureFilter=CanvasItem.TextureFilterEnum.Linear});
            // The very same walkable touch region used by Reached. The
            // caller owns visibility (story accessibility and hidden clues).
            markers.Add(new(cues,"Annexe_"+l.Id,l.Return,l.Threshold,grid,reduced,radius:46));
        }
        return markers.ToArray();
    }
}
