using Godot;
using System.Text.Json;

public partial class TempleScene
{
    internal const string PriestessInscription="Nul ne demeure inconnu, omniscient ou omnipotent. Tous seront liés aux affres du destin. Posez le genou devant la prêtresse et Il vous remerciera.";
    internal const string PriestessReward="Vous sentez une aura chaude vous entourer et vous protéger.";
    Vector2 _priestessStand;
    Rect2 _priestessHit;
    Button _priestessBubble=null!;
    Sprite2D _kneel=null!,_blessingAura=null!;
    ShaderMaterial _auraMaterial=null!;
    bool _prayerAnimating,_kneeling,_priestessPreview;
    float _prayerAge=-1;
    int _priestessPreviewStep;
    float _priestessPreviewWait;
    bool CanPray=>NativeProfile.Inventory.PriestessInscriptionRead&&!NativeProfile.Inventory.PriestessReceived;
    float ShrineRadiance
    {
        get
        {
            if(_prayerAge<0||_prayerAge>5)return 0;
            float envelope=Mathf.Clamp(_prayerAge/.75f,0,1)*Mathf.Clamp((5-_prayerAge)/1.8f,0,1);
            return envelope*(_reduced?.65f:.85f+.25f*Mathf.Sin(_prayerAge*Mathf.Tau/1.1f));
        }
    }

    void BuildPriestess(JsonElement data)
    {
        var shrine=data.GetProperty("priestess");
        _priestessStand=Point(shrine.GetProperty("stand"));
        var r=shrine.GetProperty("hit");
        _priestessHit=new Rect2(new Vector2(r[0].GetSingle(),r[1].GetSingle())*_extent,
            new Vector2(r[2].GetSingle(),r[3].GetSingle())*_extent);
        if(!Grid.Can(_priestessStand))throw new InvalidDataException("La statue doit pouvoir être examinée depuis un appui libre.");
        _priestessBubble=ButtonAt(_gui,"E · Statue",Vector2.Zero,new(180,40),()=>Approach(Target.Prayer));
        _kneel=new Sprite2D{Name="PrieurePorteur",Centered=false,Texture=GD.Load<Texture2D>("res://assets/temple/atrium/porteur-priere.png"),
            TextureFilter=CanvasItem.TextureFilterEnum.Nearest,Visible=false};
        _world.AddChild(_kneel);
        _auraMaterial=new ShaderMaterial{Shader=new Shader{Code="""
            shader_type canvas_item;
            uniform float strength=0.8;
            void fragment(){
                float inside=texture(TEXTURE,UV).a;
                float n=0.;
                float w=0.;
                for(int i=0;i<8;i++){
                    float a=float(i)*0.785398163;
                    vec2 d=vec2(cos(a),sin(a))*TEXTURE_PIXEL_SIZE;
                    n=max(n,texture(TEXTURE,UV+d*3.).a);
                    w+=texture(TEXTURE,UV+d*8.).a/8.;
                }
                float halo=(1.-inside)*clamp(n*.45+w*.9,0.,1.)*strength;
                COLOR=vec4(vec3(1.,.72,.28),halo);
            }
            """}};
        _blessingAura=new Sprite2D{Name="AuraBenediction",Centered=false,Material=_auraMaterial,
            TextureFilter=CanvasItem.TextureFilterEnum.Linear,Visible=false};
        _world.AddChild(_blessingAura);
    }

    void AcceptPriestess()
    {
        if(_panel!=Target.Prayer||!CanPray||!NativeProfile.Inventory.ReceivePriestessBlessing())return;
        Stop();_panel=Target.None;_dialog.Hide();
        _row=3;_flip=false;_kneeling=true;_prayerAnimating=true;_prayerAge=0;
        // The reward is recorded before presenting it; reload cannot re-award.
        SaveCheckpoint();
    }

    void TickPriestess(float dt)
    {
        if(_prayerAge>=0)_prayerAge+=dt;
        if(_prayerAnimating&&_prayerAge>=(_reduced?.6f:1.55f))
        {
            _prayerAnimating=false;
            ShowPanel(Target.Blessing);
        }
    }

    void PlacePriestessEffects(Sprite2D standing)
    {
        _kneel.Visible=_kneeling;
        if(_kneeling)
        {
            _kneel.Position=standing.Position;_kneel.Scale=standing.Scale;_kneel.ZIndex=standing.ZIndex;
            _characterLight.Apply(_kneel,_player/_extent,.8f);
            standing.Hide();
        }
        var posed=_kneeling?_kneel:standing;
        _blessingAura.Visible=NativeProfile.Inventory.PriestessPending&&posed.Visible;
        if(_blessingAura.Visible)
        {
            _blessingAura.Texture=posed.Texture;_blessingAura.Position=posed.Position;
            _blessingAura.Scale=posed.Scale;_blessingAura.FlipH=posed.FlipH;
            _blessingAura.ZIndex=posed.ZIndex-1;
            _auraMaterial.SetShaderParameter("strength",_reduced?.8f:.74f+.22f*Mathf.Sin(_elapsed*3.1f));
        }
    }

    void VerifyPriestessEvent()
    {
        Require(Grid.Path(_player,_priestessStand).Length>0&&CanPray,"statue accessible après lecture");
        Approach(Target.Prayer);
        for(int i=0;i<480&&_panel==Target.None;i++)Tick(.05f,false);
        Require(_panel==Target.Prayer&&_choices.Any(b=>b.Text=="S’agenouiller"),"proposition de prière");
        var refusal=_choices.Single(b=>b.Text=="Repartir");
        _dialog.EmitSignal(Control.SignalName.GuiInput,new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.Left,Position=new Vector2(700,710)});
        Require(_panel==Target.Prayer&&!NativeProfile.Inventory.PriestessReceived&&
            NativeUi.VisibleCharacters(CurrentDialoguePage,_letterTime)==CurrentDialoguePage.Length,
            "premier clic révèle sans choisir");
        refusal.EmitSignal(Button.SignalName.Pressed);
        Require(_panel==Target.None&&!NativeProfile.Inventory.PriestessReceived,"refus libre sans récompense");
        Approach(Target.Prayer);
        for(int i=0;i<480&&_panel==Target.None;i++)Tick(.05f,false);
        var prayer=_choices.Single(b=>b.Text=="S’agenouiller");
        prayer.EmitSignal(Button.SignalName.Pressed);
        Require(!NativeProfile.Inventory.PriestessReceived&&_panel==Target.Prayer,"aucune récompense tant que la décision n’est pas validée");
        prayer.EmitSignal(Button.SignalName.Pressed);
        var foot=_player;
        for(int i=0;i<40&&_panel!=Target.Blessing;i++)Tick(.05f,false);
        Require(_panel==Target.Blessing&&_sentence==PriestessReward&&_player==foot&&_kneeling&&
            NativeProfile.Inventory.PriestessPending&&NativeProfile.Inventory.PriestessReceived&&_blessingAura.Visible&&ShrineRadiance>0,
            "bénédiction, pose, lumière et verrouillage");
        ClosePanel();
        VerifyDiscoveryLesson(true);
        Require(!_kneeling&&!_prayerAnimating&&_panel==Target.None&&!CanPray,
            "retour libre sans possibilité de dupliquer la bénédiction");
        var save=NativeProfile.Inventory.Export();
        Require(NativePrologueInventory.Equivalent(save,NativePrologueInventory.Restore(save).Export()),"bénédiction persistante");
        GD.Print("PRIESTESS_EVENT_OK : indice, refus, prière, lumière, aura et récompense unique.");
    }

    // Test-video driver. Runs the exact interactive scene, with no writes.
    void TickPriestessPreview(float dt)
    {
        if(_priestessPreviewStep==0)
        {
            _priestessPreviewStep=1;ToggleFollow();Approach(Target.Inscription);
        }
        if(_priestessPreviewStep==1&&_panel==Target.Inscription)
        {
            _priestessPreviewWait+=dt;
            if(_priestessPreviewWait>3.9f)
            {
                ClosePanel();_priestessPreviewStep=10;_priestessPreviewWait=0;
            }
        }
        if(_priestessPreviewStep==2&&_panel==Target.Prayer)
        {
            _priestessPreviewWait+=dt;
            if(_priestessPreviewWait>1.3f){AcceptPriestess();_priestessPreviewStep=3;_priestessPreviewWait=0;}
        }
        if(_priestessPreviewStep==3&&_panel==Target.Blessing)
        {
            _priestessPreviewWait+=dt;
            if(_priestessPreviewWait>2.6f)
            {
                ClosePanel();_priestessPreviewStep=20;_priestessPreviewWait=0;
            }
        }
        if(_priestessPreviewStep is 10 or 20 && IsDiscoveryLesson)
        {
            _priestessPreviewWait+=dt;
            if(_priestessPreviewWait>4)
            {
                OpenDiscoveryLesson();_priestessPreviewStep++;_priestessPreviewWait=0;
            }
        }
        if(_priestessPreviewStep is 11 or 21 && _notebook.DiscoveriesOpen)
        {
            _priestessPreviewWait+=dt;
            if(_priestessPreviewWait>3.5f){_notebook.Close();_priestessPreviewStep++;_priestessPreviewWait=0;}
        }
        if(_priestessPreviewStep==12&&!_notebook.IsOpen)
        {Approach(Target.Prayer);_priestessPreviewStep=2;}
        if(_priestessPreviewStep==22&&!_notebook.IsOpen)
        {WalkTo(new Vector2(1024,944));_priestessPreviewStep=4;}
        Tick(dt,false);
    }
}
