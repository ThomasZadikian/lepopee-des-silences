using Leds.GameEngine.Domain.Combats.Tactical;
using Godot;
using System.Text.Json;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Tactical;

internal sealed class BattlePaint
{
    private record Layer(string File, string Anchor, string Phase, int[] Cell, int Columns, int Frames,
        float Fps, float[] Pivot, float WidthInHeights, int? ContactFrame, int? LoopStart, int? LoopEnd, bool AlignToPath = false, int BlendSteps = 1);
    private record Variant(string VariantName, string[] Layers);
    private record Track(string Id, Layer Data, Guid? Recipient);
    private readonly Dictionary<string, Layer> modules = [];
    private readonly Dictionary<string, Variant[]> skills = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, Variant[]> rows = [];
    private readonly List<Track> tracks = [];
    private string? replayFlurryBeat;
    private bool softenEdges;
    private string action = "";
    internal static float StrokeAlpha(float phase)=>Mathf.SmoothStep(0,.055f,phase)*(1-Mathf.SmoothStep(.86f,1,phase));
    private readonly Dictionary<string, Texture2D> images = [];
    private static bool Failed(TacticalImpactDto i) => i.Missed || i.Dodged || i.Effectiveness == "Immune" || i.VitalityCapacityOnly;
    private static bool Hurt(TacticalImpactDto i) => !Failed(i) && i.VitalityDelta > 0;
    internal void Load(Func<string,Texture2D> texture)
    {
        using var doc = JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://assets/combat-fx/manifest.json"));
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        foreach (var m in doc.RootElement.GetProperty("modules").EnumerateObject())
            modules[m.Name] = m.Value.Deserialize<Layer>(options)!;
        foreach (var a in doc.RootElement.GetProperty("actions").EnumerateArray())
        {
            var variants = a.GetProperty("variants").EnumerateArray().Select(v => new Variant(
                v.GetProperty("variant").GetString()!, v.GetProperty("layers").Deserialize<string[]>()!)).ToArray();
            rows[a.GetProperty("id").GetInt32()] = variants;
            if (a.GetProperty("skillKey").GetString() is string key) skills[key] = variants;
        }
        foreach (var id in rows.Values.SelectMany(row=>row).SelectMany(v=>v.Layers))
            if (!modules.ContainsKey(id)) throw new InvalidDataException("Calque de combat inconnu : " + id);
        // Prepare the opt-in blended VFX once while the encounter loads, not
        // during the first cast. Other artwork retains its original cadence.
        foreach(var (id,m) in modules)
            if(m.BlendSteps>1) EnsurePainted(id,m,texture);
    }

    private Texture2D EnsurePainted(string id, Layer m, Func<string,Texture2D> texture)
    {
        if (images.TryGetValue(id,out var cached)) return cached;
        var painted = BattleLavis.Paint(texture("combat-fx/"+m.File),m.Cell[0],m.Cell[1],m.Columns,m.Frames,BattleFxReadability.Transient(m.Phase));
        if(m.BlendSteps==1) return images[id]=painted;
        using (painted) return images[id]=BlendAtlas(painted,m);
    }

    private static Texture2D BlendAtlas(Texture2D texture,Layer m)
    {
        using var source=texture.GetImage();
        if(source.IsCompressed())source.Decompress();
        source.Convert(Image.Format.Rgba8);
        var input=source.GetData();int sourceWidth=source.GetWidth();
        int w=m.Cell[0],h=m.Cell[1],steps=m.BlendSteps;
        int width=m.Columns*w,frames=m.Frames*steps,height=(frames+m.Columns-1)/m.Columns*h;
        var pixels=new byte[width*height*4];
        int Original(int frame,int x,int y)=>((frame/m.Columns*h+y)*sourceWidth+frame%m.Columns*w+x)*4;
        for(int frame=0;frame<frames;frame++)
        {
            int a=frame/steps,b=Math.Min(a+1,m.Frames-1),k=frame%steps;
            // Keep the projectile tip until contact; the final burning wisp
            // dissolves continuously instead of disappearing on a hard cut.
            bool fade=m.Phase=="impact"&&a==m.Frames-1;
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                int i=Original(a,x,y),j=Original(b,x,y);
                int o=((frame/m.Columns*h+y)*width+frame%m.Columns*w+x)*4;
                int wa=input[i+3]*(steps-k),wb=fade?0:input[j+3]*k,alpha=wa+wb;
                if(alpha==0)continue;
                for(int c=0;c<3;c++)
                    pixels[o+c]=(byte)((input[i+c]*wa+input[j+c]*wb+alpha/2)/alpha);
                pixels[o+3]=(byte)((alpha+steps/2)/steps);
            }
        }
        using var image=Image.CreateFromData(width,height,false,Image.Format.Rgba8,pixels);
        return ImageTexture.CreateFromImage(image);
    }

    private static string Canonical(string? key) => key?.Trim().ToLowerInvariant() switch
    {
        "skill.wolf.bite" or "skill.basic.strike" => "action.basic.attack",
        "skill.basic.guard" => "action.basic.guard",
        var other => other ?? ""
    };
    private static HashSet<string> Effects(TacticalImpactDto? i)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        if (i is null || Failed(i)) return result;
        foreach (var applied in i.AppliedEffects ?? []) result.Add(applied.Key);
        void Changes(IReadOnlyList<CombatantStatusEffectDto>? before, IReadOnlyList<CombatantStatusEffectDto>? after)
        {
            if (before is null || after is null) return;
            foreach (var a in after)
                if (!before.Any(b => b.Key == a.Key && b.Magnitude == a.Magnitude && b.Stacks == a.Stacks)) result.Add(a.Key);
        }
        Changes(i.NonVitalityEffectsBefore, i.NonVitalityEffectsAfter);
        Changes(i.PeriodicEffectsBefore, i.PeriodicEffectsAfter);
        return result;
    }

    // Exact catalog rows only: an ambiguous effect must never select the first variant.
    // Preparation/arrival is independent of damage; impact variants are confirmed per DTO recipient.
    private IEnumerable<string> Variants(string k, TacticalCombatEventDto e, TacticalImpactDto? i)
    {
        var cast = i is null;
        var effects = Effects(i);
        bool has(string key) => effects.Contains(key);
        bool prefix(string key) => effects.Any(v => v.StartsWith(key, StringComparison.Ordinal));
        bool hurt = i is not null && Hurt(i);
        bool heal = i is not null && !Failed(i) && i.VitalityDelta < 0;
        bool guard = i?.GuardGranted > 0;
        bool absorb = i?.GuardAbsorbed > 0;
        if (i is not null && Failed(i)) yield break;
        switch (k)
        {
            case GhostEnemySkills.Torment:
                if(cast)yield return "send";
                if(has(GhostEnemySkills.Curse))yield return "curse";
                break;
            case GhostEnemySkills.Summon: break; // Spawn is shown at the actual new seat below.
            case CombatArts.VeilSkill:
                if(cast||has(CombatArts.VeilStatus))yield return "veil";
                break;
            case CombatArts.AnalyseSkill:
                if(cast) yield return "read";
                break;
            case CombatArts.TelekinesisSkill: if(cast)yield return "guide";break;
            case CombatArts.SoothingSkill:
                if(cast||i?.CombatantId==e.TargetId)yield return "soothe";
                if(heal)yield return "heal";
                break;
            case "action.basic.attack":
                if(e.Visual==TacticalActionVisual.MinaBear)
                {
                    // Ourson strikes at the target, including a fully absorbed contact.
                    // No magical cast, and no fabricated damage flash on a miss.
                    if(cast||hurt||absorb)yield return TacticalActionVisual.MinaBear;
                    break;
                }
                var visual = e.SkillKey == "skill.wolf.bite" ? "generic" : e.Visual == "grimoire" ? "book" : e.Visual;
                var weapon = new[] { "fist","claw","sword","staff","sceptre","book","magic","bow","crossbow","leap" }.Contains(visual) ? visual! : "generic";
                if (cast || hurt) yield return weapon;
                break;
            case "action.basic.guard": if (guard || cast) yield return "raise"; break;
            case "skill.porteur.perce-nuit":
                if(!SideBattle.IsSweepingPerce(e))
                {
                    if(cast) yield return e.Visual==PorteurEarthTalents.PerceVisual?"earth-flight":"flight";
                    if(hurt || absorb) yield return e.Visual==PorteurEarthTalents.PerceVisual?"earth-impact":"impact";
                }
                if(heal) yield return "recovery";
                if(i?.GuardBypassed==true)yield return "pierce-defense";
                break;
            case "skill.porteur.counter-guard":
                if (cast) yield return "brace";
                if (absorb) yield return "absorb";
                if (e.AllyRedirects?.Count > 0 && cast) yield return "interpose";
                break;
            case "skill.porteur.bond": if (cast) yield return "leap"; if (hurt) yield return "contact"; break;
            case "skill.porteur.rafale":
                if (hurt && replayFlurryBeat is "first" or "middle" or "end") yield return replayFlurryBeat;
                break;
            case "skill.porteur.frenesie": if (cast || has("talent.porteur.frenesie")) yield return "rage"; break;
            case "skill.porteur.last-oath":
                if (cast || has("porteur.last-oath.armed")) yield return "oath";
                if (e.Visual == "oath-cancel") yield return "cancel";
                break;
            case "skill.porteur.last-oath.riposte": if(cast) yield return "sweep"; if(hurt) yield return "contact"; break;
            case "skill.mina.stand-proud": if (cast) yield return "strike"; if (heal) yield return "heal"; else if (hurt) yield return "strike"; break;
            case "skill.mina.miniature": if (cast || has("mina.miniature")) yield return "arm"; break;
            case "skill.mina.the-world":
                if (cast) yield return "stop";
                if (has("mina.world.stop")) yield return "frozen";
                if (i?.NonVitalityEffectsBefore?.Any(x => x.Key == "mina.world.stop") == true && i.NonVitalityEffectsAfter?.All(x => x.Key != "mina.world.stop") == true) yield return "release";
                break;
            case "skill.mina.restoration": if(cast || hurt) yield return "strike"; if(has("mina.diamond.immobile")) yield return "immobilized"; break;
            case "skill.mina.gold-experience":
                if(has("mina.gold.guard")) yield return "gold-guard";
                if(has("mina.gold.heal")) yield return "gold-heal";
                if(has("mina.gold.damage")) yield return "gold-damage";
                break;
            case "skill.mane.compassion":
                if(cast) yield return "heal"; // common bud only
                if(heal || has("mane.compassion.regeneration") || has("mane.compassion.guard"))
                    yield return e.Visual == "vitrail-heal" ? "vitrail-heal" : "heal";
                if(hurt || has("mane.compassion.burn")) yield return e.Visual == "vitrail-damage" ? "vitrail-damage" : "damage";
                break;
            case "skill.mane.vengeance": if(cast) yield return "watch"; if(hurt) yield return "reaction"; break;
            case "skill.mane.pity": if(hurt) yield return "strike"; if(heal && e.Impacts.Any(x => x.Defeated && !Failed(x))) yield return "recovery"; break;
            case "skill.mane.brotherly-love": if(heal) yield return "cover"; if(has("mane.brotherly-love.guard")) yield return "support"; break;
            case "skill.mane.judgement": if(cast) yield return "wave"; if(heal) yield return "heal"; if(hurt) yield return "damage"; break;
            case SatyrTalents.ManaBreath:
                if(cast) yield return e.Visual=="satyr-mana-flame"?"warm":e.Visual=="satyr-mana-thunder"?"thunder":"front";
                if(hurt||absorb||has(CampaignStatusCatalog.BurningKey)||has(CampaignStatusCatalog.ParalysisKey))
                    yield return e.Visual=="satyr-mana-flame"?"warm-impact":e.Visual=="satyr-mana-thunder"?"thunder-impact":"impact";
                break;
            case SatyrTalents.Lightning:
                if(hurt||absorb||has(CampaignStatusCatalog.ParalysisKey)||has(SatyrTalents.LightningMark))yield return "impact";
                if(i?.LightningMarkConsumed==true)yield return "discharge";
                break;
            case SatyrTalents.Burn:
                if(cast)yield return "send";
                if(hurt||absorb||has(CampaignStatusCatalog.BurningKey))yield return "impact";
                break;
            case "skill.thomas.analyst":
                if(cast || has("thomas.analyzed")) yield return "read";
                if(has("thomas.ally-protection")) yield return "protect";
                if(hurt && i?.NonVitalityEffectsBefore?.Any(x => x.Key == "thomas.analyzed") == true) yield return "repeat";
                break;
            case "skill.thomas.tactical-alert": if(guard) yield return "ally"; if(has("thomas.alert.weakened")) yield return "enemy"; break;
            case "skill.thomas.synthesis": if(cast || has("thomas.analyzed")) yield return "read"; if(hurt) yield return "damage"; break;
            case "skill.hall.watcher.ward": if(cast || has("hall.watcher.ward") || has("hall.watcher.mirror")) yield return "share"; break;
            case "skill.hall.watcher.inquisition": if(hurt) yield return "strike"; if(has("hall.watcher.sentence")) yield return "sentence"; break;
            case "skill.hall.watcher.vigil": if(has("hall.watcher.vigil")) yield return "expose"; if(has("hall.watcher.grace")) yield return "grace"; break;
            case "skill.hall.watcher.sight": if(has("hall.watcher.sight")) yield return "mark"; if(e.WatcherPullSourceId.HasValue) yield return "pull"; break;
            case "skill.hall.watcher.lantern": if(cast || hurt) yield return "cast"; break;
            case "skill.hall.plateau.revers": if(hurt) yield return "melee"; break;
            case "skill.hall.plateau.renverse": if(cast || e.GroundRanks?.Count > 0) yield return "row"; if(hurt) yield return "contact"; if(has("hall.plateau.delay")) yield return "delay"; break;
            case "skill.hall.plateau.grand-service":
                if(cast || i?.CombatantId == e.TargetId) yield return "primary";
                // Rebounds require both the chosen target and a second intended result, never redirected/reflected impacts.
                if(i is not null && i.CombatantId != e.TargetId && e.ThreatenedTargetIds?.Contains(i.CombatantId) == true
                    && e.Impacts.Any(h => h.CombatantId == e.TargetId && !h.VitalityCapacityOnly)
                    && i.SharedProtectionFor?.Count is not > 0 && i.ReflectionCues?.Any(r => r.Phase == "return") != true) yield return "bounce";
                break;
            case "skill.hall.sentinel.seal": case "skill.hall.sentinel.gate":
                if(cast && e.SentinelSeal is not null) yield return "mark"; break;
            case "skill.hall.sentinel.seal.release": case "skill.hall.sentinel.gate.release":
                if(cast && e.GroundRanks?.Count > 0) yield return k.EndsWith("seal.release") ? "break" : "release";
                if(hurt) yield return "contact"; break;
            case "skill.hall.sentinel.wave": if(cast) yield return "send"; if(has("hall.sentinel.slow")) yield return "slow"; break;
            case "skill.hall.sentinel.lintel": if(cast) yield return "windup"; if(hurt) yield return "drop"; break;
            case "skill.hall.butler.bow": case "skill.hall.butler.bow-fear":
                if(cast) yield return "bow";
                if(cast && k.EndsWith("bow-fear")) yield return "wave";
                if(heal) yield return "heal"; if(has("hall.butler.inspired")) yield return "buff";
                if(k.EndsWith("bow-fear") && hurt) yield return "fear"; break;
            case "skill.hall.butler.call": if(cast) yield return "call"; if(e.SpawnedId.HasValue && cast) yield return "spawn"; break;
            case "skill.hall.butler.tea":
                if(cast) yield return "pour"; if(heal) yield return "heal"; if(hurt) yield return "burn"; if(has("hall.butler.tea-exposure")) yield return "expose"; break;
            case "hall.butler.loss": if(has("hall.butler.loss")) yield return has("hall.butler.loss-physical") || has("hall.butler.loss-magic") ? "strong" : "loss"; break;
            case "skill.hall.himlit.rewrite":
                if(e.Kind == "HimlitRewriteStart") {yield return "rise"; yield return "summon";}
                if(e.Kind == "HimlitRewriteDistortion") yield return "distort";
                if(e.Kind == "HimlitRewriteDialogue") yield return "dialogue";
                if(e.Kind == "HimlitRewriteWave") yield return "final";
                if(e.Kind == "HimlitRewriteComplete") yield return "release";
                break;
            case "canon.skill.sursaut-memoriel": if(cast || hurt) yield return "strike"; break;
            case "canon.skill.repli-de-papier": if(guard) yield return "guard"; if(absorb) yield return "catch"; break;
            case "canon.skill.brume": if(cast) yield return "mist"; if(prefix(k+":")) yield return "contact"; break;
            case "canon.skill.se-taire": if(cast) yield return "wave"; if(prefix(k+":")) yield return "silence"; break;
            case "skill.training.dummy.sweep": if(cast) yield return "sweep"; if(hurt) yield return "contact"; break;
            case "skill.training.dummy.spring": if(guard) yield return "denial"; if(hurt) yield return e.Visual=="staff" ? "effroi" : "rupture"; if(has("skill.training.dummy.hesitation")) yield return "slow"; break;
            case "skill.training.boss.sweep": if(cast) yield return "sweep"; if(hurt) yield return "contact"; break;
            case "skill.training.boss.tremor": if(cast) yield return "wave"; if(hurt) yield return "contact"; break;
            case "skill.training.boss.rotation":
                if(cast && e.Visual is "spin" or "spin-hit" or "spin-last") yield return e.Visual=="spin"?"start":e.Visual=="spin-hit"?"continue":"end";
                if(hurt) yield return "contact"; break;
            case "skill.training.sweep": if(cast) yield return "row"; if(hurt) yield return "contact"; break;
            case "item.intro.medical-herb": if(heal) yield return "heal"; break;
            case "item.hall.butler-tea": if(cast) yield return "cast"; if(heal) yield return "heal"; break;
            default:
                if(skills.TryGetValue(k,out var v) && v.Length==1 && (cast || hurt || heal || guard || effects.Count>0)) yield return v[0].VariantName;
                break;
        }
    }

    private void Add(Variant[]? choices, string variant, Guid? recipient, Func<Layer,bool>? filter = null)
    {
        foreach (var id in choices?.FirstOrDefault(v => v.VariantName == variant)?.Layers ?? [])
        {
            if (!modules.TryGetValue(id,out var m) || filter?.Invoke(m)==false) continue;
            var target = m.Anchor is "source" or "stage" or "shoulder" ? null : recipient;
            if (!tracks.Any(t => t.Id==id && t.Recipient==target)) tracks.Add(new(id,m,target));
        }
    }
    private void Row(int id,string variant,Guid? recipient) => Add(rows.GetValueOrDefault(id),variant,recipient);
    internal void Prepare(TacticalCombatEventDto e, Func<string, Texture2D> texture, string? flurryBeat = null)
    {
        tracks.Clear(); replayFlurryBeat=flurryBeat;
        var key = Canonical(e.SkillKey);
        softenEdges=e.Kind==TacticalCombatEventDto.SkillKind&&!e.Automatic&&
            !TacticalBasicAttack.IsAnyBasicKey(key)&&key!="action.basic.guard";
        if(e.Kind.StartsWith("HimlitRewrite",StringComparison.Ordinal)) key="skill.hall.himlit.rewrite";
        action=key;
        var choices = skills.GetValueOrDefault(key);
        bool scripted = e.Kind.StartsWith("HimlitRewrite",StringComparison.Ordinal);
        Guid? castTarget=key==SatyrTalents.ManaBreath
            ? (e.ThreatenedTargetIds??e.Impacts.Select(i=>i.CombatantId).ToArray()).Skip(Math.Max(0,(e.ThreatenedTargetIds?.Count??e.Impacts.Count)/2)).Select(id=>(Guid?)id).FirstOrDefault()
            :e.TargetId;
        foreach (var variant in Variants(key,e,null))
            Add(choices,variant,castTarget,m => (scripted && (e.Impacts.Count==0 || m.Anchor is "source" or "stage" or "shoulder")) || (!scripted && (m.Phase is "cast" or "travel" or "ground" or "hold" || e.SpawnedId.HasValue)));
        foreach (var i in e.Impacts)
        {
            if(i.Dodged) { Row(96,"dodge",i.CombatantId); continue; }
            if(i.Effectiveness=="Immune") { Row(96,"immune",i.CombatantId); continue; }
            if(Failed(i)) continue;
            if(e.Kind=="Tick" && i.PeriodicEffect?.EffectKey is string tick && (i.VitalityDelta!=0 || i.GuardAbsorbed>0))
            {
                Row(93,tick,i.CombatantId);
                if(tick=="canon.skill.sursaut-memoriel:DamageOverTime") Add(skills.GetValueOrDefault("canon.skill.sursaut-memoriel"),"tick",i.CombatantId);
                if(tick.StartsWith("item.hall.butler-tea")) Add(skills.GetValueOrDefault("item.hall.butler-tea"),"tick",i.CombatantId);
            }
            else foreach(var variant in Variants(key,e,i))
                Add(choices,variant,i.CombatantId,m => m.Phase is not "cast" and not "travel");
            if(i.FireAbsorbed)Row(111,"absorb",i.CombatantId);
            if(i.GuardFractured)Add(skills.GetValueOrDefault(PorteurInnate.Key),"pierce-defense",i.CombatantId);
            if(i.GuardAbsorbed>0&&!i.GuardBypassed&&!i.GuardFractured&&i.ReflectionCues?.Any(r=>r.Kind=="water"&&r.Phase=="shield")!=true) Row(96,"catch",i.CombatantId);
            if(i.Critical) Row(96,"critical",i.CombatantId);
            if(i.Defeated) Row(100,"ko",i.CombatantId);
            foreach(var r in i.ReflectionCues ?? [])
            {
                var family = r.Kind.Contains("mina",StringComparison.OrdinalIgnoreCase) || r.Kind=="gold" ? "mina" : r.Kind.Contains("watcher",StringComparison.OrdinalIgnoreCase) ? "watcher" : null;
                if(family is not null && r.Phase is "shield" or "return") Row(94,family+"-"+r.Phase,i.CombatantId);
            }
        }
        // Some successful Arts have no vitality diff. Their evidence is the accepted
        // command (Analyse) or a real rank change (Télékinésie).
        if (e.TargetId is Guid recipient && !e.Impacts.Any(i=>i.CombatantId==recipient && Failed(i)))
        {
            if (key==CombatArts.AnalyseSkill)
                foreach(var id in e.ThreatenedTargetIds??[recipient]) Add(choices,"record",id);
            if (key==CombatArts.TelekinesisSkill && e.RankChanges?.Any(r=>r.CombatantId==recipient)==true)
                Add(choices,"carry",recipient);
        }
        foreach(var d in e.MinaDetonations ?? []) Row(89,d.Kind,d.TargetId);
        foreach(var h in e.HeroicCues ?? []) Row(90,h.Key,h.TargetId);
        if(e.Kind=="Move") { Row(95,"start",e.ActorId); Row(95,"landing",e.ActorId); }
        foreach(var r in e.RankChanges ?? []) Row(95,"forced",r.CombatantId);
        if(e.SpawnedId is Guid spawned)
        {
            if(key==GhostEnemySkills.Summon)Add(choices,"spawn",spawned);
            else Row(100,"reinforce",spawned);
        }
        // A single real-recipient restoration rule. Old catalog impact particles
        // are retired; distinct casts, travel, shields, and damaging blue fire stay.
        tracks.RemoveAll(t=>t.Id is "mint" or "lily" or "teaheal" or "greentick" or "goldtick" or "mana"
            ||key==ManeTalents.Compassion&&(t.Id is "bloom" or "glass")
            ||key==MinaCombatKit.GoldExperience&&t.Id=="bless"
            ||key==ManeTalents.BrotherlyLove&&t.Id=="leaf");
        foreach(var group in e.Impacts.GroupBy(i=>i.CombatantId))
        {
            void AddShared(string id)
            {
                if(!tracks.Any(t=>t.Id==id&&t.Recipient==group.Key))
                    tracks.Add(new(id,modules[id],group.Key));
            }
            if(group.Any(ResourceRestorationVisuals.HealthGain))AddShared(ResourceRestorationVisuals.Health);
            if(group.Any(ResourceRestorationVisuals.ManaGain))AddShared(ResourceRestorationVisuals.Mana);
            if((key is HizumiLightTalents.Prayer or HizumiLightTalents.Halo)&&group.Any(i=>!Failed(i)&&(i.VitalityDelta>0||i.GuardAbsorbed>0)))
                AddShared(ResourceRestorationVisuals.Damage);
        }
        foreach(var t in tracks)
            EnsurePainted(t.Id,t.Data,texture);
    }
    private static float Start(Layer m,float contact) => m.Phase switch
    {
        "cast" => 0,
        "travel" => Math.Max(0,contact-m.Frames/m.Fps),
        "hold" => 0,
        _ => Math.Max(0,contact-(m.ContactFrame ?? 0)/m.Fps)
    };
    private float Begin(Track t,float contact) => (action,t.Id) switch
    {
        (_,ResourceRestorationVisuals.Health or ResourceRestorationVisuals.Mana or ResourceRestorationVisuals.Damage)=>contact,
        (SatyrTalents.Lightning,"satyr-lightning-discharge")=>contact+.19f,
        (_,"mint") when tracks.Any(t=>t.Id=="satyr-fire-absorb") => contact+.30f,
        (CombatArts.TelekinesisSkill,"bear") => Math.Max(0,contact-.24f),
        ("skill.porteur.perce-nuit","mint") => contact+.27f,
        _ => Start(t.Data,contact)
    };
    internal float Duration(float contactTime) => tracks.Count == 0 ? 0 :
        Math.Max(action==CombatArts.AnalyseSkill?contactTime+.8f:0,
            tracks.Max(t => Begin(t,contactTime)+BattleFxReadability.Duration(t.Data.Frames/t.Data.Fps,t.Data.Fps,t.Data.Phase,t.Data.ContactFrame)));
    // Position and tangent of the luminous tip, in arena coordinates.
    private static (Vector2 Point, Vector2 Tangent) ProjectilePath(string id, Vector2 from, Vector2 to, float t, float height, bool still)
    {
        var delta=to-from;
        var point=from.Lerp(to,t);
        if(id is not ("perce-night-flight" or "porteur-earth-flight" or "satyr-fire-orb")||still)return (point,delta);
        // Keep both ends attached to the fighters. The height scales with
        // their separation, capped by the caster's projected height so the
        // gerbe stays in the arena rather than flying across the fixed HUD.
        float rise=id=="satyr-fire-orb"?Math.Min(Math.Abs(delta.X)*.36f,height*1.85f):Math.Min(Math.Abs(delta.X)*.20f,height*1.05f);
        point.Y-=4*rise*t*(1-t);
        var tangent=delta-new Vector2(0,4*rise*(1-2*t));
        return (point,tangent);
    }
    internal static Vector2[] LightningPath(Vector2 from,Vector2 to,float progression,float time,bool still)
    {
        Vector2 delta=to-from;
        var normal=delta.LengthSquared()<.01f?Vector2.Up:new Vector2(-delta.Y,delta.X).Normalized();
        int n=(int)Mathf.Clamp(delta.Length()/19,9,38);
        float extent=still?1:Mathf.Clamp(progression,0,1);
        int count=Math.Max(2,Mathf.CeilToInt(n*extent)+1);
        Vector2[] points=new Vector2[count];
        for(int i=0;i<count;i++)
        {
            float p=i==count-1?extent:i/(float)n;
            float envelope=Mathf.Sin(Mathf.Pi*p);
            float wave=(29*Mathf.Sin(p*Mathf.Tau*1.35f)+10*Mathf.Sin(p*Mathf.Tau*2.7f)+8*Mathf.Sin(i*2.39f)
                +(still?0:3*Mathf.Sin(time*8+p*19)))*envelope;
            points[i]=from.Lerp(to,p)+normal*wave;
        }
        points[0]=from;
        if(extent>=1)points[^1]=to;
        return points;
    }
    internal static void DrawLightning(CanvasItem canvas,Vector2 from,Vector2 to,float time,float contact,bool still)
    {
        float launch=Math.Max(0,contact-.49f);
        if(time<launch||time>contact+.25f)return;
        float p=still?1:Mathf.Clamp((time-launch)/Math.Max(.01f,contact-launch),0,1);
        float alpha=still?.86f:Mathf.SmoothStep(launch,launch+.08f,time)*(1-Mathf.SmoothStep(contact+.02f,contact+.25f,time));
        var points=LightningPath(from,to,p,time,still);
        canvas.DrawPolyline(points,new Color(.28f,.61f,.80f,.17f*alpha),20,true);
        canvas.DrawPolyline(points,new Color(.50f,.80f,.91f,.35f*alpha),9,true);
        canvas.DrawPolyline(points,new Color(.60f,.84f,.92f,.90f*alpha),3.7f,true);
        canvas.DrawPolyline(points,new Color(.99f,.97f,.88f,.95f*alpha),1.5f,true);
        for(int i=3;i<points.Length-1;i+=5)
        {
            float sign=i%2==0?1:-1;var a=points[i];var b=a+new Vector2(13,sign*12);var c=b+new Vector2(16,sign*10);
            canvas.DrawPolyline([a,b,c],new Color(.56f,.81f,.91f,.30f*alpha),5,true);
            canvas.DrawPolyline([a,b,c],new Color(.68f,.89f,.99f,.66f*alpha),1.2f,true);
            canvas.DrawCircle(c,1.6f,new Color(.96f,.97f,.91f,.65f*alpha));
        }
    }

    internal void Draw(CanvasItem canvas, float time, Vector2 from, Vector2 to, float height, bool still,
        Guid? targetId = null, bool drawShared = true, float contactTime = .537f, bool omitRankGround = false, float? sourceHeight = null, Transform2D? camera = null)
    {
        foreach (var track in tracks)
        {
            if(track.Recipient is Guid id && targetId.HasValue && id!=targetId.Value) continue;
            if(track.Recipient is null && !drawShared) continue;
            var m=track.Data; var image=images[track.Id];
            if(omitRankGround&&m.Anchor=="feet"&&m.Phase is "ground" or "hold")continue;
            bool resource=track.Id is ResourceRestorationVisuals.Health or ResourceRestorationVisuals.Mana or ResourceRestorationVisuals.Damage;
            var start=resource?contactTime:still?Start(m,contactTime):Begin(track,contactTime);
            bool returning=action==CombatArts.AnalyseSkill && track.Id=="letters" && time>=contactTime+.22f;
            if(returning && !still)start=contactTime+.22f;
            if(time<start || m.AlignToPath&&time>=contactTime)continue;
            bool stillImpact=still&&m.Phase is "impact" or "release";
            if(stillImpact&&BattleFxReadability.StillImpactAlpha(time-Math.Max(contactTime,start))<=0)continue;
            float local=BattleFxReadability.LocalTime(time-start,m.Fps,m.Phase,m.ContactFrame);
            int raw=(int)MathF.Floor(local*m.Fps);
            int i=still?(resource?ResourceRestorationVisuals.StillFrame:Math.Min(m.Frames-1,m.ContactFrame??m.Frames/2)):raw;
            if(!still && m.Phase=="hold" && m.LoopStart is int first && m.LoopEnd is int last && raw>last)
                i=first+(raw-first)%(last-first+1);
            if(i<0||i>=m.Frames||still && !stillImpact && m.Phase!="hold" && raw>=m.Frames)continue;
            float travel=still?.5f:Math.Clamp((time-start)/Math.Max(.01f,contactTime-start),0,1);
            if(m.AlignToPath&&!still)travel=.8f*travel+.2f*travel*travel*(3-2*travel);
            var path=ProjectilePath(track.Id,from,to,travel,sourceHeight??height,still);
            var at=m.Anchor switch
            {
                "source"=>from, "shoulder"=>from-new Vector2(0,height*.22f),
                "stage"=>new Vector2(836,460),
                "path" or "segment"=>path.Point,
                "feet"=>to+new Vector2(0,height*.5f), _=>to
            };
            if(resource&&tracks.Any(t=>t.Recipient==track.Recipient&&t.Id==ResourceRestorationVisuals.Health)
                &&tracks.Any(t=>t.Recipient==track.Recipient&&t.Id==ResourceRestorationVisuals.Mana))
                at.X+=track.Id==ResourceRestorationVisuals.Health?-height*.20f:track.Id==ResourceRestorationVisuals.Mana?height*.20f:0;
            if(returning&&!still)
            {
                float u=Mathf.SmoothStep(0,1,(time-start)*m.Fps/m.Frames);
                at=to.Lerp(from,u)+Vector2.Up*(height*.65f*Mathf.Sin(Mathf.Pi*u));
            }
            if(action==CombatArts.TelekinesisSkill && track.Id=="bear")
            {
                // The toy travels to the shoulder and stays attached as the target moves.
                float u=still?1:Mathf.SmoothStep(start,contactTime,time);
                at=from.Lerp(to+new Vector2(-height*.41f,-height*.3f),u)
                    +Vector2.Up*(height*.6f*Mathf.Sin(Mathf.Pi*u));
                i=Math.Clamp(4+Mathf.RoundToInt((time-start)*12),4,14);
                if(still)i=8;
            }
            // The first burn ignites at the projectile's contact height, then
            // spreads around the target toward its grounded silhouette.
            if(track.Id=="perce-night-burn"&&!still)
                at-=new Vector2(0,height*.5f*(1-Mathf.SmoothStep(0,.19f,time-start)));
            var cell=new Vector2(m.Cell[0],m.Cell[1]);
            var scaleHeight=m.AlignToPath||m.Anchor is "source" or "shoulder"?(sourceHeight??height):height;
            var width=m.WidthInHeights*BattleFxReadability.EffectHeight(scaleHeight,sourceHeight??height,m.Phase,m.Anchor);
            // Télékinésie's shoulder-sized familiar is not an impact burst.
            if(!(action==CombatArts.TelekinesisSkill&&track.Id=="bear"))
                width=BattleFxReadability.Width(width,m.Phase,m.Anchor);
            var size=cell*(width/cell.X);
            var pivot=size*new Vector2(m.Pivot[0],m.Pivot[1]);
            int sample=m.BlendSteps>1?(still?i*m.BlendSteps:
                Math.Min(m.Frames*m.BlendSteps-1,(int)MathF.Floor(local*m.Fps*m.BlendSteps))):i;
            var region=new Rect2(cell*new Vector2(sample%m.Columns,sample/m.Columns),cell);
            if(m.AlignToPath)
            {
                // Follow the local tangent (curved only for Perce-nuit).
                // Its luminous tip is the trajectory anchor, not its tail.
                canvas.DrawSetTransformMatrix((camera??Transform2D.Identity)*new Transform2D(path.Tangent.Angle(),at));
                canvas.DrawTextureRectRegion(image,new Rect2(-pivot,size),region);
                canvas.DrawSetTransformMatrix(camera??Transform2D.Identity);
            }
            else
            {
                // Ease short painted strokes in and out without interpolating
                // sprites or attenuating the authoritative impact frame.
                bool soft=softenEdges&&!still&&(m.Phase is "cast" or "travel" || action==CombatArts.TelekinesisSkill && track.Id=="bear");
                float alpha=stillImpact?BattleFxReadability.StillImpactAlpha(time-Math.Max(contactTime,start)):
                    soft?StrokeAlpha(local*m.Fps/m.Frames):1;
                canvas.DrawTextureRectRegion(image,new Rect2(at-pivot,size),region,new Color(1,1,1,alpha));
            }
        }
    }
    // Existing atlas holds are rendered while the authoritative state is present,
    // not until the next event overwrites a local animation pointer.
    internal void DrawModule(CanvasItem canvas,string module,Vector2 anchor,float height,float time,bool still,
        bool loop,Func<string,Texture2D> texture,float angle=0,Transform2D? camera=null,float alpha=1,float aspectY=1)
    {
        var m=modules[module];
        var image=EnsurePainted(module,m,texture);
        int raw=(int)MathF.Floor(Math.Max(0,time)*m.Fps);
        int frame=still?m.ContactFrame??m.Frames/2:loop?
            (m.LoopStart??0)+raw%((m.LoopEnd??m.Frames-1)-(m.LoopStart??0)+1):raw;
        if(frame<0||frame>=m.Frames)return;
        var cell=new Vector2(m.Cell[0],m.Cell[1]);var size=cell*(m.WidthInHeights*height/cell.X);size.Y*=aspectY;
        int sample=frame*m.BlendSteps+(still?0:(int)((Math.Max(0,time)*m.Fps%1)*m.BlendSteps));
        var area=new Rect2(cell*new Vector2(sample%m.Columns,sample/m.Columns),cell);
        var pivot=size*new Vector2(m.Pivot[0],m.Pivot[1]);
        var modulate=new Color(1,1,1,Mathf.Clamp(alpha,0,1));
        if(Math.Abs(angle)>.001f)
        {
            canvas.DrawSetTransformMatrix((camera??Transform2D.Identity)*new Transform2D(angle,anchor));
            canvas.DrawTextureRectRegion(image,new Rect2(-pivot,size),area,modulate);
            canvas.DrawSetTransformMatrix(camera??Transform2D.Identity);
        }
        else canvas.DrawTextureRectRegion(image,new Rect2(anchor-pivot,size),area,modulate);
    }
    internal string[] TrackIds(Guid? recipient) => tracks.Where(t=>t.Recipient==recipient).Select(t=>t.Id).ToArray();

    internal void Verify(Func<string,Texture2D> texture)
    {
        BattleFxReadability.Verify();
        foreach(var (id,m) in modules)
        {
            var atlas=texture("combat-fx/"+m.File);
            if(atlas.GetWidth()<m.Columns*m.Cell[0] || atlas.GetHeight()<(m.Frames+m.Columns-1)/m.Columns*m.Cell[1])
                throw new InvalidDataException("Dimensions de la planche "+id);
        }
        GD.Print($"LAVIS_ATLAS_OK : {modules.Count} planches, {rows.Count} entrées, {rows.Values.Sum(v=>v.Length)} variantes.");
        var burning=modules[BattleStatusPaint.BurningModule];
        if(burning.Anchor!="feet"||burning.Phase!="hold"||burning.LoopStart!=1||burning.LoopEnd!=3||
            burning.WidthInHeights>.50f||burning.File!=modules["perce-night-burn"].File)
            throw new InvalidOperationException("Embrasement : la petite flamme peinte commune doit boucler aux pieds.");
        GD.Print("BATTLE_STATUS_BURNING_PAINT_OK");
        var galvanised=modules[BattleStatusPaint.GalvanizedModule];
        if(galvanised.Phase!="hold"||galvanised.LoopStart!=0||galvanised.LoopEnd!=11||galvanised.File!="png/status-galvanized.png")
            throw new InvalidOperationException("Galvanisé : un atlas d’état commun doit boucler.");

        // Measure the actual bite/strike atlas, not just a theoretical
        // brightness constant: its opaque central marks must be clearer,
        // while no transparent pixel gains coverage outside the old lavis.
        var hitModule=modules["hit"];
        using(var original=BattleLavis.PaintImage(texture("combat-fx/"+hitModule.File),hitModule.Cell[0],
            hitModule.Cell[1],hitModule.Columns,hitModule.Frames))
        using(var readable=BattleLavis.PaintImage(texture("combat-fx/"+hitModule.File),hitModule.Cell[0],
            hitModule.Cell[1],hitModule.Columns,hitModule.Frames,true))
        {
            var a=original.GetData();var b=readable.GetData();
            long before=0,after=0;int samples=0;
            for(int i=0;i<a.Length;i+=4)
            {
                if(a[i+3]==0&&b[i+3]!=0)throw new Exception("Le lavis déborde de son atlas.");
                if(a[i+3]<128)continue;
                samples++;
                before+=82*a[i]+138*a[i+1]+36*a[i+2];
                after+=82*b[i]+138*b[i+1]+36*b[i+2];
            }
            if(samples<100||after<=before*1.12)
                throw new Exception($"Le contact peint doit être visiblement plus clair sans modifier son contour ({samples} pixels, {before} → {after}).");
            GD.Print($"Contraste du lavis : {samples} pixels, +{100*(after/(double)before-1):F1} % de luminance pigmentaire.");
        }
        GD.Print("BATTLE_EFFECT_PIGMENT_OK : contraste mesuré sur l’atlas de frappe réel, alpha conservé.");
        Guid actor=Guid.NewGuid(), victim=Guid.NewGuid(), other=Guid.NewGuid();
        var piercing=TacticalCombatEventDto.Skill(actor,"Porteur",PorteurInnate.Key,PorteurInnate.Name,victim,
            [new(victim,4,false,GuardAbsorbed:4,GuardBypassed:true)],visual:"porteur-perce-defense");
        Prepare(piercing,texture);
        if(!TrackIds(victim).Contains("oathbreak")||TrackIds(victim).Contains("catch"))
            throw new InvalidOperationException("Perce-défense : fracture sans effet de garde détruite supplémentaire.");
        Prepare(piercing with{Impacts=[new(victim,0,false,GuardAbsorbed:4)]},texture);
        if(TrackIds(victim).Contains("oathbreak"))throw new InvalidOperationException("Fracture inventée sans garde contournée.");

        void Has(Guid? id,params string[] expected)
        {
            if(!expected.All(TrackIds(id).Contains)) throw new InvalidOperationException("Atlas absent: "+string.Join(",",expected));
        }
        foreach(var (key,cast,trail) in new[]{(CombatArts.VeilSkill,"watch",""),(CombatArts.AnalyseSkill,"book","letters"),
            (CombatArts.TelekinesisSkill,"call","pull"),(CombatArts.SoothingSkill,"knot","grace")})
        {
            Prepare(TacticalCombatEventDto.Skill(actor,"Art",key,"Art",victim,[new(victim,0,false)]),texture);
            Has(null,cast);
            if(trail!="")Has(victim,trail);
            if(TrackIds(victim).Any(id=>id is "hit" or "lily" or "bless"))throw new Exception("Art sans effet confirmé.");
        }
        Prepare(TacticalCombatEventDto.Skill(actor,"Hizumi",CombatArts.SoothingSkill,"Apaisement",victim,[new(victim,-5,false)]),texture);
        Has(victim,ResourceRestorationVisuals.Health);
        if(StrokeAlpha(0)!=0||StrokeAlpha(.5f)!=1||StrokeAlpha(1)!=0)throw new Exception("Fondu de talent.");
        var burnCast=TacticalCombatEventDto.Skill(actor,"Satyr",SatyrTalents.Burn,"Brûlure",victim,
            [new(victim,12,false,AppliedEffects:[new(CampaignStatusCatalog.BurningKey,"Embrasement","DamageOverTime")])]);
        Prepare(burnCast,texture);
        Has(victim,"satyr-fire-orb","satyr-fire-impact");
        Prepare(burnCast with{Impacts=[new(victim,0,false,Missed:true)]},texture);
        Has(victim,"satyr-fire-orb");
        if(TrackIds(victim).Contains("satyr-fire-impact"))throw new Exception("Brûlure manquée : impact inventé.");
        var breath=TacticalCombatEventDto.Skill(actor,"Satyr",SatyrTalents.ManaBreath,"Souffle de mana",actor,
            [new(victim,10,false),new(other,6,false)]) with{ThreatenedTargetIds=[victim,other]};
        Prepare(breath,texture);
        Has(other,"satyr-mana-front","satyr-mana-impact");
        Has(victim,"satyr-mana-impact");
        Prepare(breath with{Visual="satyr-mana-flame"},texture);
        Has(other,"satyr-mana-flame","satyr-fire-impact");
        Has(victim,"satyr-fire-impact");
        Prepare(burnCast with{Impacts=[new(victim,-8,false,FireAbsorbed:true)]},texture);
        Has(victim,"satyr-fire-absorb",ResourceRestorationVisuals.Health);
        Prepare(breath with{Visual="satyr-mana-thunder",Impacts=[new(victim,7,false),new(other,8,false,
            AppliedEffects:[new(CampaignStatusCatalog.ParalysisKey,"Paralysie","Stun")])]},texture);
        Has(other,"satyr-mana-thunder","satyr-lightning-impact");
        Has(victim,"satyr-lightning-impact");
        var lightning=TacticalCombatEventDto.Skill(actor,"Satyr",SatyrTalents.Lightning,"Foudre",victim,
            [new(victim,8,false,LightningMarkConsumed:true)]);
        Prepare(lightning,texture);
        Has(victim,"satyr-lightning-impact","satyr-lightning-discharge");
        var boltFrom=new Vector2(205,300);var boltTo=new Vector2(905,350);
        var path=LightningPath(boltFrom,boltTo,1,1,false);
        if(path[0]!=boltFrom||path[^1]!=boltTo||LightningPath(boltFrom,boltTo,.5f,1,false)[^1].DistanceTo(boltTo)<100)
            throw new Exception("Le serpent d’orage doit atteindre le véritable destinataire seulement au contact.");
        GD.Print("SATYR_LIGHTNING_PAINT_OK");
        GD.Print("SATYR_FLAME_PAINT_OK : front neutre et chaud, braise, contacts multiples et absorption.");
        GD.Print("ART_PAINT_OK : quatre signatures, soin conditionnel et fondu.");
        Prepare(TacticalCombatEventDto.Skill(actor,"Fantôme",GhostEnemySkills.Torment,"Tourment",victim,
            [new(victim,0,false,AppliedEffects:[new(GhostEnemySkills.Curse,"Malédiction","DamageOverTime")])]),texture);
        Has(victim,"mistline","ghost");
        Prepare(TacticalCombatEventDto.Skill(actor,"Fantôme",GhostEnemySkills.Torment,"Tourment",victim,
            [new(victim,0,false,Missed:true)]),texture);
        if(TrackIds(victim).Contains("ghost"))throw new Exception("Tourment manqué : contact spectral inventé.");
        Prepare(TacticalCombatEventDto.Skill(actor,"Fantôme",GhostEnemySkills.Summon,"Allié tombé",actor,[]) with {SpawnedId=other},texture);
        Has(other,"mist");
        if(TrackIds(other).Contains("portal")||TrackIds(actor).Contains("mist"))throw new Exception("Invocation : la brume doit apparaître au siège réel du soldat.");
        GD.Print("BATTLE_GHOST_PAINT_OK");
        Prepare(TacticalCombatEventDto.Skill(actor,"Porteur","action.basic.attack","Attaque",victim,
            [new(victim,5,false,Critical:true),new(other,0,false,Dodged:true)],visual:"bow"),texture);
        Has(victim,"arrow","trail","hit","crit"); Has(other,"dodge");
        if(TrackIds(other).Contains("hit"))throw new InvalidOperationException("Impact inventé sur esquive");
        Prepare(TacticalCombatEventDto.Skill(actor,"Mina","action.basic.attack","Attaque",victim,
            [new(victim,5,false)],visual:TacticalActionVisual.MinaBear),texture);
        Has(victim,"bear");
        if(TrackIds(victim).Any(id=>id is "pulse" or "punch")||TrackIds(actor).Contains("call"))throw new InvalidOperationException("Ourson : attaque de base visuelle incorrecte.");
        Prepare(TacticalCombatEventDto.Skill(actor,"Mina","action.basic.attack","Attaque",victim,
            [new(victim,0,false,GuardAbsorbed:5)],visual:TacticalActionVisual.MinaBear),texture);
        Has(victim,"bear","catch");
        Prepare(TacticalCombatEventDto.Skill(actor,"Mina","action.basic.attack","Attaque",victim,
            [new(victim,0,false,Missed:true)],visual:TacticalActionVisual.MinaBear),texture);
        if(TrackIds(victim).Contains("bear"))throw new InvalidOperationException("Ourson : contact fictif en cas d’échec.");
        GD.Print("MINA_BEAR_PAINT_OK : frappe physique sur cible, garde absorbée, aucun contact fictif.");
        Prepare(TacticalCombatEventDto.Skill(actor,"Mina","skill.mina.stand-proud","Mina",victim,
            [new(victim,-5,false),new(other,5,false)]),texture);
        Has(null,"call");Has(victim,"help",ResourceRestorationVisuals.Health);Has(other,"bear","pink");
        if(TrackIds(victim).Contains("pink"))throw new InvalidOperationException("Soin joué comme dégât");
        Prepare(TacticalCombatEventDto.Tick(victim,"Cible",[new(victim,3,false,PeriodicEffect:new("Feu",[actor],"hall.watcher.blue-fire"))]),texture);
        Has(victim,"bluetick");
        Prepare(new("HimlitRewriteStart",actor,"Him'Lit",null,null,null,[]),texture);
        if(!tracks.Any(t=>t.Id=="redbook")||!tracks.Any(t=>t.Id=="sigil"))throw new InvalidOperationException("Réécriture non raccordée");
        Prepare(TacticalCombatEventDto.Skill(actor,"Loup","skill.wolf.bite","Morsure",victim,[new(victim,9,false)],visual:"claw"),texture);
        Has(victim,"hit");
        if(TrackIds(victim).Contains("claws"))throw new InvalidOperationException("Morsure : le coup générique doit remplacer les griffes.");
        Prepare(TacticalCombatEventDto.Skill(actor,"Loup","skill.wolf.bite","Morsure",victim,[new(victim,0,false,GuardAbsorbed:5)]),texture);
        Has(victim,"catch");
        if(TrackIds(victim).Contains("claws")||TrackIds(victim).Contains("hit"))throw new InvalidOperationException("Contact dommageable absorbé");
        Prepare(TacticalCombatEventDto.Skill(actor,"Porteur","skill.porteur.perce-nuit","Perce-nuit",victim,
            [new(victim,12,false),new(actor,-6,false)],visual:"magic"),texture);
        Has(victim,"perce-night-flight","perce-night-burn");Has(actor,ResourceRestorationVisuals.Health);
        if(TrackIds(actor).Contains("perce-night-burn")||TrackIds(victim).Contains(ResourceRestorationVisuals.Health))throw new InvalidOperationException("Perce-nuit : mauvais destinataire.");
        Prepare(TacticalCombatEventDto.Skill(actor,"Porteur","skill.porteur.perce-nuit","Perce-nuit",victim,
            [new(victim,0,false,Missed:true)],visual:"magic"),texture);
        Has(victim,"perce-night-flight");
        if(TrackIds(victim).Contains("perce-night-burn")||TrackIds(actor).Contains(ResourceRestorationVisuals.Health))throw new InvalidOperationException("Perce-nuit : impact inventé.");
        Prepare(TacticalCombatEventDto.Skill(actor,"Porteur","skill.porteur.perce-nuit","Perce-nuit",victim,
            [new(victim,0,false,GuardAbsorbed:8)],visual:"magic"),texture);
        Has(victim,"perce-night-flight","perce-night-burn","catch");
        if(TrackIds(actor).Contains(ResourceRestorationVisuals.Health))throw new InvalidOperationException("Perce-nuit : aucun soin si la garde absorbe tout.");
        Prepare(TacticalCombatEventDto.Skill(actor,"Porteur","skill.porteur.perce-nuit","Perce-nuit",victim,
            [new(victim,0,false,Dodged:true)],visual:"magic"),texture);
        Has(victim,"perce-night-flight","dodge");
        if(TrackIds(victim).Contains("perce-night-burn"))throw new InvalidOperationException("Perce-nuit : brûlure malgré une esquive.");
        // A lob must rise above both equal-height endpoints, follow its
        // tangent, and meet the target precisely (also when fired leftward).
        foreach(float dx in new[]{640f,-640f})
        {
            var from=new Vector2(700,500);var to=from+new Vector2(dx,0);
            var first=ProjectilePath("perce-night-flight",from,to,0,180,false);
            var middle=ProjectilePath("perce-night-flight",from,to,.5f,180,false);
            var last=ProjectilePath("perce-night-flight",from,to,1,180,false);
            var stillPath=ProjectilePath("perce-night-flight",from,to,.5f,180,true);
            var normal=ProjectilePath("arrow",from,to,.5f,180,false);
            if(first.Point!=from||last.Point!=to||middle.Point.Y>from.Y-70||
               first.Tangent.Y>=0||last.Tangent.Y<=0||Math.Abs(middle.Tangent.Y)>.001f||
               stillPath.Point!=from.Lerp(to,.5f)||normal.Point!=from.Lerp(to,.5f))
                throw new InvalidOperationException("Perce-nuit : la gerbe ne décrit pas son arc ascendant puis descendant.");
        }
        var flight=modules["perce-night-flight"];var burn=modules["perce-night-burn"];
        const float spellContact=BattleMotionTiming.PerceContact;
        if(!flight.AlignToPath||flight.Anchor!="path"||flight.Phase!="travel"||flight.BlendSteps!=5||burn.BlendSteps!=5||
           Math.Abs(Start(flight,spellContact)+flight.Frames/flight.Fps-spellContact)>.0001f||
           burn.Anchor!="feet"||burn.Phase!="impact"||Start(burn,spellContact)!=spellContact)
            throw new InvalidOperationException("Perce-nuit : ancrage ou contact incorrect.");
        foreach(var m in new[]{flight,burn})
        {
            using var img=texture("combat-fx/"+m.File).GetImage();
            if(img.IsCompressed())img.Decompress();
            img.Convert(Image.Format.Rgba8);
            var bytes=img.GetData();
            if(img.GetWidth()!=768||img.GetHeight()!=384||m.Frames!=8)
                throw new InvalidOperationException("Perce-nuit : dimensions d’atlas incorrectes.");
            var drawings=new HashSet<string>();
            for(int i=0;i<m.Frames;i++)
            {
                int x=i%4*192,y=i/4*192;
                var area=ExplorationCharsets.Coverage(bytes,768,x,y,192,192,32);
                if(area.Opaque<30||area.Left<1||area.Right>191||area.Top<1||area.Bottom>191)
                    throw new InvalidOperationException($"Perce-nuit : cellule vide ou coupée {m.File} {i}.");
                drawings.Add(ExplorationCharsets.CellHash(bytes,768,x,y,192,192));
            }
            if(drawings.Count!=8)throw new InvalidOperationException("Perce-nuit : succession de poses incomplète.");
            string id=m==flight?"perce-night-flight":"perce-night-burn";
            if(images[id].GetSize()!=new Vector2(768,1920))
                throw new InvalidOperationException("Perce-nuit : les sous-images fondues ne sont pas prêtes.");
        }
        GD.Print("PERCE_NUIT_PAINT_OK");
        Prepare(TacticalCombatEventDto.Item(actor,"Porteur","item.intro.medical-herb","Herbe médicinale",actor,
            [new(actor,-20,false)]),texture);
        Has(actor,ResourceRestorationVisuals.Health);
        Prepare(TacticalCombatEventDto.Skill(actor,"Hizumi",HizumiLightTalents.Prayer,"Prière",victim,
            [new(victim,-8,false,ManaRestored:5,VitalityRestored:8)]),texture);
        Has(victim,ResourceRestorationVisuals.Health,ResourceRestorationVisuals.Mana);
        if(TrackIds(victim).Contains(ResourceRestorationVisuals.Damage))throw new Exception("Étoiles offensives sur un soin.");
        Prepare(TacticalCombatEventDto.Item(actor,"Porteur","item.test.mana","Mana",victim,[new(victim,0,false,ManaRestored:12)]),texture);
        Has(victim,ResourceRestorationVisuals.Mana);
        if(TrackIds(victim).Contains(ResourceRestorationVisuals.Health))throw new Exception("Restauration PM confondue avec PV.");
        Prepare(TacticalCombatEventDto.Tick(victim,"Cible",[new(victim,-5,false,PeriodicEffect:new("Récupération",[actor],CampaignStatusCatalog.RecoveryKey))]),texture);
        Has(victim,ResourceRestorationVisuals.Health);
        Prepare(TacticalCombatEventDto.Skill(actor,"Hizumi",HizumiLightTalents.Prayer,"Prière",victim,[new(victim,6,false)]),texture);
        Has(victim,ResourceRestorationVisuals.Damage);
        Prepare(TacticalCombatEventDto.Skill(actor,"Hizumi",HizumiLightTalents.Prayer,"Prière",victim,[new(victim,0,false)]),texture);
        if(TrackIds(victim).Any(id=>id is ResourceRestorationVisuals.Health or ResourceRestorationVisuals.Mana or ResourceRestorationVisuals.Damage))
            throw new Exception("Étoiles fictives sans effet réel.");
        GD.Print("RESOURCE_RESTORATION_STARS_OK : mêmes étoiles PV/PM, objets, sort, tick et attaque sans faux soin.");
        GD.Print("SIDE_BATTLE_ATLAS_OK");
    }
}
