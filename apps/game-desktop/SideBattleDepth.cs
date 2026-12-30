using Godot;

public partial class SideBattle
{
    BattleDepthScenery? battleDepth;
    bool depthTour;
    readonly List<(Sprite2D Sprite,Vector2 Original,float Depth)> clearingDepth=[];
    readonly List<Sprite2D> clearingForeground=[];

    void ConfigureDepth(string[] args)
    {
        if(IsClearing)
        {
            // The existing exploration map is already a collection of painted
            // sprites. Reuse its depth metadata without changing any asset.
            var grove=GetNode<Node2D>("ClairiereDecor");
            grove.Modulate=WorldClock.ArenaTint(NativeProfile.WorldTime.Elapsed);
            foreach(var layer in grove.GetChildren().OfType<Node2D>())
                foreach(var sprite in layer.GetChildren().OfType<Sprite2D>().Where(s=>s.HasMeta("parallax")))
                {
                    float author=sprite.GetMeta("parallax").AsSingle();
                    if(Math.Abs(author)<.001f)continue; // grounded props stay in the combat coordinates
                    float depth=Math.Clamp(1+author*5.4f,.35f,2.18f);
                    clearingDepth.Add((sprite,sprite.Position,depth));
                }
            // Keep the authored near foreground in the battle drawing pass, not
            // above HUD controls. Its node transforms still track the same camera.
            foreach(var group in new[]{"rochers-avant","ombre-avant","premier-plan"})
            {
                var foreground=grove.GetNode<Node2D>(group).GetChildren().OfType<Sprite2D>()
                    .Where(sprite=>sprite.Texture!=null&&sprite.Visible).ToArray();
                if(foreground.Length==0)throw new InvalidDataException("Premier plan de la clairière incomplet : "+group);
                foreach(var sprite in foreground)
                {
                    clearingForeground.Add(sprite);
                    sprite.Hide();
                }
            }
            clearingForeground.Sort((a,b)=>a.ZIndex.CompareTo(b.ZIndex));
            if(clearingDepth.Count<6)throw new InvalidDataException("La clairière doit disposer de plans de profondeur.");
            GD.Print($"BATTLE_DEPTH_CLEARING_OK : {clearingDepth.Count} décors indépendants ; sol et accessoires ancrés, {clearingForeground.Count} décors avant-plan.");
            return;
        }
        bool grotto=stage is BattleStage.GrottoEncounter or BattleStage.GrottoPreview;
        bool folie=stage is BattleStage.PrologueEncounter or BattleStage.ProloguePreview;
        if(!grotto&&!folie)return;
        bool lab=args.Contains("--battle-depth-lab");
        depthTour=lab&&args.Contains("--battle-depth-tour");
        var variant=lab?args.FirstOrDefault(x=>x.StartsWith("--battle-depth=",StringComparison.Ordinal))?.Split('=')[1]:"C";
        if(lab&&variant=="flat")return;
        if(variant is not ("A" or "B" or "C"))variant="C";
        battleDepth=new BattleDepthScenery(this,Canvas,variant,grotto,Tex);
        battleDepth.Update(Transform2D.Identity);
        GD.Print($"BATTLE_DEPTH_STAGE_OK : {(grotto?"Grotte":"Folie")} {variant}, cinq plans.");
    }

    void DrawAnnexLayer(bool foreground)
    {
        if(stage!=BattleStage.AnnexEncounter)return;
        // Real isolated painted props, independent of the architectural plate.
        // Leave the central floor and formation clear in every camera pose.
        var cave=roomName==TempleAnnexLinks.Find("annexe-faille-nord")?.Title;
        var tint=cave?Colors.White:WorldClock.ArenaTint(NativeProfile.WorldTime.Elapsed);
        DrawSetTransformMatrix(BattleDepthScenery.Plane(cameraPose,Canvas,foreground?1.64f:.79f,foreground?.04f:.012f));
        void Prop(string asset,Rect2 box)
        {
            var t=Tex("temple/atrium/"+asset+".webp");var scale=Math.Min(box.Size.X/t.GetWidth(),box.Size.Y/t.GetHeight());
            var size=t.GetSize()*scale;
            DrawTextureRect(t,new Rect2(box.Position+new Vector2((box.Size.X-size.X)/2,box.Size.Y-size.Y),size),false,tint);
        }
        if(cave)
        {
            if(foreground){Prop("moss-rock",new Rect2(-110,810,270,180));Prop("moss-rock",new Rect2(1530,807,275,175));}
            else {Prop("moss-rock",new Rect2(-12,343,112,80));Prop("moss-rock",new Rect2(1565,350,112,80));}
        }
        else if(foreground){Prop("rubble",new Rect2(-90,795,230,188));Prop("column-broken",new Rect2(1570,755,200,260));}
        else {Prop("amphorae",new Rect2(17,320,135,112));Prop("urn",new Rect2(1515,310,112,110));}
        WorldTransform();
    }

    void DrawClearingForeground()
    {
        if(!IsClearing)return;
        foreach(var sprite in clearingForeground)
        {
            // Global transforms include the animated grove transform and
            // local parallax; converting to this canvas avoids double zoom.
            DrawSetTransformMatrix(GetGlobalTransform().AffineInverse()*sprite.GetGlobalTransform());
            var extent=sprite.Texture.GetSize();
            DrawTextureRect(sprite.Texture,new Rect2(sprite.Centered?-extent*.5f:Vector2.Zero,extent),false,sprite.Modulate*sprite.SelfModulate*WorldClock.ArenaTint(NativeProfile.WorldTime.Elapsed));
        }
        WorldTransform();
    }

    void UpdateClearingDepth()
    {
        float s=cameraPose.Scale.X;
        var pan=cameraPose.Origin-Canvas*.5f*(1-s);
        foreach(var (sprite,original,depth) in clearingDepth)
            if(GodotObject.IsInstanceValid(sprite))
                sprite.Position=original+new Vector2(pan.X*(depth-1)/s,0);
    }
}
