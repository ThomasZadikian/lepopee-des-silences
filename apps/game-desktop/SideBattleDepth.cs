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
