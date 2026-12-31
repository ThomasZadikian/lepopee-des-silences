using Godot;
using System.Text.Json;

/// <summary>Painted architecture and modular, foot-anchored scenery.
/// Layer groups are for authoring and inspection, not fixed actor depth bands.
/// Every traversable prop shares the same Y ordering as the moving hero.</summary>
internal sealed class TempleAtriumScenery
{
    internal static readonly string[] Groups=
    [
        "architecture","sol","seuil","colonnes","steles","autels","debris","ceramiques",
        "fouilles","caisses","balisage","vegetation","luminaires","ombres","lumiere","premier-plan"
    ];
    internal sealed record Piece(string Id,string Group,Sprite2D Sprite,Vector2 Foot,Vector2 Size,Vector2 Radius,float Drift);
    internal readonly List<Piece> Pieces=[];
    readonly Dictionary<string,List<CanvasItem>> _layers;
    readonly string[] _groupOrder;
    readonly MapAtmosphere _air;
    readonly Vector2 _extent;
    readonly bool _still;
    readonly HashSet<string> _deferredGroups;
    readonly Dictionary<string,Texture2D> _textures=new(StringComparer.Ordinal);
    readonly Vector2[] _walkable;
    readonly Vector2[][] _solidWalls;
    internal Texture2D Plate {get;}
    internal CampGrid Grid {get;}
    internal int WalkableCells {get;}
    internal int LayerCount=>_layers.Count(g=>g.Value.Count>0);

    internal TempleAtriumScenery(Node2D world,JsonElement data,Vector2 extent,bool still,string[]? dynamicGroups=null)
    {
        MapContentContract.RequireExtent(extent,"temple peint");
        _extent=extent;_still=still;
        // Room contracts may name natural layers instead of pretending that
        // every cave contains columns, altars and furniture.
        _groupOrder=data.TryGetProperty("layerGroups",out var declared)
            ?declared.EnumerateArray().Select(e=>e.GetString()!).ToArray():Groups;
        if(_groupOrder.Length!=Groups.Length||_groupOrder.Distinct(StringComparer.Ordinal).Count()!=Groups.Length||
            new[]{"architecture","sol","ombres","lumiere"}.Any(g=>!_groupOrder.Contains(g)))
            throw new InvalidDataException("Contrat des calques de la carte incomplet.");
        _layers=_groupOrder.ToDictionary(g=>g,_=>new List<CanvasItem>(),StringComparer.Ordinal);
        _deferredGroups=new(dynamicGroups??[],StringComparer.Ordinal);
        if(_deferredGroups.Any(group=>!_layers.ContainsKey(group)))throw new InvalidDataException("Groupe dynamique inconnu.");
        Plate=Load(data.GetProperty("texture").GetString()!);
        // Same texture, exact adjoining atlas regions: no baked duplicate floor.
        var split=Mathf.RoundToInt(Plate.GetHeight()*data.GetProperty("floorSplit").GetSingle());
        var scale=extent/Plate.GetSize();
        void PlatePart(string group,Rect2 region)
        {
            var sprite=new Sprite2D { Name=group, Centered=false, Position=region.Position*scale,Scale=scale,
                Texture=new AtlasTexture{Atlas=Plate,Region=region,FilterClip=true},ZIndex=-2000};
            world.AddChild(sprite);_layers[group].Add(sprite);
        }
        PlatePart("architecture",new(0,0,Plate.GetWidth(),split));
        PlatePart("sol",new(0,split,Plate.GetWidth(),Plate.GetHeight()-split));
        // Registered cuts retain the exact watercolor pixels and use the same
        // depth order as the actor. A painted foreground is not a collider.
        if(data.TryGetProperty("paintedLayers",out var cuts))
            foreach(var cut in cuts.EnumerateArray())
            {
                string group=cut.GetProperty("group").GetString()!;
                if(!_layers.ContainsKey(group))throw new InvalidDataException("Calque peint inconnu : "+group);
                var points=cut.GetProperty("polygon").EnumerateArray().Select(Pair).ToArray();
                if(points.Length<3||points.Any(p=>p.X<0||p.X>1||p.Y<0||p.Y>1))
                    throw new InvalidDataException("Découpe de peinture invalide : "+group);
                var surface=new Polygon2D{Name=group,Polygon=points.Select(p=>p*extent).ToArray(),
                    UV=points.Select(p=>p*Plate.GetSize()).ToArray(),Texture=Plate,
                    ZIndex=cut.TryGetProperty("depth",out var depth)?Depth(depth.GetSingle()*extent.Y):-1999,
                    TextureFilter=CanvasItem.TextureFilterEnum.Linear};
                world.AddChild(surface);_layers[group].Add(surface);
            }
        var tintField=new PicturalCharacterLight(Plate);
        HashSet<string> pieceIds=new(StringComparer.Ordinal);
        foreach(var p in data.GetProperty("pieces").EnumerateArray())
        {
            string id=p.GetProperty("id").GetString()!,group=p.GetProperty("group").GetString()!;
            if(!_layers.ContainsKey(group))throw new InvalidDataException("Groupe de décor invalide : "+id);
            MapContentContract.AddId(pieceIds,id,"décor du temple");
            var tex=LoadProp(p.GetProperty("texture").GetString()!);
            var foot=Pair(p.GetProperty("at"))*extent;
            float w=p.GetProperty("width").GetSingle()*extent.X;
            var size=new Vector2(w,w*tex.GetHeight()/tex.GetWidth());
            if(!MapContentContract.PositiveSize(size)||!float.IsFinite(foot.X)||!float.IsFinite(foot.Y))throw new InvalidDataException("Taille ou ancre de décor invalide : "+id);
            var radius=p.TryGetProperty("radius",out var r)?Pair(r)*extent:Vector2.Zero;
            var drift=p.TryGetProperty("drift",out var d)?d.GetSingle():0;
            if(drift!=0&&radius!=Vector2.Zero)throw new InvalidDataException("Un obstacle ne peut pas dériver : "+id);
            var sprite=new Sprite2D {Name=id,Centered=false,Texture=tex,TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps,Position=foot-new Vector2(w*.5f,size.Y),
                Scale=size/tex.GetSize(), ZIndex=Depth(foot.Y)};
            if(p.TryGetProperty("flip",out var f)&&f.GetBoolean())sprite.FlipH=true;
            sprite.Modulate=Colors.White.Lerp(tintField.Tint(foot/extent),.48f);
            if(p.TryGetProperty("tint",out var tint))
                sprite.Modulate*=new Color(tint[0].GetSingle(),tint[1].GetSingle(),tint[2].GetSingle());
            if(p.TryGetProperty("ground",out var ground)&&ground.GetBoolean())sprite.ZIndex=-1999;
            world.AddChild(sprite);_layers[group].Add(sprite);
            Pieces.Add(new(id,group,sprite,foot,size,radius,drift));
        }
        // The small ivy cutouts are separate wall-hung leaves; don't sway
        // roots, architecture, ceramics, or any collision footprint.
        AmbientFoliage.Attach(Pieces.Where(p=>p.Group=="vegetation"&&p.Radius==Vector2.Zero&&p.Id.StartsWith("lierre",StringComparison.Ordinal)).Select(p=>p.Sprite),
            still,rootTop:true,strength:.005f,maximum:4);
        _walkable=data.GetProperty("walkable").EnumerateArray().Select(p=>Pair(p)*extent).ToArray();
        // A wall footprint has a distinct collision polygon, leaving the
        // actual doorway open. Decoration and depth masks never determine
        // passability by themselves.
        _solidWalls=data.TryGetProperty("solidWalls",out var walls)
            ?walls.EnumerateArray().Select(w=>w.EnumerateArray().Select(p=>Pair(p)*extent).ToArray()).ToArray()
            :Array.Empty<Vector2[]>();
        const int unit=16;int cols=Mathf.FloorToInt(extent.X/unit)+1,rows=Mathf.FloorToInt(extent.Y/unit)+1;
        var mask=new bool[cols*rows];
        var collisionPieces=Pieces.Where(p=>p.Radius.X>0&&p.Radius.Y>0).ToArray();
        bool Walkable(Vector2 at)=>Geometry2D.IsPointInPolygon(at,_walkable)&&!_solidWalls.Any(w=>Geometry2D.IsPointInPolygon(at,w))&&
            !collisionPieces.Any(p=>((at-(p.Foot-new Vector2(0,p.Radius.Y*.38f)))/(p.Radius+new Vector2(10,8))).LengthSquared()<1);
        for(int y=0;y<rows;y++)for(int x=0;x<cols;x++)mask[y*cols+x]=Walkable(new(x*unit,y*unit));
        Grid=new(cols,rows,unit,mask,Walkable);WalkableCells=mask.Count(x=>x);
        foreach(var piece in Pieces)
        {
            if(piece.Sprite.ZIndex!=-1999&&piece.Sprite.ZIndex!=Depth(piece.Foot.Y))
                throw new InvalidDataException("Profondeur incohérente : "+piece.Id);
            if(piece.Radius.X>0&&piece.Radius.Y>0&&(piece.Drift!=0||Grid.Can(piece.Foot-new Vector2(0,piece.Radius.Y*.38f))))
                throw new InvalidDataException("Appui physique incohérent : "+piece.Id);
        }
        var shadows=Pieces.Where(p=>p.Radius.X>0).Select(p=>new MapAtmosphere.Pool(
            p.Foot-new Vector2(0,p.Radius.Y*.38f),p.Radius*new Vector2(1.35f,.86f),-.12f,new Color(.045f,.035f,.09f,.47f))).ToArray();
        // Existing shared painted atmosphere: separate ground pools, fixed and
        // mobile contact shadows, depth-split moving dust and lantern glow.
        var firstChild=world.GetChildCount();
        MapAtmosphere.Pool[] Pools(JsonElement values)=>values.EnumerateArray().Select(item=>new MapAtmosphere.Pool(
            Pair(item.GetProperty("at"))*extent,Pair(item.GetProperty("radius"))*extent,
            item.GetProperty("angle").GetSingle(),new Color(item.GetProperty("color")[0].GetSingle(),item.GetProperty("color")[1].GetSingle(),
                item.GetProperty("color")[2].GetSingle(),item.GetProperty("color")[3].GetSingle()))).ToArray();
        if(data.TryGetProperty("atmosphere",out var atmosphere))
            _air=new(world,Pools(atmosphere.GetProperty("pools")),Pools(atmosphere.GetProperty("beams")),
                atmosphere.GetProperty("dust").GetInt32(),-1200,-1000,1900,still,shadows,838);
        else
            _air=new(world,
            [new(extent*new Vector2(.31f,.53f),extent*new Vector2(.19f,.048f),.15f,new Color(1,.59f,.24f,.105f)),
             new(extent*new Vector2(.68f,.57f),extent*new Vector2(.18f,.035f),-.11f,new Color(1,.65f,.34f,.09f))],
            [new(extent*new Vector2(.28f,.33f),extent*new Vector2(.26f,.025f),.38f,new Color(1,.64f,.35f,.12f)),
             new(extent*new Vector2(.48f,.46f),extent*new Vector2(.22f,.018f),.39f,new Color(1,.68f,.4f,.07f))],
            48,-1200,-1000,1900,still,shadows,838);
        for(int i=firstChild;i<world.GetChildCount();i++)
        {
            var node=(CanvasItem)world.GetChild(i);
            _layers[node.Name.ToString().Contains("Shadow",StringComparison.Ordinal)?"ombres":"lumiere"].Add(node);
        }
        if(_layers.Any(group=>group.Value.Count==0&&!_deferredGroups.Contains(group.Key)))throw new InvalidDataException("Les 16 groupes du vestibule doivent réellement posséder des éléments.");
    }

    // The target's own body isn't a wall between its contact and the player.
    // Every other solid prop and wall remains authoritative.
    internal bool ContactInside(Piece target,Vector2 at)=>target.Radius.X>0&&target.Radius.Y>0&&
        ((at-(target.Foot-new Vector2(0,target.Radius.Y*.38f)))/(target.Radius+new Vector2(10,8))).LengthSquared()<1;
    internal bool CanContact(Piece target,Vector2 at)=>ContactInside(target,at)&&
        Geometry2D.IsPointInPolygon(at,_walkable)&&!_solidWalls.Any(w=>Geometry2D.IsPointInPolygon(at,w))&&
        !Pieces.Any(p=>p!=target&&ContactInside(p,at));
    internal bool ReachPiece(Vector2 player,Piece target,CampGrid grid)=>InteractionApproach.Reaches(player,target.Foot,p=>grid.Can(p)||CanContact(target,p));
    internal bool CanContactSurface(Vector2 anchor,Vector2 at)=>
        _solidWalls.Any(w=>Geometry2D.IsPointInPolygon(anchor,w)&&Geometry2D.IsPointInPolygon(at,w))&&
        !_solidWalls.Any(w=>!Geometry2D.IsPointInPolygon(anchor,w)&&Geometry2D.IsPointInPolygon(at,w))&&
        !Pieces.Any(p=>ContactInside(p,at));
    internal void RegisterDynamicGroup(string group,IEnumerable<CanvasItem> nodes)
    {
        if(!_deferredGroups.Remove(group))throw new InvalidOperationException("Groupe non déclaré ou déjà enregistré : "+group);
        var actual=nodes.ToArray();
        if(actual.Length==0||actual.Any(node=>node.GetParent()==null))throw new InvalidOperationException("Un groupe dynamique doit posséder ses vrais éléments rendus.");
        _layers[group].AddRange(actual);
    }
    internal void VerifyCompleteLayers()
    {
        if(_deferredGroups.Count!=0||LayerCount!=Groups.Length)throw new InvalidDataException("Les 16 groupes doivent réellement posséder des éléments.");
    }
    static Texture2D Load(string path)=>GD.Load<Texture2D>(path)??throw new InvalidDataException("Texture du vestibule absente : "+path);
    Texture2D LoadProp(string path)
    {
        if(_textures.TryGetValue(path,out var cached))return cached;
        var source=Load(path);
        using var img=source.GetImage();
        if(img.IsCompressed())img.Decompress();
        if(!img.HasMipmaps())img.GenerateMipmaps();
        return _textures[path]=ImageTexture.CreateFromImage(img);
    }
    static Vector2 Pair(JsonElement e)=>new(e[0].GetSingle(),e[1].GetSingle());
    internal static int Depth(float y)=>Mathf.RoundToInt(y)+1;
    internal void SetNaturalLight(float level)=>_air.SetNaturalLight(level);
    internal void Update(Vector2 player,float dt,float zoomBlend,bool flip,float shrineRadiance=0,MapAtmosphere.Body[]? stagedBodies=null,Vector2? cameraFocus=null)
    {
        // Presentation camera shifts only the non-colliding parallax props;
        // actual feet, contact shadows and lantern still follow the actor.
        var relative=((cameraFocus??player)/_extent-Vector2.One*.5f);
        foreach(var p in Pieces.Where(p=>p.Drift!=0))
            p.Sprite.Position=p.Foot-new Vector2(p.Size.X*.5f,p.Size.Y)+
                (_still?Vector2.Zero:relative*_extent*p.Drift*(1+.35f*zoomBlend));
        _air.Update(dt,stagedBodies??[new MapAtmosphere.Body(player,27,0)],
            new(player+new Vector2(flip?-25:25,-47),player,Depth(player.Y)+1,new Color(1,.60f,.20f,.30f)),
            shrineRadiance>0?new MapAtmosphere.Pool(_extent*new Vector2(.42f,.52f),_extent*new Vector2(.49f,.31f),.12f,new Color(1,.64f,.28f,.20f*shrineRadiance)):null,
            dust:.8f+.65f*shrineRadiance,lightPower:1+shrineRadiance);
    }
    // Inspection only. Actual render nodes are revealed, not illustration cards.
    internal void ShowGroups(int count)
    {
        for(int i=0;i<_groupOrder.Length;i++)foreach(var node in _layers[_groupOrder[i]])node.Visible=i<count;
    }
    internal void Verify(Vector2 start,Vector2 exit,Vector2 inscription)
    {
        if(LayerCount!=16||WalkableCells*Grid.Unit*Grid.Unit<784384||Grid.Path(start,exit).Length==0||Grid.Path(start,inscription).Length==0)
            throw new InvalidOperationException("Atrium non traversable ou calques manquants.");
        // Measure the opaque side silhouette, not the transparent atlas cell.
        // Furniture is human-scale even when the map itself is monumental.
        var heroHeight=ExplorationCharsets.SideHeight("porteur")*TempleScene.HeroCellSize/ExplorationCharsets.Cell;
        foreach(var p in Pieces)
        {
            float max=p.Group switch
            {
                "fouilles"=>1.30f,"ceramiques"=>1.02f,"caisses"=>.80f,"balisage"=>.85f,"luminaires"=>1.55f,
                "steles"=>2.65f,"autels"=>1.9f,_=>float.PositiveInfinity
            };
            if(p.Size.Y>heroHeight*max)
                throw new InvalidOperationException($"Proportions humaines : {p.Id} mesure {p.Size.Y/heroHeight:F2} fois la silhouette.");
        }
        int barrierCount=0;
        foreach(var p in Pieces.Where(p=>p.Radius.X>0))
        {
            if(p.Drift!=0)throw new InvalidOperationException("Obstacle flottant : "+p.Id);
            var at=p.Foot-new Vector2(0,p.Radius.Y*.38f);
            if(Grid.Can(at))throw new InvalidOperationException("Collision absente : "+p.Id);
            barrierCount++;
        }
        var central=Pieces.Single(p=>p.Id=="autel-central");
        var left=central.Foot+new Vector2(-central.Radius.X-150,-10);
        var right=central.Foot+new Vector2(central.Radius.X+220,-10);
        if(!Grid.Can(left)||!Grid.Can(right)||Grid.Path(left,right).Length<2||
            Depth(central.Foot.Y-32)>=central.Sprite.ZIndex||Depth(central.Foot.Y+32)<=central.Sprite.ZIndex)
            throw new InvalidOperationException("L’autel doit être contournable et cacher les acteurs placés derrière.");
        GD.Print($"TEMPLE_LAYERS_OK : {LayerCount} groupes réels, {Pieces.Count} pièces, {barrierCount} empreintes, {WalkableCells} cellules accessibles (unité {Grid.Unit}).");
    }
}
