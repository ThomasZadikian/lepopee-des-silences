using Godot;
using System.Text.Json;
using Leds.GameEngine.Domain.Runs;

public partial class TempleFolie
{
    sealed record RoomFind(string Site,Vector2 Foot,Sprite2D Sprite,Button Bubble);
    readonly List<RoomFind> roomFinds=[];
    RoomFind? pendingFind;
    string findNotice="";
    float noticeEnd;

    void BuildRoomFinds(JsonElement data)
    {
        foreach(var entry in data.GetProperty("pickups").EnumerateArray())
        {
            string site=entry.GetProperty("id").GetString()!;
            var at=Point(entry.GetProperty("at"));
            if(!NativePrologueInventory.FolieSites.Contains(site)||roomFinds.Any(f=>f.Site==site)||
               !scenery.Grid.Can(at)||scenery.Grid.Path(arrivalMark,at).Length==0)
                throw new InvalidDataException("Trouvaille Folie inaccessible ou inconnue : "+site);
            var (key,label)=site switch
            {
                NativePrologueInventory.FolieFragmentSite=>(FolieFinds.FragmentKey,"Fragment bioluminescent"),
                NativePrologueInventory.FolieKeySite=>(FolieFinds.OldKey,"Vieille clé"),
                _=>(ClearingEncounter.HerbKey,"Herbe médicinale")
            };
            var tex=FolieFindArt.Texture(key);
            var size=tex.GetSize()*(entry.GetProperty("width").GetSingle()/tex.GetWidth());
            var sprite=new Sprite2D{Name=site,Texture=tex,Centered=false,Position=at-new Vector2(size.X/2,size.Y),
                Scale=size/tex.GetSize(),ZIndex=TempleAtriumScenery.Depth(at.Y),
                TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps};
            world.AddChild(sprite);
            var button=NativeUi.ExplorationButton("E · "+label,new Rect2(Vector2.Zero,new(254,39)),
                ()=>ApproachFind(roomFinds.Single(f=>f.Site==site)),17);
            hud.AddChild(button);button.Hide();
            roomFinds.Add(new RoomFind(site,at,sprite,button));
        }
        if(roomFinds.Count!=NativePrologueInventory.FolieSites.Length)
            throw new InvalidDataException("Quatre trouvailles uniques attendues dans la Folie.");
    }

    bool FindAvailable(RoomFind find)=>CanExplore&&!arts.BlocksMovement&&!inventory.Collected(find.Site);
    RoomFind? FindNear()=>roomFinds.Where(f=>FindAvailable(f)&&foot.DistanceTo(f.Foot)<58)
        .OrderBy(f=>foot.DistanceSquaredTo(f.Foot)).FirstOrDefault();

    RoomFind? FindAt(Vector2 at)=>roomFinds.Where(f=>FindAvailable(f)&&
        new Rect2(f.Sprite.Position,f.Sprite.Texture.GetSize()*f.Sprite.Scale).Grow(13).HasPoint(at))
        .OrderBy(f=>at.DistanceSquaredTo(f.Foot)).FirstOrDefault();

    void ApproachFind(RoomFind find)
    {
        if(!FindAvailable(find))return;
        if(foot.DistanceTo(find.Foot)<=22){CollectRoomFind(find);return;}
        Go(find.Foot);
        if(path.Count>0)pendingFind=find;
    }

    void CollectRoomFind(RoomFind find)
    {
        if(!FindAvailable(find)||foot.DistanceTo(find.Foot)>22)return;
        var item=inventory.Collect(find.Site);
        if(item==null)return;
        ExplorationSoundscape.Cue(this,"pickup");
        pendingFind=null;path.Clear();find.Sprite.Hide();find.Bubble.Hide();
        findNotice="Objet obtenu : "+item.DisplayName+" ×1";noticeEnd=elapsed+4.5f;
        SaveFolie();
    }

    void LayoutRoomFinds()
    {
        foreach(var find in roomFinds)
        {
            find.Sprite.Visible=!inventory.Collected(find.Site);
            find.Bubble.Visible=FindAvailable(find)&&foot.DistanceTo(find.Foot)<58;
            var p=world.Transform*(find.Foot-new Vector2(0,142));float w=find.Bubble.CustomMinimumSize.X;
            find.Bubble.Position=new(Mathf.Clamp(p.X-w*.5f,24,Math.Max(24,viewport.X-w-24)),
                Mathf.Clamp(p.Y,115,Math.Max(115,viewport.Y-145)));
        }
        if(!CanExplore||arts.BlocksMovement)pendingFind=null;
    }

    void VerifyRoomFinds()
    {
        void Require(bool good,string message){if(!good)throw new InvalidOperationException(message);}
        Require(roomFinds.Count==4&&roomFinds.All(f=>f.Sprite.Visible&&FindAt(f.Sprite.Position+f.Sprite.Texture.GetSize()*f.Sprite.Scale*.5f)==f),
            "Les quatre trouvailles doivent être visibles et cliquables sans résolution d’énigme.");
        if(veil.Active)veil.Toggle();
        foreach(var find in roomFinds)
        {
            // The real moving/clicking path, not an inventory-only fixture.
            var target=find.Sprite.Position+find.Sprite.Texture.GetSize()*find.Sprite.Scale*.5f;
            _UnhandledInput(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=world.Transform*target});
            for(int i=0;i<1000&&pendingFind!=null;i++)Tick(.05f,false);
            Require(inventory.Collected(find.Site)&&!find.Sprite.Visible&&!find.Bubble.Visible&&foot.DistanceTo(find.Foot)<=22,
                "Le clic doit approcher et ramasser une seule fois : "+find.Site);
            var pickup=inventory.Export();CollectRoomFind(find);
            Require(NativePrologueInventory.Equivalent(pickup,inventory.Export()),"Objet ramassé deux fois.");
        }
        Require(inventory.Count(ClearingEncounter.HerbKey)==2&&inventory.Count(FolieFinds.FragmentKey)==1&&inventory.Count(FolieFinds.OldKey)==1,
            "Deux herbes, fragment et clé doivent être présents.");
        var saved=inventory.Export();inventory=NativePrologueInventory.Restore(saved);LayoutRoomFinds();
        Require(NativePrologueInventory.Equivalent(saved,inventory.Export())&&roomFinds.All(f=>!f.Sprite.Visible),
            "Retour dans la salle : les quatre objets restent acquis.");
        GD.Print("FOLIE_ROOM_FINDS_OK : quatre objets accessibles sans Art, clic et marche réels, collecte unique et reprise.");
    }
}
