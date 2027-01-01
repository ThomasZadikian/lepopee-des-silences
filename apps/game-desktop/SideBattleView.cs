using Leds.GameEngine.Domain.Combats.Tactical;
using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Tactical;
using Unit = Leds.GameEngine.Application.Combats.Dtos.TacticalCombatantRuntimeDto;

public partial class SideBattle
{
    private Font serif = null!;
    private static readonly Color ink = new("fff1d7"), gold = new("ffe098"), edge = new("a48155"), surface = new("141122f3"), muted = new("d7c6ba"), red = new("f6a190");
    private void Box(float x, float y, float w, float h, Color? c = null)
    {
        var rect = new Rect2(x, y, w, h);
        Veilles.Panel(this,rect,c??surface,new Color(gold,.69f));
    }
    private void LabelAt(string text, float x, float y, int size, Color? color = null, float width = -1, bool center = false, bool title = false)
    {
        var f = title ? serif : ThemeDB.FallbackFont;
        if (width > 0 && text.Length > 10)
        {
            var measured = f.GetStringSize(text, fontSize: size).X;
            if (measured > width)
            {
                size = Math.Max(13, (int)(size * width / measured));
                if (f.GetStringSize(text, fontSize: size).X > width)
                {
                    int low = 0, high = text.Length;
                    while (low + 1 < high)
                    {
                        int middle = (low + high) / 2;
                        if (f.GetStringSize(text[..middle] + "…", fontSize: size).X <= width) low = middle;
                        else high = middle;
                    }
                    text = text[..low] + "…";
                }
            }
        }
        var align = center ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        DrawStringOutline(f, new(x, y), text, align, width, size, phase=="ready"&&!TutorialModal?1:3, new(0, 0, 0, .7f*(color?.A??1f)));
        DrawString(f, new(x, y), text, align, width, size, color ?? ink);
    }
    private void Center(string s, float y, int size, Color? c = null, bool title = true) => LabelAt(s, 0, y, size, c, 1672, true, title);
    private void FadeBand(float y, float height,float opacity=1)
    {
        for (int i = 0; i < 120; i++)
        {
            float a = opacity*Math.Min(1, Math.Min(i, 119 - i) / 30f);
            DrawRect(new(356 + i * 8, y, 8, height), new(.06f, .04f, .1f, .93f * a));
            DrawRect(new(356 + i * 8, y, 8, 1), new Color(gold, a));
            DrawRect(new(356 + i * 8, y + height, 8, 1), new Color(gold, a));
        }
    }
    private readonly Dictionary<string,Texture2D> roundFaces = [];
    private readonly List<(Guid Id,Rect2 Bounds)> portraitTargets = [];
    private string PortraitPath(BattleProjection.Seat seat, bool full)
    {
        if(seat.Figure=="wolf")return full?Art("wolf"):"clairiere/loup-portrait.webp";
        string suffix=full?"-figure.webp":"-face.webp";
        string fig=seat.Figure switch {"mane-canon"=>"mane","elise-canon"=>"elise",_=>seat.Figure};
        string path=seat.Ally?"hero-portraits/"+fig+suffix:fig switch
        {
            "sentinelle-seuil"=>"enemy-portraits/sentinelle"+suffix,
            "veilleur-tapis"=>"enemy-portraits/veilleur"+suffix,
            "copiste-aveugle"=>"palier/portraits/copiste"+suffix,
            "page-inachevee"=>"palier/portraits/page"+suffix,
            "echo-politesse"=>"palier/portraits/echo"+suffix,
            "tome-ouvert"=>"palier/portraits/tome"+suffix,
            _=>"enemy-portraits/"+fig+suffix
        };
        return ResourceLoader.Exists("res://assets/"+path)?path:Art(seat.Figure);
    }
    private void Portrait(Guid id, Rect2 r, bool active=false, bool full=false)
    {
        var seat=seats.FirstOrDefault(x=>x.Id==id); if(seat==null)return;
        string path=PortraitPath(seat,full);
        var t=Tex(path);
        if(full)
        {
            var size=t.GetSize();var scale=Math.Min(r.Size.X/size.X,r.Size.Y/size.Y);
            DrawTextureRect(t,new Rect2(r.GetCenter()-size*scale/2,size*scale),false);return;
        }
        if(!roundFaces.TryGetValue(path,out var circle))
        {
            var source=t.GetImage();source.Convert(Image.Format.Rgba8);
            int side=Math.Min(source.GetWidth(),source.GetHeight());
            var crop=source.GetRegion(new Rect2I((source.GetWidth()-side)/2,0,side,side));
            crop.Resize(128,128,Image.Interpolation.Lanczos);
            for(int y=0;y<128;y++)for(int x=0;x<128;x++)
            {
                var c=crop.GetPixel(x,y);float alpha=Math.Clamp(64-new Vector2(x-63.5f,y-63.5f).Length(),0,1);
                crop.SetPixel(x,y,new Color(c,c.A*alpha));
            }
            roundFaces[path]=circle=ImageTexture.CreateFromImage(crop);
        }
        float radius=r.Size.X/2;var at=r.GetCenter();
        DrawCircle(at,radius,new Color("26283d"));
        DrawTextureRect(circle,r,false);
        DrawArc(at,radius,0,Mathf.Tau,96,active?gold:seat.Ally?new Color("9ed0e6"):new Color("f2ad98"),active?2:1,true);
        if(active)DrawArc(at,radius+2,0,Mathf.Tau,96,new Color(gold,.4f),2,true);
    }
    private static Color RarityInk(string? value)=>new(value?.ToLowerInvariant() switch
    {
        "uncommon"=>"72d595","rare"=>"81bae9","epic"=>"c49ce9","legendary"=>"ffb36b","chromatic"=>"ead1fa",_=>"b8afbb"
    });
    private Vector2 Offset(Guid id)
    {
        if(DreamEyeOffset(id) is Vector2 dreamOffset)return dreamOffset;
        if(ScriptedOffset(id) is Vector2 scripted)return scripted;
        if (Paralyzed(id) || reduced || phase != "action" || cue == null || !frames.TryGetValue(cue.ActorId, out var actor)) return Vector2.Zero;
        if(cue.SkillKey==PorteurWindTalents.Tailwind&&seats.Any(s=>s.Id==id&&s.Ally)&&
            (cue.ThreatenedTargetIds?.Contains(id)==true||cue.Impacts.Any(i=>i.CombatantId==id)))
            return new Vector2(TailwindShift(Mathf.Clamp(elapsed/Math.Max(.01f,motionDuration),0,1)),0);
        if(cue.SkillKey==AnnexEnemySkills.Emerge&&cue.ActorId==id&&cue.TargetId is Guid victim&&frames.TryGetValue(victim,out var under))
        {
            // Travel occurs below ground; surface under the target only during
            // the authored emergence window, then return to the existing rank.
            float progress=BattleCharsets.Progress(elapsed,contactAt,motionDuration);
            return progress is >=.28f and <=.79f?under.Foot-actor.Foot:Vector2.Zero;
        }
        var t = elapsed<=contactAt ? .44f*elapsed/Math.Max(.001f,contactAt)
            : .44f+.56f*(elapsed-contactAt)/Math.Max(.001f,motionDuration-contactAt);
        t=Mathf.Clamp(t,0,1);
        // A rank change repositions the whole affected formation, not only the mover.
        if (movement!=null && movement.TryGetValue(id,out var destination) && frames.TryGetValue(id,out var origin))
        {
            var shift=destination.Foot-origin.Foot;
            if(shift.LengthSquared()>.01f && (cue.Kind=="Move"||t>=.44f))
            {
                float k=cue.Kind=="Move"?Mathf.SmoothStep(0,1,t):Mathf.SmoothStep(.44f,1,t);
                float step=cue.Kind=="Move"?Mathf.Sin(k*Mathf.Pi)*Mathf.Abs(Mathf.Sin(k*3*Mathf.Pi))*6:0;
                return shift*k+Vector2.Up*step;
            }
        }
        if(cue.SkillKey is PrologueEnemySkills.Whisper or PrologueEnemySkills.FlameBreath or PrologueEnemySkills.BurningAura)
        {
            if(id==cue.ActorId)return Vector2.Zero;
            if(hit&&cue.Impacts.Any(h=>h.CombatantId==id&&(h.VitalityDelta>0||h.GuardAbsorbed>0)))
            {
                float age=ActionClock-ActionContact;
                if(age<.32f)return new Vector2(Mathf.Sin(age*72)*5*(1-age/.32f),0);
            }
            return Vector2.Zero;
        }
        if(cue.SkillKey==PrologueEnemySkills.Disappear)return Vector2.Zero;
        if(ActionPresentation(id) is {} motion)return motion.Shift-new Vector2(0,motion.Lift);
        if(id==cue.ActorId&&Planted(cue))return Vector2.Zero;
        var dir = actor.Foot.X < 836 ? 1 : -1;
        if (id == cue.ActorId && cue.TargetId is Guid target && frames.TryGetValue(target, out var goal))
        {
            float windup=Mathf.Sin(Mathf.Pi*Mathf.Clamp(t/.14f,0,1));
            var k = Mathf.SmoothStep(.14f, .44f, t) * (1 - Mathf.SmoothStep(.55f, .94f, t));
            if(target==id||seats.FirstOrDefault(s=>s.Id==target)?.Ally==seats.FirstOrDefault(s=>s.Id==id)?.Ally)
                return Vector2.Zero;
            var delta = goal.Foot - actor.Foot;
            return new Vector2(dir*9*windup,3*windup)+(delta - delta.LimitLength((actor.Bounds.Size.X + goal.Bounds.Size.X) * .39f)) * k - new Vector2(0, MathF.Sin(k * MathF.PI) * 16);
        }
        if (t is > .44f and < .7f && cue.Impacts.Any(h => h.CombatantId == id && h.VitalityDelta > 0))
            return new(dir * 14 * MathF.Sin((t - .44f) * MathF.PI / .26f), 0);
        return Vector2.Zero;
    }
    private readonly Dictionary<string,Texture2D> pixelArt=[];
    private Texture2D PixelSheet(string fig)
    {
        if(!pixelArt.TryGetValue(fig,out var texture))
            pixelArt[fig]=texture=new CanvasTexture{DiffuseTexture=Tex("hall-pixel/"+fig+".webp"),TextureFilter=TextureFilterEnum.Nearest};
        return texture;
    }
    private Texture2D ExpressiveSheet(string fig,bool returning=false)
    {
        string key=fig+"-expressive"+(returning?"-return":"");
        if(!pixelArt.TryGetValue(key,out var texture))
            pixelArt[key]=texture=new CanvasTexture{DiffuseTexture=Tex("hall-pixel/"+key+".webp"),TextureFilter=TextureFilterEnum.Nearest};
        return texture;
    }
    private (Vector2 Shift,float Lift,int Pose,bool Returning)? DuelPresentation(Guid id)
    {
        if(!IsClearing||reduced||phase!="action"||elapsed>=motionDuration||cue?.ActorId!=id||
           !ExpressiveBattlePoses.DuelStrike(cue)||cue.TargetId is not Guid victim||
           !frames.TryGetValue(id,out var actor)||!frames.TryGetValue(victim,out var target))
            return null;
        var pair=(seats.FirstOrDefault(s=>s.Id==id)?.Figure,seats.FirstOrDefault(s=>s.Id==victim)?.Figure);
        if(pair is not (("wolf","porteur") or ("porteur","wolf")))return null;
        bool bite=pair.Item1=="wolf";
        float progress=BattleCharsets.Progress(elapsed,contactAt,motionDuration);
        var motion=bite?ExpressiveBattlePoses.WolfAt(progress):ExpressiveBattlePoses.StrikeAt(progress);
        var travel=bite?-ExpressiveBattlePoses.Reach(target,actor,true):ExpressiveBattlePoses.Reach(actor,target,false);
        return(travel*motion.GroundFraction,motion.Lift,motion.Pose,motion.Returning);
    }
    // A raised drawing must not pull the atmosphere's ground-contact shadow up into the air.
    private (Vector2 Ground,float Lift) GroundContact(Guid id)
    {
        var offset=Offset(id);
        float lift=ActionPresentation(id)?.Lift??0;
        return(frames[id].Foot+offset+new Vector2(0,lift),lift);
    }
    private (Texture2D Art,Rect2 Destination,Rect2? Source) FigurePose(BattleProjection.Seat seat,Rect2 bounds)
    {
        bool action=phase=="action"&&elapsed<motionDuration&&cue?.ActorId==seat.Id;
        if(action&&!reduced&&seat.Figure=="mina"&&cue?.SkillKey==MinaEarthTalents.Rengorgement)
        {
            float q=Mathf.Clamp(ActionClock/Math.Max(.01f,ActionContact),0,1);
            float scale=1+.09f*Mathf.Sin(Mathf.Pi*q);
            var size=bounds.Size*scale;bounds=new Rect2(bounds.GetCenter().X-size.X/2,bounds.End.Y-size.Y,size.X,size.Y);
        }
        float progress=motionDuration>0?Mathf.Clamp(BattleCharsets.Progress(elapsed,contactAt,motionDuration),0,1):1;
        if(seat.Figure=="mina-earth-golem")
        {
            var art=Tex(Art(seat.Figure));
            float height=bounds.Size.Y;
            if(!reduced)height*=1+.012f*Mathf.Sin(visualClock*2.7f);
            var size=art.GetSize()*(height/art.GetHeight());
            return(art,new Rect2(new Vector2(bounds.GetCenter().X-size.X/2,bounds.End.Y-size.Y),size),null);
        }
        if(seat.Figure=="wolf")
        {
            var foot=new Vector2(bounds.GetCenter().X,bounds.End.Y);
            int pose=ExpressiveBattlePoses.WolfIdle;bool returning=false;
            float age=hitAt.TryGetValue(seat.Id,out float at)?(visualClock-at)*1000/actionScale:float.PositiveInfinity;
            if(!reduced&&phase!="opening"&&!DreamFrozen(seat.Id)&&!Paralyzed(seat.Id))
            {
                if(age>=0&&age<350)pose=age<245?ExpressiveBattlePoses.WolfHit:ExpressiveBattlePoses.WolfRecover;
                else if(ActionPresentation(seat.Id) is {} motion){pose=motion.Pose;returning=motion.Returning;}
                else if(action&&cue?.Kind=="Move")pose=(int)(progress*8)%2==0?ExpressiveBattlePoses.WolfRun1:ExpressiveBattlePoses.WolfRun2;
            }
            return(ExpressiveSheet("wolf",returning),ExpressiveBattlePoses.WolfDestination(foot,bounds.Size.X),BattleCharsets.Cell(pose));
        }
        if(seat.Figure is "dream-eye" or "guette-vase")
        {
            float age=hitAt.TryGetValue(seat.Id,out float at)?(visualClock-at)*1000/actionScale:float.PositiveInfinity;
            bool still=reduced||phase=="opening"||DreamFrozen(seat.Id)||Paralyzed(seat.Id);
            int frame=still?0:BattleCharsets.Frame(seat.Figure,visualClock,action?cue:null,progress,age);
            var anchor=new Vector2(bounds.GetCenter().X,bounds.End.Y);
            if(seat.Figure=="dream-eye")
            {
                // Preserve the scripted hover, movement, pulse and handoff to the dialogue.
                anchor.Y-=36;
                return(PixelSheet(seat.Figure),BattleCharsets.Destination(seat.Figure,anchor,bounds.Size.Y*DreamEyePulse()),BattleCharsets.Cell(frame));
            }
            if(!still&&action&&cue?.SkillKey=="skill.guette-vase.affut")frame=4;
            if(!still&&ActionPresentation(seat.Id) is {} ambush)frame=ambush.Pose;
            if(!still&&!action&&age>=350)
            {
                var state=roster.FirstOrDefault(u=>u.Combatant.Id==seat.Id)?.Combatant.StatusEffects;
                frame=BattleCharsets.HunterIdle(frame,state?.Any(e=>e.Key.StartsWith(MarshHunter.Warning,StringComparison.Ordinal))==true,
                    state?.Any(e=>e.Key==MarshHunter.Open)==true);
            }
            // The previous illustrated creature was scaled by width (800x400).
            // Preserve its on-screen width; the native idle drawing has 171x80 opaque pixels.
            return(PixelSheet(seat.Figure),BattleCharsets.Destination(seat.Figure,anchor,bounds.Size.X*80/171),BattleCharsets.Cell(frame));
        }
        if(BattleCharsets.Heights.ContainsKey(seat.Figure))
        {
            if(action && cue?.Kind=="Move" && !reduced && seat.Figure is "porteur" or "mina" or "thomas" or "mane-canon")
            {
                string sheet=seat.Figure=="mane-canon"?"mane":seat.Figure;
                var walkKey=sheet+"-walk";
                if(!pixelArt.TryGetValue(walkKey,out var walk))pixelArt[walkKey]=walk=new CanvasTexture{DiffuseTexture=Tex(sheet+"-walk.png"),TextureFilter=TextureFilterEnum.Nearest};
                var step=1+(int)(progress*16)%16;
                // Face the opponent even when backpedalling. The anchor stays on the projected foot.
                if(movement!=null && movement.TryGetValue(seat.Id,out var goal) && goal.Foot.X<frames[seat.Id].Foot.X)step=17-step;
                float scale=bounds.Size.Y/ExplorationCharsets.SideHeight(sheet);
                var origin=new Vector2(bounds.GetCenter().X,bounds.End.Y)-new Vector2(ExplorationCharsets.FootX,ExplorationCharsets.FootY)*scale;
                return(walk,new Rect2(origin,Vector2.One*128*scale),new Rect2(step*128,256,128,128));
            }
            int index=Array.IndexOf(seats,seat);
            float age=hitAt.TryGetValue(seat.Id,out float at)?(visualClock-at)*1000/actionScale:float.PositiveInfinity;
            // Phase freezes the initial cell on entry or reduced-motion, as in the web client.
            int frame=reduced||phase=="opening"||DreamFrozen(seat.Id)||Paralyzed(seat.Id)?0:BattleCharsets.Frame(seat.Figure,visualClock+index*.43f,action?cue:null,progress,age);
            var foot=new Vector2(bounds.GetCenter().X,bounds.End.Y);
            if(!Paralyzed(seat.Id)&&ActionPresentation(seat.Id) is {} strike)frame=strike.Pose;
            if(seat.Figure=="fantome-guerres"&&!reduced&&action)
            {
                if(cue?.SkillKey==GhostEnemySkills.Torment)frame=progress<.32f?8:progress<.82f?9:0;
                else if(cue?.SkillKey==GhostEnemySkills.Summon)frame=progress<.32f?10:progress<.82f?11:0;
                else frame=progress<.24f?4:progress<.45f?5:progress<.68f?6:progress<.9f?7:0;
            }
            if(seat.Figure=="lithophage"&&!reduced&&action&&cue?.SkillKey==AnnexEnemySkills.Tunnel)frame=progress<.45f?4:14;
            if(seat.Figure=="lithophage"&&!reduced&&action&&cue?.SkillKey==AnnexEnemySkills.Emerge)frame=progress<.32f?14:progress<.68f?12:11;
            if(ExpressiveBattlePoses.Hero(seat.Figure)&&!(action&&approach.HasValue))
            {
                var stats=roster.FirstOrDefault(u=>u.Combatant.Id==seat.Id)?.Combatant;
                bool critical=stats!=null&&life.GetValueOrDefault(seat.Id)>0&&life[seat.Id]<=stats.MaxVitality*.25f;
                bool won=phase=="verdict"&&view.Status=="Completed"&&seat.Ally;
                if(ExpressiveBattlePoses.HeroPose(seat.Figure,action?cue:null,progress,age,
                    phase=="opening",reduced,DreamFrozen(seat.Id)||Paralyzed(seat.Id),won,critical) is int expressive)
                    return(ExpressiveSheet(seat.Figure),BattleCharsets.Destination(seat.Figure,foot,bounds.Size.Y),BattleCharsets.Cell(expressive));
            }
            return(PixelSheet(seat.Figure),BattleCharsets.Destination(seat.Figure,foot,bounds.Size.Y),BattleCharsets.Cell(Paralyzed(seat.Id)?0:frame));
        }
        if(seat.Figure=="tome-ouvert")
        {
            string pose=action&&!reduced?(elapsed<contactAt?"feuillet":"tourne"):"face";
            var art=TomeSprite(pose);
            // The painted lectern remains the grounded prop; the loose page or
            // open volume sits above it at its native aspect ratio.
            float width=bounds.Size.X*(pose=="feuillet"?.46f:.95f);
            var size=art.GetSize()*(width/art.GetWidth());
            var anchor=new Vector2(bounds.GetCenter().X,bounds.Position.Y+bounds.Size.Y*.36f);
            return(art,new Rect2(anchor-new Vector2(size.X/2,size.Y),size),null);
        }
        throw new InvalidOperationException("Figurine de combat normalisée manquante : "+seat.Figure);
    }
    private readonly BattleTargetHalo targetHalo=new();
    private readonly BattleFigureHitMask figureHitMask=new();
    private Guid UnitAt(Vector2 point)
    {
        var portrait=portraitTargets.LastOrDefault(x=>x.Bounds.HasPoint(point)).Id;
        if(portrait!=Guid.Empty)return portrait;
        point=cameraPose.AffineInverse()*point;
        var label=labels.FirstOrDefault(x=>life.GetValueOrDefault(x.Key)>0&&x.Value.HasPoint(point)).Key;
        if(label!=Guid.Empty)return label;
        var ordered=seats.OrderBy(x=>frames[x.Id].Foot.Y)
            .OrderBy(x=>stage==BattleStage.MinaDream&&dreamGaze ? x.Ally : cue?.ActorId==x.Id)
            .Reverse().Where(x=>life.GetValueOrDefault(x.Id)>0).ToArray();
        // Prefer visible ink over an overlapping, unrelated transparent
        // rectangle. Keep the wide historical fallback and label targets.
        foreach(var seat in ordered)
        {
            var bounds=frames[seat.Id].Bounds;
            bounds.Position+=Offset(seat.Id);
            var (art,destination,source)=FigurePose(seat,bounds);
            if(figureHitMask.Contains(art,source,destination,point))return seat.Id;
        }
        return ordered.FirstOrDefault(x=>frames[x.Id].Bounds.HasPoint(point))?.Id??Guid.Empty;
    }
    private Texture2D? contactShadow;
    private void DrawContactShadow(Vector2 foot,float width,float lift=0)
    {
        if(contactShadow==null)
        {
            using var image=Image.CreateEmpty(64,64,false,Image.Format.Rgba8);
            for(int y=0;y<64;y++)for(int x=0;x<64;x++)
            {
                var point=new Vector2((x+.5f)/32-1,(y+.5f)/32-1);
                image.SetPixel(x,y,new Color(1,1,1,Mathf.Pow(Mathf.Max(0,1-point.LengthSquared()),3)));
            }
            contactShadow=ImageTexture.CreateFromImage(image);
        }
        // Only a soft contact shadow, never a tactical disc or outline.
        var radius=new Vector2(width*.44f,width*.11f);
        DrawTextureRect(contactShadow,new Rect2(foot-radius+new Vector2(0,3),radius*2),false,new Color(.045f,.032f,.072f,.56f-.34f*Mathf.Clamp(lift/32,0,1)));
    }
    private Texture2D TomeSprite(string pose)
    {
        var key="combat-tome-"+pose;
        if(!pixelArt.TryGetValue(key,out var tex))pixelArt[key]=tex=new CanvasTexture{DiffuseTexture=Tex("combat-tome/"+pose+".webp"),TextureFilter=TextureFilterEnum.Nearest};
        return tex;
    }
    private PicturalCharacterLight? figureLight;
    private string? lightSource;
    private Color SceneTint(Vector2 foot)
    {
        string name=IsClearing?"clairiere/sous-bois.webp":battleDepth?.BaseAsset??backdrop;
        if(figureLight==null||name!=lightSource){figureLight=new(Tex(name));lightSource=name;}
        var uv=foot/Canvas;
        if(name=="battle-stage/hall-vitraux.webp")
        {
            var t=Tex(name);var s=t.GetSize()*(Canvas.Y*1.14f/t.GetHeight());uv=(foot-new Vector2((Canvas.X-s.X)/2,Canvas.Y-s.Y))/s;
        }
        else if(name=="battle-stage/palier-archives.webp")
        {
            var t=Tex(name);var s=t.GetSize()*Math.Min(Canvas.X/t.GetWidth(),Canvas.Y/t.GetHeight());uv=(foot-(Canvas-s)/2)/s;
        }
        var c=figureLight.Tint(uv);
        if(replay.Sconces)c*=new Color(.72f,.72f,.72f,1);
        if(stage is BattleStage.ProloguePreview or BattleStage.PrologueEncounter or BattleStage.GrottoEncounter or BattleStage.GrottoPreview)
        {
            int index=0;
            foreach(var pos in UndergroundMotes())
            {
                var paintedPosition=battleDepth?.MoteGroundPosition(index++,pos)??pos;
                float light=1-Mathf.SmoothStep(25,160,foot.DistanceTo(paintedPosition));
                c=c.Lerp(stage is BattleStage.GrottoEncounter or BattleStage.GrottoPreview?new Color(1.22f,.45f,.40f,1):new Color(.65f,.92f,1.22f,1),light*.48f);
            }
            if(UndergroundLantern() is Vector2 lamp)
                c=c.Lerp(new Color(1.34f,.93f,.57f,1),(1-Mathf.SmoothStep(0,170,foot.DistanceTo(lamp)))*.64f);
        }
        if(IsClearing||stage is BattleStage.Marsh or BattleStage.AnnexEncounter)
        {
            var time=stage==BattleStage.Marsh?NativeProfile.NoOoluth.SeasonElapsed:NativeProfile.WorldTime.Elapsed;
            c*=WorldClock.ArenaTint(time);
            var bearer=seats.FirstOrDefault(s=>s.Figure=="porteur");
            if(bearer!=null&&frames.TryGetValue(bearer.Id,out var lantern))
                c=c.Lerp(new Color(1.05f,.82f,.55f),WorldClock.Night(time)*(1-Mathf.SmoothStep(15,165,foot.DistanceTo(lantern.Foot)))*.32f);
        }
        return c;
    }
    private static bool ShowFloatingTargetPreview(TacticalTargetPreviewDto preview) => preview.Kind!="Damage";

    private void Figures()
    {
        bool showHalo=phase=="ready"&&!busy&&panel is ("" or "target");
        Guid hovered=showHalo?UnitAt(GetLocalMousePosition()):Guid.Empty;
        if(showHalo&&panel=="target"&&keyboardTarget!=Guid.Empty)
            hovered=keyboardTarget;
        if(showHalo&&automatic&&panel=="target"&&selection?.Targets.FirstOrDefault() is Guid candidate)
            hovered=candidate; // Show the exact target the demonstration will confirm.
        gaugeFocus=hovered;
        bool threatPreview=phase=="enemy-choice"&&cue!=null;
        foreach (var s in seats.OrderBy(x => frames[x.Id].Foot.Y).OrderBy(x => stage==BattleStage.MinaDream&&dreamGaze ? x.Ally : cue?.ActorId == x.Id))
        {
            var rect = frames[s.Id].Bounds; rect.Position += Offset(s.Id);
            if(life[s.Id]<=0)
            {
                if(s.Figure=="wolf"&&!reduced&&hitAt.TryGetValue(s.Id,out var impact))
                {
                    float fade=Mathf.SmoothStep(0,.52f,visualClock-impact);
                    var fallen=ExpressiveSheet("wolf");
                    var foot=new Vector2(rect.GetCenter().X,rect.End.Y);
                    DrawTextureRectRegion(fallen,ExpressiveBattlePoses.WolfDestination(foot,rect.Size.X),
                        BattleCharsets.Cell(ExpressiveBattlePoses.WolfDown),new Color(.83f,.77f,.81f,1-fade));
                }
                continue;
            }
            var (art,destination,source)=FigurePose(s,rect);
            void DrawPose(Vector2 shift,Color tint)
            {
                var r=destination;r.Position+=shift;
                if(source is Rect2 cell)DrawTextureRectRegion(art,r,cell,tint);
                else DrawTextureRect(art,r,false,tint);
            }
            if (s.Figure == "tome-ouvert")
            {
                DrawTextureRect(Tex("palier/tome/pupitre.png"), rect, false);
            }
            // The annex uses the same in-floor shadow pass as the lower
            // temple, not the atmosphere child drawn above the action atlas.
            if(!IsClearing&&(air==null||stage==BattleStage.AnnexEncounter))
            {
                var contact=GroundContact(s.Id);
                DrawContactShadow(contact.Ground,rect.Size.X,contact.Lift);
            }
            bool target=selection?.Targets.Contains(s.Id)==true||HorizonRecipients.Contains(s.Id);
            var halo=BattleTargetHalo.Resolve(showHalo,life[s.Id]>0,panel=="target",target,hovered==s.Id||HorizonRecipients.Contains(s.Id)&&HorizonRecipients.Count>1,s.Ally,visualClock,reduced);
            // Enemy intention is red on the threatened silhouette only, before
            // the action begins; it is not a selectable-ally indication.
            if(threatPreview&&cue?.ThreatenedTargetIds?.Contains(s.Id)==true)
                halo=BattleTargetHalo.Threat(elapsed,reduced);
            if(showHalo&&TutorialAction==ClearingEncounter.InspectAction&&!s.Ally)
                halo=new BattleTargetHalo.State(true,true,BattleTargetHalo.Focus,BattleTargetHalo.Pulse(visualClock,reduced));
            var color=halo.Colour;
            if(DreamFrozen(s.Id))halo=new BattleTargetHalo.State(true,false,new Color("b76ff9"),BattleTargetHalo.Pulse(visualClock,reduced));
            targetHalo.Draw(this,art,source,destination,halo);
            var tint = life[s.Id] <= 0 ? new Color(.44f, .42f, .5f, .5f) : Colors.White;
            if (hit && elapsed < impactShownAt+.18f*actionScale && cue?.Impacts.Any(h => h.CombatantId == s.Id && h.VitalityDelta > 0) == true) tint = new(1.7f, .73f, .6f);
            else if(s.Figure!="dream-eye")
            {
                tint*=SceneTint(new Vector2(rect.GetCenter().X,rect.End.Y));
                if(s.Figure=="porteur")tint=tint.Lerp(Colors.White,.22f);
                else if(BattleCharsets.Heights.ContainsKey(s.Figure)&&!IsClearing)
                    tint=tint.Lerp(Colors.White,.14f);
            }
            bool intangible=s.Figure=="prologue-veilleur"&&roster.Any(u=>u.Combatant.Id==s.Id&&u.Combatant.StatusEffects.Any(e=>e.Key==PrologueEnemySkills.DisappearStatus));
            float vanish=s.Figure=="prologue-veilleur"&&phase=="action"&&cue?.ActorId==s.Id&&cue.SkillKey==PrologueEnemySkills.Disappear
                ?Mathf.SmoothStep(0,contactAt,elapsed):intangible?1:0;
            tint.A*=1-.5f*vanish;
            if(s.Figure=="lithophage"&&roster.Any(u=>u.Combatant.Id==s.Id&&u.Combatant.StatusEffects.Any(e=>e.Key==AnnexEnemySkills.Burrow)))tint.A*=.12f;
            if(!reduced&&s.Figure=="lithophage"&&cue?.ActorId==s.Id&&cue.SkillKey==AnnexEnemySkills.Emerge&&phase=="action")
            {
                float p=BattleCharsets.Progress(elapsed,contactAt,motionDuration);
                tint.A*=Mathf.SmoothStep(.25f,.40f,p)*(1-Mathf.SmoothStep(.67f,.79f,p))+Mathf.SmoothStep(.83f,.98f,p);
            }
            DrawPose(Vector2.Zero,tint);
            if(s.Figure=="porteur"&&source is Rect2 cell)
            {
                Vector2 glass;
                if(cell.Size.X==ExplorationCharsets.Cell)
                {
                    // Rank changes use the east-facing walk sheet, including backpedalling.
                    int step=(int)(cell.Position.X/ExplorationCharsets.Cell);
                    glass=new Vector2(ExplorationCharsets.FootX,ExplorationCharsets.FootY)
                        +ExplorationCharsets.PorteurLantern(2,step,1,false);
                }
                else
                {
                    int pose=(int)(cell.Position.Y/144)*4+(int)(cell.Position.X/192);
                    glass=ExpressiveBattlePoses.Glass(art==ExpressiveSheet("porteur"),pose);
                }
                var lamp=destination.Position+glass*(destination.Size.X/cell.Size.X);
                float pulse=reduced?1:1+.07f*Mathf.Sin(visualClock*6);
                DrawTextureRect(SoftGlow,new Rect2(lamp-Vector2.One*31,Vector2.One*62),false,new Color(1,.52f,.09f,.43f*pulse));
                DrawTextureRect(SoftGlow,new Rect2(lamp-Vector2.One*9,Vector2.One*18),false,new Color(1,.83f,.32f,.74f*pulse));
            }
            if(vanish>0)DrawSpectralWisps(rect,vanish);
            if(target&&panel=="target"&&selection!=null&&HorizonRecipients.Count<=1)
            {
                int index=Array.IndexOf(selection.Targets,s.Id);
                if(index is >=0 and <9)
                {
                    var badge=new Vector2(rect.End.X+10,rect.GetCenter().Y);
                    DrawCircle(badge,12,surface);
                    DrawArc(badge,12,0,Mathf.Tau,32,halo.Focused?gold:edge,1,true);
                    LabelAt((index+1).ToString(),badge.X-12,badge.Y+5,14,ink,24,true);
                }
            }
            if(target&&hovered==s.Id&&selection?.Previews?.FirstOrDefault(p=>p.TargetId==s.Id) is {} preview&&ShowFloatingTargetPreview(preview))
            {
                string text=PreviewText(preview);
                var at=TargetPreviewBounds(s.Id);
                DrawRect(at,new Color("14101fe0"));DrawRect(at,new Color(color,.7f),false,1,true);
                LabelAt(text,at.Position.X+5,at.End.Y-6,15,color,170,true);
            }

        }
    }
    private void PartyBars(Unit unit, float x, float y, float width)
    {
        var c=unit.Combatant;
        float barWidth=Math.Max(30,width-108);
        void Track(float top,int value,int max,Color color,float height,string label)
        {
            DrawRect(new(x,top,barWidth,height),new("393141"));
            DrawRect(new(x,top,barWidth*Math.Clamp((float)value/Math.Max(max,1),0,1),height),color);
            LabelAt(label,x+barWidth+5,top+height+2,15,ink,width-barWidth-5);
        }
        Track(y,life[c.Id],c.MaxVitality,new("9fcead"),6,life[c.Id]>0?$"{life[c.Id]} PV":"K.O.");
        if(c.Guard>0 && life[c.Id]>0)
        {
            float guardWidth=barWidth*Math.Clamp((float)c.Guard/Math.Max(c.MaxVitality,1),0,1);
            DrawRect(new(x,y-2,guardWidth,10),new Color("ffd36d26"));
            DrawRect(new(x,y-2,guardWidth,10),new Color("ffd66b"),false,1,true);
        }
        if(c.MaxMana>0&&life[c.Id]>0)
        {
            // Only reveal the acting hero's committed spend. The rest of the
            // queued turn, including enemy impacts, still belongs to replay.
            int mana=c.Mana;
            if(phase=="action" && hit && cue?.ActorId==c.Id && !cue.Automatic &&
                cue.Kind==TacticalCombatEventDto.SkillKind && !queue.Any(e=>e.ActorId==c.Id && e.Kind=="Skill"))
                mana=session.View.Allies.FirstOrDefault(u=>u.Combatant.Id==c.Id)?.Combatant.Mana??mana;
            Track(y+20,mana,c.MaxMana,new("88aade"),4,$"{mana}/{c.MaxMana} PM");
        }
        DrawStatusRow(c,x,y+29,width);
    }
    private readonly Dictionary<Guid, Rect2> labels = [];
    private readonly Dictionary<Guid, Rect2> targetPreviewBounds = [];
    private List<Rect2> LabelObstacles()
    {
        var blocked=frames.Values.Select(f=>f.Bounds).ToList();
        blocked.Add(HorizonLayout.R(290,0,1100,100));
        blocked.Add(HorizonLayout.R(1548,590,346,460));
        blocked.Add(HorizonLayout.R(34,535,450,505));
        return blocked;
    }
    // Reserve room beside the projected unit without moving any combatant.
    private static Rect2 FindLabelPlacement(Vector2 goal,Vector2 size,IReadOnlyCollection<Rect2> blocked)
    {
        const float gap=6;
        float maxX=1672-8-size.X,maxY=795-size.Y;
        var xs=new HashSet<float>{goal.X,8,maxX};
        var ys=new HashSet<float>{goal.Y,102,maxY};
        foreach(var r in blocked)
            foreach(float pad in new[]{0f,gap})
            {
                xs.Add(r.Position.X-size.X-pad);xs.Add(r.End.X+pad);
                ys.Add(r.Position.Y-size.Y-pad);ys.Add(r.End.Y+pad);
            }
        var best=new Rect2(goal,size);
        float overlap=float.MaxValue,score=float.MaxValue;
        foreach(float x in xs)foreach(float y in ys)
        {
            var rect=new Rect2(Math.Clamp(x,8,maxX),Math.Clamp(y,102,maxY),size);
            float area=0,near=0;
            foreach(var r in blocked)
            {
                area+=rect.Intersection(r).Area;
                near+=rect.Intersection(r.Grow(gap)).Area;
            }
            float cost=goal.DistanceTo(rect.Position)+2*near/size.Y;
            if(area<overlap||area==overlap&&cost<score)
            {
                best=rect;overlap=area;score=cost;
                if(area==0&&cost==0)return best;
            }
        }
        return best;
    }
    private Rect2 TargetPreviewBounds(Guid id)
    {
        if(targetPreviewBounds.TryGetValue(id,out var cached))return cached;
        var anchor=labels.GetValueOrDefault(id,frames[id].Bounds);
        var size=new Vector2(180,25);
        var blocked=LabelObstacles();
        blocked.AddRange(labels.Values);
        // Keep the damage preview above the whole name/HP/mana/status group,
        // not between the label and the sprite. Allies have no floating label.
        var goal=new Vector2(anchor.GetCenter().X-size.X/2,anchor.Position.Y-size.Y-6);
        return targetPreviewBounds[id]=FindLabelPlacement(goal,size,blocked);
    }
    private void LayoutLabels()
    {
        labels.Clear();targetPreviewBounds.Clear();
        var blocked=LabelObstacles();
        foreach(var enemy in roster.Where(u=>u.Combatant.Side!="Player").OrderBy(u=>frames[u.Combatant.Id].Bounds.Position.Y))
        {
            var c=enemy.Combatant;
            if(c.CurrentVitality==0)continue;
            var frame=frames[c.Id];
            float height=c.StatusEffects.Count>0?65:48;
            var goal=new Vector2(frame.Bounds.GetCenter().X-92,frame.Bounds.Position.Y-height-12);
            var box=FindLabelPlacement(goal,new(184,height),blocked);
            blocked.Add(box);labels[c.Id]=box;
        }
    }
    private void Hud()
    {
        if(phase=="ready"){HorizonReadyHud();return;}
        portraitTargets.Clear();
        var order=view.InitiativeOrder.ToArray();
        const float gap=16, size=55;
        float start=836-(order.Length*(size+gap)-gap+8)/2;
        for(int i=0;phase!="action" && i<order.Length;i++)
        {
            var id=order[i];bool active=id==(cue?.ActorId??view.ActiveCombatantId);
            float d=active?size*1.16f:size;var r=new Rect2(start+(size-d)/2,25+(size-d)/2,d,d);
            Portrait(id,r,active);
            var enemy=roster.FirstOrDefault(u=>u.Combatant.Id==id&&u.Combatant.Side=="Enemy");
            portraitTargets.Add((id,enemy==null?r:r.GrowIndividual(0,0,0,12)));
            if(enemy!=null)
            {
                DrawEnemyArcs(enemy.Combatant,r);
                if(id==gaugeFocus)DrawArc(r.GetCenter(),d/2+2,0,Mathf.Tau,72,gold,2,true);
            }
            if(active)LabelAt("◆",r.Position.X,enemy==null?r.End.Y+11:r.Position.Y-4,15,gold,r.Size.X,true);
            if(roster.FirstOrDefault(u=>u.Combatant.Id==id) is {} unit)DrawPortraitStatuses(unit.Combatant,r);
            start+=size+gap;
        }
        if(phase!="action")
        {
            Veilles.Panel(this,new Rect2(754,98,164,26),new Color("14101fdb"),new Color("d6ad7180"));
            Center($"T O U R  {view.RoundNumber}",117,13,gold,false);
            TurnIdentity();
        }
        bool targeting=phase=="ready" && panel=="target";
        bool readingCard=phase=="ready" && reading!=null && TutorialAction==null;
        if(phase!="action" && !targeting && !(phase=="enemy-choice" && cue?.SentinelSeal!=null))
        {
            if(readingCard){Wash(613);ReadAction();}
            else if(phase=="ready" && panel=="")Wash(740);
            DrawParty();
        }
        if (phase=="turn" && cue!=null)
        {
            Veilles.Panel(this,new Rect2(577,132,518,60),surface,edge);
            Center("Tour de "+cue.ActorName,173,29);
            return;
        }
        if (phase == "action" && cue != null)
        {
            HorizonParty();
            // The arena is allowed a genuine quiet beat: no action banner, readouts
            // or command controls remain after this fade, before the next cue.
            float feedback=ActionFeedbackAlpha;
            if(feedback<=.001f)return;
            Veilles.Panel(this,new Rect2(516,134,640,87),new Color(surface,feedback*.94f),new Color(edge,feedback));
            Center(cue.ActorName.ToUpperInvariant(),164,15,new Color(gold,feedback),false);
            LabelAt(ActionName(cue),538,204,36,new Color(ink,feedback),596,true,true);
            if(hit&&ArtResult(cue) is { } result)
                LabelAt(result,540,248,19,new Color(gold,feedback),592,true);
            // All resolved feedback, including heroic triggers, shares the same screen-space cards.
            if(hit)DrawImpactReadouts();
            return;
        }
        bool compare=AttackTargetSelection && Input.IsKeyPressed(Key.Shift);
        WorldTransform();
        DrawEnemyGauges(compare);
        if(stage==BattleStage.Marsh&&!compare&&phase=="ready")
        {
            var cueStatus=view.Enemies.Single().Combatant.StatusEffects.FirstOrDefault(e=>
                e.Key.StartsWith(MarshHunter.Warning,StringComparison.Ordinal)||e.Key==MarshHunter.Open);
            if(cueStatus!=null)
            {
                Box(635,142,402,41);
                LabelAt(cueStatus.DisplayName,641,170,21,cueStatus.Key==MarshHunter.Open?gold:red,390,true);
            }
        }
        ScreenTransform();
        if(!compare)DrawEnemyDetail();
        if(phase=="enemy-choice"&&cue!=null){DrawEnemyMenu(cue);return;}
        if(panel is not ("journal" or "meter" or "menu")&&(panel!="inspect"||profileLesson<0))
        {
            if (phase=="ready" && TutorialAction!=null)
            {
                Box(412,634,848,75,new Color("171326dd"));
                LabelAt(TutorialTitle(),430,659,19,gold,810);
                LabelAt(TutorialInstruction(),430,688,18,ink,810);
            }
            if(panel=="items"){DrawBattleItems();return;}
            DrawRanks();
            if(targeting){TargetStrip();return;}
            if(!readingCard && panel!="")Veilles.Panel(this,dock,new Color("141224f2"),new Color("d2a864be"));
            if(panel is not ("" or "inspect"))LabelAt(heading,dock.Position.X+15,dock.Position.Y+21,17,ink,dock.Size.X-30);
            else if(hint!="")LabelAt(hint,dock.Position.X+14,dock.End.Y-8,14,gold,dock.Size.X-28);
        }
    }
    // Foreground transient passes are separate from HUD. Painted effects
    // are not clipped by branches, front arches or room props, and the action
    // banner stays readable above them. Persistent scenery remains layered.
    private void DrawActionPaint()
    {
        if(phase!="action"||cue==null||
            (reduced?elapsed>=contactAt+BattleFxReadability.StillImpactDuration:elapsed>=motionDuration))return;
        WorldTransform();
        if (frames.TryGetValue(cue.ActorId, out var source))
        {
            var ids=cue.Impacts.Select(h=>h.CombatantId).Concat(cue.MinaDetonations?.Select(h=>h.TargetId)??[])
                .Concat(cue.HeroicCues?.Select(h=>h.TargetId)??[])
                .Concat(cue.TargetId is Guid t?[t]:[]).Distinct().ToList();
            if(cue.SpawnedId is Guid spawned&&!ids.Contains(spawned))ids.Add(spawned);
            if(ids.Count==0)ids.Add(cue.ActorId);
            bool shared=true;
            var origin=source.Bounds.GetCenter()+Offset(cue.ActorId);
            if(cue.SkillKey is PorteurInnate.Key or PorteurFireTalents.Gerbes or PorteurFireTalents.Veille or PorteurEarthTalents.Wall or PorteurEarthTalents.Crust or PorteurWindTalents.Slash or PorteurWindTalents.Haste or PorteurWindTalents.Tailwind)
            {
                // Keep the emission point fixed after release, including during recovery.
                var plate=BattleCharsets.Destination("porteur",new(source.Bounds.GetCenter().X,source.Bounds.End.Y),source.Bounds.Size.Y);
                var glass=ExpressiveBattlePoses.Glass(!reduced,reduced?0:ExpressiveBattlePoses.Cast);
                origin=plate.Position+glass*(plate.Size.X/192);
            }
            if(cue.SkillKey==SatyrTalents.Lightning&&cue.TargetId is Guid boltTarget&&frames.TryGetValue(boltTarget,out var boltDest))
                BattlePaint.DrawLightning(this,origin+new Vector2(source.Bounds.Size.X*.18f,-source.Bounds.Size.Y*.06f),
                    boltDest.Bounds.GetCenter()+Offset(boltTarget),ActionClock,ActionContact,reduced);
            DrawCombatItemFlight(cue,origin);
            DrawIceAction(cue,origin);
            DrawPorteurFireAction(cue,origin,source.Bounds.Size.Y);
            DrawEarthAction(cue,origin,source.Bounds.Size.Y);
            DrawWindAction(cue,origin,source.Bounds.Size.Y);
            DrawMinaEarthAction(cue,origin,source.Bounds.Size.Y);
            DrawMinaWindAction(cue,origin,source.Bounds.Size.Y);
            DrawMinaDarkAction(cue,origin,source.Bounds.Size.Y);
            DrawHizumiWaterAction(cue,origin,source.Bounds.Size.Y);
            foreach(var id in ids)
            {
                var dest=frames.GetValueOrDefault(id);
                if(dest==null&&cue.SpawnedId==id)
                {
                    var unit=session.View.Enemies.Concat(session.View.Allies).SingleOrDefault(u=>u.Combatant.Id==id);
                    if(unit!=null)
                    {
                        var placement=ProjectFormation([..seats,BattleProjection.From(unit,unit.Combatant.Side=="Player")]);
                        dest=placement.GetValueOrDefault(id);
                    }
                }
                if(dest==null)continue;
                paint.Draw(this,ActionClock,origin,dest.Bounds.GetCenter()+Offset(id),dest.Bounds.Size.Y,reduced,id,shared,ActionContact,RankGroundModule(cue)!=null,source.Bounds.Size.Y,cameraPose);
                shared=false;
            }
        }
    }
    private void DrawEnemyMenu(TacticalCombatEventDto e)
    {
        if(e.SentinelSeal is {} seal)
        {
            Wash(680);
            DrawParty();
            string ranks=string.Join(" · ",seal.Ranks.Select(Rank));
            LabelAt(ActionName(e),49,742,38,ink,468,false,true);
            LabelAt("SCEAU    /    "+ranks.ToUpperInvariant(),51,784,18,red,471);
            LabelAt($"Impact au prochain tour de {e.ActorName}.",563,738,24,ink,1020);
            LabelAt("Quittez le rang marqué ou mettez le lanceur K.O.",564,779,21,gold,1020);
            return;
        }
        Veilles.Panel(this,new Rect2(520,706,632,94),surface,new Color(red,.7f));
        LabelAt("INTENTION    ·    "+e.ActorName,542,737,16,red,588,true);
        LabelAt(ActionName(e),542,778,32,ink,588,true,true);
    }
    private string[] Report()
    {
        if (panel == "journal") return journal.AsEnumerable().Reverse().ToArray();
        if (panel == "meter" && developerMode) return view.DamageMeter?.Entries.Select(e =>
            $"{e.SourceName}   ·   {e.SkillName}      {e.Normal + e.Critical + e.Periodic} dégâts     {e.Guard} absorbés     {e.CriticalHits+e.PeriodicCriticalHits} crit.").ToArray() ?? [];
        if (panel != "inspect") return [];
        return []; // The dossier is its own native sidebar, not a report.
    }
    private static string? RankGroundModule(TacticalCombatEventDto? e)=>e?.SkillKey switch
    {
        "skill.hall.sentinel.seal"=>"fault","skill.hall.sentinel.gate"=>"gatefault",
        "skill.hall.sentinel.seal.release" or "skill.hall.sentinel.gate.release"=>"quake",_=>null
    };
    private (Vector2 Foot,float Height)? RankAnchor(string rank)
    {
        var number=rank switch {"front"=>0,"middle"=>1,"back"=>2,_=>-1};
        if(number<0)return null;
        var members=seats.Where(s=>s.Ally&&!s.Dead&&s.Rank==number).ToArray();
        if(members.Length>0)return (members.Aggregate(Vector2.Zero,(p,s)=>p+frames[s.Id].Foot)/members.Length,
            members.Average(s=>frames[s.Id].Bounds.Size.Y));
        // A ground attack still has a destination if a rank is completely empty.
        // Project a visual-only replacement of a real seat with the same camera, without adding a combatant.
        var reference=seats.FirstOrDefault(s=>s.Ally);
        if(reference==null)return null;
        var layout=seats.Select(s=>s.Id==reference.Id?s with {Rank=number,Dead=false}:s).ToArray();
        var f=ProjectFormation(layout)[reference.Id];
        return (f.Foot,f.Bounds.Size.Y);
    }
    private void DrawRankGround()
    {
        var active=phase=="action"&&elapsed<motionDuration?RankGroundModule(cue):null;
        var activeRanks=active!=null?(cue?.GroundRanks??cue?.SentinelSeal?.Ranks??[]):[];
        foreach(var seal in replay.Seals)
            foreach(var rank in seal.Ranks)
                if((!activeRanks.Contains(rank)||!hit)&&RankAnchor(rank) is {} at)
                    paint.DrawModule(this,seal.SafeRank!=null?"gatehold":"crack",at.Foot,at.Height,visualClock,reduced,true,Tex);
        if(active!=null&&ActionClock>=ActionContact-.06f)
            foreach(var rank in activeRanks)
                if(RankAnchor(rank) is {} at)
                    paint.DrawModule(this,active,at.Foot,at.Height,
                        Math.Max(0,ActionClock-ActionContact+.06f),reduced,false,Tex);
    }
    private bool Paralyzed(Guid id)=>roster.Any(u=>u.Combatant.Id==id&&u.Combatant.StatusEffects.Any(e=>e.Key==CampaignStatusCatalog.ParalysisKey));
    private void DrawPersistentFigures()
    {
        foreach(var unit in roster.Where(u=>u.Combatant.CurrentVitality>0))
        {
            if(!frames.TryGetValue(unit.Combatant.Id,out var f))continue;
            var at=f.Bounds.GetCenter()+Offset(unit.Combatant.Id);
            var effects=unit.Combatant.StatusEffects;
            if(BattleStatusPaint.Selected(effects,visualClock)==BattleStatusPaint.Mark.Frenzy)
                paint.DrawModule(this,"heat",at,f.Bounds.Size.Y,visualClock,reduced,true,Tex);
            if(BattleStatusPaint.Selected(effects,visualClock)==BattleStatusPaint.Mark.Miniature)
                paint.DrawModule(this,"tiny",at-new Vector2(0,f.Bounds.Size.Y*.22f),f.Bounds.Size.Y,visualClock,reduced,true,Tex);
            if(BattleStatusPaint.Selected(effects,visualClock)==BattleStatusPaint.Mark.TimeStop)
                paint.DrawModule(this,"freeze",at,f.Bounds.Size.Y,visualClock,true,false,Tex);
        }
    }
    private void DrawGalvanized(Rect2 bounds)
    {
        var pulse=reduced?.7f:.72f+.19f*Mathf.Sin(visualClock*5);
        foreach(var side in new[]{-1,1})
            paint.DrawModule(this,BattleStatusPaint.GalvanizedModule,bounds.GetCenter()+new Vector2(side*bounds.Size.X*.37f,0),
                bounds.Size.Y,visualClock+(side<0?0:.27f),reduced,true,Tex,angle:-.18f*side,camera:cameraPose,alpha:pulse);
    }
    private void DrawActiveStatusMarks()
    {
        foreach(var unit in roster.Where(u=>u.Combatant.CurrentVitality>0))
            if(frames.TryGetValue(unit.Combatant.Id,out var f))
            {
                var bounds=new Rect2(f.Bounds.Position+Offset(unit.Combatant.Id),f.Bounds.Size);
                var state=BattleStatusPaint.Selected(unit.Combatant.StatusEffects,visualClock);
                if(state==BattleStatusPaint.Mark.Burn)
                {
                    var anchors=BattleStatusPaint.BurningAnchors(bounds);
                    for(int i=0;i<anchors.Length;i++)
                        paint.DrawModule(this,BattleStatusPaint.BurningModule,anchors[i],bounds.Size.Y,
                            visualClock+i*1.35f/7f,reduced,true,Tex);
                }
                else if(state==BattleStatusPaint.Mark.Galvanized)DrawGalvanized(bounds);
                else if(state==BattleStatusPaint.Mark.Protection)DrawEarthProtection(bounds);
                else if(state==BattleStatusPaint.Mark.Weakened)DrawMinaWeakened(bounds);
                else if(state==BattleStatusPaint.Mark.DarkVows)DrawMinaDarkVowState(bounds);
                else if(state==BattleStatusPaint.Mark.WaterWard)DrawWaterWard(bounds,visualClock);
                else if(state==BattleStatusPaint.Mark.Concentrated)DrawWaterRipples(bounds,visualClock);
                else if(state==BattleStatusPaint.Mark.Weakness)
                    paint.DrawModule(this,"status-weakness-earth",new Vector2(bounds.GetCenter().X,bounds.End.Y-3),
                        bounds.Size.Y,visualClock,reduced,true,Tex,aspectY:.35f);
                else if(state is BattleStatusPaint.Mark.Haste or BattleStatusPaint.Mark.Bleeding)DrawWindState(bounds,state.Value);
                else BattleStatusPaint.Draw(this,bounds,state,visualClock,reduced);
                if(unit.Combatant.StatusEffects.Any(e=>e.Key==PorteurEarthTalents.MarkKey))
                    DrawEarthMark(bounds);
            }
    }
    private void DrawSpectralWisps(Rect2 bounds,float amount)
    {
        var center=bounds.GetCenter();
        for(int i=0;i<14;i++)
        {
            float t=reduced?0:visualClock;
            float theta=i*2.39996f+t*(.24f+(i%3)*.10f);
            var position=center+new Vector2(Mathf.Cos(theta)*bounds.Size.X*.43f,Mathf.Sin(theta*1.17f)*bounds.Size.Y*.53f);
            float a=amount*(.22f+.16f*Mathf.Sin(theta*2));
            DrawCircle(position,6,new Color(.55f,.77f,.94f,a*.22f),true);
            DrawCircle(position,1.7f,new Color(.87f,.95f,1,a),true);
        }
    }
    private void DrawWhisperWave(Vector2 center)
    {
        float total=Math.Max(1f,frames.Where(kv=>seats.Any(s=>s.Id==kv.Key&&s.Ally)).Max(kv=>kv.Value.Bounds.GetCenter().DistanceTo(center)));
        float p=reduced?.7f:Mathf.Clamp(elapsed/Math.Max(.01f,contactAt),0,1.35f);
        float radius=8+total*p;
        float a=(1-Mathf.Clamp(p/1.35f,0,1))*.65f;
        for(int i=0;i<4;i++)DrawArc(center,radius+i*7,0,Mathf.Tau,128,new Color(.66f,.91f,.89f,a/(i+1)),4+i*2,true);
    }
    private static readonly Vector2[] MoteOrigins=[new(.19f,.43f),new(.39f,.53f),new(.54f,.37f),new(.71f,.55f),new(.83f,.40f),new(.48f,.65f)];
    private IEnumerable<Vector2> UndergroundMotes()
    {
        float t=reduced?0:visualClock;
        for(int i=0;i<MoteOrigins.Length;i++)
            yield return MoteOrigins[i]*Canvas+new Vector2(64*Mathf.Sin(t*.29f+i*2.39f),27*Mathf.Cos(t*.41f+i*1.83f));
    }
    private Vector2? UndergroundLantern()
    {
        var carrier=seats.FirstOrDefault(x=>x.Figure=="porteur"&&life.GetValueOrDefault(x.Id)>0);
        if(carrier==null||!frames.TryGetValue(carrier.Id,out var f))return null;
        var plate=BattleCharsets.Destination("porteur",new(f.Bounds.GetCenter().X,f.Bounds.End.Y),f.Bounds.Size.Y);
        return plate.Position+new Vector2(120,116)*(plate.Size.X/192)+Offset(carrier.Id);
    }
    private GradientTexture2D? moteGlow;
    private GradientTexture2D SoftGlow=>moteGlow??=new GradientTexture2D{Width=128,Height=128,Fill=GradientTexture2D.FillEnum.Radial,FillFrom=new(.5f,.5f),FillTo=new(1,.5f),
            Gradient=new Gradient{Colors=[new Color(1,1,1,.9f),new Color(1,1,1,.18f),new Color(1,1,1,0)],Offsets=[0,.28f,1]}};
    private void DrawUndergroundLights()
    {
        if(stage is not (BattleStage.ProloguePreview or BattleStage.PrologueEncounter or BattleStage.GrottoEncounter or BattleStage.GrottoPreview))return;
        bool red=stage is BattleStage.GrottoEncounter or BattleStage.GrottoPreview;
        int i=0;
        foreach(var pos in UndergroundMotes())
        {
            if(battleDepth!=null)DrawSetTransformMatrix(battleDepth.MoteTransform(i));
            float pulse=reduced?.7f:.72f+.19f*Mathf.Sin(visualClock*1.35f+i);
            i++;
            DrawTextureRect(SoftGlow,new Rect2(pos-new Vector2(95,65),new Vector2(190,130)),false,red?new Color(.96f,.15f,.23f,pulse*.27f):new Color(.32f,.62f,.98f,pulse*.27f));
            DrawTextureRect(SoftGlow,new Rect2(pos-Vector2.One*13,Vector2.One*26),false,red?new Color(1,.32f,.30f,pulse*.92f):new Color(.46f,.81f,1,pulse*.92f));
            DrawCircle(pos,2.4f,red?new Color(1,.70f,.59f,pulse):new Color(.84f,.97f,1,pulse),true);
        }
        WorldTransform();
        if(UndergroundLantern() is Vector2 lamp)
            DrawTextureRect(SoftGlow,new Rect2(lamp-new Vector2(114,83),new Vector2(228,166)),false,new Color(1,.65f,.24f,.32f));
    }
    private GradientTexture2D? veilGlow;
    private void DrawCombatVeil()
    {
        if(!roster.Any(u=>u.Combatant.StatusEffects.Any(e=>e.Key==CombatArts.VeilStatus)))return;
        veilGlow??=new GradientTexture2D{Width=256,Height=256,Fill=GradientTexture2D.FillEnum.Radial,
            FillFrom=new(.5f,.5f),FillTo=new(1,.5f),Gradient=new Gradient{
                Colors=[new Color(1,.80f,.40f,.35f),new Color(.98f,.73f,.32f,.11f),new Color(.8f,.55f,.15f,0)],Offsets=[0,.48f,1]}};
        foreach(var unit in roster.Where(u=>u.Combatant.CurrentVitality>0&&BattleStatusPaint.Selected(u.Combatant.StatusEffects,visualClock)==BattleStatusPaint.Mark.Veil))
        {
            if(!frames.TryGetValue(unit.Combatant.Id,out var f))continue;
            Vector2 size=new(f.Bounds.Size.Y*2.7f,f.Bounds.Size.Y*1.6f);
            DrawTextureRect(veilGlow,new Rect2(f.Bounds.GetCenter()+Offset(unit.Combatant.Id)-size/2,size),false,
                new Color(1,1,1,reduced?.85f:.85f+.12f*Mathf.Sin(visualClock*2.2f)));
        }
    }
    private Texture2D? stageShade;
    private void DrawBattleBackdrop()
    {
        var texture=Tex(backdrop);
        if(backdrop=="battle-stage/hall-vitraux.webp")
        {
            // Historical HallCombatBackdrop: 114% height, anchored to the floor, no distortion.
            var size=texture.GetSize()*(Canvas.Y*1.14f/texture.GetHeight());
            DrawTextureRect(texture,new Rect2((Canvas.X-size.X)/2,Canvas.Y-size.Y,size.X,size.Y),false,
                replay.Sconces?new Color(.72f,.72f,.72f):Colors.White);
            if(stageShade==null)
            {
                var shade=Image.CreateEmpty(64,64,false,Image.Format.Rgba8);
                for(int y=0;y<64;y++)for(int x=0;x<64;x++)
                {
                    float t=y/63f,v=x/63f;
                    float a=t<.4f?.8f*(1-t/.4f):t>.75f?.55f*(t-.75f)/.25f:.06f;
                    float b=.45f*Mathf.Max(0,1-Math.Min(v,1-v)/.22f);
                    shade.SetPixel(x,y,new Color(.025f,.02f,.06f,1-(1-a)*(1-b)));
                }
                stageShade=ImageTexture.CreateFromImage(shade);
            }
            DrawTextureRect(stageShade,new Rect2(Vector2.Zero,Canvas),false);
        }
        else if(backdrop=="battle-stage/palier-archives.webp")
        {
            // Historical V2 archives use object-fit:contain; never stretch the perspective.
            var scale=Math.Min(Canvas.X/texture.GetWidth(),Canvas.Y/texture.GetHeight());
            var size=texture.GetSize()*scale;DrawRect(new Rect2(Vector2.Zero,Canvas),new Color(.025f,.025f,.06f));
            DrawTextureRect(texture,new Rect2((Canvas-size)/2,size),false);
        }
        else DrawTextureRect(texture,new Rect2(Vector2.Zero,Canvas),false,stage==BattleStage.Marsh?WorldClock.ArenaTint(NativeProfile.NoOoluth.SeasonElapsed):stage==BattleStage.AnnexEncounter&&roomName!=TempleAnnexLinks.Find("annexe-faille-nord")?.Title?WorldClock.ArenaTint(NativeProfile.WorldTime.Elapsed):Colors.White);
    }
    private readonly BattleArtSeal artSeal=new();
    private bool ArtSealActive => phase=="action"&&elapsed<motionDuration&&cue!=null&&
        BattleArtSeal.IsInvocation(cue,roster.FirstOrDefault(u=>u.Combatant.Id==cue.ActorId)?.Combatant.Skills);
    private void DrawArtSeal()
    {
        if(!ArtSealActive||cue==null||life.GetValueOrDefault(cue.ActorId)<=0||
           !frames.TryGetValue(cue.ActorId,out var actor))return;
        artSeal.Draw(this,actor.Foot+Offset(cue.ActorId),actor.Bounds.Size.Y,
            BattleArtSeal.Sample(ActionClock,ActionContact,ActionMotion,reduced));
    }
    public override void _Draw()
    {
        if (view == null || smoke && !checkingDraw) return;
        // A skipped headless redraw has no new hit geometry. Retain the last
        // real rendered badge list until the next complete drawing pass.
        statusHits.Clear();
        if(ProfileOpen&&!HorizonModalOpen){DrawProfile();checkingDraw=false;return;}
        if(AtlasOpen){DrawEnemyAtlas();checkingDraw=false;return;}
        WorldTransform();
        if (!IsClearing && battleDepth==null) DrawBattleBackdrop();
        if(dreamSky!=null)DrawTextureRect(dreamSky.Texture,new Rect2(Vector2.Zero,Canvas),false);
        battleDepth?.DrawMiddle(this);DrawAnnexLayer(false);
        DrawUndergroundLights();
        if(ShowingVictory)
        {
            VictoryParty();
            battleDepth?.DrawForeground(this,visualClock,reduced);
            DrawClearingForeground();DrawAnnexLayer(true);
            ScreenTransform();DrawVictory();checkingDraw=false;return;
        }
        HorizonRankLines();DrawRankGround();DrawIceGround();DrawShadowSeals();DrawHizumiHaloGround();MarkFormation();DrawCombatVeil();DrawInvocationLight();DrawImpactPigment();DrawArtSeal();DrawDreamEyeLight();
        Figures();DrawMaterializedOurson();DrawMinaWindPersistentBeat();DrawPersistentFigures();DrawAnnexEffects(persistent:true);
        battleDepth?.DrawForeground(this,visualClock,reduced);
        DrawClearingForeground();DrawAnnexLayer(true);
        DrawActiveStatusMarks();DrawIceMarks();
        if(phase=="action"&&elapsed<motionDuration&&cue?.SkillKey==PrologueEnemySkills.Whisper&&frames.TryGetValue(cue.ActorId,out var waveSource))
            DrawWhisperWave(waveSource.Bounds.GetCenter()+Offset(cue.ActorId));
        DrawAnnexEffects(persistent:false);
        if(phase=="action"&&elapsed<motionDuration&&cue?.SkillKey==PrologueEnemySkills.FlameBreath)DrawSalamanderBreath();
        DrawActionPaint();
        ScreenTransform();
        if(DrawDreamDialogue()||DrawScriptedDialogue()||DrawReward()||DrawTutorialGuard())return;
        if (phase is "opening" or "verdict")
        {
            DrawRect(new(Vector2.Zero, Canvas), new(0.03f, .02f, .08f, .55f));
            if (phase == "opening")
            {
                DrawTextureRect(Tex("transitions/silences.webp"), new(Vector2.Zero, Canvas), false, new(1, 1, 1, .65f));
                FadeBand(375, 175); Center(IsClearing ? "LA CLAIRIÈRE" : roomName.ToUpperInvariant(), 430, 18, gold, false);
                var featured = seats.FirstOrDefault(u => u.Boss) ?? seats.First(u => !u.Ally);
                var enemy = view.Enemies.First(u => u.Combatant.Id == featured.Id).Combatant;
                Center(enemy.DisplayName, 505, enemy.DisplayName.Length > 25 ? 46 : 60);
                var rarity = enemy.Rarity?.ToLowerInvariant() switch
                { "uncommon" => "Inhabituel", "rare" => "Rare", "epic" => "Épique", "legendary" => "Légendaire", "chromatic" => "Chromatique", _ => "" };
                if (rarity != "") Center(rarity, 543, 18, gold, false);
            }
            else
            {
                FadeBand(302, 350); Center("◇", 370, 42, gold, false); Center("FIN DU COMBAT", 418, 18, gold, false);
                Center(stage==BattleStage.MinaDream?"Défaite":ScriptedVerdict(view.Status), 512, 89);
            }
        }
        else Hud();
        checkingDraw=false;
        if(StatusOpen&&!HorizonModalOpen){DrawStatusWindow();return;}
        if(panel=="inspect"&&profileLesson>=0)DrawProfileLesson();
        if (!HorizonModalOpen && panel is ("journal" or "meter" or "menu"))
        {
            DrawRect(new(Vector2.Zero, Canvas), new(.04f, .02f, .08f, .77f));
            Box(405, 182, 862, 570);
            Center(panel switch { "journal" => "Journal de combat", "meter" => "Bilan des dégâts", "inspect" => "Dossier", _ => "Combat" }, 252, 44, gold);
            var lines = Report();
            int j = 0;
            foreach (var line in lines.Skip(page * 10).Take(10))LabelAt(line,448,307+j++*35,18,ink,775);
            if (lines.Length == 0 && panel != "menu") Center("Aucune donnée pour ce tour", 415, 26);
        }
    }
}
