using Godot;
using Leds.GameEngine.Domain.Combats.Tactical;

public partial class SideBattle
{
    // Presentation consumes the same contact/impact boundary as the existing
    // battle replay. These pigment fragments/filaments never decide effects.
    void DrawAnnexEffects(bool persistent)
    {
        if(stage!=BattleStage.AnnexEncounter)return;
        if(persistent)
        {
            foreach(var seat in seats.Where(s=>s.Figure=="lithophage"&&life.GetValueOrDefault(s.Id)>0))
            {
                var unit=roster.FirstOrDefault(u=>u.Combatant.Id==seat.Id);
                var stacks=unit?.Combatant.StatusEffects.Where(e=>e.Key is AnnexEnemySkills.StonePhysical or AnnexEnemySkills.StoneMagic or AnnexEnemySkills.Claw).Sum(e=>e.Magnitude/2)??0;
                if(stacks==0||unit is null||BattleStatusPaint.Selected(unit.Combatant.StatusEffects,visualClock)!=BattleStatusPaint.Mark.Stone||!frames.TryGetValue(seat.Id,out var frame))continue;
                for(int i=0;i<Math.Min(stacks,12);i++)
                {
                    float a=i*2.39996f+(reduced?0:visualClock*.35f);
                    var center=frame.Foot+new Vector2(Mathf.Cos(a)*frame.Bounds.Size.X*.40f,-frame.Bounds.Size.Y*(.42f+.18f*Mathf.Sin(a)));
                    Fragment("lithophage",center,17+(i%3)*3,1,i);
                }
            }
            return;
        }
        if(phase!="action"||cue?.SkillKey is not string key||!AnnexEnemySkills.IsSkill(key)||
            elapsed>=motionDuration||!frames.TryGetValue(cue.ActorId,out var source))return;
        float t=Mathf.Clamp(elapsed/Math.Max(.01f,motionDuration),0,1);
        float contact=Mathf.Clamp(elapsed/Math.Max(.01f,contactAt),0,1);
        float tail=1-Mathf.SmoothStep(contactAt,motionDuration,elapsed);
        var from=source.Bounds.GetCenter()+Offset(cue.ActorId);
        foreach(var id in cue.Impacts.Select(i=>i.CombatantId).Distinct())
        {
            if(!frames.TryGetValue(id,out var target))continue;
            var at=target.Bounds.GetCenter()+Offset(id);
            if(key is AnnexEnemySkills.Mend or AnnexEnemySkills.Paste)
            {
                for(int i=0;i<8;i++)
                {
                    float a=i*Mathf.Tau/8+(reduced?0:t*.9f);
                    var pos=at+new Vector2(Mathf.Cos(a),Mathf.Sin(a)*.64f)*(1-contact)*target.Bounds.Size.X*.60f;
                    Fragment("porcelaire",pos,19+(i%3)*4,tail,i);
                }
            }
            else if(key is AnnexEnemySkills.Shard or AnnexEnemySkills.Stones)
            {
                var point=from.Lerp(at,contact)-new Vector2(0,Mathf.Sin(contact*Mathf.Pi)*(reduced?0:42));
                int number=key==AnnexEnemySkills.Shard?1:6;
                for(int i=0;i<number;i++)Fragment(key==AnnexEnemySkills.Shard?"porcelaire":"lithophage",
                    point+new Vector2((i%3-1)*12,(i/3-.5f)*14),key==AnnexEnemySkills.Shard?42:22,tail,i);
            }
            else if(key is AnnexEnemySkills.Thread or AnnexEnemySkills.Silk or AnnexEnemySkills.Fork or AnnexEnemySkills.Gold)
            {
                var color=key==AnnexEnemySkills.Gold?new Color(.98f,.77f,.31f,tail*.94f):new Color(.85f,.79f,.68f,tail*.8f);
                for(int i=0;i<6;i++)
                {
                    var path=new Vector2[25];
                    for(int j=0;j<path.Length;j++)
                    {
                        float f=j/(float)(path.Length-1),q=f*contact;
                        path[j]=from.Lerp(at,q)+new Vector2(0,Mathf.Sin(q*11+i*1.1f+t*4)*(8+i*4)*Mathf.Sin(q*Mathf.Pi));
                    }
                    DrawPolyline(path,new Color(color,.34f*tail),7,true);DrawPolyline(path,color,2.4f,true);
                }
            }
            else if(key==AnnexEnemySkills.Toxic)
            {
                for(int i=0;i<8;i++)
                {
                    var point=from.Lerp(at,contact)+new Vector2(Mathf.Cos(i*2.4f)*19,Mathf.Sin(i*2.4f)*12);
                    Fragment("porcelaire",point,18,tail,i,new Color(.53f,.78f,.36f));
                }
            }
            else if(key is AnnexEnemySkills.Tunnel or AnnexEnemySkills.Emerge)
            {
                var ground=key==AnnexEnemySkills.Tunnel?source.Foot:target.Foot;
                for(int i=0;i<9;i++)
                {
                    float a=i*Mathf.Tau/9;
                    Fragment("lithophage",ground+new Vector2(Mathf.Cos(a)*55,Mathf.Sin(a)*21)*t-new Vector2(0,Mathf.Sin(t*Mathf.Pi)*18),17,tail,i);
                }
            }
        }
    }

    void Fragment(string figure,Vector2 position,float size,float alpha,int index,Color? tone=null)
    {
        var tex=Tex("combat-fx/annex/"+figure+"-fragments.webp");
        var cell=new Rect2((index%4)*48,0,48,48);
        var color=tone??Colors.White;color.A*=Mathf.Clamp(alpha,0,1);
        DrawTextureRectRegion(tex,new Rect2(position-new Vector2(size,size)*.5f,new Vector2(size,size)),cell,color);
    }
}
