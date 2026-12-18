import {describe,expect,it} from 'vitest';
import type {Fighter} from './battle';
import { compassionFlow, judgementCrest, judgementDestination } from './paintedManeFlow';
import { paintBattleBeat, type PaintedBeat } from './paintedFxTracks';
const unit = (id:string,side:Fighter['side'],rank:Fighter['rank'],hp=80):Fighter =>
  ({id,name:id,side,rank,hp,maxHp:100,figure:'mane-canon'});
const roster=[unit('mané','ally','middle'), unit('mina','ally','front'), unit('veilleur','enemy','front'),
  unit('echo','enemy','back'),unit('sentinelle','enemy','back',0)];
const anchors={
  'mané':{x:21,groundX:20,y:33,feet:53},
  mina:{x:31,groundX:32,y:44,feet:63},
  veilleur:{x:68,groundX:67,y:34,feet:55},
  echo:{x:83,groundX:81,y:31,feet:46},
};
function judgement():PaintedBeat {
  return{ id:1,start:100,event:{kind:'Skill',skillKey:'skill.mane.judgement',skillName:'Jugement',actorId:'mané',actorName:'Mané',
    impacts:[{combatantId:'mina',vitalityDelta:-18,missed:false,defeated:false},{combatantId:'veilleur',vitalityDelta:25,missed:false,defeated:false},
      {combatantId:'echo',vitalityDelta:19,missed:false,defeated:false}]},
    pose:{actor:'mané',target:'mina',action:'strike',message:'',timing:{contactMs:980,durationMs:1740}}};
}
describe('Mané: preparation, travel and result',()=>{
  it('sends the wave past the distant enemy even when the first label is a friendly heal',()=>{
    const beat=judgement();
    const [wave]=paintBattleBeat(beat,roster,[],true);
    expect(wave).toMatchObject({module:'wave',source:'mané',target:'echo',duration:980});
    const steps=[.05,.26,.45,.67,.87].map(p=>judgementCrest(wave,anchors,p)!);
    expect(steps[0].center[0]).toBe(200);
    expect(steps[1].center[0]).toBeLessThan(320);
    expect(steps[3].center[0]).toBeGreaterThan(650);
    expect(steps[4].center[0]).toBeGreaterThan(anchors.echo.groundX * 10);
    expect(steps[3].halfSpan).toBeGreaterThan(steps[1].halfSpan+25);
    expect(steps[3].present).toBeGreaterThan(.6);
    expect(judgementCrest(wave,anchors,1)?.present).toBe(0);
  });
  it('follows cast and reveal clocks separately without additional readouts',()=>{
    const start=judgement();
    const r=(targetId:string,step:number)=>paintBattleBeat({...start,settled:1080,impact:{targetId,step,at:1080+step*900}},roster,[],true)
      .map(x=>[x.module,x.target,x.phase,x.start]);
    expect(r('mina',0)).toEqual([['wave','echo','cast',100],['lily','mina','impact',1080]]);
    expect(r('veilleur',1)).toEqual([['wave','echo','cast',100],['ruby','veilleur','impact',1980]]);
    expect(r('echo',2)).toEqual([['wave','echo','cast',100],['ruby','echo','impact',2880]]);
  });
  it('mirrors the arena projection for a caster on the right, and does not choose dead units',()=>{
    expect(judgementDestination(roster,'mané')).toBe('echo');
    expect(judgementDestination(roster,'echo')).toBe('mané');
    const crest=judgementCrest({source:'echo',target:'mané'},anchors,.90);
    expect(crest?.side).toBe(-1);
    expect(crest?.center[0]).toBeLessThan(200);
  });
  it('only adds the healing ribbon on a positive recorded heal to the selected recipient',()=>{
    const raw=judgement();
    const beat={...raw,event:{...raw.event,skillKey:'skill.mane.compassion', impacts:[raw.event.impacts[0]]}};
    const [bud]=paintBattleBeat(beat,roster,[],true);
    expect(bud).toMatchObject({module:'bud',target:'mina',maneFlow:'healing',duration:980});
    const flow=compassionFlow(bud,anchors,.60)!;
    expect(flow.at(flow.t)[0]).toBeGreaterThan(flow.a[0]);
    expect(flow.alpha).toBeGreaterThan(.5);
    expect(paintBattleBeat({...beat,event:{...beat.event,impacts:[{...beat.event.impacts[0],vitalityDelta:0}]}},roster,[],true)[0]?.maneFlow).toBeUndefined();
  });
});

it('sends thorns only for a confirmed offensive Compassion', () => {
  const b = judgement();
  b.event.skillKey = 'skill.mane.compassion';
  b.pose.target = 'veilleur';
  const launch = () => paintBattleBeat(b, roster, [], true)[0]?.maneFlow;
  expect(launch()).toBe('thorns');
  const dodge = {...b, event:{...b.event, impacts:b.event.impacts.map(hit => ({...hit, dodged:true}))}};
  expect(paintBattleBeat(dodge, roster, [], true)[0]?.maneFlow).toBeUndefined();
});
