using Godot;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Application.Combats.Dtos;

// Normalized HD-2D sprite registry. Each 192×144 cell shares (96,132)
// as the grounded foot pivot. The original event timing is unchanged.
internal static class BattleCharsets
{
    internal static readonly IReadOnlyDictionary<string,int> Heights = new Dictionary<string,int>
    {
        ["fantome-guerres"]=112,["allie-tombe"]=101,["porcelaire"]=69,["mue"]=78,["lithophage"]=88,
        ["prologue-veilleur"]=104,["prologue-particule"]=96,["prologue-salamandre"]=96,
        ["guette-vase"]=80,["dream-eye"]=102,
        ["copiste-aveugle"]=104,["page-inachevee"]=104,["echo-politesse"]=104,
        ["porteur"]=110,["mina"]=80,["thomas"]=115,["mane-canon"]=96,["wolf"]=69,
        ["sentinelle-seuil"]=106,["veilleur-tapis"]=107,["veilleur-lanterne"]=104,
        ["himlit"]=104,["majordome"]=104,["porteur-plateau"]=104,
        ["elise-canon"]=106,["john"]=104,["oeil-du-visionnaire"]=102,["homoncule"]=102,
        ["enfant-argile"]=102,["echo-colere"]=102,["imperatrice-vipere"]=102,["grand-mannequin"]=102,
        ["training-dummy"]=102,["training-warden"]=102,["training-instructor"]=102,
        ["training-archer"]=102,["training-mage"]=102,["training-rank-1"]=102,["training-rank-2"]=102,
        ["training-rank-3"]=102,["training-sweep"]=102,["training-sword"]=102,["training-claw"]=102,["training-fist"]=102
    };
    private static readonly int[] Breath=[0,0,1,2,2,1,0,0,0,3,0,0], Reading=[0,0,1,1,2,2,2,1,0,0],
        Floating=[0,1,2,3,2,1], Heavy=[0,1,2,1,0,3];
    internal static int Idle(string figure,float seconds)
    {
        bool floating=figure is "echo-politesse" or "page-inachevee" or "porteur-plateau" or "dream-eye" || figure.StartsWith("veilleur-") || figure.StartsWith("prologue-")&&figure!="prologue-salamandre";
        bool heavy=figure=="sentinelle-seuil",reading=figure=="thomas";
        var frames=floating?Floating:heavy?Heavy:reading?Reading:Breath;
        float period=figure=="page-inachevee"?1.12f:floating?1.8f:heavy?2.8f:reading?3.4f:figure=="mina"?2.1f:2.55f;
        return frames[(int)Mathf.Floor(Math.Max(0,seconds)/period*frames.Length)%frames.Length];
    }
    internal static float Progress(float seconds,float contact,float duration) =>
        seconds<=contact?.54f*seconds/Math.Max(.001f,contact):.54f+.46f*(seconds-contact)/Math.Max(.001f,duration-contact);
    // Boundaries are normalized to the replay contact at 0.54.
    private static int Release(float progress,ReadOnlySpan<float> cuts)
    {
        int i=0;
        while(i<cuts.Length&&progress>=cuts[i])i++;
        return 4+i;
    }
    internal static int Frame(string figure,float seconds,TacticalCombatEventDto? cue,float progress,float sinceHitMs)
    {
        if(sinceHitMs>=0&&sinceHitMs<350)
            return sinceHitMs<42?12:sinceHitMs<145?13:sinceHitMs<245?14:15;
        if(cue==null||cue.SkillKey=="talent.intro.salamandre.aura-brulante"||cue.Kind is "Interrupt" or "Pass" or "Move" or "Tick"||progress>=1)
            return Idle(figure,seconds);
        if(cue.Visual=="guard"||cue.SkillKey is "skill.basic.guard" or "action.basic.guard")return progress<.24f||progress>.8f?4:12;
        // The actors stay planted. Hold each skill's authored release pose
        // through contact while the existing VFX and scripted camera play.
        if(cue.SkillKey==PrologueEnemySkills.FlameBreath)
            return Release(progress,[.12f,.28f,.42f,.51f,.66f,.78f,.9f]);
        if(cue.SkillKey==PrologueEnemySkills.Whisper)
            return Release(progress,[.18f,.32f,.43f,.51f,.63f,.72f,.87f]);
        if(cue.SkillKey==PrologueEnemySkills.Disappear)
            return progress<.69f?Release(progress,[.15f,.34f,.50f]):Release(1-progress,[.08f,.19f]);
        if(figure=="dream-eye"&&cue.SkillKey=="skill.story.eye.regard-infini")
            return Release(progress,[.18f,.32f,.48f,.65f,.76f,.85f,.93f]);
        if(cue.Visual=="butler-bow")return progress<.24f?4:progress<.72f?5:11;
        if(progress<.28f)return progress<.14f?4:5;
        if(progress<.54f)return progress<.38f?6:progress<.47f?7:8;
        return progress<.68f?9:progress<.8f?10:progress<.94f?11:0;
    }
    // Visual telegraph reads only the existing encounter status. No gameplay mutation.
    internal static int HunterIdle(int normal,bool warned,bool exposed) => exposed?6:warned?4:normal;
    internal static Rect2 Cell(int frame)=>new((frame%4)*192,(frame/4)*144,192,144);
    internal static Rect2 Destination(string figure,Vector2 foot,float height)
    {
        float unit=height/Heights[figure];
        return new Rect2(foot-new Vector2(96,132)*unit,new Vector2(192,144)*unit);
    }
    internal static void Verify(Func<string,Texture2D> tex)
    {
        string[] expressiveMonsters=["fantome-guerres","allie-tombe","porcelaire","mue","lithophage","prologue-veilleur","prologue-particule","prologue-salamandre","guette-vase","dream-eye"];
        if(expressiveMonsters.Any(key=>!Heights.ContainsKey(key)))
            throw new Exception("Le référentiel Pixel expressif doit couvrir tous les monstres actifs.");
        foreach(var (figure,height) in Heights)
        {
            var sheet=tex("hall-pixel/"+figure+".webp");
            if(sheet.GetSize()!=new Vector2(768,576))throw new Exception("Planche combat invalide : "+figure);
            using var image=sheet.GetImage();if(image.IsCompressed())image.Decompress();image.Convert(Image.Format.Rgba8);var bytes=image.GetData();
            var drawings=new HashSet<string>();
            for(int i=0;i<16;i++)
            {
                var cell=Cell(i);var b=ExplorationCharsets.Coverage(bytes,768,(int)cell.Position.X,(int)cell.Position.Y,192,144);
                if(b.Opaque<100||b.Top<1||b.Left<1||b.Right>191||Math.Abs(b.Bottom-132)>2)
                    throw new Exception($"Pose combat tronquée ou ancre incorrecte : {figure}/{i}, {b}.");
                drawings.Add(ExplorationCharsets.CellHash(bytes,768,(int)cell.Position.X,(int)cell.Position.Y,192,144));
                if(i==0&&Math.Abs(b.Bottom-b.Top-height)>3)throw new Exception($"Hauteur combat invalide : {figure} ({b.Bottom-b.Top} ≠ {height}).");
            }
            if(drawings.Count<(expressiveMonsters.Contains(figure)?8:5))throw new Exception($"Planche combat sans poses distinctes : {figure}.");
            var dst=Destination(figure,new(200,340),height);
            if(dst.Position+new Vector2(96,132)!=new Vector2(200,340)||Cell(15).End!=sheet.GetSize())
                throw new Exception("Ancre ou découpage invalide : "+figure);
        }
        var cue=TacticalCombatEventDto.Skill(Guid.NewGuid(),"Mina","skill.basic.strike","Attaque",Guid.NewGuid(),[]);
        if(!new float[]{0,.14f,.28f,.38f,.47f,.54f,.68f,.8f,1}.Select(p=>Frame("mina",0,cue,p,float.PositiveInfinity)).SequenceEqual(new int[]{4,5,6,7,8,9,10,11,0})||
           !new float[]{0,42,145,245,350}.Select(ms=>Frame("mina",0,cue,1,ms)).SequenceEqual(new int[]{12,13,14,15,0})||
           Math.Abs(Progress(.397f,.397f,.736f)-.54f)>.0001f)
            throw new Exception("La cadence des poses historiques a changé.");
        if(HunterIdle(2,false,false)!=2||HunterIdle(2,true,false)!=4||HunterIdle(2,false,true)!=6)
            throw new Exception("Le Guette-vase doit montrer son affût et sa gorge vulnérable.");
        GD.Print("SIDE_BATTLE_MONSTERS_PIXEL_EXPRESSIF_OK : cinq atlas de créatures, poses et ancrages contrôlés.");
        GD.Print($"SIDE_BATTLE_CHARSETS_OK {Heights.Count} planches × 16 cellules, pivot 96/132, contact .54");
    }
}
