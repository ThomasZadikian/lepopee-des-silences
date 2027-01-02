using Godot;
using Leds.GameEngine.Application.Runs;

/// <summary>One non-book quick selector for all freely explorable maps. A chosen
/// contextual Art projects the same world-space ellipse as the Voile; a target
/// decides whether the Art succeeds, never the menu itself.</summary>
internal sealed partial class ExplorationArtPalette : Control
{
    readonly Func<bool> free;
    readonly Func<ExplorerNotebook.Entry[]> party;
    readonly ExplorationVeil veil;
    readonly Action save,stop;
    readonly Func<Vector2,bool> canStand;
    readonly Node2D world;
    bool reduced;
    internal void SetReducedMotion(bool value)=>reduced=value;
    readonly Func<NativePrologueInventory> inventory;
    readonly Control panel;
    readonly VBoxContainer rows;
    readonly List<Button> options=[];
    readonly Sprite2D halo;
    readonly ColorRect tint;
    readonly ShaderMaterial ground,tintMaterial;
    readonly Node2D shadow,castEffect;
    readonly BattleArtSeal seal=new();
    string? owner;
    string displayed="";
    int selected;
    bool opened,choosingHeal;
    float castTime,elapsed,stride;
    Vector2 lastCompanion;
    internal Sprite2D Caster {get;}
    internal Vector2 CasterFoot {get;private set;}
    internal string? ContextOwner=>owner;
    internal bool IsOpen=>opened;
    internal bool BlocksMovement=>opened||castTime>0;
    internal bool ContextActive=>owner!=null;
    internal Func<bool>? AllowContextualSoothe {get;set;}
    internal bool Projected=>halo.Visible;
    internal static readonly Vector2 GroundRadius=ExplorationVeil.GroundRadius;
    internal bool Contains(Vector2 centre,Vector2 target)=>ExplorationVeil.Contains(centre,target);

    internal ExplorationArtPalette(Node scene,Node2D world,Node host,Func<bool> free,Func<ExplorerNotebook.Entry[]> party,
        ExplorationVeil veil,Action save,Action stop,Func<Vector2,bool> canStand,int groundZ,int tintLayer,bool reduced,Func<NativePrologueInventory>? inventory=null)
    {
        this.inventory=inventory??(()=>NativeProfile.Inventory);
        this.world=world;this.free=free;this.party=party;this.veil=veil;this.save=save;this.stop=stop;this.canStand=canStand;this.reduced=reduced;
        Name="PaletteRapideArts";Size=scene.GetViewport().GetVisibleRect().Size;ZIndex=65;MouseFilter=MouseFilterEnum.Ignore;
        host.AddChild(this);
        panel=new Control{Name="Palette",Position=new Vector2(Size.X-450,100),Size=new Vector2(424,302),MouseFilter=MouseFilterEnum.Stop,Visible=false};
        AddChild(panel);panel.Draw+=()=>NativeUi.DrawPanel(panel,new Rect2(Vector2.Zero,panel.Size),.96f);
        rows=new VBoxContainer{Position=new(18,16),Size=new(388,265)};
        rows.AddThemeConstantOverride("separation",7);panel.AddChild(rows);
        var white=Image.CreateEmpty(2,2,false,Image.Format.Rgba8);white.Fill(Colors.White);
        ground=ExplorationVeilMaterials.Ground();
        halo=new Sprite2D{Texture=ImageTexture.CreateFromImage(white),Centered=false,Scale=GroundRadius*1.12f,ZIndex=groundZ,Material=ground,Visible=false,Name="PorteeArt"};
        world.AddChild(halo);
        var layer=new CanvasLayer{Layer=tintLayer};scene.AddChild(layer);
        tintMaterial=ExplorationVeilMaterials.Overlay();
        tint=new ColorRect{Material=tintMaterial,MouseFilter=MouseFilterEnum.Ignore,Visible=false};
        layer.AddChild(tint);tint.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        Caster=new Sprite2D{Name="CompagnonArt",Centered=false,Visible=false,Texture=new AtlasTexture{Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath("mane")),Region=new(0,0,128,128)}};
        ExplorationCharsets.Configure(Caster);world.AddChild(Caster);
        shadow=new Node2D{ZIndex=groundZ+1,Visible=false};world.AddChild(shadow);
        shadow.Draw+=()=>{shadow.DrawSetTransform(Vector2.Zero,0,new(1,.34f));shadow.DrawCircle(Vector2.Zero,25,new Color(.03f,.025f,.045f,.46f));};
        seal.Load(path=>GD.Load<Texture2D>("res://assets/"+path));
        castEffect=new Node2D{ZIndex=groundZ+2,Material=new CanvasItemMaterial{LightMode=CanvasItemMaterial.LightModeEnum.Unshaded,BlendMode=CanvasItemMaterial.BlendModeEnum.Add}};
        world.AddChild(castEffect);castEffect.Draw+=()=>{if(castTime>0&&Caster.Visible)seal.Draw(castEffect,CasterFoot,100,BattleArtSeal.Sample(1.05f-castTime,.5f,1.05f,reduced));};
        Draw+=DrawMode;
    }
    void DrawMode()
    {
        if(!free()||opened||owner==null)return;
        var art=CharacterArts.For(owner).Single();
        var box=new Rect2(22,110,480,52);NativeUi.DrawPanel(this,box);
        DrawString(ThemeDB.FallbackFont,new Vector2(40,143),$"{art.Name} · {inventory().ManaFor(owner)} PM",HorizontalAlignment.Left,300,NativeTypography.Body,NativeUi.Gold);
        DrawString(ThemeDB.FallbackFont,new Vector2(310,142),"R / Échap : annuler",HorizontalAlignment.Right,176,NativeUi.ShortcutFontSize,NativeUi.ShortcutInk);
    }
    internal void TogglePalette()
    {
        if(!free()||!veil.Unlocked)return;
        if(opened){ClosePalette();return;}
        if(castTime>0)return;
        owner=null;choosingHeal=false;OpenList();
    }
    void OpenList()
    {
        stop();opened=true;MouseFilter=MouseFilterEnum.Stop;panel.Show();BuildRows();
    }
    void ClosePalette()
    {
        opened=false;MouseFilter=MouseFilterEnum.Ignore;panel.Hide();GetViewport().GuiGetFocusOwner()?.ReleaseFocus();
        if(choosingHeal){owner=null;choosingHeal=false;}
    }
    internal void CancelContext()
    {
        owner=null;castTime=0;choosingHeal=false;opened=false;MouseFilter=MouseFilterEnum.Ignore;panel.Hide();Caster.Hide();halo.Hide();tint.Hide();shadow.Hide();
        GetViewport().GuiGetFocusOwner()?.ReleaseFocus();QueueRedraw();
    }
    internal bool SelectOwner(string key)
    {
        if(!free()||!veil.Unlocked||!party().Any(e=>e.Key==key))return false;
        var art=CharacterArts.For(key).SingleOrDefault();if(art==null)return false;
        if(key=="porteur")
        {
            if(!veil.Toggle())return false;
            if(veil.Active)ExplorationSoundscape.Cue(this,"veil",null,-15);
            owner=null;choosingHeal=false;opened=false;MouseFilter=MouseFilterEnum.Ignore;panel.Hide();save();QueueRedraw();return true;
        }
        if(inventory().ManaFor(key)<art.ExplorationManaCost)return false;
        if(veil.Active){veil.Toggle();save();}
        owner=key;
        if(key=="mane"){choosingHeal=true;OpenList();}
        else{opened=false;choosingHeal=false;MouseFilter=MouseFilterEnum.Ignore;panel.Hide();GetViewport().GuiGetFocusOwner()?.ReleaseFocus();}
        QueueRedraw();return true;
    }
    void BuildRows()
    {
        foreach(var c in rows.GetChildren()){rows.RemoveChild(c);c.QueueFree();}
        options.Clear();selected=0;
        var heading=new Label{Text=choosingHeal?"Apaisement · Choisir un allié":"Arts · "+GameControls.Label(GameControls.Arts),LabelSettings=new LabelSettings{Font=Veilles.Title,FontSize=27,FontColor=NativeUi.Gold}};
        rows.AddChild(heading);
        foreach(var member in party())
        {
            var key=member.Key;string text;bool disabled;Action action;
            if(choosingHeal)
            {
                text=$"{member.Name}   ·   {member.Vitality}/{member.Stats.MaxVitality} PV";
                disabled=!inventory().CanSoothe(key);
                action=()=>{if(inventory().Soothe(key)>0){var target=options.Single(b=>b.Name=="Art-"+key);var center=GetGlobalTransform().AffineInverse()*target.GetGlobalRect().GetCenter();AddChild(new FieldRecoveryBurst(center,true,false,member.Name));ExplorationSoundscape.Cue(this,"rune");save();opened=false;choosingHeal=false;MouseFilter=MouseFilterEnum.Ignore;panel.Hide();castTime=1.05f;GetViewport().GuiGetFocusOwner()?.ReleaseFocus();}};
            }
            else
            {
                var art=CharacterArts.For(key).SingleOrDefault();if(art==null)continue;
                text=key=="porteur"?(veil.Active?"Désactiver le Voile":veil.Ready?"À travers le voile · 10 s":$"Voile · recharge {Math.Ceiling(veil.CooldownRemaining):0} s")
                    :$"{art.Name}   ·   {art.ExplorationManaCost} PM  ({member.Mana})";
                disabled=key=="porteur"?(!veil.Active&&!veil.Ready):member.Mana<art.ExplorationManaCost;
                action=()=>SelectOwner(key);
            }
            var b=NativeUi.ExplorationButton(text,new Rect2(Vector2.Zero,new(388,48)),action,20);
            b.Name="Art-"+key;b.Disabled=disabled;rows.AddChild(b);options.Add(b);
        }
        if(choosingHeal&&AllowContextualSoothe?.Invoke()==true)
        {
            var target=NativeUi.ExplorationButton("Apaiser une créature",new Rect2(Vector2.Zero,new(388,48)),()=>{
                choosingHeal=false;opened=false;MouseFilter=MouseFilterEnum.Ignore;panel.Hide();GetViewport().GuiGetFocusOwner()?.ReleaseFocus();QueueRedraw();
            },20);
            target.Name="Art-creature";rows.AddChild(target);options.Add(target);
        }
        panel.Size=new(424,Math.Max(110,rows.GetCombinedMinimumSize().Y+32));panel.QueueRedraw();
        selected=options.FindIndex(b=>!b.Disabled);
        if(selected>=0)options[selected].GrabFocus();
        else panel.GrabFocus();
    }
    public override void _Input(InputEvent e){if(opened||castTime>0)HandleInput(e);}
    internal bool HandleInput(InputEvent e)
    {
        if(!free()||!veil.Unlocked)return false;
        if(e is InputEventKey{Pressed:true,Echo:false} k)
        {
            if(k.IsActionPressed(GameControls.Arts)){TogglePalette();GetViewport().SetInputAsHandled();return true;}
            if(k.IsActionPressed(GameControls.Cancel)&&(opened||owner!=null||veil.Active))
            {
                if(opened)ClosePalette();
                else if(owner!=null)CancelContext();
                else{veil.Toggle();save();}
                GetViewport().SetInputAsHandled();return true;
            }
            if(opened)
            {
                if(k.Keycode is Key.Up or Key.Down or Key.Left or Key.Right)
                {
                    if(options.Any(b=>!b.Disabled))
                    {
                        int actual=options.IndexOf(GetViewport().GuiGetFocusOwner() as Button??options[Math.Max(selected,0)]);
                        int step=k.Keycode is Key.Up or Key.Left?-1:1;
                        for(int i=0;i<options.Count;i++){actual=(actual+step+options.Count)%options.Count;if(!options[actual].Disabled){selected=actual;options[selected].GrabFocus();break;}}
                    }
                }
                else if(GameControls.Advance(k))
                {
                    var b=GetViewport().GuiGetFocusOwner() as Button;
                    if(b!=null&&options.Contains(b)&&!b.Disabled)b.EmitSignal(Button.SignalName.Pressed);
                    else if(selected>=0&&!options[selected].Disabled)options[selected].EmitSignal(Button.SignalName.Pressed);
                }
                GetViewport().SetInputAsHandled();return true;
            }
            if(castTime>0){GetViewport().SetInputAsHandled();return true;}
        }
        // Camp handles _Input before GUI; do not mark mouse as handled: the
        // actual Button still needs the click, while movement must not see it.
        return opened||castTime>0;
    }

    internal void Layout(Vector2 footprint,Sprite2D protagonist,float dt,IEnumerable<Vector2>? targets=null,Action<Sprite2D,Vector2>? applyLight=null)
    {
        elapsed+=dt;
        if(!free()){if(owner!=null||opened)CancelContext();halo.Hide();tint.Hide();Caster.Hide();shadow.Hide();return;}
        if(veil.Active&&owner!=null)CancelContext();
        if(castTime>0){castTime=Math.Max(0,castTime-dt);if(castTime==0)CancelContext();}
        bool show=owner!=null;
        halo.Visible=tint.Visible=Caster.Visible=shadow.Visible=show;
        if(!show){QueueRedraw();return;}
        var viewport=GetViewportRect().Size;
        halo.Position=footprint-GroundRadius*1.12f;
        float pulse=reduced?.78f:.79f+.13f*Mathf.Sin(elapsed*3.2f);
        ground.SetShaderParameter("pulse",pulse);
        var transform=world.GetGlobalTransformWithCanvas();
        tintMaterial.SetShaderParameter("foot",transform*footprint/viewport);
        tintMaterial.SetShaderParameter("radius",GroundRadius*world.Scale/viewport);
        var valid=(targets??[]).Where(t=>Contains(footprint,t)).Select(t=>transform*t/viewport).Concat(Enumerable.Repeat(new Vector2(-10,-10),5)).Take(5).ToArray();
        tintMaterial.SetShaderParameter("revealed",valid);tintMaterial.SetShaderParameter("pulse",pulse);
        if(displayed!=owner)
        {
            displayed=owner!;((AtlasTexture)Caster.Texture).Atlas=GD.Load<Texture2D>(ExplorationCharsets.WalkPath(displayed));stride=0;
        }
        float size=protagonist.Scale.X*ExplorationCharsets.Cell;float gap=Mathf.Max(44,size*.67f);
        var offsets=new Vector2[]{new(gap,13),new(-gap,13),new(gap,-20),new(-gap,-20),new(0,42),new(0,-42)};
        Vector2 found=offsets.Select(o=>footprint+o).FirstOrDefault(p=>canStand(p));
        if(found==Vector2.Zero||!canStand(found)){Caster.Hide();shadow.Hide();return;}
        var change=found-lastCompanion;bool walking=lastCompanion!=Vector2.Zero&&change.Length()<gap&&change.Length()>.1f;stride+=walking?change.Length():0;
        CasterFoot=found;lastCompanion=found;
        int row=protagonist.Texture is AtlasTexture a?(int)a.Region.Position.Y/ExplorationCharsets.Cell:0;
        ExplorationCharsets.Place(Caster,found,size,row,ExplorationCharsets.Frame(stride,walking),protagonist.FlipH);
        Caster.ZIndex=TempleAtriumScenery.Depth(found.Y)+1;
        shadow.Position=found;shadow.Scale=Vector2.One*(size/115f);
        applyLight?.Invoke(Caster,found);castEffect.QueueRedraw();QueueRedraw();
    }

    internal void VerifyKeyboardPalette(string ownerKey)
    {
        // Actual selector events and focus, not a bypass of the real command.
        if(!HandleInput(new InputEventKey{Pressed=true,Keycode=Key.R})||!IsOpen)throw new InvalidOperationException("R doit ouvrir la palette.");
        var target=options.Single(b=>b.Name=="Art-"+ownerKey);
        for(int i=0;i<options.Count&&GetViewport().GuiGetFocusOwner()!=target;i++)
            HandleInput(new InputEventKey{Pressed=true,Keycode=Key.Down});
        HandleInput(new InputEventKey{Pressed=true,Keycode=Key.Enter});
        if(ownerKey!="porteur"&&ContextOwner!=ownerKey)throw new InvalidOperationException("Flèches + Entrée doivent choisir l’Art.");
    }
}
