using Godot;

// Shared element labels and colors, independent of any inspection window.
internal static class BattleDossierPanel
{
    internal static string Register(string r)=>r.ToLowerInvariant() switch
    {"neutral"=>"Neutre","fire"=>"Feu","water"=>"Eau","ice"=>"Glace","lightning"=>"Foudre","earth"=>"Terre",
        "wind"=>"Vent","light"=>"Lumière","darkness"=>"Ténèbres",_=>"Neutre"};
    internal static string ElementLabel(string r)=>(r.ToLowerInvariant() switch
    {"fire"=>"▲","water"=>"◉","ice"=>"❄","lightning"=>"ϟ","earth"=>"◆","wind"=>"≈","light"=>"✦","darkness"=>"●",_=>"·"})+" "+Register(r);
    internal static Color RegisterColor(string r)=>new(r.ToLowerInvariant() switch
    {"fire"=>"ffad85","water"=>"77bdff","ice"=>"b0edff","lightning"=>"f6cf79","earth"=>"d2aa78",
        "wind"=>"a4e7b5","light"=>"fff0b8","darkness"=>"c8a9f3",_=>"d4d2e8"});


}
