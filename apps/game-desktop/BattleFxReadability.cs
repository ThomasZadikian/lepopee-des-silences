using Godot;

/// <summary>Presentation only. Preserve the atlas, anchor, direction and
/// authoritative contact of every effect; make transient pigment readable at
/// the actual wide arena scale. Persistent decorations remain unobtrusive.</summary>
internal static class BattleFxReadability
{
    internal static bool Transient(string phase)=>phase is "impact" or "release" or "travel" or "cast" or "ground";
    // A Porcelaire, Mue or other small target is not a miniature spell.
    // Use a bounded fraction of the projected caster as a readability floor.
    // Larger figures keep their normal local scale; stage-wide effects and
    // persistent holds retain their authored geometry. No stage-specific rule.
    internal static float EffectHeight(float targetHeight,float sourceHeight,string phase,string anchor)
    {
        if(!Transient(phase)||anchor is "stage" or "source" or "shoulder")return targetHeight;
        return Math.Max(targetHeight,Math.Min(120f,sourceHeight*.82f));
    }

    internal static float Width(float authoredWidth,string phase,string anchor)
    {
        if(!Transient(phase)||anchor=="stage")return authoredWidth;
        // A short hit on a small distant target was sometimes a stain of
        // only a few dozen pixels. Enlarge the active cell without making
        // giant bosses' effects disproportionately huge.
        var (factor,floor,extra)=phase switch
        {
            "impact" or "release"=>(1.28f,132f,60f),
            "travel"=>(1.22f,100f,48f),
            "cast"=>(1.18f,96f,42f),
            _=>(1.12f,100f,30f)
        };
        return Math.Max(authoredWidth,Math.Min(Math.Max(floor,authoredWidth*factor),authoredWidth+extra));
    }

    // Only the post-contact drawing is prolonged. Arrival and contact frame
    // are not moved; no freezing of the game simulation or repeated impact.
    const float ContactHold=.12f, TailStretch=1.30f;
    internal static bool ExtendImpact(string phase,int? contactFrame)=>phase=="impact"&&contactFrame.HasValue;
    internal static float LocalTime(float local,float fps,string phase,int? contactFrame)
    {
        if(!ExtendImpact(phase,contactFrame))return local;
        float contact=contactFrame!.Value/fps;
        if(local<=contact)return local;
        return contact+Math.Max(0,local-contact-ContactHold)/TailStretch;
    }
    internal static float Duration(float duration,float fps,string phase,int? contactFrame)
    {
        if(!ExtendImpact(phase,contactFrame))return duration;
        float contact=contactFrame!.Value/fps;
        return contact+ContactHold+Math.Max(0,duration-contact)*TailStretch;
    }

    // Accessibility mode shows one recognisable key pose, not rapidly
    // advancing atlas cells. Hold it after contact without changing gameplay.
    internal const float StillImpactDuration=.42f;
    internal static float StillImpactAlpha(float age)=>age<0||age>=StillImpactDuration?0:
        1-Mathf.SmoothStep(StillImpactDuration-.13f,StillImpactDuration,age);

    internal static float ContactLight(float age,bool reduced)=>age<0?0:
        (reduced?.16f:.34f)*(1-Mathf.SmoothStep(.10f,.46f,age));

    internal static void Verify()
    {
        if(EffectHeight(65,145,"impact","target")<115||
           EffectHeight(160,145,"impact","target")!=160||
           EffectHeight(65,145,"hold","target")!=65||
           EffectHeight(65,145,"impact","stage")!=65||
           EffectHeight(60,300,"impact","target")>120)
            throw new Exception("Échelle commune des effets : petite cible, grand boss et poses persistantes.");
        if(Width(60,"impact","target")<115||Width(97,"impact","target")<132||
           Width(450,"impact","target")>510||Width(95,"hold","target")!=95||
           Width(300,"impact","stage")!=300)
            throw new Exception("Lisibilité : taille des effets incompatibles avec les silhouettes.");
        const float fps=30;const int key=2;
        float c=key/fps,end=10/fps;
        if(Math.Abs(LocalTime(c,fps,"impact",key)-c)>.0001f||
           Math.Abs(LocalTime(c+.10f,fps,"impact",key)-c)>.0001f||
           LocalTime(c+.22f,fps,"impact",key)<=c||
           Duration(end,fps,"impact",key)<end+.17f||
           LocalTime(.22f,fps,"travel",key)!=.22f||Duration(end,fps,"ground",key)!=end)
            throw new Exception("Lisibilité : une pose de contact doit rester visible sans déplacer le contact.");
        if(StillImpactAlpha(-.01f)!=0||StillImpactAlpha(.20f)<.99f||
           StillImpactAlpha(StillImpactDuration)!=0||ContactLight(-.01f,false)!=0||
           ContactLight(.1f,false)<=ContactLight(.1f,true)||ContactLight(.46f,false)!=0)
            throw new Exception("Lisibilité : fondu des impacts ou mouvement réduit.");
        GD.Print("TEMPLE_EFFECT_SCALE_OK : plancher de lisibilité commun aux petites cibles, effets persistants et grands sprites inchangés.");
        GD.Print("BATTLE_EFFECT_READABILITY_OK : échelle bornée, pose de contact prolongée, trajet et contact intacts, mouvement réduit.");
    }
}
