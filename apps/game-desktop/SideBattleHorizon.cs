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
    private CombatantStatusEffectDto[] HorizonOrdered(CombatantRuntimeDto c)=>c.StatusEffects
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
            DrawTextureRect(HorizonStatusIcon(e),new Rect2(r.Position+new Vector2(2,2),new Vector2(21,r.Size.Y-4)),false);
            LabelAt("×"+Math.Max(1,e.Stacks),r.Position.X+22,r.Position.Y+12,12,ink,r.Size.X-22);
            LabelAt(HorizonTicks(e),r.Position.X+22,r.End.Y-2,10,muted,r.Size.X-23);
        }
        if(StatusAvailable)statusHits.Add(new(c.Id,e?.Key,r));
    }
    private void HorizonParty()
    {
        var ordered=party.OrderBy(u=>u.Combatant.SourceDefinitionKey switch{"character.player.self"=>0,"character.thomas"=>1,"character.mina"=>2,"character.mane"=>3,_=>4}).ToArray();
        for(int i=0;i<ordered.Length;i++)
        {
            var u=ordered[i];var c=u.Combatant;var box=HorizonLayout.Party(i,party.Length);bool current=c.Id==(cue?.ActorId??view.ActiveCombatantId);
            HPanel(box,current?new Color("352c29ca"):new Color("0d1322bd"));
            if(current)DrawLine(box.Position+Vector2.Down*3,new Vector2(box.Position.X,box.End.Y-3),HorizonLayout.Gold,2,true);
            float sx=box.Position.X+9,sy=box.Position.Y+7;float sz=Math.Min(52,box.Size.Y-25);
            var portrait=new Rect2(sx,sy,sz,sz);Portrait(c.Id,portrait,current);portraitTargets.Add((c.Id,box));
            float x=portrait.End.X+8,w=box.End.X-x-8;
            LabelAt(c.DisplayName,x,sy+17,21,current?HorizonLayout.Gold:HorizonLayout.Ink,w-35,false,true);
            if(c.Guard>0)LabelAt("◇ "+c.Guard,box.End.X-42,sy+16,12,gold,41,true);
            void Bar(float y,int number,int maximum,Color col,string label)
            {
                float width=Math.Max(25,w-78);LabelAt(label,x,y+5,10,col,22);
                DrawRect(new Rect2(x+25,y,width,4),new Color("344053"));DrawRect(new Rect2(x+25,y,width*Mathf.Clamp(number/(float)Math.Max(1,maximum),0,1),4),col);
                LabelAt($"{number}/{maximum}",x+29+width,y+6,11,HorizonLayout.Ink,w-width-29,true);
            }
            int hp=life.GetValueOrDefault(c.Id,c.CurrentVitality);Bar(sy+25,hp,c.MaxVitality,HorizonLayout.Hp,"PV");
            int mana=c.Mana;
            if(phase=="action"&&hit&&cue?.ActorId==c.Id&&!cue.Automatic&&cue.Kind==TacticalCombatEventDto.SkillKind&&!queue.Any(e=>e.ActorId==c.Id&&e.Kind=="Skill"))
                mana=session.View.Allies.FirstOrDefault(u=>u.Combatant.Id==c.Id)?.Combatant.Mana??mana;
            Bar(sy+40,mana,c.MaxMana,HorizonLayout.Mp,"PM");
            var states=HorizonOrdered(c);float cw=HorizonLayout.X(55),gap=HorizonLayout.X(5);int cols=Math.Max(1,(int)((w+gap)/(cw+gap)));
            int shown=states.Length>cols?Math.Max(0,cols-1):states.Length;
            float y=box.End.Y-HorizonLayout.X(31);for(int j=0;j<shown;j++)HorizonChip(c,states[j],new Rect2(x+j*(cw+gap),y,cw,HorizonLayout.X(28)));
            if(shown<states.Length)HorizonChip(c,null,new Rect2(x+shown*(cw+gap),y,cw,HorizonLayout.X(28)),states.Length-shown);
        }
    }
    private sealed record HorizonLane(Vector2[] Ribbon,Color[] Colors,Vector2 Label,int Rank);
    private readonly Dictionary<bool,HorizonLane[]> horizonLanes=[];
    private HorizonLane[] HorizonLanes(bool soloBoss)
    {
        if(horizonLanes.TryGetValue(soloBoss,out var cached))return cached;
        var lanes=new List<HorizonLane>(6);
        for(int side=0;side<2;side++)for(int rank=0;rank<3;rank++)
        {
            bool ally=side==0;float top=HorizonLayout.RankTop(rank,ally);var color=HorizonLayout.RankColor(rank);
            float[] heights=[top,top+44,842-32,842];float[] alpha=[.03f,.52f,.52f,.03f];
            // Single interpolated ribbon per lane, reused during camera motion.
            // Avoid hundreds of per-frame line draw calls in the native client.
            var vertices=new Vector2[8];var colors=new Color[8];for(int i=0;i<4;i++)
            {
                var c=HorizonLayout.RankPoint(rank,ally,heights[i],soloBoss);vertices[i]=c+Vector2.Left;vertices[7-i]=c+Vector2.Right;
                colors[i]=colors[7-i]=new Color(color,alpha[i]);
            }
            lanes.Add(new(vertices,colors,HorizonLayout.RankPoint(rank,ally,861,soloBoss),rank));
        }
        return horizonLanes[soloBoss]=lanes.ToArray();
    }
    private void HorizonRankLines()
    {
        if(stage==BattleStage.MinaDream)return;
        foreach(var lane in HorizonLanes(HorizonLayout.SoloBoss(seats)))
        {
            DrawPolygon(lane.Ribbon,lane.Colors);
            var rankLabel=new Rect2(lane.Label.X-38,lane.Label.Y-15,76,19);
            DrawRect(rankLabel,new Color("111426c7"));
            LabelAt(HorizonLayout.Name(lane.Rank),lane.Label.X-38,lane.Label.Y,12,new Color(HorizonLayout.RankColor(lane.Rank),.95f),76,true);
        }
    }
    private void HorizonTimeline()
    {
        HPanel(HR(25,15,235,65),new Color("0d1222d7"));
        HText("Tour "+view.RoundNumber.ToString("00"),36,47,33,HorizonLayout.Gold,210,title:true);
        HText(roomName.ToUpperInvariant(),37,67,13,HorizonLayout.Muted,235);
        var living=view.InitiativeOrder.Where(id=>life.GetValueOrDefault(id)>0).ToArray();
        int shown=Math.Min(12,living.Length);
        float timelineWidth=104+shown*50+(living.Length>12?40:0)+(view.NextInitiativeOrder is {Count:>0}?216:0);
        HPanel(HR(278,15,Math.Min(1170,timelineWidth),65),new Color("0d1222d7"));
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
        if(Active is {} a&&phase=="ready")
        {
            HPanel(HR(34,650,445,43),new Color("0d1222d7"));
            HText("À VOUS    "+a.Combatant.DisplayName+" · "+Rank(a.Rank),42,682,24,HorizonLayout.Gold,435,false,true);
        }
    }
    private void HorizonActiveGauge()
    {
        if(phase!="ready"||Active is not {} a||a.Combatant.Side!="Player"||!frames.TryGetValue(a.Combatant.Id,out var f))return;
        var c=a.Combatant;var foot=cameraPose*f.Bounds.Position;float center=(cameraPose*f.Bounds.GetCenter()).X;var r=new Rect2(center-40,foot.Y-33,80,25);
        HPanel(r,new Color("12182be6"),new Color("b89b6e77"));
        void Bar(int cur,int max,float y,Color col,string label)
        {LabelAt(label,r.Position.X+4,r.Position.Y+y+4,10,col,17);var a=new Rect2(r.Position.X+24,r.Position.Y+y,51,4);DrawRect(a,new Color("344053"));DrawRect(new Rect2(a.Position,new Vector2(a.Size.X*Mathf.Clamp(cur/(float)Math.Max(1,max),0,1),4)),col);}
        Bar(life.GetValueOrDefault(c.Id,c.CurrentVitality),c.MaxVitality,5,HorizonLayout.Hp,"PV");Bar(c.Mana,c.MaxMana,15,HorizonLayout.Mp,"PM");
    }
    private void HorizonEnemyDetails()
    {
        var blocked=new List<Rect2>{HorizonLayout.R(1548,590,346,460),HorizonLayout.R(34,535,450,505)};
        foreach(var seat in seats.Where(s=>!s.Ally && life.GetValueOrDefault(s.Id)>0).OrderBy(s=>frames[s.Id].Foot.Y))
        {
            var c=roster.Single(u=>u.Combatant.Id==seat.Id).Combatant;var f=frames[seat.Id];var top=cameraPose*f.Bounds.Position;float x=(cameraPose*f.Bounds.GetCenter()).X;
            bool gauge=CanRevealEnemyGauge(c)&&(HorizonRecipients.Contains(c.Id)||keyboardTarget==c.Id||Input.IsKeyPressed(Key.Shift));
            float y=top.Y-11;
            if(gauge)
            {
                var r=new Rect2(Mathf.Clamp(x-87,8,Canvas.X-180),y-34,174,31);HPanel(r,new Color("111426e6"),new Color("b89b6e77"));
                bool concealed=c.SourceDefinitionKey==Leds.GameEngine.Domain.Runs.Run.HallExitGuardEnemyKey;
                LabelAt(c.DisplayName+(concealed?" · ??? PV":$" · {c.CurrentVitality} PV"),r.Position.X+3,r.Position.Y+15,14,ink,r.Size.X-6,true,true);
                if(!concealed){float frac=Mathf.Clamp(c.CurrentVitality/(float)Math.Max(1,c.MaxVitality),0,1);DrawRect(new Rect2(r.Position.X+24,r.End.Y-6,r.Size.X-48,4),new Color("344053"));DrawRect(new Rect2(r.Position.X+24,r.End.Y-6,(r.Size.X-48)*frac,4),HorizonLayout.Hp);}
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
        var r=HorizonLayout.Action;HPanel(r,new Color("0c1121f4"),new Color("e4bb7880"));
        HText("CIBLAGE"+(skill!=null?" · "+BattleDossierPanel.Register(skill.EmotionalRegister).ToUpperInvariant():"")+(mana.HasValue?$" · {mana} PM":""),58,809,14,HorizonLayout.Gold,398);
        var icon=item!=null?ExpeditionUi.Icon(item.DefinitionKey):HorizonSkillIcon(choice.Order.Key,skill?.EmotionalRegister??"neutral");if(icon!=null)DrawTextureRect(icon,HR(58,824,48,48),false);
        HText(hint,118,855,30,HorizonLayout.Gold,320,false,true);
        var magnitude=skill!=null?SkillCardMagnitude.Lines(skill.Magnitude):[];
        if(magnitude.Length>0){HText(magnitude[0],58,883,15,muted,392);if(magnitude.Length>1)HText(magnitude[1],58,904,15,ink,392);}
        var desc=item!=null?BattleItemEffect(item):art?.Description??(skill!=null?BattleSkillDescriptions.WithoutBasePower(view.SkillDescriptions?.GetValueOrDefault(skill.Key)??SkillSummary(skill),skill.Magnitude?.BasePower):"Choisir la cible de l’attaque.");
        var clean=desc.Replace('\n',' ');var words=clean.Split(' ',StringSplitOptions.RemoveEmptyEntries);float descY=magnitude.Length>1?925:908;string line="";int rows=0;foreach(var word in words){string next=line.Length==0?word:line+" "+word;if(ThemeDB.FallbackFont.GetStringSize(next,fontSize:HorizonLayout.Font(15)).X>HorizonLayout.X(390)&&line.Length>0){HText(line,58,descY+rows*18,15,ink,390);rows++;line=word;if(rows>=2)break;}else line=next;}if(rows<2&&line.Length>0)HText(line,58,descY+rows*18,15,ink,390);
        string targets=HorizonRecipients.Count>1?$"{HorizonRecipients.Count} cibles concernées":target?.Combatant.DisplayName??"Cible";
        HText(targets,58,962,16,ink,388);
        HText("Clic sur la cible / Entrée : lancer",58,991,16,HorizonLayout.Gold,390);
    }
    private void HorizonReadyHud()
    {
        portraitTargets.Clear();HorizonTimeline();HorizonParty();HorizonActiveGauge();HorizonEnemyDetails();
        if(panel=="target"){HorizonTargetPanel();return;}
        if(panel=="items"){DrawBattleItems();return;}
        if(panel=="move"){DrawRanks();return;}
        if(panel is "skills" or "arts" or "register" or "art-direction" or "mobile")
        {
            HPanel(dock,new Color("0c1121ed"),new Color("e4bb7870"));LabelAt(heading,dock.Position.X+12,dock.Position.Y+24,18,gold,dock.Size.X-24,false,true);
            if(reading!=null&&actionCards.TryGetValue(reading,out var card))
            {
                // Do not open a second card over the arena. Full description stays
                // in the left targeting panel; the list footer carries a compact summary.
                LabelAt(card.Cost,dock.Position.X+12,dock.End.Y-22,13,HorizonLayout.Mp,dock.Size.X-24);
                if(card.Magnitudes is {Length:>0})LabelAt(string.Join(" · ",card.Magnitudes),dock.Position.X+12,dock.End.Y-6,13,muted,dock.Size.X-24);
            }
        }
        if(TutorialAction!=null&&!HorizonModalOpen){HPanel(new Rect2(430,775,800,55),new Color("111426e6"));LabelAt(TutorialTitle(),442,797,16,gold,780);LabelAt(TutorialInstruction(),442,817,15,ink,780);}
        if(hint!=""&&panel==""){HPanel(HR(34,624,445,24),new Color("0d1222d7"));HText(hint,42,643,15,HorizonLayout.Gold,425);}
    }
}
