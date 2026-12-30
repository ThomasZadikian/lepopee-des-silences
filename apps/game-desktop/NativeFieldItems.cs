using Leds.GameEngine.Domain.Runs;

// The scene owns the current roster. The checkpoint may also contain heroes
// who haven't joined yet, or who have temporarily left the expedition.
internal sealed partial class NativePrologueInventory
{
    internal readonly record struct Recovery(int Vitality,int Mana)
    {
        internal bool Useful=>Vitality>0||Mana>0;
        internal string Summary=>!Useful?"Sans effet":Vitality<=0?$"+{Mana} PM":Mana<=0?$"+{Vitality} PV":$"+{Vitality} PV   +{Mana} PM";
    }

    internal static bool IsRemedy(string key)=>key is ClearingEncounter.HerbKey or ExpeditionFinds.ManaHerbKey
        or HotelFinds.AppleKey or EngravedStones.GreenKey;

    internal Recovery PreviewRecovery(RunItem item,string hero)
    {
        if(item.Quantity<=0||!item.IsUsableOutsideCombat||!IsRemedy(item.DefinitionKey)||
           item.IsGroupHeal&&!ArtsIntroduced||hero!="porteur"&&!item.IsGroupHeal&&!item.CanTargetCompanionOutsideCombat||
           Resource(hero) is not {IsDefeated:false} target)return default;
        bool mana=item.DefinitionKey==ExpeditionFinds.ManaHerbKey;
        return new(Math.Min(target.MaxVitality-target.CurrentVitality,mana?0:item.EffectAmount),
            Math.Min(target.MaxMana-target.Mana,mana?item.EffectAmount:HotelFinds.FlatMana(item)));
    }

    internal Recovery ApplyRemedy(string key,string target,IReadOnlyCollection<string> party)
    {
        var item=Items.FirstOrDefault(x=>x.DefinitionKey==key);
        if(item==null||!party.Contains(target))return default;
        int hp=0,mp=0;
        foreach(var hero in party.Distinct())
        {
            if(hero!=target&&!item.IsGroupHeal)continue;
            var gain=PreviewRecovery(item,hero);
            if(!gain.Useful)continue;
            var recipient=Resource(hero)!;
            if(gain.Vitality>0)recipient.Heal(gain.Vitality);
            if(gain.Mana>0)recipient.GainMana(gain.Mana);
            hp+=gain.Vitality;mp+=gain.Mana;
        }
        if(hp+mp>0)item.ConsumeOne();
        return new(hp,mp);
    }

    bool CanRestore(string key,string target)=>Items.Any(i=>i.DefinitionKey==key&&PreviewRecovery(i,target).Useful);
    internal bool CanUseApple(string key)=>CanRestore(HotelFinds.AppleKey,key);
    internal (int Vitality,int Mana) UseApple(string key)
    {
        var gain=ApplyRemedy(HotelFinds.AppleKey,key,[key]);
        return (gain.Vitality,gain.Mana);
    }
    internal bool CanUseHerb=>CanRestore(ClearingEncounter.HerbKey,"porteur");
    internal int UseHerb()=>ApplyRemedy(ClearingEncounter.HerbKey,"porteur",["porteur"]).Vitality;
    internal bool CanUseManaHerb(string key)=>CanRestore(ExpeditionFinds.ManaHerbKey,key);
    internal int UseManaHerb(string key)=>ApplyRemedy(ExpeditionFinds.ManaHerbKey,key,[key]).Mana;
}
