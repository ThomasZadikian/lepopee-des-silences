using Godot;
using Leds.GameEngine.Application.Progression;
using Leds.GameEngine.Application.Runs;

public partial class SideBattle
{
    sealed record VictoryLine(ExperienceGain Gain,string Name,Texture2D Portrait,VictoryRecovery Recovery);
    static readonly string[] NotebookOrder=["character.player.self","character.mane","character.thomas","character.mina"];
    VictoryLine[] victory=[];
    bool gainDetails;
    bool ShowingVictory=>phase=="verdict"&&victory.Length>0&&panel=="";
    static Texture2D? victoryWash;

    void PrepareVictory()
    {
        victory=[];gainDetails=false;
        if(view.Status!="Completed"||session is not SideBattleSession story||
            stage is not (BattleStage.Clearing or BattleStage.Marsh or BattleStage.GrottoEncounter or BattleStage.PrologueEncounter or BattleStage.AnnexEncounter))return;
        victory=story.PreviewVictory(stage).OrderBy(g=>Array.IndexOf(NotebookOrder,g.Owner)).Select(g=>
        {
            var ally=view.Allies.First(a=>CharacterArts.CanonicalOwner(a.Combatant.SourceDefinitionKey)==g.Owner).Combatant;
            var id=seats.First(s=>s.Id==ally.Id).Figure.Replace("-canon","");
            string name=id=="porteur"?ally.DisplayName:ally.DisplayName.Split(' ')[0];
            return new VictoryLine(g,name,Tex($"hero-portraits/{id}-face.webp"),story.PreviewRecovery(stage,ally));
        }).ToArray();
    }

    // Bake once. Two scales of paper grain break up the advancing edge.
    static Texture2D Watercolor(Texture2D paper)
    {
        using var img=paper.GetImage();
        if(img==null||img.IsEmpty())return paper;
        if(img.IsCompressed()&&img.Decompress()!=Error.Ok)return paper;
        img.Convert(Image.Format.Rgba8);
        img.Resize(1152,941,Image.Interpolation.Bilinear);
        using var noise=new FastNoiseLite{Frequency=.043f,Seed=617};
        var rng=new Random(511);
        var bytes=img.GetData();
        for(int y=0;y<941;y++)
        {
            float wave=Mathf.Sin(y*.017f)*16+noise.GetNoise2D(0,y*.31f)*29;
            for(int x=0;x<174;x++)
            {
                int index=4*(y*1152+x);
                float d=x-78+wave+noise.GetNoise2D(x,y)*43+rng.NextSingle()*7;
                float alpha=.33f*Mathf.SmoothStep(-68,10,d)+.67f*Mathf.SmoothStep(-23,33,d);
                bytes[index+3]=(byte)(bytes[index+3]*alpha*Mathf.SmoothStep(0,20,x));
                if(d is >-49 and <15&&rng.NextSingle()<.003f)
                {
                    bytes[index]=255;bytes[index+1]=209;bytes[index+2]=139;bytes[index+3]=174;
                }
            }
        }
        img.SetData(1152,941,false,Image.Format.Rgba8,bytes);
        return ImageTexture.CreateFromImage(img);
    }

    void ToggleGains()
    {
        gainDetails=!gainDetails;
        elapsed=Math.Max(elapsed,2.4f);
        Controls();QueueRedraw();
    }
    public override void _Input(InputEvent e)
    {
        if(!ShowingVictory||busy||finished||e is not InputEventKey{Pressed:true,Echo:false} k)return;
        bool toggle=k.Keycode==Key.Tab||gainDetails&&k.Keycode==Key.Escape;
        if(!toggle&&k.Keycode is not (Key.Enter or Key.KpEnter))return;
        // Finish can remove the battle from the tree synchronously.
        GetViewport().SetInputAsHandled();
        if(toggle)ToggleGains();else Finish();
    }

    void VictoryButtons()
    {
        void Keycap(string key,string label,Action action,int x)
        {
            var b=Btn(key=="Tab"?$"{key}    {label}":$"{label}    ·    {key}",action,x,810,282,command:true);
            foreach(string state in new[]{"font_color","font_hover_color","font_pressed_color","font_focus_color","font_hover_pressed_color"})
                b.AddThemeColorOverride(state,Colors.Transparent);
            b.Draw+=()=>
            {
                var width=key=="Tab"?68:94;
                var frame=new Rect2(7,4,width,38);
                b.DrawRect(frame,new Color("110e21c0"));
                b.DrawRect(frame,new Color(gold,.77f),false,1,true);
                b.DrawString(ThemeDB.FallbackFont,new(7,30),key,HorizontalAlignment.Center,width,NativeUi.ShortcutFontSize,NativeUi.ShortcutInk);
                b.DrawString(ThemeDB.FallbackFont,new(width+22,30),label,HorizontalAlignment.Left,254-width,NativeTypography.Body,ink);
            };
        }
        Keycap("Tab",gainDetails?"Retour aux gains":"Détail des gains",ToggleGains,751);
        if(developerMode)Btn("Bilan des dégâts",()=>Browse("meter"),1030,810,190);
        Keycap("Entrée","Continuer",Finish,1221);
        FadeButtons();
    }
    float Reveal(float start,float end)=>reduced||gainDetails?1:Mathf.SmoothStep(start,end,elapsed);
    void FadeButtons()
    {
        float alpha=Reveal(.54f,.85f);
        foreach(var b in buttons)
        {
            b.Modulate=new Color(1,1,1,alpha);
            b.MouseFilter=alpha<.15f?MouseFilterEnum.Ignore:MouseFilterEnum.Stop;
        }
    }

    void VictoryParty()
    {
        DrawRect(new(Vector2.Zero,Canvas),new Color("08061f30"));
        Vector2 Foot(BattleProjection.Seat s)=>s.Figure switch
        {
            "mane-canon"=>new(166,600),"thomas"=>new(366,629),"mina"=>new(235,750),
            _=>victory.Length==1?new(322,680):new(480,721)
        };
        foreach(var seat in seats.Where(s=>s.Ally&&s.Figure!="mina-earth-golem"&&!s.Dead&&life[s.Id]>0).OrderBy(s=>Foot(s).Y))
        {
            var f=frames[seat.Id];
            float t=Reveal(0,.68f);
            var p=f.Foot.Lerp(Foot(seat),t);
            float h=Mathf.Lerp(f.Bounds.Size.Y,BattleCharsets.Heights[seat.Figure]*1.5f,t);
            var (art,dest,source)=FigurePose(seat,new Rect2(p.X-72,p.Y-h,144,h));
            DrawContactShadow(p,130);
            DrawTextureRectRegion(art,dest,source!.Value);
            var owner=CharacterArts.CanonicalOwner(view.Allies.First(a=>a.Combatant.Id==seat.Id).Combatant.SourceDefinitionKey);
            if(victory.FirstOrDefault(v=>v.Gain.Owner==owner) is {} v)
                DrawVictoryRecovery(v.Recovery,p-new Vector2(0,h*.75f));
        }
    }

    // Actual capped deltas, with the generic painted recovery stars, not a second heal.
    void DrawVictoryRecovery(VictoryRecovery gain,Vector2 center)
    {
        float age=elapsed-.8f;
        const float span=2.0f;
        if(age<0||age>=span||(gain.Health==0&&gain.Mana==0))return;
        float alpha=Mathf.Clamp((span-age)/.40f,0,1);
        int frame=reduced?ResourceRestorationVisuals.StillFrame:Math.Clamp((int)(age*ResourceRestorationVisuals.Fps),0,ResourceRestorationVisuals.Frames-1);
        float drift=reduced?0:age*28;
        void Draw(int amount,string module,Color tint,float side,string suffix)
        {
            if(amount==0)return;
            var at=center+new Vector2(side*34,-drift);
            if(age<ResourceRestorationVisuals.Frames/(float)ResourceRestorationVisuals.Fps)
                DrawTextureRectRegion(Tex($"combat-fx/png/{module}.png"),
                    new Rect2(at-new Vector2(55,55),new Vector2(110,110)),ResourceRestorationVisuals.Frame(frame),new Color(1,1,1,alpha));
            var value=$"+{amount} {suffix}";
            var font=ThemeDB.FallbackFont;
            var baseline=at+new Vector2(-font.GetStringSize(value,HorizontalAlignment.Left,-1,22).X/2,-27);
            DrawStringOutline(font,baseline,value,HorizontalAlignment.Left,-1,22,3,new Color(.06f,.04f,.10f,alpha));
            DrawString(font,baseline,value,HorizontalAlignment.Left,-1,22,new Color(tint,alpha));
        }
        Draw(gain.Health,ResourceRestorationVisuals.Health,new Color("9cea92"),gain.Mana>0?-1:0,"PV");
        Draw(gain.Mana,ResourceRestorationVisuals.Mana,new Color("a6cfff"),gain.Health>0?1:0,"PM");
    }

    void DrawVictory()
    {
        // A dilute, wider stain precedes the darker front. The texture settles
        // before lettering finishes appearing, with no secondary motion at rest.
        float t=Reveal(.06f,.78f);
        if(t<1)
        {
            var edge=1672-1152*Reveal(0,.69f);
            DrawTextureRect(victoryWash!,new Rect2(edge-38,-21,1190,984),false,new Color(1.34f,1.08f,1.42f,.52f*(1-t*t)));
        }
        DrawTextureRect(victoryWash!,new Rect2(1672-1152*t,0,1152,941),false);
        var a=Reveal(.50f,.85f);
        var leaf=new Color(gold,a);
        var white=new Color(ink,a);
        var region=stage switch{BattleStage.Marsh=>"M A R É C A G E",BattleStage.Clearing=>"C L A I R I È R E",BattleStage.GrottoEncounter=>"G R O T T E",BattleStage.AnnexEncounter=>"A N N E X E",_=>"F O L I E"};
        var foe=seats.FirstOrDefault(s=>s.Boss)??seats.First(s=>!s.Ally);
        string name=view.Enemies.Count>1?(stage==BattleStage.AnnexEncounter?roomName:"Chambre de la Folie"):view.Enemies.First(e=>e.Combatant.Id==foe.Id).Combatant.DisplayName;
        LabelAt(region,52,159,NativeTypography.Body,white,540,true);
        ExperienceInk.Ornament(this,new(322,213),181,leaf);
        DrawString(serif,new(52,321),"Victoire",HorizontalAlignment.Center,540,113,leaf);
        if(stage==BattleStage.Marsh)LabelAt("Plaque souple  ·  Poignet",52,432,NativeTypography.Section,leaf,540,true);
        LabelAt(name,52,373,NativeTypography.Title,white,540,true,true);
        DrawRect(new(634,39,972,861),new Color(.063f,.055f,.13f,.77f*a));
        DrawRect(new(650,55,940,829),new Color(.08f,.066f,.14f,.38f*a));
        DrawRect(new(645,49,949,841),new Color(leaf,.55f*a),false,1,true);
        foreach(int sign in new[]{-1,1})
        {
            var corner=new Vector2(sign>0?645:1594,49);
            for(int i=1;i<=3;i++)DrawArc(corner,13*i,sign>0?0:Mathf.Pi/2,sign>0?Mathf.Pi/2:Mathf.Pi,22,leaf,1,true);
            ExperienceInk.Star(this,corner+new Vector2(16*sign,16),7,leaf);
            ExperienceInk.Star(this,corner+new Vector2(54*sign,0),5,leaf);
        }
        LabelAt(gainDetails?"Détail des gains":"Expérience",669,143,NativeTypography.Title,white,900,true,true);
        ExperienceInk.Ornament(this,new(1119,180),359,leaf);
        ExperienceInk.Ornament(this,new(1119,889),343,leaf);
        for(int i=0;i<victory.Length;i++)VictoryRow(victory[i],i,228+72*(4-victory.Length)+144*i);
    }

    void VictoryRow(VictoryLine row,int index,int y)
    {
        var g=row.Gain;
        float start=.55f+index*.18f;
        float alpha=Reveal(start,start+.3f);
        if(alpha<=0)return;
        var white=new Color(ink,alpha);
        var leaf=new Color(gold,alpha);
        var p=new Vector2(785,y+50);
        var uv=new Vector2[48];
        var points=new Vector2[48];
        for(int i=0;i<48;i++)
        {
            var v=Vector2.FromAngle(Mathf.Tau*i/48);
            points[i]=p+50*v;uv[i]=(Vector2.One+v)*.5f;
        }
        DrawColoredPolygon(points,new Color(1,1,1,alpha),uv,row.Portrait);
        foreach(int radius in new[]{50,54})DrawArc(p,radius,0,Mathf.Tau,65,leaf,1,true);
        for(int j=0;j<4;j++)ExperienceInk.Star(this,p+Vector2.FromAngle(j*Mathf.Pi/2)*54,4,leaf);
        LabelAt(row.Name,874,y+34,NativeTypography.Title,white,390,false,true);
        DrawString(serif,new(1270,y+34),$"+{ExperienceInk.Number(g.Amount)} XP",HorizontalAlignment.Right,225,NativeTypography.Title,leaf);
        int earned=g.After.Completed-g.Before.Completed;
        var note=earned>0?$"+{earned} point{(earned>1?"s":"")} de talent":$"Contribution   +{g.BonusPercent} %";
        if(gainDetails)
        {
            LabelAt($"Combat   {g.BaseAmount} XP     ·     Contribution   +{g.BonusPercent} %   (+{g.Amount-g.BaseAmount} XP)",875,y+70,NativeTypography.Body,white,620);
            LabelAt($"Total   {ExperienceInk.Number(g.After.Total)} XP     ·     Points disponibles   {g.After.Available}",875,y+100,NativeTypography.Compact,leaf,620);
        }
        else
        {
            float t=Reveal(start+.1f,start+1.28f);
            float prior=g.PreviousCost is int cost?(float)g.Before.Remainder/cost:1;
            float next=g.NextCost is int n?(float)g.After.Remainder/n:1;
            float fill=earned==0?Mathf.Lerp(prior,next,t):t<.55f?Mathf.Lerp(prior,1,t/.55f):next*(t-.55f)/.45f;
            ExperienceInk.Thread(this,new(875,y+59),620,earned>0&&t>=.55f?0:prior,fill,alpha);
            LabelAt(note,875,y+96,NativeTypography.Body,earned>0?leaf:white,333);
            DrawString(ThemeDB.FallbackFont,new(1210,y+96),ExperienceInk.Balance(g.After.Remainder,g.NextCost),HorizontalAlignment.Right,285,NativeTypography.Body,white);
        }
        DrawLine(new(738,y+122),new(1496,y+122),new Color(gold,.32f*alpha));
    }
}
