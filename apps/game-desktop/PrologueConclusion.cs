using Godot;

/// <summary>Living chapter painting, then a durable checkpoint at the final threshold.
/// Continue into the actual forest only when its walkable arrival exists. Input remains locked.</summary>
public partial class PrologueConclusion : Control
{
    internal const string EndMessage="Le prologue est terminé. La suite arrive bientôt";
    const float PaintingSeconds=12f, MessageAt=13f, ContinueAt=13.5f, SaveAt=17.5f;
    readonly bool reduced=OS.GetCmdlineUserArgs().Contains("--reduced-motion");
    readonly bool film=OS.GetCmdlineUserArgs().Contains("--prologue-end-film");
    NativePrologueSave.Snapshot? pending, forestArrival;
    ShaderMaterial paintMaterial=null!;
    ColorRect shade=null!;
    Label message=null!,error=null!;
    Button retry=null!;
    Node2D dust=null!;
    float clock;
    bool saving,failed;
    public override void _Ready()
    {
        pending=NativeProfile.Resume;
        if(!film&&(pending is not {Scene:"corridor",Completed:false,X:2928,Y:682}||!NativePrologueSave.Valid(pending)))
        {GD.PushError("Seuil de fin de prologue invalide.");GetTree().Quit(1);return;}
        if(!film&&pending!=null)forestArrival=NativePrologueTravel.PrepareResume(pending with{Completed=true});
        var painting=new TextureRect{Texture=GD.Load<Texture2D>("res://assets/chapters/acte-ii.webp"),
            ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter=MouseFilterEnum.Ignore};
        paintMaterial=new ShaderMaterial{Shader=GD.Load<Shader>("res://assets/chapters/acte-ii.gdshader")};
        painting.Material=paintMaterial;AddChild(painting);painting.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        dust=new Node2D();AddChild(dust);dust.Draw+=DrawDust;
        shade=new ColorRect{Color=Colors.Black,Modulate=new Color(1,1,1,0),MouseFilter=MouseFilterEnum.Ignore};
        AddChild(shade);shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var center=new CenterContainer{MouseFilter=MouseFilterEnum.Ignore};AddChild(center);center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var stack=new VBoxContainer{Alignment=BoxContainer.AlignmentMode.Center,MouseFilter=MouseFilterEnum.Ignore};stack.AddThemeConstantOverride("separation",24);center.AddChild(stack);
        message=new Label{Text=EndMessage,HorizontalAlignment=HorizontalAlignment.Center,Visible=false};
        message.AddThemeFontOverride("font",Veilles.Title);message.AddThemeFontSizeOverride("font_size",46);
        message.AddThemeColorOverride("font_color",NativeUi.Text);stack.AddChild(message);
        error=new Label{Text="La sauvegarde a échoué. Réessayez avant de quitter.",HorizontalAlignment=HorizontalAlignment.Center,Visible=false};
        error.AddThemeFontSizeOverride("font_size",24);stack.AddChild(error);
        retry=new Button{Text="Réessayer la sauvegarde",Visible=false};NativeUi.StyleButton(retry);stack.AddChild(retry);retry.Pressed+=Finish;
        if(OS.GetCmdlineUserArgs().Contains("--faille-flow-smoke"))CallDeferred(nameof(VerifyEnding));
    }
    public override void _Process(double delta)
    {
        if(paintMaterial==null||saving||failed)return;
        Advance((float)delta);
    }
    void Advance(float dt)
    {
        clock+=dt;
        paintMaterial.SetShaderParameter("elapsed",clock);
        paintMaterial.SetShaderParameter("motion_scale",reduced?0f:1f);
        dust.QueueRedraw();
        shade.Modulate=new Color(1,1,1,Mathf.SmoothStep(0,1,Mathf.Clamp((clock-PaintingSeconds)/(MessageAt-PaintingSeconds),0,1)));
        message.Visible=forestArrival==null&&clock>=MessageAt;
        message.Modulate=new Color(1,1,1,Mathf.SmoothStep(0,1,Mathf.Clamp((clock-MessageAt)/.7f,0,1)));
        if(clock>=(forestArrival==null?SaveAt:ContinueAt))Finish();
    }
    void DrawDust()
    {
        if(reduced||clock>=PaintingSeconds)return;
        var size=GetViewportRect().Size;
        float enter=Mathf.SmoothStep(0,1,Mathf.Clamp((clock-.8f)/2f,0,1));
        for(int i=0;i<32;i++)
        {
            float x=size.X*(.12f+Mathf.PosMod(i*.1731f+clock*.0024f,.76f)),y=size.Y*(.36f+Mathf.PosMod(i*.2396f+clock*.0018f,.51f));
            var pos=new Vector2(x+5*Mathf.Sin(clock*.47f+i),y+4*Mathf.Cos(clock*.39f+i));
            float a=enter*(.07f+.055f*Mathf.Sin(clock*.52f+i*3.1f));
            dust.DrawCircle(pos,2.2f,new(.96f,.72f,.35f,a*.24f));dust.DrawCircle(pos,.85f,new(.97f,.87f,.61f,a));
        }
    }
    void Finish()
    {
        if(saving)return;
        if(film){saving=true;GetTree().Quit();return;}
        if(pending==null)return;
        var completed=pending with{Completed=true};
        bool verification=OS.GetCmdlineUserArgs().Contains("--faille-flow-smoke");
        string? path=verification?System.IO.Path.Combine(System.IO.Path.GetTempPath(),$"iw-prologue-completed-{Guid.NewGuid():N}.json"):null;
        if(!NativePrologueSave.Write(completed,path))
        {failed=true;error.Show();retry.Show();retry.GrabFocus();return;}
        if(verification)
        {
            NativePrologueTravel.VerifyCheckpoint(completed);
            GetTree().Root.SetMeta("prologue_completed_save",path!);
            NativePrologueTravel.SetStage(GetTree(),forestArrival==null?"title-after-prologue":"noooluth-after-prologue");
        }
        saving=true;failed=false;error.Hide();retry.Hide();
        NativeProfile.Resume=null;NativeProfile.ResumeCamp=false;
        CallDeferred(forestArrival==null?nameof(ReturnToTitle):nameof(ContinueToForest));
    }
    void ContinueToForest()
    {
        if(forestArrival is not {} destination)return;
        // The completed corridor checkpoint is already durable. Preparing
        // the scene does not overwrite it; No’Ooluth persists its recovered
        // walkable foot and discoveries only after arrival.
        NativePrologueTravel.LoadScene(GetTree(),NativeProfile.NoOoluthScene,"No’Ooluth",()=>
        {
            NativeProfile.Resume=destination;NativeProfile.ResumeCamp=false;
            NativeProfile.NewPrologue=false;NativeProfile.ArrivingFromClearing=false;
            NativeProfile.NoOoluth=NoOoluthProgress.Restore(destination.NoOoluth);
        });
    }
    void ReturnToTitle()
    {
        var result=GetTree().ChangeSceneToFile(NativeProfile.MenuScene);
        if(result!=Error.Ok){saving=false;failed=true;error.Text="Le retour au titre a échoué. Réessayez.";error.Show();retry.Show();retry.GrabFocus();}
    }
    void VerifyEnding()
    {
        try
        {
            if(NativePrologueTravel.Stage(GetTree())!="corridor-finale"||pending==null||pending.Completed||message.Visible||!ResourceLoader.Exists("res://assets/chapters/acte-ii.webp"))
                throw new InvalidOperationException("La conclusion doit venir de la vraie marche, avant toute fin durable.");
            NativePrologueTravel.VerifyBag(GetTree());
            PrologueVisualChecks.VerifyLive(this,"acte-ii");
            Advance(11.9f);
            if(message.Visible||saving)throw new InvalidOperationException("La peinture doit précéder le message.");
            Advance(1.9f);
            if(forestArrival==null)
            {
                if(!message.Visible||message.Text!=EndMessage||saving)throw new InvalidOperationException("Le message doit rester lisible avant la sauvegarde.");
                Advance(4f);
                if(!saving||!GetTree().Root.HasMeta("prologue_completed_save"))throw new InvalidOperationException("Fin du prologue non enregistrée.");
                GD.Print("PROLOGUE_END_LIVE_OK : peinture animée, annonce, sauvegarde puis retour (suite non raccordée).");
            }
            else
            {
                if(message.Visible||!saving||NativePrologueTravel.Stage(GetTree())!="noooluth-after-prologue"||!GetTree().Root.HasMeta("prologue_completed_save"))
                    throw new InvalidOperationException("La peinture doit enchaîner sur l’Acte II sans message de suite indisponible, après sauvegarde du seuil.");
                GD.Print("PROLOGUE_END_LIVE_OK : peinture animée, sauvegarde durable puis transition vers No’Ooluth.");
            }
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
}
