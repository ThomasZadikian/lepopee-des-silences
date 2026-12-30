using Godot;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Application.Combats.Dtos;
using Order=SideBattleSession.Order;

// The panel projects authoritative battle rows, never merges inventory instances.
public partial class SideBattle
{
    private sealed record ItemGroup(CombatUsableItemDto[] Instances)
    {
        internal CombatUsableItemDto First=>Instances[0];
        internal int Quantity=>Instances.Sum(i=>i.Quantity);
        internal string? Reason=>First.UnavailableReason??(First.LegalTargetIds?.Count>0?null:"Aucune cible");
    }
    private static ItemGroup[] GroupBattleItems(IEnumerable<CombatUsableItemDto> items)
    {
        var groups=new List<List<CombatUsableItemDto>>();
        static bool Compatible(CombatUsableItemDto a,CombatUsableItemDto b)=>
            a.EffectType!="EquipmentAbility"&&a.DefinitionKey==b.DefinitionKey&&a.DisplayName==b.DisplayName&&
            a.EffectType==b.EffectType&&a.EffectAmount==b.EffectAmount&&a.TargetingType==b.TargetingType&&
            a.TacticalAreaShape==b.TacticalAreaShape&&a.UnavailableReason==b.UnavailableReason&&
            (a.LegalTargetIds??[]).OrderBy(x=>x).SequenceEqual((b.LegalTargetIds??[]).OrderBy(x=>x))&&
            (a.TargetPreviews??[]).OrderBy(x=>x.TargetId).SequenceEqual((b.TargetPreviews??[]).OrderBy(x=>x.TargetId));
        foreach(var item in items.Where(i=>i.Quantity>0))
        {
            var match=groups.FirstOrDefault(g=>Compatible(g[0],item));
            if(match==null)groups.Add([item]);else match.Add(item);
        }
        return groups.Select(g=>new ItemGroup(g.ToArray())).ToArray();
    }
    private ItemGroup[] battleItemGroups=[];
    private readonly Dictionary<Button,int> battleItemRows=[];
    private int itemCursor;
    private const int ItemsPerPage=4;
    private static readonly Rect2 ItemDock=new(24,153,372,474);
    private void ResetItemPanel()
    {
        battleItemRows.Clear();
        if(panel!="items"){battleItemGroups=[];itemCursor=0;}
    }
    private void BattleItemControls(Guid actor)
    {
        heading="Sac de combat";
        dock=ItemDock;
        battleItemGroups=spatial==null?GroupBattleItems(view.UsableBattleItems):[];
        itemCursor=Math.Clamp(itemCursor,0,Math.Max(0,battleItemGroups.Length-1));
        page=itemCursor/ItemsPerPage;
        for(int i=page*ItemsPerPage;i<Math.Min(battleItemGroups.Length,(page+1)*ItemsPerPage);i++)
        {
            int index=i;
            var group=battleItemGroups[i];
            var button=Btn($"{group.First.DisplayName} ×{group.Quantity}",()=>UseBattleItem(index,actor),
                ItemDock.Position.X+14,ItemDock.Position.Y+54+(i-page*ItemsPerPage)*54,ItemDock.Size.X-28,group.Reason);
            button.Icon=ExpeditionUi.Icon(group.First.DefinitionKey);
            button.ExpandIcon=true;button.AddThemeConstantOverride("icon_max_width",38);
            button.Alignment=HorizontalAlignment.Left;
            button.FocusMode=Control.FocusModeEnum.None;
            var normal=button.GetThemeStylebox("normal") as StyleBoxFlat;
            if(normal!=null){normal.ContentMarginLeft=8;normal.ContentMarginRight=8;}
            battleItemRows[button]=index;
            button.MouseEntered+=()=>itemCursor=index;
            button.TooltipText=group.Reason??BattleItemEffect(group.First);
        }
        var previous=Btn("‹",()=>MoveBattleItemPage(-1),ItemDock.Position.X+14,ItemDock.End.Y-60,40,
            page==0?"Première page":null);
        var next=Btn("›",()=>MoveBattleItemPage(1),ItemDock.Position.X+60,ItemDock.End.Y-60,40,
            (page+1)*ItemsPerPage>=battleItemGroups.Length?"Dernière page":null);
        var back=Btn("Retour  Échap",()=>Browse(""),ItemDock.End.X-180,ItemDock.End.Y-60,166);
        foreach(var button in new[]{previous,next,back})button.FocusMode=Control.FocusModeEnum.None;
    }
    private void MoveBattleItemPage(int step)
    {
        if(battleItemGroups.Length==0)return;
        itemCursor=Math.Clamp((page+step)*ItemsPerPage,0,battleItemGroups.Length-1);
        Controls();
    }
    private void UseBattleItem(int index,Guid actor)
    {
        if(index<0||index>=battleItemGroups.Length||battleItemGroups[index].Reason!=null)return;
        var item=battleItemGroups[index].First;
        // Submit the real instance advertised in this combat state, not a synthetic stack id.
        var order=new Order("item",actor,Item:item.ItemId);
        if(item.TargetingType is "Self" or "AllAllies")Submit(order with {Target=item.LegalTargetIds!.First()});
        else Pick(order,item.LegalTargetIds??[],item.TargetPreviews,item.DisplayName);
    }
    private bool BattleItemInput(InputEvent e)
    {
        if(panel!="items"||phase!="ready"||e is not InputEventKey{Pressed:true,Echo:false} k)return false;
        if(k.Keycode is Key.Up or Key.Down)
        {
            if(battleItemGroups.Length>0)
            {
                int oldPage=page;
                itemCursor=(itemCursor+(k.Keycode==Key.Up?-1:1)+battleItemGroups.Length)%battleItemGroups.Length;
                if(oldPage!=itemCursor/ItemsPerPage)Controls();
            }
            return true;
        }
        if(k.Keycode is Key.Left or Key.Pageup){MoveBattleItemPage(-1);return true;}
        if(k.Keycode is Key.Right or Key.Pagedown){MoveBattleItemPage(1);return true;}
        if(k.Keycode is Key.Enter or Key.KpEnter)
        {
            if(Active is {} active)UseBattleItem(itemCursor,active.Combatant.Id);
            return true;
        }
        return false;
    }
    private static string BattleItemEffect(CombatUsableItemDto item)
    {
        if(CampaignItemCatalog.Contains(item.DefinitionKey))
        {
            var definition=CampaignItemCatalog.Create(item.DefinitionKey);
            if(definition.EffectType.ToString()==item.EffectType&&definition.EffectAmount==item.EffectAmount)
                return ExpeditionUi.Effect(definition);
        }
        return item.EffectType switch
        {
            "Heal"=>$"Restaure {item.EffectAmount} PV.",
            "HealPercent"=>$"Restaure {item.EffectAmount} % des PV max.",
            "ManaRestore"=>$"Restaure {item.EffectAmount} PM.",
            "Guard"=>$"Restaure {item.EffectAmount} points de garde.",
            "ChargeRestore"=>$"Restaure {item.EffectAmount} charges.",
            "HealAndManaRestorePercent"=>$"Restaure {item.EffectAmount} % des PV et PM max.",
            "RevivePercent"=>$"Ranime avec {item.EffectAmount} % des PV max.",
            "HealPercentAndCleanseDot"=>$"Restaure {item.EffectAmount} % des PV et dissipe les dégâts périodiques.",
            "HealPercentAndSilence"=>$"Restaure {item.EffectAmount} % des PV et inflige Silence.",
            "HealPercentAndEvasion"=>$"Restaure {item.EffectAmount} % des PV et améliore l’esquive.",
            "ConditionalHealOrPoison"=>"Soin ou poison selon la cible.",
            "AttackPowerBuff"=>EngravedStones.RedEffect,
            "MagicDamageReductionBuff"=>EngravedStones.BlueEffect,
            "Blind"=>FolieFinds.FragmentEffect,
            "Poison"=>TempleLibraryFinds.HemlockEffect,
            "Dazzled"=>LuminescentMushroom.EffectLabel,
            "HealAndManaRestoreFlat"=>HotelFinds.AppleEffect,
            "EquipmentAbility"=>"Capacité de l’équipement, utilisable une fois par combat.",
            _=>item.DisplayName+" · Effet de combat"
        };
    }
    private void DrawBattleItems()
    {
        Veilles.Panel(this,ItemDock,new Color("141224f2"),new Color("d2a864be"));
        float x=ItemDock.Position.X+14,y=ItemDock.Position.Y;
        LabelAt("Sac de combat",x,y+29,25,gold,ItemDock.Size.X-28,false,true);
        Rule(x,y+40,ItemDock.Size.X-28);
        foreach(var (button,index) in battleItemRows)
            if(index==itemCursor)
            {
                var r=button.GetRect();
                DrawRect(r.Grow(2),new Color("cd9c513d"));
                DrawRect(r.Grow(2),gold,false,2);
            }
        if(battleItemGroups.Length==0)
            LabelAt(spatial==null?"Aucun objet utilisable":"Objets indisponibles ici",x,y+105,19,muted,ItemDock.Size.X-28);
        else
        {
            var item=battleItemGroups[itemCursor];
            Rule(x,y+279,ItemDock.Size.X-28);
            LabelAt(item.First.DisplayName,x,y+305,20,gold,ItemDock.Size.X-28);
            var effect=BattleItemEffect(item.First);
            var line="";
            int lineY=(int)y+330;
            foreach(var word in effect.Split(' ',StringSplitOptions.RemoveEmptyEntries))
            {
                string next=line.Length==0?word:line+" "+word;
                if(line.Length!=0&&ThemeDB.FallbackFont.GetStringSize(next,fontSize:17).X>ItemDock.Size.X-28)
                {LabelAt(line,x,lineY,17,ink,ItemDock.Size.X-28);lineY+=20;line=word;}
                else line=next;
            }
            if(lineY<=y+370)LabelAt(line,x,lineY,17,ink,ItemDock.Size.X-28);
            string target=item.First.TargetingType switch
            {
                "SingleEnemy"=>"Un ennemi","SingleAlly"=>"Un allié","Self"=>"Soi-même",
                "AllAllies"=>"Tout le groupe","AllEnemies"=>"Tous les ennemis",_=>"Choisir une cible"
            };
            LabelAt(item.Reason??$"{target}  ·  Réserve ×{item.Quantity}",x,y+390,16,item.Reason==null?muted:red,ItemDock.Size.X-28);
        }
        LabelAt($"{page+1}/{Math.Max(1,(battleItemGroups.Length+ItemsPerPage-1)/ItemsPerPage)}",
            x+112,ItemDock.End.Y-26,15,muted,48,true);
    }
}
