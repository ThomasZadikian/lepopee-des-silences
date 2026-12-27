using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Presentation only: an Art shares the authoritative category of the
/// skill being cast, not the weapon gesture, mana cost or localized name.
/// Automatic consequences and basic actions do not constitute a new invocation.</summary>
internal sealed class BattleArtSeal
{
    internal const int Cells = 32;
    internal const int Cell = 192;
    private const int PageCells = 8;
    private Texture2D[] pages = [];
    internal readonly record struct Pose(int Frame,float Opacity);

    internal static bool IsInvocation(TacticalCombatEventDto? cue,IReadOnlyCollection<CombatantSkillRuntimeDto>? skills)
        => cue is { Kind: TacticalCombatEventDto.SkillKind, Automatic:false, SkillKey: { } key } &&
           !TacticalBasicAttack.IsAnyBasicKey(key) && key is not ("action.basic.guard" or "skill.basic.guard") &&
           (CombatArts.IsArt(key)||(key == MinaCombatKit.StandProud && cue.Visual == "magic")||skills?.Any(s=>string.Equals(s.Key,key,StringComparison.OrdinalIgnoreCase) &&
               string.Equals(s.Category,"Magic",StringComparison.OrdinalIgnoreCase))==true);

    internal static Pose Sample(float elapsed,float contact,float duration,bool reduced)
    {
        if(duration<=0||elapsed<0||elapsed>=duration)return new(0,0);
        contact=Math.Clamp(contact,0,duration);
        float appear=reduced?Math.Min(.08f,duration*.3f):Math.Min(.10f,duration*.24f);
        float reveal=reduced?1:Mathf.SmoothStep(0,Math.Max(.001f,Math.Min(.26f,contact*.352f)),elapsed);
        float fadeStart=reduced?Math.Min(contact,duration*.9f):Math.Min(contact+.02f,duration*.9f);
        float fadeEnd=reduced?Math.Max(fadeStart+.001f,duration-.01f):
            Math.Max(fadeStart+.001f,Math.Min(duration-.04f,fadeStart+.54f));
        float opacity=Mathf.SmoothStep(0,Math.Max(.001f,appear),elapsed)*(1-Mathf.SmoothStep(fadeStart,fadeEnd,elapsed));
        if(!reduced)
            reveal*=1-.20f*Mathf.SmoothStep(Mathf.Lerp(fadeStart,fadeEnd,.315f),fadeEnd,elapsed);
        return new(Math.Clamp(Mathf.RoundToInt(reveal*(Cells-1)),0,Cells-1),opacity);
    }

    internal void Load(Func<string,Texture2D> texture)
    {
        if(pages.Length!=0)return;
        pages=Enumerable.Range(0,Cells/PageCells)
            .Select(i=>texture($"combat-fx/arts/stellar-{i}.webp")).ToArray();
        if(pages.Any(p=>p.GetWidth()!=Cell*PageCells||p.GetHeight()!=Cell))
            throw new InvalidDataException("Dimensions du sceau stellaire incorrectes.");
    }

    internal void Draw(CanvasItem canvas,Vector2 foot,float figureHeight,Pose pose)
    {
        if(pose.Opacity<=.001f)return;
        float width=Math.Clamp(figureHeight*1.52f,90,240);
        Vector2 extent=new(width,width*58f/158f);
        var region=new Rect2((pose.Frame%PageCells)*Cell,0,Cell,Cell);
        // Before all figures: feet naturally occlude the rear arc.
        canvas.DrawTextureRectRegion(pages[pose.Frame/PageCells],new Rect2(foot-extent/2+new Vector2(0,2),extent),
            region,new Color(1,1,1,pose.Opacity));
    }

    internal static void Verify(Func<string,Texture2D> texture)
    {
        Guid id=Guid.NewGuid();
        var magic=new CombatantSkillRuntimeDto("skill.test.art","Art","Damage","SingleEnemy","Damage",
            8,0,18,[],"neutral",Category:"Magic");
        var physical=magic with { Key="skill.test.physical",Category="Physical" };
        var cue=TacticalCombatEventDto.Skill(id,"Mage",magic.Key,magic.DisplayName,id,[],visual:"grimoire");
        if(!IsInvocation(cue with { SkillKey=CombatArts.VeilSkill },[]) || !IsInvocation(cue,[magic,physical]) ||
           IsInvocation(cue with { SkillKey=physical.Key,Visual="magic" },[magic,physical]) ||
           !IsInvocation(cue with { SkillKey=MinaCombatKit.StandProud,Visual="magic" },[physical with { Key=MinaCombatKit.StandProud }]) ||
           IsInvocation(cue with { SkillKey=MinaCombatKit.StandProud,Visual="mina-bear" },[physical with { Key=MinaCombatKit.StandProud }]) ||
           IsInvocation(cue with { Automatic=true },[magic]) ||
           IsInvocation(cue with { SkillKey=TacticalBasicAttack.Key },[magic with {Key=TacticalBasicAttack.Key}]) ||
           IsInvocation(cue with { SkillKey="skill.basic.guard" },[magic with {Key="skill.basic.guard"}]) ||
           IsInvocation(TacticalCombatEventDto.Item(id,"Mage",magic.Key,"Objet",id,[]),[magic]) ||
           IsInvocation(TacticalCombatEventDto.Tick(id,"Mage",[]),[magic]) ||
           IsInvocation(TacticalCombatEventDto.Move(id,"Mage"),[magic]) ||
           IsInvocation(cue,[])||IsInvocation(cue,null))
            throw new Exception("Le sceau doit identifier un véritable sort magique, pas une action physique, passive ou inconnue.");
        var start=Sample(0,.74f,1.34f,false);
        var middle=Sample(.15f,.74f,1.34f,false);
        var peak=Sample(.34f,.74f,1.34f,false);
        var fade=Sample(1.05f,.74f,1.34f,false);
        var end=Sample(1.34f,.74f,1.34f,false);
        var still=Sample(.15f,.205f,.38f,true);
        if(start.Opacity!=0||middle.Frame<=0||middle.Frame>=Cells-1||peak.Frame!=Cells-1||peak.Opacity<.99f||
           fade.Opacity<=0||fade.Opacity>=peak.Opacity||end.Opacity!=0||still.Frame!=Cells-1||
           Sample(.38f,.205f,.38f,true).Opacity!=0)
            throw new Exception("Apparition ou disparition du sceau stellaire incorrecte.");
        var seal=new BattleArtSeal();seal.Load(texture);
        GD.Print("BATTLE_ART_SEAL_OK : catégorie magique, exclusion actions/passifs, atlas, apparition/dispersion et mouvement réduit.");
    }
}
