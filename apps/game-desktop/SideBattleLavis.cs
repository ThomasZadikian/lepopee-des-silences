using Godot;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats.Tactical;

public partial class SideBattle
{
    private static string StatusCaption(CombatantStatusEffectDto status)
    {
        if(status.IsPermanent || status.TicksRemaining is not int remaining)return status.DisplayName;
        // The veil lasts through the end of the last protected activation.
        if(status.Key==CombatArts.VeilStatus)remaining--;
        var turns=Math.Max(1, (remaining + (long)CombatTime.TicksPerTurn - 1) / CombatTime.TicksPerTurn);
        var name=status.Key==CombatArts.VeilStatus?"Voile":status.DisplayName;
        return $"{name} · {turns} tour{(turns==1?"":"s")}";
    }

    private static string PreviewText(TacticalTargetPreviewDto preview)
    {
        if(preview.RedirectedToName is {} redirect)return "Vers "+redirect;
        if(preview.Effectiveness=="Immune")return "Immunisé";
        var guard=preview.GuardAbsorbed>0?$" · {preview.GuardAbsorbed} absorbés":"";
        var sign=preview.Amount==0?"":preview.Kind=="Heal"?"+":"−";
        return $"{sign}{preview.Amount} PV{guard}";
    }

    private static string? ArtResult(TacticalCombatEventDto e)
    {
        if(e.TargetId==null||e.Impacts.Any(i=>i.CombatantId==e.TargetId&&
            (i.Missed||i.Dodged||i.Effectiveness=="Immune")))return null;
        static bool Removed(IReadOnlyList<CombatantStatusEffectDto>? before,IReadOnlyList<CombatantStatusEffectDto>? after)
            => after!=null && before?.Any(old=>!after.Any(status=>status.Key==old.Key))==true;
        return e.SkillKey switch
        {
            CombatArts.VeilSkill when e.Impacts.Any(i=>i.AppliedEffects?.Any(s=>s.Key==CombatArts.VeilStatus)==true)
                => "Groupe protégé",
            CombatArts.AnalyseSkill => "Espèce consignée dans le Tome",
            CombatArts.TelekinesisSkill when e.RankChanges?.FirstOrDefault(r=>r.CombatantId==e.TargetId) is {} moved
                => Rank(moved.PreviousRank)+"   →   "+Rank(moved.Rank),
            CombatArts.SoothingSkill when e.Impacts.Any(i=>i.CombatantId==e.TargetId&&
                (Removed(i.NonVitalityEffectsBefore,i.NonVitalityEffectsAfter)||Removed(i.PeriodicEffectsBefore,i.PeriodicEffectsAfter)))
                => "Altération dissipée",
            _=>null
        };
    }

    private TacticalCombatantRuntimeDto[] party = [];
    private void DrawParty()
    {
        // Use the replay, never the final state of the pending event queue.
        var allies=party;
        if(allies.Length==0)return;
        DrawRect(new Rect2(0,815,1672,126),new("100f1be8"));
        Veilles.ArchivePanel(this,new Rect2(0,813,1672,134),new("171927dd"),new("b9955ba0"));
        float w=1672f/allies.Length;
        for(int i=0;i<allies.Length;i++)
        {
            var ally=allies[i];var c=ally.Combatant;
            float x=i*w;
            bool current=c.Id==(cue?.ActorId??view.ActiveCombatantId);
            if(current)
                Veilles.Panel(this,new Rect2(x+12,818,w-24,118),new("b07a383b"),new("dfba7ac0"));
            if(i!=0)DrawLine(new(x,831),new(x,922),new Color("d6ad7150"));
            var portrait=new Rect2(x+Math.Min(w*.05f,30),836,82,82);
            Portrait(c.Id,portrait,current);portraitTargets.Add((c.Id,portrait));
            float left=portrait.End.X+20,available=x+w-left-21;
            LabelAt(c.DisplayName,left,856,26,current?gold:ink,available,false,true);
            PartyBars(ally,left,872,available);
        }
    }

    private Texture2D? pigment;
    private static Texture2D MakeLight()
    {
        using var img=Image.CreateEmpty(160,160,false,Image.Format.Rgba8);
        for(int y=0;y<160;y++)
        for(int x=0;x<160;x++)
        {
            float a=1-Math.Min(1,new Vector2(x-79.5f,y-79.5f).Length()/80);
            img.SetPixel(x,y,new Color(1,1,1,a*a));
        }
        return ImageTexture.CreateFromImage(img);
    }

    private void DrawInvocationLight()
    {
        if(!ArtSealActive||cue==null||!frames.TryGetValue(cue.ActorId,out var source))return;
        pigment??=MakeLight();
        Color hue=new(seats.First(s=>s.Id==cue.ActorId).Figure switch
        {
            "porteur"=>"ffad59","mina"=>"ed7fa3","thomas"=>"89b9ff","mane-canon"=>"91ebc0",_=>"d9a884"
        });
        float age=ActionClock-ActionContact;
        float wash=Mathf.SmoothStep(0,.15f,ActionClock)*(1-Mathf.SmoothStep(ActionMotion*.62f,ActionMotion,ActionClock));
        DrawRect(new Rect2(Vector2.Zero,Canvas),new Color(new Color("100c26"),wash*(reduced?.06f:.22f)));
        void Light(Guid id,float intensity)
        {
            if(!frames.TryGetValue(id,out var f))return;
            float h=f.Bounds.Size.Y;
            Vector2 ray=new(h*2.9f,h*2.45f),floor=new(h*2.7f,h*.48f),shift=Offset(id);
            DrawTextureRect(pigment,new Rect2(f.Bounds.GetCenter()+shift-ray/2,ray),false,new Color(hue,intensity*.50f));
            DrawTextureRect(pigment,new Rect2(f.Foot+shift-floor/2,floor),false,new Color(hue,intensity*.82f));
        }
        Light(cue.ActorId,wash*(reduced?.45f:1-Mathf.SmoothStep(0,.42f,age)));
        if(!hit)return;
        foreach(var impact in cue.Impacts)
            if(!impact.Missed&&!impact.Dodged&&impact.Effectiveness!="Immune"&&!impact.VitalityCapacityOnly)
                Light(impact.CombatantId,wash*(reduced?.42f:1-Mathf.SmoothStep(0,.53f,age)));
    }
}
