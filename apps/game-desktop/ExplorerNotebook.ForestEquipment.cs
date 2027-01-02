using Godot;
using Leds.Catalog.Domain.Items;
using Leds.GameEngine.Domain.Runs;
using static ExpeditionUi;
using Piece=NativePrologueInventory.Wearable;

internal sealed partial class ExplorerNotebook
{
    ForestSlot? equipmentSlot;
    bool confirming,fromBag;
    Piece? candidate;
    Control wearer=null!,options=null!,preview=null!;
    readonly Dictionary<ForestSlot,Button> slotButtons=[];
    readonly Dictionary<Piece,Button> pieces=[];
    string Person(string? k)=>current.FirstOrDefault(e=>e.Key==k)?.Name??k switch
    {
        "mane"=>"Hizumi","mina"=>"Mina","thomas"=>"Satyr","porteur"=>"Porteur",_=>"Dans le sac"
    };
    void GearView()
    {
        if(!inventory().EquipmentAvailable)equipmentSlot=ForestSlot.Ring;
        equipmentSlot??=inventory().PrologueEquipmentGranted?ForestSlot.Torso:ForestSlot.MainWeapon;
        wearer=Region(content,67,140,408,705);
        L(content,"Équipement",496,134,328,61,46);
        if(fromBag)B(content,"‹  Inventaire",823,145,160,43,()=>Turn(3));
        slotButtons.Clear();
        ForestSlot[] slots=inventory().EquipmentAvailable?[ForestSlot.MainWeapon,ForestSlot.Head,ForestSlot.Neck,ForestSlot.Cape,ForestSlot.Torso,ForestSlot.Belt,ForestSlot.Wrist,ForestSlot.Hand,ForestSlot.Legs,ForestSlot.Feet,ForestSlot.Ring,ForestSlot.Relic]:[ForestSlot.Ring];
        if(slots.Length==1)L(content,"Tenue de départ",499,286,455,56,28,Mute);
        int row=0;
        foreach(var slot in slots)
        {
            var b=B(content,"",495,207+row++*53,491,50,()=>SelectSlot(slot));
            b.Name="EquipmentSlot-"+slot;slotButtons.Add(slot,b);
        }
        Panel(content,1010,145,597,700);
        options=Region(content,1036,165,545,146);
        preview=Region(content,1036,321,545,504);
        SelectHero(selected,fromBag?bagSelected:null,false);
    }
    void SelectHero(int index,string? requested=null,bool focus=true)
    {
        selected=index;var hero=current[index];var bag=inventory();
        RenderWearer(index);
        foreach(var (slot,b) in slotButtons)
        {
            Clear(b);var d=bag.Worn(hero.Key,slot)?.Definition;
            if(d!=null)Pic(b,Icon(d.Key),8,4,42,42);
            L(b,SlotName(slot),59,1,121,48,18,Brass);
            L(b,d?.Name??"Emplacement libre.",182,1,301,48,20,d==null?Mute:Ivory);
            b.TooltipText=d==null?"Emplacement libre.":d.Name+" · "+d.EffectLabel;
        }
        SelectSlot(equipmentSlot!.Value,requested,focus);
    }
    void SelectSlot(ForestSlot slot,string? requested=null,bool focus=true)
    {
        equipmentSlot=slot;Clear(options);pieces.Clear();
        var hero=current[selected].Key;
        foreach(var (s,b) in slotButtons)Paint(b,slot==s);
        if(focus)slotButtons[slot].GrabFocus();
        var choices=inventory().Wardrobe().Where(p=>p.Slot==slot&&p.Definition.Fits(hero))
            .OrderBy(p=>p.Owner==hero?0:p.Owner==null?1:2).ThenBy(p=>p.Definition.Name)
            .GroupBy(p=>(p.Key,p.Owner)).ToArray();
        L(options,SlotName(slot).ToUpperInvariant()+"   ·   PIÈCES COMPATIBLES",3,0,512,37,18,Brass);
        var (sc,grid)=Grid(options,6,0,47,545,94,9);
        foreach(var group in choices)
        {
            var piece=group.First();
            var b=B(grid,"",0,0,79,79,()=>{candidate=piece;PreviewGear();});
            pieces.Add(piece,b);b.Name="Piece-"+(piece.Id?.ToString("N")??"old");
            b.TooltipText=piece.Definition.Name+" · "+Person(piece.Owner)+" · "+piece.Definition.EffectLabel;
            Pic(b,Icon(piece.Key),5,4,69,69);
            if(piece.Owner==hero)L(b,"✓",6,47,40,28,21,Gain);
            else if(piece.Owner is {} owner)Pic(b,GD.Load<Texture2D>($"res://assets/notebook/{owner}-face.webp"),44,44,34,34);
            if(group.Count()>1)L(b,"×"+group.Count(),40,46,36,26,17,Ivory,true);
            b.FocusEntered+=()=>{if(candidate!=piece){candidate=piece;PreviewGear();}};
        }
        candidate=pieces.Keys.FirstOrDefault(p=>p.Key==requested&&p.Owner==null)
            ??pieces.Keys.FirstOrDefault(p=>p.Key==requested)
            ??pieces.Keys.FirstOrDefault(p=>p.Owner==null)??pieces.Keys.FirstOrDefault();
        if(candidate!=null)sc.CallDeferred(ScrollContainer.MethodName.EnsureControlVisible,pieces[candidate]);
        PreviewGear();
    }
    void PreviewGear(bool confirm=false)
    {
        Clear(preview);confirming=confirm;
        UpdateWearerCompatibility(candidate?.Definition);
        if(candidate is not {} p)
        {
            L(preview,"Aucune pièce compatible dans le sac.",0,8,537,60,22,Mute);return;
        }
        foreach(var (g,b) in pieces)Paint(b,g==p,EquipmentRarity(g.Definition.Rarity));
        var bag=inventory();var hero=current[selected];var d=p.Definition;
        bool remove=p.Owner==hero.Key,transfer=p.Owner!=null&&!remove;
        var fit=bag.CompareGear(hero.Key,p.Slot,remove?null:d);
        var donor=transfer?bag.CompareGear(p.Owner!,p.Slot,null):null;
        Pic(preview,Icon(p.Key),0,1,111,111);
        L(preview,EquipmentRarityName(d.Rarity)+"   ·   "+(p.Owner==null?"Dans le sac":"Porté par "+Person(p.Owner)),124,0,419,29,18,Brass);
        L(preview,d.Name,124,27,422,51,33);
        L(preview,d.EffectLabel,124,77,421,48,18,Mute,false,true);
        if(d.Description is {} lore)L(preview,lore,0,128,542,52,17,Mute,false,true);
        L(preview,remove?"Retirer cette pièce":fit.Replaces==null?"Emplacement libre.":"Remplace « "+fit.Replaces+" »",0,d.Description==null?137:181,543,37,20,Mute);
        Compare(preview,fit,hero.Name,0,d.Description==null?181:225,542);
        if(donor!=null)
        {
            string changes=string.Join(" · ",donor.Changes.Select(v=>$"{v.Name} {v.After-v.Before:+0;-0}"));
            L(preview,Person(p.Owner)+" perd cette pièce. "+changes+
                (donor.Clips?" · "+CapNotice(donor):"")+(donor.Special==null?"":" · "+donor.Special),0,351,542,79,18,Loss,false,true);
        }
        bool caution=transfer||fit.Clips;
        void Apply()
        {
            if(closing||candidate!=p||current[selected].Key!=hero.Key)return;
            if(caution&&!confirm){PreviewGear(true);return;}
            if(bag.ChangeGear(p,hero.Key)){inventoryChanged();current=entries();}
            SelectHero(selected,p.Key);
        }
        if(confirm)
        {
            var cancel=B(preview,"Annuler",0,441,224,58,()=>{PreviewGear();pieces[p].GrabFocus();});
            cancel.Name="CancelGear";cancel.GrabFocus();
        }
        else if(!remove&&bag.Worn(hero.Key,p.Slot) is {} mine)
            B(preview,"Retirer la pièce portée",0,441,227,58,()=>{candidate=mine;PreviewGear();pieces[mine].GrabFocus();},18);
        var apply=B(preview,confirm?"Confirmer":remove?"Retirer":transfer?"Transférer":"Équiper  →",239,441,303,58,Apply,27);
        Paint(apply,false,primary:true);apply.Name=confirm?"ConfirmGear":"ApplyGear";
    }
    void UpdateWearerCompatibility(ForestEquipmentDefinition? definition)
    {
        // These buttons are still navigation, even for an incompatible hero.
        var heading=wearer.FindChild("EquipmentCompatibilityHeading",false,false) as Label;
        if(heading==null)
        {
            heading=L(wearer,"",0,0,405,20,14,Brass,true);
            heading.Name="EquipmentCompatibilityHeading";
        }
        heading.Text=definition!=null?"COMPATIBILITÉ DE LA PIÈCE":"PERSONNAGES";
        foreach(var hero in current)
        {
            var button=(Button)wearer.FindChild("Wearer-"+hero.Key,false,false)!;
            Clear(button);
            EquipmentPortrait(button,hero,definition,3,3,72);
        }
    }
    void PressGear()
    {
        ((Button)preview.FindChild("ApplyGear",true,false)!).EmitSignal(Button.SignalName.Pressed);
        if(confirming)((Button)preview.FindChild("ConfirmGear",true,false)!).EmitSignal(Button.SignalName.Pressed);
    }
    internal async Task VerifyForestEquipmentUi(Func<string,Task> capture)
    {
        OpenTo(2);motion?.Kill();sheet.Hide();
        if(slotButtons.Count!=12)throw new InvalidOperationException("Douze emplacements réels attendus dans le Carnet.");
        await capture("equipement-explorateur");
        var g=inventory().GrantForestReward("shop-ring");
        slotButtons[ForestSlot.Ring].EmitSignal(Button.SignalName.Pressed);
        pieces.Single(p=>p.Key.Id==g.Id).Value.EmitSignal(Button.SignalName.Pressed);
        PressGear();
        if(inventory().EquippedForest(current[selected].Key,ForestSlot.Ring)?.Id!=g.Id)
            throw new InvalidOperationException("Choix réel d’équipement invalide.");
        await capture("equipement-choix-bague");
        motion?.Kill();FinishClose();
        GD.Print("NOOOLUTH_EQUIPMENT_UI_OK : emplacements, icônes de rareté, choix et statistiques raccordés.");
    }
}
