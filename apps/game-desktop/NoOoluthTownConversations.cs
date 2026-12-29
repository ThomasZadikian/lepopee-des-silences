using Godot;
using static NoOoluthHotelConversations;

internal static class NoOoluthTownConversations
{
    internal sealed record Citizen(string Key,string Name,Vector2 Anchor,Line[] Lines,bool Merchant=false,bool AmbientChatter=true,bool NotesPatrol=false);
    static Line R(string text)=>new(Speaker.Resident,text);
    static Line P(string text)=>new(Speaker.Porteur,text);
    static Line M(string text)=>new(Speaker.Mina,text);
    static Line S(string text)=>new(Speaker.Satyr,text);
    internal static Line[] HotelMorning(int id)=>id switch
    {
        0=>[R("Bonjour ! J’espère que vous avez bien dormi. Les autres sont déjà sortis. Vous trouverez Moteno au laboratoire."),R(NoOoluthLabLocation.Direction)],
        6=>[R("Je vais remettre les chambres en ordre. Prenez soin de vous lorsque vous quitterez l’hôtel.")],
        _=>throw new ArgumentOutOfRangeException(nameof(id))
    };
    internal static readonly Citizen[] All=[
        new("arthur","Arthur",new(7900,8222),[R("Non. Je ne souhaite pas discuter avec vous.")]),
        new("selane","Sélane",new(10490,8200),[R("J’ai profité du répit pour sortir quelques réserves. Ce serait dommage de les perdre.")]),
        new("chef","Chef de la ville",new(9200,7525),[R("Nous avons encore beaucoup à faire. Moteno pourra vous expliquer ce qu’il sait des astres.")]),
        new("iridia","Iridia",new(8550,8430),[R("Après les intempéries, la cité reprend son souffle. Il ne faut jamais perdre ces instants précieux.")]),
        new("illia","Illia",new(9560,8510),[R("Ah, Mina ! Je suis heureuse de te revoir. Comment va Ourson ?"),M("Très bien ! Il est avec moi, comme toujours.")]),
        new("moteno","Moteno",new(8660,9675),[R("Vous êtes réveillés ! Nous nous retrouverons au laboratoire. J’aimerais vous montrer comment nous établissons les prévisions."),R(NoOoluthLabLocation.Direction)]),
        new("aveline","Aveline",new(8170,8330),[
            R("Vous avez aperçu No’Ooluth ? Il ne semble même pas avoir besoin de se nourrir."),
            P("Comment une créature d’une telle taille peut-elle survivre ainsi ?"),
            R("Nos légendes parlent d’un poisson-rêve, un être immense qui dort et que seuls huit instruments peuvent réveiller."),
            M("Huit instruments ? C’est étrange…"),
            R("Ce n’est qu’une légende. La créature qui parcourt notre ciel lui ressemble beaucoup, mais elle, ne dort pas.")]),
        new("corven","Corven",new(9280,8060),[
            R("On m’a dit que vous manipuliez l’énergie avec des sceaux. Comment est-ce possible ?"),
            S("Dans mon monde, j’ai formulé la théorie de l’Éther. Je pense qu’une substance magique, présente dans l’air, permet de concentrer l’énergie et de la canaliser à travers les Arts."),
            R("Vous êtes donc l’auteur de cette théorie ? Intéressant. Mais… pourquoi faudrait-il une substance dans l’air ?"),
            S("Parce que c’est le seul moyen d’expliquer la propagation de cette énergie."),
            R("Ah, ah… Les ondes n’ont pas besoin d’une substance magique pour se propager. Certaines peuvent même voyager dans le vide."),
            S("Des… ondes ? Je ne sais pas exactement ce que vous entendez par là. Je vais le noter."),R("Je ne cherche pas à vous offenser. Je serais curieux de comparer nos observations."),
            S("Évidemment. Ce n’est qu’une théorie, après tout…")]),
        new("mael","Maël",new(8730,9850),[
            R("Vous dites être explorateur ? Vous avez déjà visité une forêt comme la nôtre ?"),
            P("Une jungle immense, tout au sud de ma région natale. Nous y avions découvert un ancien temple."),
            P("J’y ai failli être dévoré par des serpents. Je ne tenais presque plus debout."),
            R("Comment avez-vous réussi à en sortir ?"),
            P("Ma lanterne. J’ai brûlé les serpents un à un, jusqu’à retrouver assez de forces pour courir hors du temple."),
            R("Et ensuite ?"),
            P("J’ai prévenu le Conseil et fait condamner l’endroit. On l’appelle aujourd’hui le Temple des serpents.")]),
        new("nerine","Nérine",new(9830,9990),[
            R("Est-ce que votre monde ressemble au nôtre, petite ?"),
            M("Pas vraiment. Mais je rêve souvent d’endroits impossibles. La dernière fois, avant cette nuit, j’étais dans une bibliothèque infinie."),
            R("Infinie ?"),
            M("Elle contenait toutes les connaissances de l’univers, du passé, du présent et du futur. J’y ai passé plusieurs jours… Pourtant, les gens qui y vivaient savaient si peu de choses."),
            R("Perdus au milieu de toutes ces connaissances, ils ne savaient probablement pas vers quoi s’orienter. Sans direction, on n’approfondit jamais vraiment rien."),
            M("C’est exactement ce que m’a dit un clerc ! Lui avait choisi de ne s’intéresser qu’aux religions. Et à une seule en particulier : le lituisme."),
            R("Il avait peut-être trouvé la meilleure manière de lire une bibliothèque sans fin : choisir un sujet et le comprendre.")]),
        new("vera","Véra",NoOoluthTownShops.For("vera")!.Foot,[R("Bonjour, je suis Véra. J’ai des fruits et des herbes pour la route. Prenez de quoi tenir entre deux abris.")],true),
        new("jorvan","Jorvan",NoOoluthTownShops.For("jorvan")!.Foot,[R("Je suis Jorvan. Lanternes, livres de terrain, sceptres et petits anneaux : choisissez ce qui conviendra à votre groupe.")],true),
        new("amani","Amani",NoOoluthTownShops.For("amani")!.Foot,[R("Bienvenue à mon atelier. Ici, une cape solide et de bonnes bottes valent parfois davantage que le courage.")],true),
        new("odran","Odran",NoOoluthTownShops.For("odran")!.Foot,[R("Je suis Odran. Regardez mes bagues et mes bijoux : ils ne vous offriront pas tous les mêmes avantages.")],true),
        new("unknown-traveler","Inconnue",new(9050,8520),[
            R("C’est donc vous qui venez d’un autre pays. Je serai curieuse de voir d’autres contrées. Parfois, je m’amuse à en écrire certaines, donner la vie est une sensation particulière, même sur du papier")
        ],AmbientChatter:false,NotesPatrol:true)
    ];
    internal static Line[] Guard(Citizen local,NoOoluthCityGates.Gate gate)=>local.Key switch
    {
        "arthur"=>[R("Non. Vous ne sortirez pas par ici. Rendez-vous d’abord au laboratoire, sans quoi vous ne survivrez pas dehors.")],
        "selane"=>[R("Attendez ! Ne partez pas comme cela. Allez au laboratoire de Moteno avant de sortir ; sans ses prévisions, vous ne sauriez pas survivre dans la forêt.")],
        _=>[R("Je comprends que vous souhaitiez repartir, mais vous devez vous rendre au laboratoire. Sans comprendre le ciel, vous ne pourrez pas survivre dehors.")]
    };
}
