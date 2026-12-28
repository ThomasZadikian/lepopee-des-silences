using Godot;
using Leds.Catalog.Domain.Items;
using Leds.GameEngine.Domain.Runs;

internal sealed partial class ExplorerNotebook
{
    ForestSlot? equipmentSlot;
    static Color EquipmentRarity(string? rarity)=>new(rarity?.ToLowerInvariant() switch
    {
        "uncommon"=>"72d595","rare"=>"81bae9","epic"=>"c49ce9","legendary"=>"ffb36b",
        "chromatic"=>"ead1fa",_=>"b8afbb"
    });
    static string EquipmentRarityName(string rarity)=>rarity.ToLowerInvariant() switch
    {
        "uncommon"=>"Non commune","rare"=>"Rare","epic"=>"Épique","legendary"=>"Légendaire","chromatic"=>"Chromatique",_=>"Commune"
    };
    static string SlotName(ForestSlot slot)=>slot switch
    {
        ForestSlot.MainWeapon=>"Arme",ForestSlot.Head=>"Tête",ForestSlot.Neck=>"Cou",ForestSlot.Cape=>"Cape",
        ForestSlot.Wrist=>"Brassards",ForestSlot.Hand=>"Mains",ForestSlot.Legs=>"Jambes",ForestSlot.Feet=>"Pieds",
        ForestSlot.Ring=>"Anneau",_=>"Bijou"
    };
    static PanelContainer EquipmentIcon(ForestEquipmentDefinition? item,int size,bool oldRing=false)
    {
        var panel=new PanelContainer{CustomMinimumSize=new(size,size),MouseFilter=Control.MouseFilterEnum.Ignore,Name="EquipmentIcon"};
        var style=new StyleBoxFlat{BgColor=new Color("17141e"),BorderColor=item==null&&!oldRing?new Color("544b52"):EquipmentRarity(item?.Rarity)};
        style.SetBorderWidthAll(2);style.SetCornerRadiusAll(3);
        style.ContentMarginLeft=style.ContentMarginRight=style.ContentMarginTop=style.ContentMarginBottom=3;
        panel.AddThemeStyleboxOverride("panel",style);
        var path=oldRing?"res://assets/temple/faille/vieille-bague.webp":item==null?null:$"res://assets/noooluth-equipment/{item.IconKey}.png";
        if(path!=null&&ResourceLoader.Exists(path))
            panel.AddChild(new TextureRect{Texture=GD.Load<Texture2D>(path),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,MouseFilter=Control.MouseFilterEnum.Ignore});
        else
            panel.AddChild(new Label{Text="◇",HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,MouseFilter=Control.MouseFilterEnum.Ignore});
        return panel;
    }
    void RefreshEquipmentNotebook()
    {
        inventoryChanged();current=entries();Render();
    }
    void RenderForestEquipment(Entry hero)
    {
        var bag=inventory();
        Write(details,"Équipement",Vector2.Zero,new(560,46),34,Gold).AddThemeFontOverride("font",headings);
        if(equipmentSlot is not {} slot)
        {
            Write(details,"Choisissez un emplacement.",Vector2.Zero,new(560,30),20,Light);
            var slots=new GridContainer{Columns=2};
            slots.AddThemeConstantOverride("h_separation",10);slots.AddThemeConstantOverride("v_separation",8);details.AddChild(slots);
            foreach(var s in Enum.GetValues<ForestSlot>())
            {
                var g=bag.EquippedForest(hero.Key,s);var def=NoOoluthEquipment.Find(g?.DefinitionKey);
                bool old=s==ForestSlot.Ring&&bag.FernRingOwner==hero.Key;
                var row=new HBoxContainer {CustomMinimumSize=new(268,67)};row.AddThemeConstantOverride("separation",7);slots.AddChild(row);
                row.AddChild(EquipmentIcon(def,52,old));
                var button=Styled($"{SlotName(s)}\n{(old?"Vieille bague":def?.Name??"Libre")}",Vector2.Zero,new(205,61),16);
                button.Name="EquipmentSlot-"+s;button.Alignment=HorizontalAlignment.Left;button.TextOverrunBehavior=TextServer.OverrunBehavior.TrimEllipsis;
                button.TooltipText=old?$"Vieille bague · {FernFinds.OldRingEffect}":def is null?"Emplacement libre.":$"{def.Name} · {def.Bonuses.Label}";
                button.Pressed+=()=>{equipmentSlot=s;Render();details.FindChildren("*","Button",true,false).OfType<Button>().FirstOrDefault()?.GrabFocus();};row.AddChild(button);
            }
            return;
        }
        var back=Styled("‹  Tous les emplacements",Vector2.Zero,new(560,39),20);
        back.Name="EquipmentBack";back.Pressed+=()=>{equipmentSlot=null;Render();};
        details.AddChild(back);
        Write(details,SlotName(slot),Vector2.Zero,new(560,32),25,Gold);
        var equipped=bag.EquippedForest(hero.Key,slot);var equippedDef=NoOoluthEquipment.Find(equipped?.DefinitionKey);
        bool hasOld=slot==ForestSlot.Ring&&bag.FernRingOwner==hero.Key;
        Write(details,$"Équipé : {(hasOld?"Vieille bague":equippedDef?.Name??"Aucun")}  ·  {(hasOld?FernFinds.OldRingEffect:equippedDef?.Bonuses.Label??"")}",Vector2.Zero,new(560,36),18,Light);
        var scroller=new ScrollContainer{CustomMinimumSize=new(580,285),HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode=ScrollContainer.ScrollMode.Auto,FollowFocus=true};details.AddChild(scroller);
        var list=new VBoxContainer{CustomMinimumSize=new(540,0)};list.AddThemeConstantOverride("separation",7);scroller.AddChild(list);
        foreach(var g in bag.ForestGearItems.Where(g=>NoOoluthEquipment.Find(g.DefinitionKey) is {} d&&d.Slot==slot&&d.Fits(hero.Key))
            .OrderByDescending(g=>g.EquippedBy==hero.Key).ThenBy(g=>g.EquippedBy!=null).ThenBy(g=>NoOoluthEquipment.Find(g.DefinitionKey)!.Name))
        {
            var def=NoOoluthEquipment.Find(g.DefinitionKey)!;
            var row=new HBoxContainer{CustomMinimumSize=new(540,70)};row.AddThemeConstantOverride("separation",8);list.AddChild(row);
            row.AddChild(EquipmentIcon(def,58));var words=new VBoxContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};row.AddChild(words);
            Write(words,def.Name,Vector2.Zero,new(325,28),21,Light);
            Write(words,def.Bonuses.Label,Vector2.Zero,new(325,23),18,EquipmentRarity(def.Rarity));
            var other=current.FirstOrDefault(e=>e.Key==g.EquippedBy)?.Name??g.EquippedBy;
            if(g.EquippedBy!=null)Write(words,$"Équipé : {other}",Vector2.Zero,new(325,20),15,Gold);
            bool mine=g.EquippedBy==hero.Key;
            var choose=Styled(mine?"Retirer":g.EquippedBy!=null?"Transférer":"Équiper",Vector2.Zero,new(122,42),18);
            choose.Name="EquipForest-"+g.Id.ToString("N");row.AddChild(choose);
            choose.Pressed+=()=>{if(closing)return;if(mine?bag.UnequipForest(g.Id,hero.Key):bag.EquipForest(g.Id,hero.Key))RefreshEquipmentNotebook();};
        }
        if(slot==ForestSlot.Ring&&bag.HasOldRing)
        {
            var row=new HBoxContainer{CustomMinimumSize=new(540,70)};row.AddThemeConstantOverride("separation",8);list.AddChild(row);
            row.AddChild(EquipmentIcon(null,58,true));var words=new VBoxContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};row.AddChild(words);
            Write(words,"Vieille bague",Vector2.Zero,new(325,28),21,Light);
            Write(words,FernFinds.OldRingEffect,Vector2.Zero,new(325,23),18,EquipmentRarity("Common"));
            bool mine=bag.FernRingOwner==hero.Key;
            var b=Styled(mine?"Retirer":bag.FernRingOwner==null?"Équiper":"Transférer",Vector2.Zero,new(122,42),18);
            b.Name="EquipOldRing";row.AddChild(b);b.Pressed+=()=>{if(closing)return;if(mine?bag.UnequipFernRing(hero.Key):bag.EquipFernRing(hero.Key))RefreshEquipmentNotebook();};
        }
        if(list.GetChildCount()==0)Write(list,"Aucune pièce compatible dans le sac.",Vector2.Zero,new(520,60),22,Light);
    }

    internal async Task VerifyForestEquipmentUi(Func<string,Task> capture)
    {
        OpenTo(2);equipmentSlot=null;Render();motion?.Kill();sheet.Hide();
        if(details.FindChildren("EquipmentIcon","PanelContainer",true,false).Count!=10)
            throw new InvalidOperationException("Dix emplacements réels attendus dans le Carnet.");
        await capture("equipement-explorateur");
        var button=(Button)details.FindChild("EquipmentSlot-Ring",true,false)!;button.EmitSignal(Button.SignalName.Pressed);
        var g=inventory().GrantForestReward("shop-ring");Render();
        var equip=(Button)details.FindChild("EquipForest-"+g.Id.ToString("N"),true,false)!;
        equip.EmitSignal(Button.SignalName.Pressed);
        if(inventory().EquippedForest(current[selected].Key,ForestSlot.Ring)?.Id!=g.Id)
            throw new InvalidOperationException("Choix réel d’équipement invalide.");
        await capture("equipement-choix-bague");
        motion?.Kill();FinishClose();
        GD.Print("NOOOLUTH_EQUIPMENT_UI_OK : emplacements, icônes de rareté, choix et statistiques raccordés.");
    }
}
