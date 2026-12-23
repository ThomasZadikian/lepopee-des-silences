using Godot;
using Leds.GameEngine.Application.Rewards.Dtos;
using Leds.GameEngine.Application.Common.Exceptions;

public partial class SideBattle
{
    private RewardOfferDto? pendingOffer;
    private (Guid Request,Guid Choice)? rewardRequest;
    private bool HasReward=>pendingOffer is {State:"Pending"};
    private void SyncReward()
    {
        pendingOffer=(session as NativeCampaignSession)?.PendingReward;
        if(!HasReward)rewardRequest=null;
    }
    // Called by the verdict's existing Continue button. No reward from a training duel.
    private bool OpenReward()
    {
        if(!HasReward)return false;
        Browse("reward");return true;
    }
    private bool RewardControls()
    {
        if(panel!="reward"||pendingOffer is not {} offer)return false;
        var choices=offer.Choices.ToArray();
        int pages=Math.Max(1,(choices.Length+2)/3);
        page=Math.Clamp(page,0,pages-1);
        var visible=choices.Skip(page*3).Take(3).ToArray();
        for(int i=0;i<visible.Length;i++)
        {
            var choice=visible[i];
            Btn("Choisir",()=>ClaimReward(choice.Id),480,405+i*100,170,
                rewardRequest is {} prior&&prior.Choice!=choice.Id?"Une sélection attend confirmation.":null);
        }
        if(pages>1)
        {
            Btn("Précédent",()=>{page--;Controls();},440,745,160,page==0?"Première page":null);
            Btn("Suivant",()=>{page++;Controls();},620,745,160,page>=pages-1?"Dernière page":null);
        }
        return true;
    }
    private async void ClaimReward(Guid choice)
    {
        if(busy||session is not NativeCampaignSession campaign||!HasReward)return;
        if(rewardRequest is {} old&&old.Choice!=choice)return;
        var request=rewardRequest??(Guid.NewGuid(),choice);
        rewardRequest=request;busy=true;
        try
        {
            await campaign.SelectRewardAsync(request.Item1,choice);
            if(!IsInsideTree())return;
            SyncReward();
            panel="";hint="";page=0;Phase("verdict",0);
        }
        catch(ConflictException e)
        {
            if(IsInsideTree()){hint=e.Message;rewardRequest=null;Controls();}
        }
        catch(Exception e)
        {
            GD.PushError(e.ToString());if(IsInsideTree()){hint="Sélection interrompue ; réessaie le même choix.";Controls();}
        }
        finally{busy=false;}
    }
    private bool DrawReward()
    {
        if(panel!="reward"||pendingOffer is not {} offer)return false;
        DrawRect(new Rect2(Vector2.Zero,Canvas),new Color(.04f,.02f,.08f,.8f));
        Box(405,182,862,620);Center("Butin du combat",252,44,gold);
        var currency=offer.PalaceShardsAwarded;
        LabelAt(currency>0?$"{currency} éclats du Palais · récompense enregistrée":"Choisis ta récompense",448,309,20,gold,770);
        int i=0;
        foreach(var choice in offer.Choices.Skip(page*3).Take(3))
        {
            var y=373+i++*100;
            Box(450,y,765,91);
            LabelAt(choice.Label,674,y+32,23,gold,520,false,true);
            var lines=NativeUi.Paginate(choice.Description).FirstOrDefault()?.Split('\n')??[];
            for(int j=0;j<Math.Min(2,lines.Length);j++)
                LabelAt(lines[j],674,y+56+j*20,15,ink,520);
        }
        if(offer.BonusLoot.Count>0)
            LabelAt(string.Join(" · ",offer.BonusLoot.Select(l=>$"{l.ItemDisplayName} ×{l.InBag+l.OnGround}")),450,704,18,ink,770);
        if(hint!="")LabelAt(hint,450,735,15,red,770);
        return true;
    }
    // Called only by the isolated campaign smoke fixture, through the actual verdict and reward buttons.
    internal async Task VerifyCampaignRewardUi()
    {
        SetProcess(false);
        for(int i=0;i<100&&duration>0;i++)Next();
        if(phase!="verdict"||!HasReward)throw new Exception("Le verdict persistant ne propose pas son butin.");
        buttons.Single(b=>b.Text.StartsWith("Continuer")).EmitSignal(Button.SignalName.Pressed);
        if(panel!="reward")throw new Exception("Le bouton Continuer a sauté la récompense.");
        buttons.Single(b=>b.Text=="Choisir").EmitSignal(Button.SignalName.Pressed);
        for(int i=0;i<120&&busy;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        if(busy||HasReward||phase!="verdict")throw new Exception("L'écran n'a pas persisté le choix.");
        int closes=0;Finished+=_=>closes++;
        buttons.Single(b=>b.Text.StartsWith("Continuer")).EmitSignal(Button.SignalName.Pressed);
        Finish();
        if(closes!=1)throw new Exception("Le verdict a été envoyé plusieurs fois.");
        GD.Print("NATIVE_CAMPAIGN_UI_OK");
    }
}
