using Godot;
using static NativePrologueInventory;

// A quest definition is read-only authored content. The projection receives
// facts from the actual game state, not independent counters or saved flags.
internal sealed record QuestDefinition(string Id,string Title,QuestKind Kind,string Context,
    CampaignReward? Reward=null,string? Place=null,bool Trackable=true)
{
    internal QuestEntry Project(QuestState state,string objective,string[] completed,string? Condition=null,
        string? RewardText=null,bool ShowReward=true,Vector2? Destination=null,string? PlaceOverride=null,string? EntryId=null)
        =>new(EntryId??Id,Title,Kind,state,Context,objective,completed,Condition,
            ShowReward?(RewardText??Reward?.Description):null,Destination,PlaceOverride??Place,Id);
}

internal static class CampaignQuestCatalog
{
    internal static readonly string[] TeamObjectives=["Retrouvez Basile au camp des fouilles.","Faites connaissance avec Hizumi.","Retrouvez Mina et Satyr.","Retournez voir Basile avec votre équipe."];
    internal const string Hizumi="find-hizumi";
    static QuestDefinition Main(CampaignReward reward,string context)=>new(reward.Id,reward.Title,QuestKind.Main,context,reward,Trackable:false);
    static QuestDefinition Side(CampaignReward reward,QuestKind kind,string context,string? place=null)
        =>new(reward.Id,reward.Title,kind,context,reward,place);
    static readonly QuestDefinition[] definitions=
    [
        Main(CampaignRewards.Team,"Basile m’attend au camp des fouilles. Il a réuni une équipe d’experts pour explorer un temple particulièrement ancien. Avant de nous aventurer dans les ruines, je dois retrouver mes compagnons et prendre connaissance de ses consignes."),
        Main(CampaignRewards.ExpeditionChapter,"Basile a confié à notre groupe l’exploration d’un temple dont les premières fouilles ont laissé de nombreuses questions."),
        Main(CampaignRewards.DepthsChapter,"Les souterrains recèlent des vestiges et des phénomènes que personne ne sait expliquer. Nous devons poursuivre notre exploration."),
        new(Hizumi,"Chercher Hizumi",QuestKind.Main,"L’œil a emporté Hizumi. Il nous faut comprendre ce monde et retrouver sa trace.",Trackable:false),
        Side(CampaignRewards.Secrets,QuestKind.Secondary,"Deux des compagnons de Basile ont perdu la raison en explorant les profondeurs du temple. Nous devons poursuivre leur expédition et découvrir ce qui s’y est produit."),
        Side(CampaignRewards.Arts,QuestKind.Secondary,"Les compagnons viennent de présenter leurs Arts. Il est temps de les mettre en pratique dans cette salle.","Chambre des lentilles voilées"),
        Side(CampaignRewards.Temple,QuestKind.Secondary,"Explorer le temple entièrement en découvrant toutes les pièces."),
        new("temple-priestess","La prière de la prêtresse",QuestKind.Tertiary,"Une inscription ancienne semble inviter les voyageurs à accomplir un geste devant la statue.",Place:"Vestibule du temple"),
        Side(CampaignRewards.Library,QuestKind.Tertiary,"Des livres anciens témoignent d’un monde aujourd’hui oublié.","Bibliothèque du temple"),
        Side(CampaignRewards.Relic,QuestKind.Tertiary,"Les livres évoquent un trésor de l’empereur conservé au sous-sol.","Chambre retirée"),
        new("alex",CampaignRewards.Alex.Title,QuestKind.Tertiary,"Un vieux crayon a été retrouvé parmi le matériel de fouilles. Basile pourra sans doute nous dire à qui il appartenait.",CampaignRewards.Alex,"Camp des fouilles"),
        new("temple-runes","Les quatre runes",QuestKind.Mystery,"Quatre signes anciens ont été gravés sur la paroi de la grotte.",Place:"Grotte de la Salamandre"),
        new("temple-salamander","La salamandre géante",QuestKind.Secondary,"Une entité s’est emparée de la petite salamandre. La grotte s’est embrasée de lumière rouge.",Place:"Grotte de la Salamandre"),
        new("calf","Le sentier des petits",QuestKind.Secondary,"De petites empreintes longent les grandes. Les anciennes lanternes portent aussi un dessin étrange."),
        new("shore","Le rivage absent",QuestKind.Secondary,"Des marques de hauteur et des gravures semblent dessiner l’ancien bord de la mer."),
        new("survey","La ligne qui marchait",QuestKind.Secondary,"Les silhouettes relevées par les arpenteurs ne coïncident pas toujours. Satyr veut comprendre ce qui s’est déplacé."),
        new("grove","Les arbres qui respirent",QuestKind.Mystery,"Les membranes du Bosquet réagissent les unes aux autres. Leurs mouvements suivent peut-être un ordre."),
        new("bell","La cloche d’en dessous",QuestKind.Mystery,"La cloche des Pilotis a sonné sans personne près du battant. Des rides dans l’eau trahissent peut-être l’origine du bruit."),
        new("station","Le poste sans sommet",QuestKind.Secondary,"Un ancien poste d’observation est hors service. Les plaques et les relevés de vent aideront à le remettre en état."),
        new("sea","La mer au-dessus des arbres",QuestKind.Expedition,"Des fossiles et des relevés d’eau suggèrent qu’une mer occupait autrefois cette région."),
        new("galleries","La ville vue d’en haut",QuestKind.Expedition,"Les traces de l’ancienne ville ne sont visibles que depuis certains passages de la forêt."),
        new("convoy","Le convoi des salamandres",QuestKind.Expedition,"De petites lueurs suivent un chemin invisible aux autres heures. En suivant leurs traces, nous pourrions comprendre où elles vont."),
        new("pump","La pompe des Vannes",QuestKind.Secondary,"Des marques sur la règle de la pompe pourraient indiquer comment les gardiens utilisaient le flotteur."),
        new("studies","Les croquis des gardiens",QuestKind.Secondary,"Un dessin de feuille et une empreinte sur la craie se ressemblent. Comparons-les."),
        new("hunter","Le Guette-vase",QuestKind.Hunt,"Une créature guette les voyageurs dans le marais."),
    ];
    static readonly IReadOnlyDictionary<string,QuestDefinition> byId=definitions.ToDictionary(d=>d.Id,StringComparer.Ordinal);
    internal static IReadOnlyList<QuestDefinition> All{get;}=Array.AsReadOnly(definitions);
    // 'temple-rock' is a legacy tracked ID: it was folded into the Arts quest.
    // The main display ID remains the same across all chapter definitions.
    internal static string[] TrackableIds=>[QuestTracking.Main,..definitions.Where(d=>d.Trackable).Select(d=>d.Id),"temple-rock"];
    internal static QuestDefinition Require(string id)=>byId.TryGetValue(id,out var definition)?definition:
        throw new InvalidDataException("Quête inconnue : "+id);
    internal static QuestState State(bool done,bool missed=false,bool waiting=false,bool ready=false)
        =>done?QuestState.Complete:missed?QuestState.Missed:waiting?QuestState.Waiting:ready?QuestState.Ready:QuestState.InProgress;
}
