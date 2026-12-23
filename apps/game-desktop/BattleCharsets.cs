using Godot;
using Leds.GameEngine.Application.Combats.Dtos;

// Direct port of hallPixelMotion.ts, palierCombatFigures.ts and scene.ts at
// 85f0aa289. The original 4×4 images are packed without changing a pixel.
// Each 192×144 cell shares the original (96,132) foot pivot.
internal static class BattleCharsets
{
    internal static readonly IReadOnlyDictionary<string,int> Heights = new Dictionary<string,int>
    {
        ["copiste-aveugle"]=104,["page-inachevee"]=104,["echo-politesse"]=104,
        ["porteur"]=102,["mina"]=106,["thomas"]=112,["mane-canon"]=105,
        ["sentinelle-seuil"]=106,["veilleur-tapis"]=107,["veilleur-lanterne"]=104,
        ["himlit"]=104,["majordome"]=104,["porteur-plateau"]=104
    };
    private static readonly int[] Breath=[0,0,1,2,2,1,0,0,0,3,0,0], Reading=[0,0,1,1,2,2,2,1,0,0],
        Floating=[0,1,2,3,2,1], Heavy=[0,1,2,1,0,3];
    internal static int Idle(string figure,float seconds)
    {
        bool floating=figure is "echo-politesse" or "page-inachevee" or "porteur-plateau" || figure.StartsWith("veilleur-");
        bool heavy=figure=="sentinelle-seuil",reading=figure=="thomas";
        var frames=floating?Floating:heavy?Heavy:reading?Reading:Breath;
        float period=figure=="page-inachevee"?1.12f:floating?1.8f:heavy?2.8f:reading?3.4f:figure=="mina"?2.1f:2.55f;
        return frames[(int)Mathf.Floor(Math.Max(0,seconds)/period*frames.Length)%frames.Length];
    }
    internal static float Progress(float seconds,float contact,float duration) =>
        seconds<=contact?.54f*seconds/Math.Max(.001f,contact):.54f+.46f*(seconds-contact)/Math.Max(.001f,duration-contact);
    internal static int Frame(string figure,float seconds,TacticalCombatEventDto? cue,float progress,float sinceHitMs)
    {
        if(sinceHitMs>=0&&sinceHitMs<350)
            return sinceHitMs<42?12:sinceHitMs<145?13:sinceHitMs<245?14:15;
        if(cue==null||cue.Kind is "Interrupt" or "Pass" or "Move" or "Tick"||progress>=1)
            return Idle(figure,seconds);
        if(cue.Visual=="guard"||cue.SkillKey is "skill.basic.guard" or "action.basic.guard")return progress<.24f||progress>.8f?4:12;
        if(cue.Visual=="butler-bow")return progress<.24f?4:progress<.72f?5:11;
        if(progress<.28f)return progress<.14f?4:5;
        if(progress<.54f)return progress<.38f?6:progress<.47f?7:8;
        return progress<.68f?9:progress<.8f?10:progress<.94f?11:0;
    }
    internal static Rect2 Cell(int frame)=>new((frame%4)*192,(frame/4)*144,192,144);
    internal static Rect2 Destination(string figure,Vector2 foot,float height)
    {
        float unit=height/Heights[figure];
        return new Rect2(foot-new Vector2(96,132)*unit,new Vector2(192,144)*unit);
    }
    internal static void Verify(Func<string,Texture2D> tex)
    {
        foreach(var (figure,height) in Heights)
        {
            var sheet=tex("hall-pixel/"+figure+".webp");
            if(sheet.GetSize()!=new Vector2(768,576))throw new Exception("Planche historique invalide : "+figure);
            var dst=Destination(figure,new(200,340),height);
            if(dst.Position+new Vector2(96,132)!=new Vector2(200,340)||Cell(15).End!=sheet.GetSize())
                throw new Exception("Ancre ou découpage invalide : "+figure);
        }
        var cue=TacticalCombatEventDto.Skill(Guid.NewGuid(),"Mina","skill.basic.strike","Attaque",Guid.NewGuid(),[]);
        if(!new float[]{0,.14f,.28f,.38f,.47f,.54f,.68f,.8f,1}.Select(p=>Frame("mina",0,cue,p,float.PositiveInfinity)).SequenceEqual(new int[]{4,5,6,7,8,9,10,11,0})||
           !new float[]{0,42,145,245,350}.Select(ms=>Frame("mina",0,cue,1,ms)).SequenceEqual(new int[]{12,13,14,15,0})||
           Math.Abs(Progress(.397f,.397f,.736f)-.54f)>.0001f)
            throw new Exception("La cadence des poses historiques a changé.");
        GD.Print("SIDE_BATTLE_CHARSETS_OK 13 planches × 16 poses, pivot 96/132, contact .54");
    }
}
