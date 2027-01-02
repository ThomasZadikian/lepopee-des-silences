using Godot;
using Leds.GameEngine.Domain.Runs;

public partial class Camp
{
    const string AlexPencilConversation="basile-alex-pencil";

    void PresentAlexPencil(string speaker,string? portrait)
    {
        Add(speaker,"Ce crayon… Où avez-vous trouvé cela ?",portrait);
        Add(speaker,"Il appartenait à Alex, l’un des deux amis dont je vous ai parlé. Il est entré dans ce temple et a sombré dans la folie. Je reconnaîtrais ce crayon entre mille.",portrait);
        Add(speaker,"Merci de me l’avoir rapporté. Prenez ces deux herbes médicinales et cette pierre gravée rouge. Elles vous seront sans doute plus utiles qu’à moi.",portrait);
    }

    void ReceiveAlexPencilReward()
    {
        if(!NativeProfile.Inventory.ReturnAlexPencil(ExplorerNotebook.Party(NativeProfile.DisplayName,phase).Select(e=>e.Key)))return;
        NativeProfile.Inventory.AnchorDiscovery("basile.alex",ActorFoot(actors.Single(a=>a.Id=="basile")));
        Save(showNotice:false);
    }

    // Exercised through the actual Camp interaction, after returning from
    // the Temple with the hidden pencil. Cancellation neither consumes it
    // nor grants the gifts; completing the conversation commits both.
    void VerifyAlexPencilReturn()
    {
        var original=pos;
        if(QuestRegistry.Prologue(ObjectiveText,NativeProfile.Inventory,"Camp des fouilles").Single(q=>q.Id=="alex").State!=QuestState.Ready||
            !NativeProfile.Inventory.Quests.IsFollowed("alex"))
            throw new Exception("La quête du crayon doit être automatiquement suivie avant de parler à Basile.");
        // Legacy saves enrol projected quests on read. Establish the baseline
        // after migration, before opening the dialogue; the entire inventory
        // and tracking state must remain identical upon cancellation.
        var beforeApproach=NativeProfile.Inventory.Export();var objective=ObjectiveText;
        int originalPhase=phase;
        var target=sites["basile"];
        Go(Stand(target),target);
        for(int i=0;i<1200&&dialog=="";i++)_Process(.05);
        if(dialog!=AlexPencilConversation||!pages.Any(p=>p.Text.Contains("Alex",StringComparison.Ordinal)))
            throw new Exception("Le retour du crayon doit proposer le dialogue de Basile.");
        var before=NativeProfile.Inventory.Export();
        if(!CampDomainProof.EquivalentAfterWalking(beforeApproach,before))throw new Exception("Approche de Basile : récupération uniquement.");
        _Input(new InputEventKey{Keycode=Key.Escape,Pressed=true});
        if(dialog!=""||!NativePrologueInventory.Equivalent(before,NativeProfile.Inventory.Export())||
            !NativeProfile.Inventory.HasAlexPencil||NativeProfile.Inventory.AlexPencilReturned)
            throw new Exception("Annuler l'échange ne doit pas consommer le crayon ni accorder les récompenses.");

        int herbs=NativeProfile.Inventory.Count(ClearingEncounter.HerbKey);
        int stones=NativeProfile.Inventory.Count(EngravedStones.RedKey);
        int items=NativeProfile.Inventory.Items.Sum(i=>i.Quantity);
        _Input(new InputEventKey{Keycode=Key.E,Pressed=true});
        if(dialog!=AlexPencilConversation)throw new Exception($"Le retour du crayon doit rester possible après annulation : {dialog}, contact {Nearby()?.Id}, pos {pos}.");
        while(dialog!=""){pageTime=999;Advance();}
        if(!NativeProfile.Inventory.AlexPencilReturned||NativeProfile.Inventory.HasAlexPencil||
            phase!=originalPhase||ObjectiveText!=objective||
            NativeProfile.Inventory.Count(ClearingEncounter.HerbKey)!=herbs+2||
            NativeProfile.Inventory.Items.Sum(i=>i.Quantity)!=items+2||
            NativeProfile.Inventory.Count(EngravedStones.RedKey)!=stones+1||
            !NativeDiscoveries.Read(NativeProfile.Inventory).Any(e=>e.Key=="temple.alex-pencil"&&e.Resolved))
            throw new Exception("Le retour du crayon doit donner exactement deux herbes et une pierre rouge, sans changer l'objectif.");
        if(QuestRegistry.Prologue(ObjectiveText,NativeProfile.Inventory,"Camp des fouilles").Single(q=>q.Id=="alex").State!=QuestState.Complete)
            throw new Exception("Le crayon rendu doit rester dans l’historique.");
        GD.Print("QUEST_REGISTER_ALEX_OK");
        var completed=NativeProfile.Inventory.Export();
        NativeProfile.Inventory=NativePrologueInventory.Restore(completed);
        _Input(new InputEventKey{Keycode=Key.E,Pressed=true});
        if(dialog!="basile"||pages.Any(p=>p.Text.Contains("Alex",StringComparison.Ordinal)))
            throw new Exception("Le dialogue ordinaire de Basile doit revenir après remise du crayon.");
        while(dialog!=""){pageTime=999;Advance();}
        if(!NativePrologueInventory.Equivalent(completed,NativeProfile.Inventory.Export()))
            throw new Exception("La récompense du crayon ne peut être dupliquée après une reprise.");
        pos=original;Layout();
        GD.Print("CAMP_ALEX_PENCIL_OK : retour physique à Basile, annulation, don unique, reprise et objectif préservé.");
    }
}
