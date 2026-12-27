using Leds.GameEngine.Domain.Combats.Tactical;
using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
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
        DrawStringOutline(f, new(x, y), text, align, width, size, 3, new(0, 0, 0, .7f*(color?.A??1f)));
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
        if (reduced || phase != "action" || cue == null || !frames.TryGetValue(cue.ActorId, out var actor)) return Vector2.Zero;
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
        var dir = actor.Foot.X < 836 ? 1 : -1;
        if (id == cue.ActorId && cue.TargetId is Guid target && frames.TryGetValue(target, out var goal))
        {
            float windup=Mathf.Sin(Mathf.Pi*Mathf.Clamp(t/.14f,0,1));
            var k = Mathf.SmoothStep(.14f, .44f, t) * (1 - Mathf.SmoothStep(.55f, .94f, t));
            if (target == id) return new(0, 6 * k);
            var delta = goal.Foot - actor.Foot;
            if (cue.Visual is "bow" or "magic" or "staff" or "crossbow" or "grimoire") return delta.LimitLength(18) * k;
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
    private Texture2D WolfPose(string pose)
    {
        string key="wolf-"+pose;
        if(!pixelArt.TryGetValue(key,out var texture))
        {
            var image=Tex("clairiere/loup-"+pose+".webp").GetImage();
            image.FlipX(); // The supplied cinematic faces right; the enemy faces the party.
            pixelArt[key]=texture=new CanvasTexture{DiffuseTexture=ImageTexture.CreateFromImage(image),TextureFilter=TextureFilterEnum.Nearest};
        }
        return texture;
    }
    private (Texture2D Art,Rect2 Destination,Rect2? Source) FigurePose(BattleProjection.Seat seat,Rect2 bounds)
    {
        bool action=phase=="action"&&elapsed<motionDuration&&cue?.ActorId==seat.Id;
        float progress=motionDuration>0?Mathf.Clamp(BattleCharsets.Progress(elapsed,contactAt,motionDuration),0,1):1;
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
            int frame=reduced||phase=="opening"||DreamFrozen(seat.Id)?0:BattleCharsets.Frame(seat.Figure,visualClock+index*.43f,action?cue:null,progress,age);
            var foot=new Vector2(bounds.GetCenter().X,bounds.End.Y);
            return(PixelSheet(seat.Figure),BattleCharsets.Destination(seat.Figure,foot,bounds.Size.Y),BattleCharsets.Cell(frame));
        }
        if(seat.Figure=="dream-eye")
        {
            var art=Tex("mina-dream/eye.png");
            float pulse=DreamEyePulse();
            var size=art.GetSize()*(bounds.Size.Y/art.GetHeight())*pulse;
            return(art,new Rect2(new Vector2(bounds.GetCenter().X-size.X/2,bounds.End.Y-size.Y-36),size),null);
        }
        if(seat.Figure=="wolf")
        {
            string pose=!action||reduced||cue?.SkillKey=="skill.wolf.bite"?"stand":progress<.25f?"growl":progress<.47f?"crouch":progress<.72f?"lunge":"stand";
            var art=WolfPose(pose);
            var size=art.GetSize()*(bounds.Size.X/224f);

            return(art,new Rect2(new Vector2(bounds.GetCenter().X-size.X/2,bounds.End.Y-size.Y),size),null);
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
    private Guid UnitAt(Vector2 point)
    {
        var portrait=portraitTargets.LastOrDefault(x=>x.Bounds.HasPoint(point)).Id;
        if(portrait!=Guid.Empty)return portrait;
        point=cameraPose.AffineInverse()*point;
        var label=labels.FirstOrDefault(x=>life.GetValueOrDefault(x.Key)>0&&x.Value.HasPoint(point)).Key;
        if(label!=Guid.Empty)return label;
        return seats.OrderBy(x=>frames[x.Id].Foot.Y).OrderBy(x=>cue?.ActorId==x.Id).Reverse()
            .FirstOrDefault(x=>life.GetValueOrDefault(x.Id)>0&&frames[x.Id].Bounds.HasPoint(point))?.Id??Guid.Empty;
    }
    private Texture2D? contactShadow;
    private void DrawContactShadow(Vector2 foot,float width)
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
        DrawTextureRect(contactShadow,new Rect2(foot-radius+new Vector2(0,3),radius*2),false,new Color(.045f,.032f,.072f,.56f));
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
        string name=IsClearing?"clairiere/sous-bois.webp":backdrop;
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
            foreach(var pos in UndergroundMotes())
            {
                float light=1-Mathf.SmoothStep(25,160,foot.DistanceTo(pos));
                c=c.Lerp(stage is BattleStage.GrottoEncounter or BattleStage.GrottoPreview?new Color(1.22f,.45f,.40f,1):new Color(.65f,.92f,1.22f,1),light*.48f);
            }
            if(UndergroundLantern() is Vector2 lamp)
                c=c.Lerp(new Color(1.34f,.93f,.57f,1),(1-Mathf.SmoothStep(0,170,foot.DistanceTo(lamp)))*.64f);
        }
        return c;
    }
    private void Figures()
    {
        bool showHalo=phase=="ready"&&!busy&&panel is ("" or "target");
        Guid hovered=showHalo?UnitAt(GetLocalMousePosition()):Guid.Empty;
        if(showHalo&&automatic&&panel=="target"&&selection?.Targets.FirstOrDefault() is Guid candidate)
            hovered=candidate; // Show the exact target the demonstration will confirm.
        bool threatPreview=phase=="enemy-choice"&&cue!=null&&EnemyChoiceLocked(cue);
        foreach (var s in seats.OrderBy(x => frames[x.Id].Foot.Y).OrderBy(x => stage==BattleStage.MinaDream&&dreamGaze ? x.Ally : cue?.ActorId == x.Id))
        {
            var rect = frames[s.Id].Bounds; rect.Position += Offset(s.Id);
            if(life[s.Id]<=0)
            {
                if(s.Figure=="wolf"&&!reduced&&hitAt.TryGetValue(s.Id,out var impact))
                {
                    float fade=Mathf.SmoothStep(0,.52f,visualClock-impact);
                    var fallen=WolfPose("crouch");
                    var extent=fallen.GetSize()*(rect.Size.X/224f);
                    DrawTextureRect(fallen,new Rect2(new Vector2(rect.GetCenter().X-extent.X/2,rect.End.Y-extent.Y),extent),false,new Color(.83f,.77f,.81f,1-fade));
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
            if(!IsClearing&&air==null)DrawContactShadow(frames[s.Id].Foot+Offset(s.Id),rect.Size.X);
            bool target=selection?.Targets.Contains(s.Id)==true;
            var halo=BattleTargetHalo.Resolve(showHalo,life[s.Id]>0,panel=="target",target,hovered==s.Id,s.Ally,elapsed,reduced);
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
            else if(s.Figure!="dream-eye")tint*=SceneTint(new Vector2(rect.GetCenter().X,rect.End.Y));
            bool intangible=s.Figure=="prologue-veilleur"&&roster.Any(u=>u.Combatant.Id==s.Id&&u.Combatant.StatusEffects.Any(e=>e.Key==PrologueEnemySkills.DisappearStatus));
            float vanish=s.Figure=="prologue-veilleur"&&phase=="action"&&cue?.ActorId==s.Id&&cue.SkillKey==PrologueEnemySkills.Disappear
                ?Mathf.SmoothStep(0,contactAt,elapsed):intangible?1:0;
            tint.A*=1-.5f*vanish;
            DrawPose(Vector2.Zero,tint);
            if(vanish>0)DrawSpectralWisps(rect,vanish);
            if(target&&hovered==s.Id&&selection?.Previews?.FirstOrDefault(p=>p.TargetId==s.Id) is {} preview)
            {
                string text=preview.RedirectedToName is {} redirect?"Vers "+redirect:$"{preview.Amount} PV";
                var at=TargetPreviewBounds(s.Id);
                DrawRect(at,new Color("14101fe0"));DrawRect(at,new Color(color,.7f),false,1,true);
                LabelAt(text,at.Position.X+5,at.End.Y-6,15,color,170,true);
            }

        }
    }
    private void Bars(Unit unit, float x, float y, float width, bool ally)
    {
        var c=unit.Combatant;
        if(c.SourceDefinitionKey==Leds.GameEngine.Domain.Runs.Run.HallExitGuardEnemyKey){LabelAt("??? PV",x,y+5,16,gold,width,true);return;}
        float barWidth=Math.Max(30,width-(ally?108:92));
        void Track(float top,int value,int max,Color color,float height,string label)
        {
            DrawRect(new(x,top,barWidth,height),new("393141"));
            DrawRect(new(x,top,barWidth*Math.Clamp((float)value/Math.Max(max,1),0,1),height),color);
            LabelAt(label,x+barWidth+5,top+height+2,ally?15:13,ink,width-barWidth-5);
        }
        Track(y,life[c.Id],c.MaxVitality,new(ally?"9fcead":"e7907d"),6,life[c.Id]>0?$"{life[c.Id]} PV":"K.O.");
        if(c.Guard>0 && life[c.Id]>0)
        {
            float guardWidth=barWidth*Math.Clamp((float)c.Guard/Math.Max(c.MaxVitality,1),0,1);
            DrawRect(new(x,y-2,guardWidth,10),new Color("ffd36d26"));
            DrawRect(new(x,y-2,guardWidth,10),new Color("ffd66b"),false,1,true);
        }
        if(c.MaxMana>0&&life[c.Id]>0)Track(y+20,c.Mana,c.MaxMana,new("88aade"),4,$"{c.Mana}/{c.MaxMana} mana");
        var statuses=string.Join("  ·  ",c.StatusEffects.Select(s=>s.DisplayName+(s.TicksRemaining!=null?$" {s.TicksRemaining}":"")));
        if(statuses!="")LabelAt(statuses,x,y+43,13,gold,width);
    }
    private readonly Dictionary<Guid, Rect2> labels = [];
    private readonly Dictionary<Guid, Rect2> targetPreviewBounds = [];
    private List<Rect2> LabelObstacles()
    {
        var blocked=frames.Values.Select(f=>f.Bounds).ToList();
        blocked.Add(new(495,0,682,125));      // initiative
        blocked.Add(new(1280,595,383,210));   // reports
        blocked.Add(new(412,634,848,175));    // tutorial and command dock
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
            float height=c.StatusEffects.Count>0?79:57;
            var goal=new Vector2(frame.Foot.X-112,frame.Bounds.Position.Y-height-14);
            var box=FindLabelPlacement(goal,new(224,height),blocked);
            blocked.Add(box);labels[c.Id]=box;
        }
    }
    private void Hud()
    {
        portraitTargets.Clear();
        var order=view.InitiativeOrder.ToArray();
        const float gap=16, size=55;
        float start=836-(order.Length*(size+gap)-gap+8)/2;
        for(int i=0;i<order.Length;i++)
        {
            var id=order[i];bool active=id==(cue?.ActorId??view.ActiveCombatantId);
            float d=active?size*1.16f:size;var r=new Rect2(start+(size-d)/2,25+(size-d)/2,d,d);
            Portrait(id,r,active);portraitTargets.Add((id,r));
            if(active)LabelAt("◆",r.Position.X,r.End.Y+11,15,gold,r.Size.X,true);
            start+=size+gap;
        }
        DrawRect(new(785,92,102,25),new Color("14101fdb"));
        DrawRect(new(785,92,102,25),new Color("d6ad7150"),false,1);
        Center($"T O U R  {view.RoundNumber}",111,13,gold,false);
        if (phase == "action" && cue != null)
        {
            // The arena is allowed a genuine quiet beat: no action banner, readouts
            // or command controls remain after this fade, before the next cue.
            float feedback=ActionFeedbackAlpha;
            if(feedback<=.001f)return;
            FadeBand(136,82,feedback);
            Center(cue.ActorName.ToUpperInvariant(),164,15,new Color(gold,feedback),false);
            Center(ActionName(cue),204,36,new Color(ink,feedback));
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
                if(cue.SkillKey=="skill.porteur.perce-nuit")
                {
                    // The launch occurs during pose 4 of the normalized Porteur atlas.
                    // Measured point (120,116), at the luminous lantern glass.
                    // Lock the emission point on that pose rather than dragging the
                    // projectile's origin along with the later attack frames.
                    var plate=BattleCharsets.Destination("porteur",new(source.Bounds.GetCenter().X,source.Bounds.End.Y),source.Bounds.Size.Y);
                    origin=plate.Position+new Vector2(120,reduced?110:116)*(plate.Size.X/192);
                }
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
                    if(elapsed<motionDuration)
                        paint.Draw(this,ActionClock,origin,dest.Bounds.GetCenter()+Offset(id),dest.Bounds.Size.Y,reduced,id,shared,ActionContact,RankGroundModule(cue)!=null,source.Bounds.Size.Y,cameraPose);
                    shared=false;
                }

                foreach (var hero in cue.HeroicCues ?? [])
                    if (frames.TryGetValue(hero.TargetId, out var mark))
                        LabelAt("✦  Talent héroïque", mark.Foot.X - 120, mark.Foot.Y + 39, 19, new Color(gold,feedback), 240, true);

            }
            if(hit)DrawImpactReadouts();
            ScreenTransform();
            return;
        }
        DrawRect(new(0,815,1672,126),new("120f1efb"));DrawLine(new(0,815),new(1672,815),edge);
        float x=0,w=1672f/view.Allies.Count;
        foreach(var ally in view.Allies)
        {
            var c=ally.Combatant;
            bool current=phase=="ready"&&c.Id==view.ActiveCombatantId;
            if(current)
            {
                for(int i=0;i<24;i++)DrawRect(new(x,815+i*5,w,5),new Color(.72f,.55f,.26f,.22f*(1-i/24f)));
                DrawLine(new(x,816),new(x+w,816),gold,2);
            }
            DrawLine(new(x+w,815),new(x+w,941),new Color("d6ad7133"));
            float faceSize=82;var portrait=new Rect2(x+Math.Min(w*.05f,30),836,faceSize,faceSize);
            Portrait(c.Id,portrait,current);portraitTargets.Add((c.Id,portrait));
            float left=portrait.End.X+20,available=x+w-left-21;
            LabelAt(c.DisplayName,left,856,25,ink,available,false,true);
            Bars(ally,left,872,available,true);
            x+=w;
        }
        WorldTransform();
        foreach(var enemy in view.Enemies)
        {
            var c=enemy.Combatant;
            if(!labels.TryGetValue(c.Id,out var box))continue;
            // Borderless translucent gradient, as in the validated web layout.
            if(enemyLabelShade==null)
            {
                var shade=Image.CreateEmpty(128,1,false,Image.Format.Rgba8);
                for(int i=0;i<128;i++)shade.SetPixel(i,0,new Color(.082f,.063f,.133f,.90f*Math.Min(1,Math.Min(i,127-i)/20f)));
                enemyLabelShade=ImageTexture.CreateFromImage(shade);
            }
            DrawTextureRect(enemyLabelShade,box,false);
            LabelAt(c.DisplayName,box.Position.X+12,box.Position.Y+17,18,RarityInk(c.Rarity),box.Size.X-24,true,true);
            Bars(enemy,box.Position.X+15,box.Position.Y+25,box.Size.X-30,false);
        }
        ScreenTransform();
        if(phase=="enemy-choice"&&cue!=null){DrawEnemyMenu(cue);return;}
        if(panel is not ("journal" or "meter" or "menu")&&(panel!="inspect"||profileLesson<0))
        {
            if (phase=="ready" && TutorialAction!=null)
            {
                Box(412,634,848,75,new Color("171326dd"));
                LabelAt(TutorialTitle(),430,659,19,gold,810);
                LabelAt(TutorialInstruction(),430,688,18,ink,810);
            }
            Box(dock.Position.X,dock.Position.Y,dock.Size.X,dock.Size.Y,new Color("171326dd"));
            if(panel=="target")LabelAt("Sélectionne une cible sur la scène.",dock.Position.X+14,dock.Position.Y+29,16,ink,dock.Size.X-150);
            else if(panel is not ("" or "inspect"))LabelAt(heading,dock.Position.X+15,dock.Position.Y+21,17,ink,dock.Size.X-30);
            else if(hint!="")LabelAt(hint,dock.Position.X+14,dock.End.Y-8,14,gold,dock.Size.X-28);
        }
    }
    private bool EnemyChoiceLocked(TacticalCombatEventDto e)
    {
        int count=EnemyChoiceOptions(e).Length;
        return elapsed>=(count>0?.6f+(reduced?1:count)*.65f:0);
    }
    private void DrawEnemyMenu(TacticalCombatEventDto e)
    {
        var options=EnemyChoiceOptions(e);
        bool locked=EnemyChoiceLocked(e),opened=elapsed>=.6f||options.Length==0;
        int choice=locked||reduced?options.Length-1:Math.Clamp((int)((elapsed-.6f)/.65f),0,Math.Max(0,options.Length-1));
        string category=CombatArts.IsArt(e.SkillKey)?"Arts":e.SkillKey=="action.basic.attack"?"Attaque":e.Kind=="Skill"?"Talents":e.Kind=="Item"?"Objets":"Déplacement";
        int h=options.Length>0&&opened?105+options.Length*30:95;
        float y=804-h;
        Box(605,y,462,h,new Color("171326ed"));
        LabelAt("❖   TOUR ENNEMI",622,y+22,13,red);
        LabelAt(e.ActorName,622,y+44,22,ink,430,false,true);
        LabelAt("›  "+category,622,y+65,16,gold);
        if(opened)for(int i=0;i<options.Length;i++)
        {
            float top=y+75+i*30;bool selected=i==choice;
            DrawRect(new Rect2(621,top,430,27),selected?new Color("53364a"):new Color("21192c"));
            if(selected)DrawRect(new Rect2(621,top,430,27),red,false,1);
            string cooldown=e.OptionCooldowns?.GetValueOrDefault(options[i]) is {} cd?$"   {cd.Remaining}/{cd.Total} t.":"";
            LabelAt((selected?(locked?"✓  ":"›  "):"    ")+options[i]+cooldown,628,top+19,16,selected?gold:ink,415);
        }
        LabelAt(locked?"Choix confirmé":opened?"Choix du sort…":e.ActorName+" ouvre son menu…",622,794,15,muted,430);
    }
    private Texture2D? enemyLabelShade;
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
    private void DrawPersistentFigures()
    {
        foreach(var unit in roster.Where(u=>u.Combatant.CurrentVitality>0))
        {
            if(!frames.TryGetValue(unit.Combatant.Id,out var f))continue;
            var at=f.Bounds.GetCenter()+Offset(unit.Combatant.Id);
            var effects=unit.Combatant.StatusEffects;
            if(effects.Any(e=>e.Key=="talent.porteur.frenesie"))
                paint.DrawModule(this,"heat",at,f.Bounds.Size.Y,visualClock,reduced,true,Tex);
            if(effects.Any(e=>e.Key=="mina.miniature"))
                paint.DrawModule(this,"tiny",at-new Vector2(0,f.Bounds.Size.Y*.22f),f.Bounds.Size.Y,visualClock,reduced,true,Tex);
            if(effects.Any(e=>e.Key=="mina.world.stop"&&e.Kind=="Stun"))
                paint.DrawModule(this,"freeze",at,f.Bounds.Size.Y,visualClock,true,false,Tex);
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
        float a=(1-Mathf.Clamp(p/1.35f,0,1))*.45f;
        for(int i=0;i<4;i++)DrawArc(center,radius+i*7,0,Mathf.Tau,128,new Color(.66f,.91f,.89f,a/(i+1)),3+i*2,true);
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
    private void DrawUndergroundLights()
    {
        if(stage is not (BattleStage.ProloguePreview or BattleStage.PrologueEncounter or BattleStage.GrottoEncounter or BattleStage.GrottoPreview))return;
        moteGlow??=new GradientTexture2D{Width=128,Height=128,Fill=GradientTexture2D.FillEnum.Radial,FillFrom=new(.5f,.5f),FillTo=new(1,.5f),
            Gradient=new Gradient{Colors=[new Color(1,1,1,.9f),new Color(1,1,1,.18f),new Color(1,1,1,0)],Offsets=[0,.28f,1]}};
        bool red=stage is BattleStage.GrottoEncounter or BattleStage.GrottoPreview;
        int i=0;
        foreach(var pos in UndergroundMotes())
        {
            if(battleDepth!=null)DrawSetTransformMatrix(battleDepth.MoteTransform(i));
            float pulse=reduced?.7f:.72f+.19f*Mathf.Sin(visualClock*1.35f+i++);
            DrawTextureRect(moteGlow,new Rect2(pos-new Vector2(95,65),new Vector2(190,130)),false,red?new Color(.96f,.15f,.23f,pulse*.27f):new Color(.32f,.62f,.98f,pulse*.27f));
            DrawTextureRect(moteGlow,new Rect2(pos-Vector2.One*13,Vector2.One*26),false,red?new Color(1,.32f,.30f,pulse*.92f):new Color(.46f,.81f,1,pulse*.92f));
            DrawCircle(pos,2.4f,red?new Color(1,.70f,.59f,pulse):new Color(.84f,.97f,1,pulse),true);
        }
        WorldTransform();
        if(UndergroundLantern() is Vector2 lamp)
            DrawTextureRect(moteGlow,new Rect2(lamp-new Vector2(114,83),new Vector2(228,166)),false,new Color(1,.65f,.24f,.32f));
    }
    private GradientTexture2D? veilGlow;
    private void DrawCombatVeil()
    {
        if(!roster.Any(u=>u.Combatant.StatusEffects.Any(e=>e.Key==CombatArts.VeilStatus)))return;
        veilGlow??=new GradientTexture2D{Width=256,Height=256,Fill=GradientTexture2D.FillEnum.Radial,
            FillFrom=new(.5f,.5f),FillTo=new(1,.5f),Gradient=new Gradient{
                Colors=[new Color(1,.80f,.40f,.35f),new Color(.98f,.73f,.32f,.11f),new Color(.8f,.55f,.15f,0)],Offsets=[0,.48f,1]}};
        foreach(var unit in roster.Where(u=>u.Combatant.CurrentVitality>0&&u.Combatant.StatusEffects.Any(e=>e.Key==CombatArts.VeilStatus)))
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
        else DrawTextureRect(texture,new Rect2(Vector2.Zero,Canvas),false);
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
        if (view == null || smoke) return;
        if(AtlasOpen){DrawEnemyAtlas();return;}
        WorldTransform();
        if (!IsClearing && battleDepth==null) DrawBattleBackdrop();
        if(dreamSky!=null)DrawTextureRect(dreamSky.Texture,new Rect2(Vector2.Zero,Canvas),false);
        battleDepth?.DrawMiddle(this);
        DrawUndergroundLights();
        DrawRankGround();DrawCombatVeil();DrawArtSeal();DrawDreamEyeLight();
        if(phase=="action"&&elapsed<motionDuration&&cue?.SkillKey==PrologueEnemySkills.Whisper&&frames.TryGetValue(cue.ActorId,out var waveSource))
            DrawWhisperWave(waveSource.Bounds.GetCenter()+Offset(cue.ActorId));
        Figures();DrawPersistentFigures();
        if(phase=="action"&&elapsed<motionDuration&&cue?.SkillKey==PrologueEnemySkills.FlameBreath)DrawSalamanderBreath();
        battleDepth?.DrawForeground(this,visualClock,reduced);
        ScreenTransform();
        if(DrawDreamDialogue()||DrawScriptedDialogue()||DrawReward()||DrawTutorialGuard())return;
        if (phase is "opening" or "turn" or "verdict")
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
            else if (phase == "turn")
            {
                float slide = reduced ? 0 : 80 * (1 - Mathf.SmoothStep(0, .27f, elapsed));
                FadeBand(380, 180); Portrait(cue!.ActorId, new(440 - slide, 267, 300, 410), full:true);
                LabelAt(view.Allies.Any(u=>u.Combatant.Id==cue.ActorId)?cue.ActorName:"Adversaire", 744 + slide, 451, 24, gold);
                LabelAt(view.Allies.Any(u => u.Combatant.Id == cue.ActorId) ? "À toi de jouer" : "Tour de " + cue.ActorName, 744 + slide, 512, 48, ink, -1, false, true);
            }
            else
            {
                FadeBand(302, 350); Center("◇", 370, 42, gold, false); Center("FIN DU COMBAT", 418, 18, gold, false);
                Center(stage==BattleStage.MinaDream?"Défaite":ScriptedVerdict(view.Status), 512, 89);
            }
        }
        else Hud();
        if(panel=="inspect"&&profileLesson>=0)DrawProfileLesson();
        if (panel is "journal" or "meter" or "menu")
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
