using Godot;
using System.Text.Json;
using Leds.GameEngine.Domain.Runs;

// The same local Art and ground seal as the Camp. Sites are authored in map coordinates.
public partial class TempleScene
{
    sealed record HiddenFind(Target Target,string Site,Vector2 Foot,Sprite2D Sprite,Button Bubble);
    readonly List<HiddenFind> _hiddenFinds=[];
    readonly ExplorationVeil _templeVeil=new(()=>NativeProfile.ArtsIntroduced);
    const float TempleGroundMargin=1.12f;
    static Vector2 TempleGroundSize=>ExplorationVeil.GroundRadius*(2*TempleGroundMargin);
    Sprite2D _veilGround=null!;
    ColorRect _veilTint=null!;
    ShaderMaterial _veilGroundShader=null!,_veilTintShader=null!;
    float _findNoticeUntil;
    bool TempleVeilVisible=>_templeVeil.Active&&!TempleArrivalActive&&_panel==Target.None&&!_arrived&&!_notebook.IsOpen&&!_prayerAnimating&&!DiscoveryLessonPending&&!_hearthTransition&&quickTempleArts?.IsOpen!=true;
    bool FindAvailable(HiddenFind find)=>TempleVeilVisible&&!NativeProfile.Inventory.Collected(find.Site)&&ExplorationVeil.Contains(_player,find.Foot);
    bool IsFind(Target t)=>t is Target.Pencil or Target.BlueStone;
    HiddenFind Find(Target t)=>_hiddenFinds.Single(f=>f.Target==t);
    Vector2 FindFoot(Target t)=>Find(t).Foot;
    void BuildHiddenFinds(JsonElement data)
    {
        var flat=Image.CreateEmpty(2,2,false,Image.Format.Rgba8);flat.Fill(Colors.White);
        _veilGroundShader=ExplorationVeilMaterials.Ground();
        _veilGround=new Sprite2D{Texture=ImageTexture.CreateFromImage(flat),Centered=false,Scale=TempleGroundSize/2,
            ZIndex=-1998,Material=_veilGroundShader,Visible=false};
        _world.AddChild(_veilGround);
        var layer=new CanvasLayer{Layer=1};AddChild(layer);
        _veilTintShader=ExplorationVeilMaterials.Overlay();
        _veilTint=new ColorRect{Material=_veilTintShader,MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false};
        layer.AddChild(_veilTint);_veilTint.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        foreach(var entry in data.GetProperty("hiddenPickups").EnumerateArray())
        {
            string site=entry.GetProperty("id").GetString()!;
            var target=site switch{NativePrologueInventory.PencilSite=>Target.Pencil,NativePrologueInventory.BlueSite=>Target.BlueStone,_=>throw new InvalidDataException("Trouvaille inconnue : "+site)};
            var foot=Point(entry);
            if(!Grid.Can(foot)||Grid.Path(_start,foot).Length==0||_hiddenFinds.Any(x=>x.Target==target))
                throw new InvalidDataException("Trouvaille inaccessible : "+site);
            var tex=GD.Load<Texture2D>(entry.GetProperty("texture").GetString()!)??throw new InvalidDataException("Illustration manquante : "+site);
            var size=tex.GetSize()*(F(entry,"width")/tex.GetWidth());
            var sprite=new Sprite2D{Texture=tex,Centered=false,Position=foot-new Vector2(size.X/2,size.Y),Scale=size/tex.GetSize(),
                ZIndex=TempleAtriumScenery.Depth(foot.Y),Visible=false,TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps};
            _world.AddChild(sprite);
            var bubble=ButtonAt(_gui,"E · "+entry.GetProperty("label").GetString(),Vector2.Zero,new(248,42),()=>Approach(target));
            bubble.Hide();_hiddenFinds.Add(new(target,site,foot,sprite,bubble));
        }
        Require(_hiddenFinds.Count==2,"deux trouvailles uniques dans le vestibule");
    }

    void ToggleTempleVeil()
    {
        if(!_templeVeil.Toggle()){_status.Notice=_templeVeil.UnavailableReason;_findNoticeUntil=_elapsed+3;return;}
        if(_templeVeil.Active)ExplorationSoundscape.Cue(this,"veil");
        SaveCheckpoint();
        if(!_templeVeil.Active&&IsFind(_pending))Stop();
    }

    Target FindNear()=>_hiddenFinds.Where(f=>FindAvailable(f)&&InteractionApproach.Reaches(_player,f.Foot,Grid))
        .OrderBy(f=>_player.DistanceTo(f.Foot)).Select(f=>f.Target).FirstOrDefault();

    Target FindAt(Vector2 point)=>_hiddenFinds.Where(f=>FindAvailable(f)&&
        new Rect2(f.Sprite.Position,f.Sprite.Texture.GetSize()*f.Sprite.Scale).Grow(12).HasPoint(point))
        .OrderBy(f=>point.DistanceTo(f.Foot)).Select(f=>f.Target).FirstOrDefault();

    void CollectTempleFind(Target target,bool keyboard=false)
    {
        var find=Find(target);
        if(!FindAvailable(find)||!(keyboard?InteractionApproach.Reaches(_player,find.Foot,Grid):_player.DistanceTo(find.Foot)<=18))return;
        Stop();
        var item=NativeProfile.Inventory.Collect(find.Site);
        if(item==null)return;
        NativeProfile.Inventory.AnchorDiscovery(find.Site,find.Foot);
        find.Sprite.Hide();find.Bubble.Hide();
        SaveCheckpoint();
    }

    void LayoutTempleFinds()
    {
        if(_veilTint==null)return;
        _veilGround.Visible=_veilTint.Visible=TempleVeilVisible;
        if(IsFind(_pending)&&!FindAvailable(Find(_pending)))Stop();
        foreach(var find in _hiddenFinds)
        {
            find.Sprite.Visible=FindAvailable(find);
            find.Bubble.Visible=find.Sprite.Visible&&InteractionApproach.Reaches(_player,find.Foot,Grid);
            PutBubble(find.Bubble,find.Foot);
        }
        if(_veilTint.Visible)
        {
            _veilGround.Position=_player-TempleGroundSize*.5f;
            float pulse=_reduced?.78f:.79f+.13f*Mathf.Sin(_elapsed*3.2f);
            _veilGroundShader.SetShaderParameter("pulse",pulse);
            _veilTintShader.SetShaderParameter("foot",(_world.GetGlobalTransformWithCanvas()*_player)/_viewportSize);
            _veilTintShader.SetShaderParameter("radius",ExplorationVeil.GroundRadius*_world.Scale/_viewportSize);
            var positions=_hiddenFinds.Select(f=>f.Sprite.Visible?f.Sprite.GetGlobalTransformWithCanvas()*(f.Sprite.Texture.GetSize()/2f)/_viewportSize:new Vector2(-10,-10))
                .Concat(Enumerable.Repeat(new Vector2(-10,-10),5-_hiddenFinds.Count)).ToArray();
            _veilTintShader.SetShaderParameter("revealed",positions);
            _veilTintShader.SetShaderParameter("pulse",_reduced?.65f:.65f+.22f*Mathf.Sin(_elapsed*3.2f));
        }
        if(_elapsed>=_findNoticeUntil)_status.Notice="";
        _status.QueueRedraw();
    }

    void ExportLootCapture(string path)
    {
        // Explicit visual fixture only; the player's real Arts progression stays locked.
        NativeProfile.Inventory.IntroduceArtsFromStory();
        _player=Find(Target.Pencil).Foot+new Vector2(32,0);
        _templeVeil.Toggle();ApplyLayout(0);
        ExportCapture(path);
    }

    void VerifyTempleLoot()
    {
        var inventory=new NativePrologueInventory();
        Require(inventory.Collect(NativePrologueInventory.PencilSite)!=null&&inventory.Quests.IsFollowed("alex"),
            "crayon accessible dans l’inventaire et nouvelle quête suivie dès la collecte");
        Require(inventory.Collect(NativePrologueInventory.BlueSite)!=null,"pierre bleue accessible dans l’inventaire");
        Require(inventory.Collect(NativePrologueInventory.PencilSite)==null&&inventory.Collect(NativePrologueInventory.AlexRewardSites[2])==null,"crayon et récompenses non répétables");
        Require(inventory.ReturnAlexPencil()&&!inventory.ReturnAlexPencil()&&inventory.AlexPencilReturned&&inventory.Count(ClearingEncounter.HerbKey)==2&&inventory.Count(EngravedStones.RedKey)==1&&inventory.Count(EngravedStones.BlueKey)==1,"échange exact, unique et atomique");
        var redeemed=inventory.Export();
        Require(NativePrologueInventory.Equivalent(redeemed,NativePrologueInventory.Restore(redeemed).Export()),"identifiants et retour du crayon persistent");
        Require(!NativePrologueInventory.Valid(redeemed with{Pickups=redeemed.Pickups.Where(p=>p.Site!=NativePrologueInventory.AlexRewardSites[2]).ToArray()}),"récompense partielle refusée");
        var red=inventory.Items.Single(i=>i.DefinitionKey==EngravedStones.RedKey);
        inventory.MarkCombatItemsConsumed([red.Id.Value]);inventory.MarkCombatItemsConsumed([red.Id.Value]);
        Require(inventory.Count(EngravedStones.RedKey)==0&&inventory.Count(EngravedStones.BlueKey)==1&&NativePrologueInventory.Valid(inventory.Export()),"consommation précise et unique; pas de réapparition");

        var original=NativeProfile.Inventory.Export();var originalPos=_player;
        var pencil=Find(Target.Pencil);var blue=Find(Target.BlueStone);
        Require(_hiddenFinds.All(f=>!f.Sprite.Visible&&!FindAvailable(f)),"les deux objets restent cachés avant activation");
        _player=pencil.Foot;ApplyLayout(0);
        CollectTempleFind(Target.Pencil);
        Require(!NativeProfile.Inventory.HasAlexPencil&&!_templeVeil.Toggle(),"impossible de prendre l’objet sans Art autorisé");
        NativeProfile.Inventory.IntroduceArtsFromStory();
        _templeVeil.Advance(10);_notebook.VerifyVeilCommand();ApplyLayout(0);
        Require(pencil.Sprite.Visible&&FindAvailable(pencil)&&!blue.Sprite.Visible&&!FindAvailable(blue)&&_veilGround.Visible&&
            (_veilGround.Position+TempleGroundSize*.5f).DistanceTo(_player)<.01f&&_veilGround.ZIndex<_heroes[0].ZIndex,"voile local doré ancré aux pieds");
        _UnhandledInput(new InputEventKey{Keycode=Key.E,Pressed=true});
        for(int i=0;i<60&&_pending!=Target.None;i++)Tick(.05f,false);
        Require(NativeProfile.Inventory.HasAlexPencil&&!pencil.Sprite.Visible,"E ramasse le crayon une seule fois");
        Require(NativeDiscoveries.Read(NativeProfile.Inventory).Any(e=>e.Key=="temple.alex-pencil"&&!e.Resolved),"crayon remarqué dans le journal, pas encore remis");
        // The Voile is now a resource, not permanent radar. Travel with it
        // switched off, then deliberately activate it near the next object.
        _notebook.VerifyVeilCommand();ApplyLayout(0);
        int beforeTravel=NativeProfile.Inventory.Mana;
        WalkTo(blue.Foot);
        for(int i=0;i<900&&_path.Count>0;i++)Tick(.05f,false);
        Require(NativeProfile.Inventory.Mana==beforeTravel&&!blue.Sprite.Visible,"marcher sans Voile ne coûte rien et ne révèle rien");
        _templeVeil.Advance(10);_notebook.VerifyVeilCommand();ApplyLayout(0);
        Require(blue.Sprite.Visible&&FindAt(blue.Sprite.Position+blue.Sprite.Texture.GetSize()*blue.Sprite.Scale*.5f)==Target.BlueStone,"déplacement et clic ciblent la pierre visible");
        Approach(Target.BlueStone);
        for(int i=0;i<60&&_pending!=Target.None;i++)Tick(.05f,false);
        Require(NativeProfile.Inventory.Count(EngravedStones.BlueKey)==1&&!blue.Sprite.Visible,"pierre bleue ramassée");
        _notebook.VerifyVeilCommand();ApplyLayout(0);
        var saved=NativeProfile.Inventory.Export();
        NativeProfile.Inventory=NativePrologueInventory.Restore(saved);
        Require(NativePrologueInventory.Equivalent(saved,NativeProfile.Inventory.Export()),"trouvailles conservées à la reprise");
        // Preserve the actual found objects in the full cross-map scenario, so
        // the Camp smoke exercises the real delivery dialogue.
        if(!OS.GetCmdlineUserArgs().Contains("--desktop-flow-smoke"))
            NativeProfile.Inventory=NativePrologueInventory.Restore(original);
        else NativeProfile.Inventory=NativePrologueInventory.Restore(saved with{ArtsIntroduced=original.ArtsIntroduced,Mana=original.Mana});
        _player=originalPos;ApplyLayout(0);
        GD.Print("TEMPLE_HIDDEN_FINDS_OK : verrou narratif, portée locale, crayon, pierre, remise unique et reprise.");
    }
}
