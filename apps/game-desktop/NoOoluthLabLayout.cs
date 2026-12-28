using Godot;

// Authored supports are in plate-local 1672 × 941 coordinates. Cover shapes
// use the same coordinates and sort by contact (not bitmap top).
internal static class NoOoluthLabLayout
{
    internal const int Ground=0,Upper=1,Basement=2;
    internal static readonly Vector2 Extent=new(1672,941),Entry=new(836,690);
    internal sealed record Passage(int From,Vector2 At,int To,Vector2 Arrival,string Hint);
    internal static readonly Passage[] Passages=[
        new(Ground,new(835,785),-1,Vector2.Zero,"Sortie vers la cité"),
        new(Ground,new(1431,461),Upper,new(1485,412),"Monter à l’étage"),
        new(Upper,new(1482,471),Ground,new(1432,558),"Descendre au rez-de-chaussée"),
        new(Ground,new(292,650),Basement,new(215,255),"Descendre aux réserves"),
        new(Basement,new(230,185),Ground,new(377,655),"Remonter au rez-de-chaussée")];
    internal sealed record Resident(string Key,string Name,int Floor,Vector2 Home,Vector2 Task,string[] Lines);
    internal static readonly Resident[] Residents=[
        new("moteno","Moteno",Ground,new(490,398),new(555,368),["N’oubliez pas de consulter le Calendrier des saisons avant de repartir. Un chemin impraticable aujourd’hui peut s’ouvrir demain."]),
        new("yselle","Yselle",Ground,new(1170,584),new(1205,680),["Je consigne les écarts entre nos calculs et les observations. Les petites erreurs s’accumulent très vite : passé une semaine, nos estimations perdent leur fiabilité."]),
        new("neran","Néran",Upper,new(805,590),new(815,694),["Je reporte la position des trois astres sur nos cartes. Aucun relevé ne suffit à lui seul : il faut comparer les mesures de plusieurs jours."]),
        new("soria","Soria",Upper,new(1145,365),new(1090,404),["Je fabrique les lentilles et les filtres de nos instruments. On ne regarde jamais les astres sans une protection adaptée."])
    ];
    internal sealed record Station(int Floor,Vector2 At,Rect2 Hit,string Key,string Hint);
    internal static readonly Station[] Stations=[
        new(Ground,new(835,665),new(555,300,590,340),"forecast","Consulter les sept prochains jours"),
        new(Ground,new(452,382),new(335,145,215,210),"office","Observer le bureau d’études"),
        new(Upper,new(1260,355),new(1185,40,285,290),"telescope","Observer les trois astres"),
        new(Basement,new(910,300),new(730,100,430,210),"bed","Observer la chambre"),
        new(Basement,new(1125,550),new(1195,350,435,300),"stock","Examiner les instruments")];
    static Rect2 R(float x,float y,float w,float h)=>new(x,y,w,h);
    static Vector2[] P(params float[] xy)=>Enumerable.Range(0,xy.Length/2).Select(i=>new Vector2(xy[i*2],xy[i*2+1])).ToArray();
    internal sealed record Plane(int Layer,Vector2[] Poly,float Foot);
    internal static readonly Plane[][] Covers=[
        [new(10,P(548,463,558,434,603,399,642,368,698,335,775,330,817,306,879,308,910,338,969,352,1034,367,1104,414,1141,455,1141,586,1100,614,1015,628,680,631,597,612,550,581),630),
         new(9,P(629,217,727,178,733,196,689,238,700,299,675,309,642,307,649,269,628,241),308),
         new(9,P(337,245,543,245,552,328,510,341,345,341),341),
         new(10,P(0,434,68,424,148,427,205,448,242,481,244,563,330,607,344,667,308,698,38,714,0,657),708),
         new(10,P(1322,282,1338,274,1365,289,1361,479,1364,527,1325,529),530),
         new(13,P(0,677,83,723,216,736,414,751,595,787,659,779,659,941,0,941),920),
         new(13,P(915,790,1040,786,1215,757,1425,744,1573,692,1672,641,1672,941,915,941),920),
         new(13,P(637,907,637,820,684,758,750,722,833,718,912,733,958,774,982,823,982,908,915,908,915,844,890,800,837,772,785,779,750,807,723,850,723,907),910)],
        [new(9,P(204,527,243,469,282,471,298,518,399,523,401,618,317,626,317,655,279,655,279,620,207,615),655),
         new(9,P(508,462,773,461,779,604,683,604,684,634,637,634,637,608,520,608),635),
         new(9,P(945,525,1154,524,1154,636,1090,636,1090,649,1037,650,1037,639,945,639),650),
         new(10,P(1184,163,1180,151,1433,55,1458,78,1447,101,1354,140,1325,185,1321,234,1372,305,1357,324,1210,324,1195,300,1240,236,1255,189),325),
         new(9,P(1000,270,1019,248,1042,247,1064,271,1067,345,1002,345),345),
         new(9,P(1418,317,1436,270,1465,269,1482,318,1523,321,1524,392,1418,391),392),
         new(10,P(1168,411,1190,404,1380,466,1390,510,1356,526,1168,477),524),
         new(10,P(1352,418,1379,411,1426,445,1440,552,1415,726,1355,729,1360,654,1390,565,1390,478),729),
         new(13,P(0,677,110,731,300,754,500,780,1160,780,1440,742,1580,720,1672,650,1672,941,0,941),920)],
        [new(9,P(744,196,820,184,838,207,838,255,744,255),255),
         new(9,P(978,164,1014,132,1109,132,1132,165,1130,245,1066,251,1038,271,1003,270,1003,249,978,247),272),
         new(10,P(1190,440,1210,376,1252,353,1590,350,1618,380,1629,635,1190,656),656),
         new(10,P(240,209,269,212,267,300,230,350,195,425,191,482,220,532,268,559,285,610,285,663,254,677,248,606,238,581,193,545,165,490,166,427,203,330,239,258),677),
         new(10,P(675,88,714,89,733,116,733,333,676,346),347),
         new(10,P(1156,90,1201,88,1216,121,1216,339,1167,347),348),
         new(13,P(0,658,115,708,274,731,432,759,599,778,1077,777,1348,739,1556,708,1672,640,1672,941,0,941),920)]
    ];
    static readonly Rect2[][] Walk=[
        [R(110,390,1450,357),R(190,302,1150,115),R(751,730,166,200),R(1380,411,120,141),R(259,615,115,105)],
        [R(126,401,1245,345),R(838,250,697,222),R(1410,400,114,94),R(160,375,670,60)],
        [R(274,337,925,398),R(1170,665,400,80),R(740,260,409,93),R(397,290,245,60),R(1237,292,292,51),R(191,620,120,80),R(131,356,88,294),R(145,269,100,104),R(190,154,120,141)]
    ];
    static readonly Rect2[][] Solid=[
        [R(555,467,585,165),R(337,285,211,59),R(134,305,86,86),R(634,262,74,45),R(840,255,214,44),R(138,440,119,174)],
        [R(210,559,187,86),R(511,529,264,103),R(948,578,207,75),R(1201,253,165,76),R(1000,300,67,46),R(1416,344,111,51),R(1180,444,180,51)],
        [R(745,200,94,59),R(983,186,148,85),R(1191,372,440,285),R(679,268,55,74),R(1162,268,52,77)]
    ];
    internal static bool Can(int floor,Vector2 at)=>floor is >=0 and <=2&&float.IsFinite(at.X)&&float.IsFinite(at.Y)&&Walk[floor].Any(r=>r.HasPoint(at))&&!Solid[floor].Any(r=>r.Grow(4).HasPoint(at));
    internal static CampGrid Grid(int floor,Func<Vector2,bool>? precise=null)
    {
        const int unit=10,cols=168,rows=95;
        return new(cols,rows,unit,Enumerable.Range(0,cols*rows).Select(i=>Can(floor,new(i%cols*unit,i/cols*unit))).ToArray(),precise??(p=>Can(floor,p)));
    }
    internal static void Verify()
    {
        foreach(var floor in Enumerable.Range(0,3))
        {
            var g=Grid(floor);var from=floor==Ground?Entry:Passages.First(p=>p.To==floor).Arrival;
            foreach(var at in Passages.Where(p=>p.From==floor).Select(p=>p.At).Concat(Stations.Where(p=>p.Floor==floor).Select(p=>p.At)).Concat(Residents.Where(p=>p.Floor==floor).SelectMany(p=>new[]{p.Home,p.Task})))
                if(!Can(floor,at)||g.Path(from,at).Length==0)throw new Exception($"Appui laboratoire {floor}: {from} -> {at}.");
        }
        foreach(var r in Residents)
        {
            var tex=GD.Load<Texture2D>($"res://assets/noooluth-hotel/residents/{r.Key}-walk.png");
            using var image=tex.GetImage();if(image.IsCompressed())image.Decompress();image.Convert(Image.Format.Rgba8);
            var pixels=image.GetData();
            for(int row=0;row<5;row++)
            {
                var poses=new HashSet<string>();
                for(int frame=0;frame<17;frame++)
                {
                    var b=ExplorationCharsets.Coverage(pixels,2176,128*frame,128*row,128,128);
                    if(b.Opaque<100||b.Top<2||Math.Abs(b.Bottom-114)>2)throw new Exception($"Appui charset {r.Key}/{row}/{frame}.");
                    if(frame>0)poses.Add(ExplorationCharsets.CellHash(pixels,2176,128*frame,128*row,128,128));
                }
                if(poses.Count<8)throw new Exception($"Marche sans huit poses {r.Key}/{row}.");
            }
        }
        foreach(var state in NoOoluthRegionalClimate.States)if(!new NoOoluthRegionalClimate().Load(state).Can(NoOoluthLabLocation.DoorFoot))throw new Exception("Porte laboratoire inaccessible "+state);
        GD.Print("NOOOLUTH_LAB_LAYOUT_OK : trois niveaux raccordés, accès, appuis et six climats.");
    }
}
