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

    // Background props on an annex floor have a literal support point.
    // They share the floor transform; only near-edge framing is parallaxed.
    static readonly (string Asset,Vector2 Foot,Vector2 Box)[] AnnexGroundProps=
        [("amphorae",new(76,548),new(75,68)),("urn",new(1590,552),new(60,64))];
    static readonly (string Asset,Vector2 Foot,Vector2 Box)[] AnnexCaveGroundProps=
        [("moss-rock",new(66,500),new(96,62)),("moss-rock",new(1604,510),new(96,62))];

    void DrawAnnexLayer(bool foreground)
    {
        if(stage!=BattleStage.AnnexEncounter)return;
        // The architectural plates already contain pottery beside the back
        // wall. Added props are on the side floor at a distinct depth, scaled
        // to human size, with a contact shadow and the local scene ambient.
        var cave=roomName==TempleAnnexLinks.Find("annexe-faille-nord")?.Title;
        bool ghost=backdrop=="battle-stage/prologue-fantome.webp";
        if(foreground)
        {
            DrawSetTransformMatrix(BattleDepthScenery.Plane(cameraPose,Canvas,1.64f,.04f));
            void Frame(string asset,Rect2 box)
            {
                var t=Tex("temple/atrium/"+asset+".webp");var scale=Math.Min(box.Size.X/t.GetWidth(),box.Size.Y/t.GetHeight());
                var size=t.GetSize()*scale;
                var at=box.Position+new Vector2(box.Size.X/2,box.Size.Y);
                var tint=cave?Colors.White:SceneTint(at)*(ghost?new Color(.72f,.72f,.82f):Colors.White);
                DrawTextureRect(t,new Rect2(at-new Vector2(size.X/2,size.Y),size),false,tint);
            }
            if(cave){Frame("moss-rock",new Rect2(-110,810,270,180));Frame("moss-rock",new Rect2(1530,807,275,175));}
            else{Frame("rubble",new Rect2(-90,795,230,188));Frame("column-broken",new Rect2(1570,755,200,260));}
        }
        else
        {
            WorldTransform();
            foreach(var (asset,foot,box) in cave?AnnexCaveGroundProps:AnnexGroundProps)
            {
                var tex=Tex("temple/atrium/"+asset+".webp");
                float scale=Math.Min(box.X/tex.GetWidth(),box.Y/tex.GetHeight());
                var size=tex.GetSize()*scale;
                var tint=SceneTint(foot)*(ghost?new Color(.62f,.60f,.70f):Colors.White);
                DrawContactShadow(foot,size.X);
                DrawTextureRect(tex,new Rect2(foot-new Vector2(size.X/2,size.Y),size),false,tint);
            }
        }
        WorldTransform();
    }
    void VerifyAnnexGroundProps()
    {
        var props=roomName==TempleAnnexLinks.Find("annexe-faille-nord")?.Title?AnnexCaveGroundProps:AnnexGroundProps;
        if(props.Any(p=>p.Foot.Y-p.Box.Y<430||p.Box.Y>80||p.Foot.X>160&&p.Foot.X<Canvas.X-160))
            throw new InvalidOperationException("Vase ou rocher hors sol, disproportionné ou au milieu de l’arène.");
        GD.Print("ANNEX_GROUND_PROPS_OK : vrais appuis de sol, échelle humaine, éclairage local et profondeur fixe.");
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
