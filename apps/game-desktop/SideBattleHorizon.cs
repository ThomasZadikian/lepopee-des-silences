using Godot;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Unit=Leds.GameEngine.Application.Combats.Dtos.TacticalCombatantRuntimeDto;

public partial class SideBattle
{
    private static Vector2 HP(float x,float y)=>HorizonLayout.P(x,y);
    private static Rect2 HR(float x,float y,float w,float h)=>HorizonLayout.R(x,y,w,h);
    private void HText(string text,float x,float y,float size,Color? color=null,float width=-1,bool center=false,bool title=false)
    {
        var p=HP(x,y);LabelAt(text,p.X,p.Y,HorizonLayout.Font(size),color??HorizonLayout.Ink,width<0?-1:HorizonLayout.X(width),center,title);
    }
    private void HPanel(Rect2 r,Color color,Color? border=null)
    { DrawRect(r,color); if(border.HasValue)DrawRect(r,border.Value,false,1,true); }
    private readonly Dictionary<string,Texture2D> horizonIcons=[];
    private Texture2D HorizonSkillIcon(string key,string element)
    {
        int approved=key switch{var k when k==SatyrTalents.Burn=>0,var k when k==SatyrTalents.ManaBreath=>1,var k when k==SatyrTalents.Lightning=>2,var k when k.Contains("stalact",StringComparison.OrdinalIgnoreCase)=>3,var k when k==SatyrTalents.IceTerrain=>4,var k when k.Contains("frost-armor",StringComparison.OrdinalIgnoreCase)=>5,var k when k.Contains("colossus",StringComparison.OrdinalIgnoreCase)=>6,_=>-1};
        if(approved>=0)return Tex($"combat-horizon/icons/satyr-{approved}.png");
        // Reuse a single representative frame of existing painted effect atlases.
        // Explicit mappings for the reference spells; elemental fallback for other skills.
        string name=key switch
        {
            var k when k==SatyrTalents.ManaBreath=>"satyr-mana-front",
            var k when k==SatyrTalents.IceTerrain=>"bluetick",
            var k when k.Contains("stalact",StringComparison.OrdinalIgnoreCase)=>"freeze",
            var k when k.Contains("frost",StringComparison.OrdinalIgnoreCase)||k.Contains("givre",StringComparison.OrdinalIgnoreCase)=>"blueguard",
            var k when k.Contains("coloss",StringComparison.OrdinalIgnoreCase)=>"glass",
            var k when k==CombatArts.AnalyseSkill=>"scan",
            var k when k==CombatArts.VeilSkill=>"veil",
            var k when k==CombatArts.TelekinesisSkill=>"pulse",
            var k when k==CombatArts.SoothingSkill=>"recovery-stars-health",
            var k when k==PorteurInnate.Key=>"perce-night-flight",
            _=>element.ToLowerInvariant() switch {"fire"=>"burn","lightning"=>"satyr-lightning-impact","ice"=>"freeze","water"=>"wave","earth"=>"stone","wind"=>"porteur-wind-blade","light"=>"grace","darkness"=>"ghost",_=>"spark"}
        };
        return HorizonAtlasIcon(name);
    }
    private Texture2D HorizonAtlasIcon(string name)
    {
        if(horizonIcons.TryGetValue(name,out var icon))return icon;
        var atlas=Tex("combat-fx/png/"+name+".png");
        int w=atlas.GetWidth(),h=atlas.GetHeight();
        int cell=w switch{768=>192,448=>112,640=>160,1536=>256,_=>Math.Min(w,h)};
        // Crop consistently to the middle of the action sheet. Cache once per icon.
        int columns=Math.Max(1,w/cell),rows=Math.Max(1,h/cell),n=columns*rows/2;
        var t=new AtlasTexture{Atlas=atlas,Region=new Rect2((n%columns)*cell,(n/columns)*cell,cell,cell)};
        horizonIcons[name]=t;return t;
    }
    private Texture2D HorizonStatusIcon(CombatantStatusEffectDto e)
    {
        string? specific=e.Key switch
        {
            CampaignStatusCatalog.BurningKey=>"burn",CampaignStatusCatalog.PoisonKey=>"poison",CampaignStatusCatalog.CurseKey=>"curse",CampaignStatusCatalog.BleedingKey=>"bleed",
            CampaignStatusCatalog.SlowKey=>"slow",CampaignStatusCatalog.WeaknessKey=>"weak",CampaignStatusCatalog.BlindKey or CampaignStatusCatalog.DazzledKey=>"blind",CampaignStatusCatalog.ParalysisKey=>"para",
            CampaignStatusCatalog.ProtectionKey=>"protect",CampaignStatusCatalog.GalvanizedKey=>"galv",CampaignStatusCatalog.HasteKey=>"speed",CampaignStatusCatalog.RecoveryKey=>"recover",_=>null
        };
        if(specific!=null)return Tex($"combat-horizon/icons/status-{specific}.png");
        return HorizonAtlasIcon(e.Kind=="HealOverTime"?"recovery-stars-health":e.Kind=="DamageOverTime"?"doom":e.Polarity=="Buff"?"bless":"weaken");
    }
    private static bool HorizonBeneficial(CombatantStatusEffectDto e)=>e.Polarity=="Buff"||e.Kind=="HealOverTime";
    private static string HorizonTicks(CombatantStatusEffectDto e)
    {
        if(e.IsPermanent)return "∞";
        if(e.TicksRemaining is not int t)return "–";
        if(e.Key==CombatArts.VeilStatus)t--;
        return Math.Max(1,(t+(long)CombatTime.TicksPerTurn-1)/CombatTime.TicksPerTurn)+"t";
    }
    private CombatantStatusEffectDto[] HorizonOrdered(CombatantRuntimeDto c)=>VisibleStatuses(c)
        .OrderBy(HorizonBeneficial).ThenByDescending(e=>e.Key==CampaignStatusCatalog.ParalysisKey)
        .ThenByDescending(IsPeriodicChip).ToArray();
    private void HorizonChip(CombatantRuntimeDto c,CombatantStatusEffectDto? e,Rect2 r,int overflow=0)
    {
        var color=e==null?HorizonLayout.Gold:HorizonBeneficial(e)?HorizonLayout.Buff:HorizonLayout.Debuff;
        HPanel(r,e==null?new Color("30281ee8"):HorizonBeneficial(e)?new Color("1c3933dd"):new Color("481e2cdd"));
        DrawLine(new(r.Position.X,r.End.Y-1),r.End-new Vector2(0,1),color,1,true);
        if(e==null)LabelAt("+"+overflow,r.Position.X+2,r.End.Y-6,13,color,r.Size.X-4,true);
        else
        {
            float icon=Math.Min(21,r.Size.Y-4);bool compact=r.Size.Y<21;
            DrawTextureRect(HorizonStatusIcon(e),new Rect2(r.Position+new Vector2(2,2),new Vector2(icon,r.Size.Y-4)),false);
            LabelAt("×"+Math.Max(1,e.Stacks),r.Position.X+icon+3,r.Position.Y+(compact?9:12),compact?9:12,ink,r.Size.X-icon-4);
            LabelAt(HorizonTicks(e),r.Position.X+icon+3,r.End.Y-1,compact?8:10,muted,r.Size.X-icon-4);
        }
        if(StatusAvailable)statusHits.Add(new(c.Id,e?.Key,r));
    }
    private void HorizonParty()
    {
        var ordered=party.OrderBy(u=>u.Combatant.SourceDefinitionKey switch{"character.player.self"=>0,"character.thomas"=>1,"character.mina"=>2,"character.mane"=>3,_=>4}).ToArray();
        for(int i=0;i<ordered.Length;i++)
        {
            var u=ordered[i];var c=u.Combatant;var box=HorizonLayout.Party(i,party.Length);bool current=c.Id==(cue?.ActorId??view.ActiveCombatantId);
            HPanel(box,current?new Color("352c29ca"):HorizonLayout.Glass);
            if(current)DrawLine(box.Position+Vector2.Down*3,new Vector2(box.Position.X,box.End.Y-3),HorizonLayout.Gold,2,true);
            float sx=box.Position.X+7,sy=box.Position.Y+5;float sz=Math.Min(39,box.Size.Y-12);
            var portrait=new Rect2(sx,sy,sz,sz);Portrait(c.Id,portrait,current);portraitTargets.Add((c.Id,box));
            float x=portrait.End.X+6,w=box.End.X-x-6;
            LabelAt(c.DisplayName,x,sy+13,16,current?HorizonLayout.Gold:HorizonLayout.Ink,w-35,false,true);
            if(c.Guard>0)LabelAt("◇ "+c.Guard,box.End.X-39,sy+13,11,gold,41,true);
            void Bar(float y,int number,int maximum,Color col,string label)
            {
                float width=Math.Max(25,w-65);LabelAt(label,x,y+4,9,col,20);
                if(label=="PV")HealthGauge.Paint(this,new Rect2(x+21,y,width,3),number,maximum,c.Guard);
                else{DrawRect(new Rect2(x+21,y,width,3),new Color("344053"));DrawRect(new Rect2(x+21,y,width*Mathf.Clamp(number/(float)Math.Max(1,maximum),0,1),3),col);}
                LabelAt($"{number}/{maximum}",x+24+width,y+4,9,HorizonLayout.Ink,w-width-24,true);
            }
            int hp=life.GetValueOrDefault(c.Id,c.CurrentVitality);Bar(sy+19,hp,c.MaxVitality,HealthGauge.Ink(hp,c.MaxVitality),"PV");
            int mana=c.Mana;
            if(phase=="action"&&hit&&cue?.ActorId==c.Id&&!cue.Automatic&&cue.Kind==TacticalCombatEventDto.SkillKind&&!queue.Any(e=>e.ActorId==c.Id&&e.Kind=="Skill"))
                mana=session.View.Allies.FirstOrDefault(u=>u.Combatant.Id==c.Id)?.Combatant.Mana??mana;
            Bar(sy+30,mana,c.MaxMana,HorizonLayout.Mp,"PM");
            var states=HorizonOrdered(c);float cw=HorizonLayout.X(48),gap=HorizonLayout.X(3);int cols=Math.Max(1,(int)((w+gap)/(cw+gap)));
            int shown=states.Length>cols?Math.Max(0,cols-1):states.Length;
            float y=box.End.Y-HorizonLayout.X(23);for(int j=0;j<shown;j++)HorizonChip(c,states[j],new Rect2(x+j*(cw+gap),y,cw,HorizonLayout.X(21)));
            if(shown<states.Length)HorizonChip(c,null,new Rect2(x+shown*(cw+gap),y,cw,HorizonLayout.X(21)),states.Length-shown);
        }
    }
    private sealed record HorizonLane(Vector2[] Ribbon,Color[] Colors,Vector2[] Center,Vector2 Label,int Rank,bool Ally);
    private readonly Dictionary<bool,HorizonLane[]> horizonLanes=[];
    private HorizonLane[] HorizonLanes(bool soloBoss)
    {
        if(horizonLanes.TryGetValue(soloBoss,out var cached))return cached;
        var lanes=new List<HorizonLane>(6);
        for(int side=0;side<2;side++)for(int rank=0;rank<3;rank++)
        {
            bool ally=side==0;float top=HorizonLayout.RankTop(rank,ally);var color=HorizonLayout.RankColor(rank);
            float[] heights=[top,top+44,762-32,762];float[] alpha=[.03f,.52f,.52f,.03f];
            // Single interpolated ribbon per lane, reused during camera motion.
            // Avoid hundreds of per-frame line draw calls in the native client.
            var vertices=new Vector2[8];var colors=new Color[8];for(int i=0;i<4;i++)
            {
                var c=HorizonLayout.RankPoint(rank,ally,heights[i],soloBoss);vertices[i]=c+Vector2.Left;vertices[7-i]=c+Vector2.Right;
                colors[i]=colors[7-i]=new Color(color,alpha[i]);
            }
            var center=Enumerable.Range(0,4).Select(i=>(vertices[i]+vertices[7-i])/2).ToArray();
            lanes.Add(new(vertices,colors,center,HorizonLayout.RankPoint(rank,ally,781,soloBoss),rank,ally));
        }
        return horizonLanes[soloBoss]=lanes.ToArray();
    }
    private BattleProjection.Seat? HorizonTurnSeat()
    {
        if(phase is not ("ready" or "turn" or "action" or "enemy-choice"))return null;
        Guid? id=phase=="ready"?view.ActiveCombatantId:cue?.ActorId;
        return seats.FirstOrDefault(s=>s.Id==id&&!s.Dead&&life.GetValueOrDefault(s.Id)>0);
    }
    private void HorizonRankLines()
    {
        if(stage==BattleStage.MinaDream&&panel!="move")return;
        var current=HorizonTurnSeat();
        foreach(var lane in HorizonLanes(HorizonLayout.SoloBoss(seats)))
        {
            bool picking=phase=="ready"&&panel=="move"&&lane.Ally;
            string rank=RankOrder[2-lane.Rank];
            bool legal=picking&&CanMoveTo(rank);
            bool selected=picking&&rankCursor==rank;
            bool active=current!=null&&current.Ally==lane.Ally&&current.Rank==lane.Rank;
            DrawPolygon(lane.Ribbon,lane.Colors);
            if(active||legal)
            {
                var color=HorizonLayout.RankColor(lane.Rank).Lerp(HorizonLayout.Gold,selected?.85f:.25f);
                float pulse=reduced?1:.76f+.24f*BattleTargetHalo.Pulse(visualClock,reduced);
                DrawPolyline(lane.Center,new Color(color,(legal?.32f:.14f)*pulse),legal?14:5,true);
                DrawPolyline(lane.Center,new Color(color,(selected||legal?.95f:.86f)*pulse),selected?4:2,true);
            }
            var rankLabel=new Rect2(lane.Label.X-38,lane.Label.Y-15,76,19);
            DrawRect(rankLabel,selected||active?new Color("352c29ca"):HorizonLayout.Glass);
            LabelAt(HorizonLayout.Name(lane.Rank),lane.Label.X-38,lane.Label.Y,12,
                selected||active?HorizonLayout.Gold:picking&&!legal?HorizonLayout.Muted:new Color(HorizonLayout.RankColor(lane.Rank),.95f),76,true);
        }
    }
    private void HorizonTimeline()
    {
        HPanel(HR(25,15,235,65),HorizonLayout.Glass);
        HText("Tour "+view.RoundNumber.ToString("00"),36,47,33,HorizonLayout.Gold,210,title:true);
        HText(roomName.ToUpperInvariant(),37,67,13,HorizonLayout.Muted,235);
        var living=view.InitiativeOrder.Where(id=>life.GetValueOrDefault(id)>0).ToArray();
        int shown=Math.Min(12,living.Length);
        float timelineWidth=104+shown*50+(living.Length>12?40:0)+(view.NextInitiativeOrder is {Count:>0}?216:0);
        HPanel(HR(278,15,Math.Min(1170,timelineWidth),65),HorizonLayout.Glass);
        HText("CE TOUR",290,46,13,HorizonLayout.Gold,79);
        float x=370;float gap=50;int max=12;
        foreach(var id in living.Take(max))
        {
            bool active=id==view.ActiveCombatantId;float size=active?48:41;
            var r=HR(x+(48-size)/2,21+(48-size)/2,size,size);Portrait(id,r,active);portraitTargets.Add((id,r));
            var unit=roster.FirstOrDefault(u=>u.Combatant.Id==id);
            if(unit!=null && roster.Count(u=>u.Combatant.SourceDefinitionKey==unit.Combatant.SourceDefinitionKey)>1)
            {int ordinal=roster.Where(u=>u.Combatant.SourceDefinitionKey==unit.Combatant.SourceDefinitionKey).ToList().FindIndex(u=>u.Combatant.Id==id)+1;HText(ordinal.ToString(),x+35,67,12,gold);}
            x+=gap;
        }
        if(living.Length>max){HText("+"+(living.Length-max),x,49,13,muted);x+=40;}
        if(view.NextInitiativeOrder is {Count:>0} next&&x<1220)
        {
            DrawLine(HP(x+5,25),HP(x+5,68),new Color(HorizonLayout.Gold,.4f));x+=20;HText("SUITE PRÉVUE",x,46,12,muted,110);x+=116;
            foreach(var id in next.Where(id=>life.GetValueOrDefault(id)>0).Take(2)){var r=HR(x,28,34,34);Portrait(id,r);portraitTargets.Add((id,r));x+=43;}
        }

    }
    private void HorizonActiveGauge()
    {
        if(phase!="ready"||Active is not {} a||a.Combatant.Side!="Player"||!frames.TryGetValue(a.Combatant.Id,out var f))return;
        var c=a.Combatant;var foot=cameraPose*f.Bounds.Position;float center=(cameraPose*f.Bounds.GetCenter()).X;var r=new Rect2(center-40,foot.Y-33,80,25);
        HPanel(r,new Color("12182be6"),new Color("b89b6e77"));
        void Bar(int cur,int max,float y,Color col,string label)
        {LabelAt(label,r.Position.X+4,r.Position.Y+y+4,10,col,17);var a=new Rect2(r.Position.X+24,r.Position.Y+y,51,4);
            if(label=="PV")HealthGauge.Paint(this,a,cur,max,c.Guard);
            else{DrawRect(a,new Color("344053"));DrawRect(new Rect2(a.Position,new Vector2(a.Size.X*Mathf.Clamp(cur/(float)Math.Max(1,max),0,1),4)),col);}}
        int hp=life.GetValueOrDefault(c.Id,c.CurrentVitality);
        Bar(hp,c.MaxVitality,5,HealthGauge.Ink(hp,c.MaxVitality),"PV");Bar(c.Mana,c.MaxMana,15,HorizonLayout.Mp,"PM");
    }
    private void HorizonEnemyDetails()
    {
        var blocked=new List<Rect2>{HorizonLayout.SideDock(true),HorizonLayout.SideDock(false)};
        foreach(var seat in seats.Where(s=>!s.Ally && life.GetValueOrDefault(s.Id)>0).OrderBy(s=>frames[s.Id].Foot.Y))
        {
            var c=roster.Single(u=>u.Combatant.Id==seat.Id).Combatant;var f=frames[seat.Id];var top=cameraPose*f.Bounds.Position;float x=(cameraPose*f.Bounds.GetCenter()).X;
            bool gauge=CanRevealEnemyGauge(c)&&(HorizonRecipients.Contains(c.Id)||keyboardTarget==c.Id||Input.IsKeyPressed(Key.Shift));
            float y=top.Y-11;
            if(gauge)
            {
                // Independent areas preserve the resource even when a long name needs an ellipsis.
                var value=$"{c.CurrentVitality} PV";
                float valueWidth=MathF.Ceiling(ThemeDB.FallbackFont.GetStringSize(value,fontSize:NativeTypography.Compact).X)+10;
                float nameWidth=MathF.Ceiling(serif.GetStringSize(c.DisplayName,fontSize:NativeTypography.Compact).X);
                float width=Mathf.Clamp(nameWidth+valueWidth+22,174,330);
                var r=new Rect2(Mathf.Clamp(x-width/2,8,Canvas.X-width-8),y-34,width,31);HPanel(r,new Color("111426e6"),new Color("b89b6e77"));
                LabelAt(c.DisplayName,r.Position.X+6,r.Position.Y+15,14,ink,r.Size.X-valueWidth-20,false,true);
                LabelAt(value,r.End.X-valueWidth-6,r.Position.Y+15,14,ink,valueWidth,true);
                float guardWidth=c.Guard>0?34:0;
                HealthGauge.Paint(this,new Rect2(r.Position.X+24,r.End.Y-6,r.Size.X-48-guardWidth,4),c.CurrentVitality,c.MaxVitality,c.Guard);
                if(c.Guard>0)LabelAt($"◇ {c.Guard}",r.End.X-55,r.End.Y-2,10,HealthGauge.GuardInk,50,true,true);
                blocked.Add(r);y=r.Position.Y-6;
            }
            var status=HorizonOrdered(c);if(status.Length==0)continue;
            // Exactly four debuffs and four buffs fit when both groups are present.
            var rows=new[]{status.Where(e=>!HorizonBeneficial(e)).ToArray(),status.Where(HorizonBeneficial).ToArray()}.Where(a=>a.Length>0).ToArray();
            float w=HorizonLayout.X(55),gap=HorizonLayout.X(5),h=HorizonLayout.X(29);int max=4;
            var total=new Vector2(max*(w+gap)-gap,rows.Length*(h+4));
            var r0=new Rect2(Mathf.Clamp(x-total.X/2,8,Canvas.X-total.X-8),y-total.Y,total.X,total.Y);
            // Raise only if another tray/card would overlap. Preserve attachment to the same unit.
            for(int tries=0;tries<8&&blocked.Any(b=>b.Intersects(r0));tries++)r0.Position-=new Vector2(0,total.Y+4);
            if(r0.Position.Y<65)r0.Position=new Vector2(r0.Position.X,65);
            blocked.Add(r0);
            for(int row=0;row<rows.Length;row++)
            {
                var entries=rows[row];int count=entries.Length>max?max-1:entries.Length;float xx=r0.GetCenter().X-(Math.Min(max,entries.Length)*(w+gap)-gap)/2;
                for(int j=0;j<count;j++) HorizonChip(c,entries[j],new Rect2(xx+j*(w+gap),r0.Position.Y+row*(h+4),w,h));
                if(entries.Length>count)HorizonChip(c,null,new Rect2(xx+count*(w+gap),r0.Position.Y+row*(h+4),w,h),entries.Length-count);
            }
        }
    }
    private void HorizonTargetPanel()
    {
        if(selection is not {} choice || Active is not {} actor)return;
        var target=roster.FirstOrDefault(u=>u.Combatant.Id==keyboardTarget);var skill=actor.Combatant.Skills.FirstOrDefault(s=>s.Key==choice.Order.Key);var art=actor.Arts?.FirstOrDefault(a=>a.Key==choice.Order.Key);
        var forecast=choice.Previews?.FirstOrDefault(p=>p.TargetId==keyboardTarget);var item=choice.Order.Item is Guid itemId?view.UsableBattleItems.FirstOrDefault(i=>i.ItemId==itemId):null;
        int? mana=forecast?.EffectiveManaCost??art?.ManaCost??skill?.EffectiveManaCost??skill?.ManaCost;
        var magnitude=skill!=null?SkillCardMagnitude.Lines(skill.Magnitude):[];
        var desc=item!=null?BattleItemEffect(item):art?.Description??(skill!=null?BattleSkillDescriptions.WithoutBasePower(view.SkillDescriptions?.GetValueOrDefault(skill.Key)??SkillSummary(skill),skill.Magnitude?.BasePower):"Choisir la cible de l’attaque.");
        float x=HorizonLayout.Margin+16,w=380;
        var description=HorizonWrapDescription(desc,w);
        var r=HorizonLayout.TargetPanel(magnitude.Length,description.Length);dock=r;
        float top=HorizonLayout.Bottom-r.Size.Y*HorizonLayout.Design.Y/HorizonLayout.Logical.Y;
        HPanel(r,HorizonLayout.Glass,HorizonLayout.GlassBorder);
        HText("CIBLAGE"+(skill!=null?" · "+BattleDossierPanel.Register(skill.EmotionalRegister).ToUpperInvariant():"")+(mana.HasValue?$" · {mana} PM":""),x,top+22,15,HorizonLayout.Gold,w);
        var icon=item!=null?ExpeditionUi.Icon(item.DefinitionKey):HorizonSkillIcon(choice.Order.Key,skill?.EmotionalRegister??"neutral");if(icon!=null)DrawTextureRect(icon,HR(x,top+32,36,36),false);
        HText(hint,x+47,top+59,26,HorizonLayout.Gold,w-47,false,true);
        DrawLine(HP(x,top+74),HP(x+w,top+74),HorizonLayout.GlassBorder);
        for(int i=0;i<magnitude.Length;i++)HText(magnitude[i],x,top+95+i*19,15,i==0?muted:ink,w);
        for(int i=0;i<description.Length;i++)
            HText(description[i],x,top+HorizonLayout.TargetDescriptionY(magnitude.Length)+i*19,15,ink,w);
        string targets=HorizonRecipients.Count>1?$"{HorizonRecipients.Count} cibles concernées":target?.Combatant.DisplayName??"Cible";
        float recipientY=top+HorizonLayout.TargetRecipientY(magnitude.Length,description.Length);
        HText(targets,x,recipientY,16,ink,w);
        HText("Clic sur la cible / Entrée : lancer",x,recipientY+20,13.7f,NativeUi.ShortcutInk,w);
    }
    private static string[] HorizonWrapDescription(string description,float width)
    {
        var font=ThemeDB.FallbackFont;int size=HorizonLayout.Font(15);float max=HorizonLayout.X(width);
        var lines=new List<string>();string line="";
        foreach(var word in description.Replace('\n',' ').Split(' ',StringSplitOptions.RemoveEmptyEntries))
        {
            string next=line.Length==0?word:line+" "+word;
            if(font.GetStringSize(next,fontSize:size).X>max&&line.Length>0){lines.Add(line);line=word;}
            else line=next;
        }
        if(line.Length>0)lines.Add(line);
        if(lines.Count>5)
        {
            string last=lines[4];
            while(last.Length>0&&font.GetStringSize(last+" […]",fontSize:size).X>max)last=last[..^1].TrimEnd();
            lines[4]=last+" […]";lines.RemoveRange(5,lines.Count-5);
        }
        return lines.Count==0?[""]:lines.ToArray();
    }
    private void HorizonReadyHud()
    {
        portraitTargets.Clear();HorizonTimeline();HorizonParty();HorizonActiveGauge();HorizonEnemyDetails();
        if(panel=="target"){HorizonTargetPanel();return;}
        if(panel=="items"){DrawBattleItems();return;}
        if(panel=="move"){DrawRanks();return;}
        if(panel is "skills" or "arts" or "register" or "art-direction" or "mobile")
        {
            HPanel(dock,HorizonLayout.Glass,HorizonLayout.GlassBorder);LabelAt(heading,dock.Position.X+12,dock.Position.Y+24,18,gold,dock.Size.X-24,false,true);

        }
        if(TutorialAction!=null&&!HorizonModalOpen){HPanel(new Rect2(430,775,800,55),new Color("111426e6"));LabelAt(TutorialTitle(),442,797,16,gold,780);LabelAt(TutorialInstruction(),442,817,15,ink,780);}
        if(hint!=""&&panel==""){HPanel(HR(25,754,292,24),HorizonLayout.Glass);HText(hint,32,772,13,HorizonLayout.Gold,278);}
    }
}
