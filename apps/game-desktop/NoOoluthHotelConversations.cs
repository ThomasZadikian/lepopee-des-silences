// Narrative content deliberately separated from placement and rendering.
// IDs correspond to the existing resident atlas slots; save keys never rely
// on a translated name or a line of dialogue.
internal static class NoOoluthHotelConversations
{
    internal enum Speaker { Resident, Porteur, Mina, Satyr, Action }
    internal enum Gesture { None, ShowOurson, Nod }
    internal sealed record Line(Speaker Who,string Text,Gesture Motion=Gesture.None);
    internal sealed record Conversation(string Id,string Name,Line[] Lines,int RepeatAt=0);
    static Line R(string text)=>new(Speaker.Resident,text);
    static Line P(string text)=>new(Speaker.Porteur,text);
    static Line M(string text)=>new(Speaker.Mina,text);
    static Line S(string text)=>new(Speaker.Satyr,text);
    static Line A(string text,Gesture animation)=>new(Speaker.Action,text,animation);
    static readonly Conversation[] Roster=[
        new("althea","Althéa",[
            R("Il se fait tard. Je m’appelle Althéa, je tiens cet hôtel. Vous pouvez prendre une chambre à l’étage, le village prendra les frais à sa charge pour cette nuit. Nous aurons tout le loisir de discuter demain."),
            P("Merci de votre hospitalité. Avec ce qui vient de nous arriver, nous ne savions même pas où passer la nuit."),
            R("Il y a encore de la soupe près du feu. Vous n’êtes pas obligés de parler ce soir."),
            M("Vous nous garderez une place pour notre amie quand nous l’aurons retrouvée ?"),
            R("Bien sûr, petite. Vous serez les bienvenus.")]),
        new("selane","Sélane",[
            R("Je m’appelle Sélane. Vous n’avez pas dû manger grand-chose depuis votre arrivée. La forêt n’est pas généreuse avec ceux qui ne la connaissent pas."),
            P("C’est pourtant ma quinzième expédition. Lors d’aucune des précédentes, je n’ai dû me demander si le ciel allait changer d’une heure à l’autre."),
            R("Ici, on prépare les réserves dès que les astres nous laissent un peu de répit. Les fruits séchés et les racines se conservent mieux que les feuilles."),
            P("Dans mon monde, j’ai l’habitude d’emporter quelques vivres pour quelques journées. Ici, je crois qu’il va falloir revoir mes habitudes."),
            R("Alors revenez me voir avant de repartir. Je vous expliquerai ce que nous mangeons par ici.")]),
        new("iridia","Iridia",[
            R("Bonjour, étranger. Je m’appelle Iridia. Vous venez vraiment d’en dehors de la montagne ?"),
            P("Oui, en effet. Vous n’êtes jamais sortie ?"),
            R("Non, malheureusement… Ce ne sont pas les cavernes qui manquent, mais elles mènent toutes à des culs-de-sac, quand elles ne sont pas habitées par des créatures immondes."),
            M("En parlant de créatures immondes, c’est quoi ce monstre qui vole dans le ciel ?"),
            R("On le nomme No’Ooluth. C’est d’après lui que la jungle se nomme. D’après nos légendes, c’est le gardien de ce lieu."),
            S("Vous ne savez pas d’où il vient ?"),
            R("Pas du tout, les légendes ne parlent pas de son origine."),
            P("Et vous ne savez rien sur un œil volant ?"),
            R("Non plus ; ça ne me dit rien, désolée."),
            P("Ne le soyez pas, merci de cette conversation.")]),
        new("arthur","Arthur",[
            P("Bonjour ! Je m’appelle [[PLAYER]], et vous ?"),
            R("Arthur."),
            P("Enchanté Arthur, est-ce que je peux…"),
            R("Non. Je ne souhaite pas discuter avec vous.")],3),
        new("illia","Illia",[
            M("J’adore votre robe !"),
            R("Merci ! Je m’appelle Illia, et vous ?"),
            M("Mina ! Et lui, c’est Ourson."),
            A("Mina tend sa peluche à Illia.",Gesture.ShowOurson),
            R("Il est très mignon. J’espère qu’Ourson et toi vous plairez ici !"),
            M("Oh, mais nous ne restons pas. Nous comptons bien retrouver notre amie et partir d’ici."),
            R("Oh, comme j’aimerais vous dire que c’est possible, mais malheureusement No’Ooluth ne vous laissera pas faire. Les derniers à avoir essayé de s’enfuir ont été retrouvés morts."),
            M("Ah… Bon, d’accord."),
            S("N’effrayez pas ma petite sœur ainsi, mademoiselle. Nous arriverons à sortir, Mina, je te le promets !"),
            A("Mina acquiesce.",Gesture.Nod)]),
        new("moteno","Moteno",[
            R("Bonjour, je m’appelle Moteno."),
            P("Je suis [[PLAYER]] ; voici Satyr et Mina. Que faites-vous dans la ville ?"),
            R("Je suis astrologue. Je fais partie de l’équipe qui a réussi à ajouter une journée à nos prédictions."),
            S("Comment faites-vous pour réussir à prévenir les intempéries ? Je pensais ce problème insoluble."),
            R("Pour faire simple, nous avons observé les mouvements et la manière dont les soleils se déplacent. Nous avons remarqué qu’en fonction du placement de chacun, cela allait provoquer telle ou telle catastrophe. Nous avons un taux de précision de 89 %, ce qui est plutôt intéressant. Mais des fois, comme là, nous nous faisons avoir et le cycle entier est à repenser."),
            S("Je vois… Vous n’avez pas réellement réussi à prévoir les mouvements. Vous avez principalement réussi à comprendre les mouvements et leurs influences sur votre monde. C’est réellement impressionnant."),
            R("Je vous remercie ! Et attendez de voir mon laboratoire et la machine de conversion météorologique ! Notre plus grande fierté."),
            S("Je suis curieux de voir cela et de comprendre."),
            S("Mais vous ne maîtrisez pas les Arts ?"),
            R("Les… quoi ?"),
            S("Les Arts. Nous concentrons les énergies dans l’air grâce à ces runes afin de pouvoir leur donner une forme en fonction des affinités de chacun."),
            R("Non, absolument pas. Cela nous aurait aidés pour le système à trois corps ?"),
            S("Je ne pense pas…"),
            R("Alors ce n’était pas notre priorité.")],8),
        new("liora","Liora",[
            R("Je m’appelle Liora. La chambre à trois lits est prête. Vous pouvez vous y installer."),
            R("Vous deux, vous vous ressemblez beaucoup. Vous êtes de la même famille ?"),
            M("Oui ! Satyr, c’est mon grand frère. On ne se quitte jamais."),
            S("Elle supporte assez mal que je parte quelque part sans elle."),
            M("Parce que tu oublies de lever les yeux de tes livres !"),
            R("Gardez cette habitude de veiller l’un sur l’autre. C’est précieux, ici."),
            S("Je n’ai pas l’intention de la perdre.")]),
        new("chef","Chef de la ville",[
            M("Mais… il y avait du soleil il y a à peine quelques instants !"),
            P("Pourquoi tout le monde s’est-il précipité à l’intérieur ?"),
            R("Parce qu’ici, le ciel peut changer plus vite que vous ne pouvez trouver un abri. Nos trois soleils sont constamment en mouvement. Leur attraction mutuelle engendre des trajectoires dont les variations déterminent notre climat."),
            S("Le problème à trois corps… J’en connaissais la théorie, mais jamais je n’aurais imaginé en observer les conséquences sur un monde habité."),
            R("Vous venez de traverser une période d’accalmie. Il existe aussi des périodes de chaleur extrême, de gel, de pluies torrentielles, d’orage et d’obscurité. La forêt se transforme avec elles. Des chemins disparaissent tandis que d’autres deviennent praticables."),
            M("Et comment faites-vous pour vivre dans un endroit pareil ?"),
            R("Nous avons consacré des générations à étudier les astres. Nous savons désormais estimer leurs mouvements pour les sept prochains jours. Au-delà, nos calculs deviennent trop incertains. Certaines de nos machines nous permettent aussi d’atténuer localement les effets du climat. Mais elles ne commandent pas aux soleils."),
            P("Mais notre amie qui a été enlevée, que va-t-il lui arriver si elle reste dehors ?"),
            R("J’ai peu d’espoir pour elle, malheureusement. À moins qu’elle n’ait trouvé un abri, il y en a quelques-uns dans la jungle."),
            M("Elle n’est pas sortie de son plein gré… Cette chose l’a emportée. Elle ne pouvait rien faire."),
            R("Décrivez-moi cette chose."),
            P("Un œil immense, suspendu dans les airs. Nous l’avions déjà aperçu dans le temple. Il semblait nous observer, mais cette fois-ci, il s’en est pris directement à Hizumi."),
            R("Je crains de ne pas savoir ce que vous avez rencontré."),
            S("Vous vivez pourtant ici depuis des générations. Avez-vous connaissance d’autres lieux habités au-delà de cette forêt ?"),
            R("Je ne saurais vous répondre avec certitude. Il y a une différence entre ce que nous avons pu cartographier et ce qui existe réellement au-delà."),
            M("Ne pense même pas à sortir maintenant."),
            S("Elle a raison. Si nous partons sans connaître les refuges ni les prochains changements de climat, nous risquons de disparaître à notre tour."),
            R("Restez ici jusqu’à la fin de l’orage. Lorsque le temps se sera calmé, je vous présenterai Moteno, l’un de nos astrologues. Il vous montrera comment nous établissons nos prévisions. Vous aurez au moins une chance de savoir quand et où chercher."),
            P("Très bien. Mais dès que nous pourrons repartir, nous irons la chercher.")])];
    internal static Conversation Get(int id)=>Roster[id];
    internal static Line[] Start(int id,bool seen)=>id==7&&seen?[R("Restez à l’abri. Nous reprendrons notre conversation lorsque le temps nous le permettra.")]:Get(id).Lines[(seen?Get(id).RepeatAt:0)..];
    internal static string EventKey(int id)=>"hotel-dialogue-"+Get(id).Id;
    internal static string Name(int id,Speaker speaker)=>speaker switch {Speaker.Porteur=>NativeProfile.DisplayName,Speaker.Mina=>"Mina",Speaker.Satyr=>"Satyr",Speaker.Action=>"",_=>Get(id).Name};
    internal static string? Portrait(Speaker speaker)=>speaker switch {Speaker.Porteur=>"porteur",Speaker.Mina=>"mina",Speaker.Satyr=>"thomas",_=>null};
    internal static void Verify()
    {
        if(Roster.Length!=8||Roster.Select(c=>c.Id).Distinct().Count()!=8)throw new Exception("Huit dialogues distincts.");
        if(Start(3,false).Length!=4||Start(3,true).Length!=1||Start(3,true)[0].Text!="Non. Je ne souhaite pas discuter avec vous.")throw new Exception("Rejeu Arthur incorrect.");
        if(Start(5,false).Length!=14||Start(5,true)[0].Who!=Speaker.Satyr||Start(5,true)[0].Text!="Mais vous ne maîtrisez pas les Arts ?"||!Start(5,false).Any(l=>l.Text.Contains("89 %")))throw new Exception("Rejeu Moteno incorrect.");
        foreach(int id in new[]{0,1,2,4,6})if(!Start(id,false).SequenceEqual(Start(id,true)))throw new Exception("Rejeu complet obligatoire.");
        if(!Start(4,false).Any(l=>l.Motion==Gesture.ShowOurson)||Start(4,false)[^1].Motion!=Gesture.Nod)throw new Exception("Mise en scène Mina incomplète.");
        Godot.GD.Print("NOOOLUTH_HOTEL_DIALOGUES_OK : dialogues, reprise Arthur/Moteno, gestes et personnages.");
    }
}
