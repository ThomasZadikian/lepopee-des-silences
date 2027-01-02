using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats.Tactical;

public partial class SideBattle
{
    private static readonly Color Jade = new("a3ddbf"), Azure = new("99d9e7");
    // Cache the pigment edge in design coordinates. No changing noise during idle poses.
    private readonly Dictionary<int,Vector2[]> fringes=[];
    private void Wash(float top)
    {
        var paper = Tex("combat-tome/indigo.webp");
        var rect = new Rect2(0, top, Canvas.X, Canvas.Y-top);
        DrawTextureRectRegion(paper, rect, new Rect2(0,0,paper.GetWidth(),paper.GetHeight()*rect.Size.Y/Canvas.Y));
        DrawRect(rect, new Color("0d0a1960"));
        if(top<=0)return;
        if(!fringes.TryGetValue((int)top,out var fringe))
        {
            fringe=new Vector2[169];
            for(int i=0;i<fringe.Length;i++)
                fringe[i]=new Vector2(i*10,top-3+Mathf.Sin(i*.21f)*3+Mathf.Sin(i*2.7f)*2);
            fringes.Add((int)top,fringe);
        }
        DrawPolyline(fringe,new Color("1f1636a0"),11,true);
        DrawPolyline(fringe,new Color("130f25e0"),6,true);
        Rule(28,top+3,1616);
    }

    private void Rule(float x,float y,float width)
    {
        DrawLine(new(x,y),new(x+width,y),new Color(gold,.46f),1,true);
        var mid = new Vector2(x+width/2,y);
        DrawColoredPolygon([mid+Vector2.Left*7,mid+Vector2.Up*4,mid+Vector2.Right*7,mid+Vector2.Down*4],gold);
    }

    private void GroundMark(Vector2 at,Color color,float radius)
    {
        float pulse = BattleTargetHalo.Pulse(visualClock,reduced);
        DrawSetTransformMatrix(cameraPose * new Transform2D(0,new Vector2(1,.22f),0,at));
        DrawArc(Vector2.Zero,radius,0,Mathf.Tau,64,new Color(color,.9f),2,true);
        DrawArc(Vector2.Zero,radius+6,0,Mathf.Tau,64,new Color(color,pulse*.62f),1,true);
        WorldTransform();
    }
    private void MarkFormation()
    {
        if(phase=="enemy-choice" && cue?.SentinelSeal is {} incoming)
        {
            foreach(var member in party.Where(u=>incoming.Ranks.Contains(u.Rank) && life[u.Combatant.Id]>0))
                GroundMark(frames[member.Combatant.Id].Foot,red,84);
            return;
        }
        if(phase!="ready" || panel is not ("" or "skills" or "arts" or "items" or "target" or "move"))return;
        foreach(var seat in seats)
        {
            if(life[seat.Id]<=0)continue;
            var at=frames[seat.Id].Foot;
            // The active turn uses the corresponding lit rank line; target
            // and special mechanic circles retain their tactical meaning.
            if(panel=="target" && HorizonRecipients.Contains(seat.Id))GroundMark(at,gold,Math.Min(70,frames[seat.Id].Bounds.Size.X*.6f));
            if(seat.Ally && replay.Seals.Any(s=>s.Ranks.Contains(RankOrder[2-seat.Rank])))GroundMark(at,red,84);
        }
    }
    private void TurnIdentity()
    {
        var actor=roster.FirstOrDefault(u=>u.Combatant.Id==(cue?.ActorId??view.ActiveCombatantId));
        if(actor==null)return;
        LabelAt(actor.Combatant.Side=="Player"?"À VOUS":"TOUR ENNEMI",38,45,16,gold);
        LabelAt(actor.Combatant.DisplayName,36,89,37,ink,370,false,true);
        if(phase!="ready")return;
        if(panel is "" or "move" or "target" && replay.Seals.Count>0)
        {
            int y=135;
            foreach(var seal in replay.Seals)
            {
                var name=roster.FirstOrDefault(x=>x.Combatant.Id==seal.CasterId)?.Combatant.DisplayName;
                string ranks=string.Join(" · ",seal.Ranks.Select(Rank));
                LabelAt("SCEAU   /   "+ranks.ToUpperInvariant(),37,y,17,red,398);
                LabelAt("Impact au prochain tour de "+name,37,y+28,17,ink,415);
                y+=64;
            }
        }
    }

    private sealed record Card(string Name,string Meta,string Body,string Cost,string[]? Magnitudes=null);
    private readonly Dictionary<Button,Card> actionCards=[];
    private Button? reading;
    private void RegisterCard(Button button)
    {
        if(Active is not {} a || panel is not ("skills" or "arts" or "items") ||
            button.Text.StartsWith("Suite  ") || button.Text.StartsWith("‹"))return;
        var hero=a.Combatant;
        // Ready talents now have a bare name; a cooldown suffix is the only
        // remaining label decoration. Match exact names before suffixes.
        bool IsName(string name)=>button.Text==name||button.Text.StartsWith(name+" ·",StringComparison.Ordinal);
        var skill=hero.Skills.FirstOrDefault(v=>button.Text==v.DisplayName)??hero.Skills.FirstOrDefault(v=>IsName(v.DisplayName));
        var art=a.Arts?.FirstOrDefault(v=>IsName(v.DisplayName));
        var item=view.UsableBattleItems.FirstOrDefault(v=>button.Text.StartsWith(v.DisplayName+" ×",StringComparison.Ordinal));
        string name=button.Text, meta="", body=button.TooltipText,cost="";
        string[]? magnitudes=null;
        string Mana(int n)=>n>hero.Mana?$"{n} PM requis":$"{hero.Mana}  →  {hero.Mana-n} PM";
        if(panel=="skills" && skill!=null)
        {
            name=skill.DisplayName;
            var damageCategory=skill.ResolvedDamageCategory??skill.Category;
            var category=damageCategory=="Magic"?"Magie":damageCategory=="Physical"?"Physique":"Talent";
            meta=category+"   /   "+BattleDossierPanel.ElementLabel(skill.EmotionalRegister);
            body=BattleSkillDescriptions.WithoutBasePower(view.SkillDescriptions?.GetValueOrDefault(skill.Key)??SkillSummary(skill),skill.Magnitude?.BasePower);
            magnitudes=SkillCardMagnitude.Lines(skill.Magnitude);
            cost=Mana(skill.EffectiveManaCost??skill.ManaCost);
            if(skill.ChargeCost>0)cost+=$"   ·   {skill.ChargeCost} charge";
        }
        else if(panel=="arts" && art!=null)
        {
            name=art.DisplayName;meta="Art   /   Une fois par combat";body=art.Description;cost=Mana(art.ManaCost);
        }
        else if(panel=="items" && item!=null)
        {
            name=item.DisplayName;meta="Objet";cost=$"En réserve   × {item.Quantity}";
            if(item.EffectType=="Heal")body=$"Rend {item.EffectAmount} PV à la cible.";
            else if(body=="")body="Choisissez la cible de cet objet.";
        }
        else if(name=="Contre-garde"){meta="Réaction";body="Protégez un allié en interceptant une attaque.";}
        if(button.Disabled)cost=button.TooltipText;
        actionCards[button]=new(name,meta,body,cost,magnitudes);
        if(TutorialAction==null&&!button.Disabled)button.TooltipText="";
        button.MouseEntered+=()=>reading=button;
        button.FocusEntered+=()=>reading=button;
        if(reading==null || reading.Disabled&&!button.Disabled)reading=button;
    }
    private static string SkillSummary(CombatantSkillRuntimeDto skill)
    {
        var effect=skill.EffectType switch {"Damage"=>"Dégâts","Heal"=>"Soin","Guard"=>"Garde",_=>"Effet du talent"};
        var target=skill.TargetingType switch {"SingleEnemy"=>"un ennemi","SingleAlly"=>"un allié","Self"=>"soi-même",
            "AllEnemies"=>"tous les ennemis","AllAllies"=>"tout le groupe",_=>"selon la cible"};
        return $"{effect} sur {target}"+
            (skill.Cooldown>0?$"   ·   Recharge {skill.Cooldown} t.":"");
    }
    private bool CardInput(InputEvent e)
    {
        if(reading==null || e is not InputEventKey{Pressed:true,Echo:false} k)return false;
        if(k.Keycode is Key.Enter or Key.KpEnter)
        {
            if(!reading.Disabled)reading.EmitSignal(Button.SignalName.Pressed);
            return true;
        }
        if(k.Keycode is not (Key.Left or Key.Right or Key.Up or Key.Down))return false;
        var choices=buttons.Where(actionCards.ContainsKey).ToArray();
        int step=k.Keycode is Key.Up or Key.Left?-1:1;
        reading=choices[(Array.IndexOf(choices,reading)+step+choices.Length)%choices.Length];
        return true;
    }

    private void ReadAction()
    {
        if(reading==null || !actionCards.TryGetValue(reading,out var card))return;
        var selected=reading.GetRect();
        DrawRect(selected,new Color("cd9c5138"));
        DrawLine(selected.Position,new Vector2(selected.End.X,selected.Position.Y),gold,2,true);
        Portrait(Active!.Combatant.Id,new Rect2(49,634,72,72),true);
        if(card.Magnitudes is {Length:>0} lines)
        {
            LabelAt(card.Meta.ToUpperInvariant(),145,645,12,gold,350);
            LabelAt(card.Name,144,670,24,ink,350,false,true);
            LabelAt(lines[0],145,688,14,muted,350);
            LabelAt(lines[1],145,706,14,ink,350);
        }
        else
        {
            LabelAt(card.Meta.ToUpperInvariant(),145,653,15,gold,334);
            LabelAt(card.Name,144,699,36,ink,337,false,true);
        }
        DrawLine(new(500,637),new(500,704),edge);
        string body=card.Body.Replace('\n',' ');
        int size=19;
        while(size>14 && ThemeDB.FallbackFont.GetStringSize(body,fontSize:size).X>1960)size--;
        DrawMultilineString(ThemeDB.FallbackFont,new(530,652),body,HorizontalAlignment.Left,713,size,3,ink);
        LabelAt(reading.Disabled?"INDISPONIBLE":"RESSOURCES",1267,651,15,gold,376,true);
        LabelAt(card.Cost,1267,691,22,reading.Disabled?red:Azure,376,true);
    }
    private void TargetStrip()
    {
        if(selection is not {} choice || Active is not {} actor)return;
        var id=choice.Targets.Contains(keyboardTarget)?keyboardTarget:choice.Targets[0];
        var target=roster.Single(u=>u.Combatant.Id==id);
        var forecast=choice.Previews?.FirstOrDefault(v=>v.TargetId==id);
        var skill=actor.Combatant.Skills.FirstOrDefault(s=>s.Key==choice.Order.Key);
        var art=actor.Arts?.FirstOrDefault(v=>v.Key==choice.Order.Key);
        int? mana=forecast?.EffectiveManaCost??art?.ManaCost??skill?.EffectiveManaCost??skill?.ManaCost;
        // Preserve portrait targeting even for a defeated ally with no sprite on the floor.
        var friends=party.Where(u=>choice.Targets.Contains(u.Combatant.Id)).ToArray();
        for(int i=0;i<friends.Length;i++)
        {
            var friend=friends[i].Combatant;
            var bounds=new Rect2(836-friends.Length*42+84*i+8,727,66,66);
            Portrait(friend.Id,bounds,friend.Id==id);
            portraitTargets.Add((friend.Id,bounds));
            if(life[friend.Id]<=0)LabelAt("K.O.",bounds.Position.X,bounds.End.Y,16,red,66,true);
        }
        Wash(813);
        Portrait(actor.Combatant.Id,new Rect2(32,845,63,63),true);
        LabelAt(hint,115,868,33,ink,304,false,true);
        LabelAt(mana is int m?$"{m} PM":"Choix de la cible",116,907,18,Azure,300);
        LabelAt(target.Combatant.DisplayName,443,867,29,gold,350,false,true);
        LabelAt($"←  →    Cible   {Array.IndexOf(choice.Targets,id)+1} / {choice.Targets.Length}",444,907,18,muted,340);
        var result=forecast==null?"":PreviewText(forecast);
        string note=forecast==null?"":"Estimation hors critique";
        if(forecast?.CasterHeal is int heal)note=heal>0?$"Soin estimé   +{heal} PV":"Aucun soin prévu";
        if(choice.Order.Key==CombatArts.AnalyseSkill)
        {
            result=target.CanInspect?"Espèce connue":"Espèce inconnue";
            note="Consigne la fiche dans le Tome";
        }
        else if(forecast==null){result=art?.DisplayName??"Cible valide";note=art?.Description??"Validez pour poursuivre";}
        LabelAt(result,804,868,25,ink,430,true);
        LabelAt(note,804,906,18,forecast?.CasterHeal>0?Jade:muted,430,true);
    }
}
