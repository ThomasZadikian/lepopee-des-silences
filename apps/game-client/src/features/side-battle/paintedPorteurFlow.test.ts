import {describe,expect,it} from 'vitest';
import type {TacticalImpactDto} from '../combat/types/combatContracts';
import {paintBattleBeat,type PaintedBeat} from './paintedFxTracks';
import {porteurFlow,porteurFlowFrame} from './paintedPorteurFlow';
import {counterGuardRiposteKey,delayedRiposteKey,secondRiposteKey} from './porteurTalentEffects';

const a={x:22,groundX:23,y:31,feet:53,fxScale:1.04};
const b={x:73,groundX:74,y:30,feet:49,fxScale:.85};
const points={p:a,enemy:b};
function beat(ordinal:0|1|2=0,mod:Partial<TacticalImpactDto>={}):PaintedBeat{
  return {id:ordinal+1,start:100,event:{kind:'Skill',skillKey:'skill.porteur.rafale',skillName:'Rafale',actorId:'p',
    actorName:'Porteur',targetId:'enemy',impacts:[{combatantId:'enemy',vitalityDelta:12,defeated:false,missed:false,...mod}]},
    pose:{actor:'p',target:'enemy',action:'strike',message:'',timing:{contactMs:245,durationMs:455},
      porteurArt:{variant:'rafale',contactIds:['enemy'],beat:ordinal}}};
}
describe('Porteur pilot visual choreography',()=>{
  it('distinguishes all three Rafale poses without inventing a hit before reveal',()=>{
    for(const n of [0,1,2] as const) {
      const flow=porteurFlow(beat(n))!;
      expect(flow.asset).toBe(['arc','back','finish'][n]);
      expect(porteurFlowFrame(flow,points,points,270)?.ribbon.length).toBeGreaterThan(15);
      expect(porteurFlowFrame(flow,points,points,340)?.contact).toBeUndefined();
      expect(porteurFlowFrame(flow,points,points,340)?.pale).toBe('');
    }
  });
  it('draws distinct hit, absorption and evasion (no cut) from the exact recipient',()=>{
    const reveal={targetId:'enemy',step:0,at:345};
    for(const [mod,kind] of [
      [{},'hit'],[{vitalityDelta:0,guardAbsorbed:3},'guard'],[{vitalityDelta:0,dodged:true},'avoid'],
    ] as const){
      const flow=porteurFlow({...beat(1,mod),impact:reveal})!;
      const visible=porteurFlowFrame(flow,points,points,380)!;
      expect(visible.contact).toBe(kind);
      expect(visible.pale.startsWith('M')).toBe(kind==='hit');
      expect(porteurFlowFrame(flow,points,points,770)?.contact).toBeUndefined();
    }
    const faux = porteurFlow({...beat(1,{sharedProtectionFor:['ally']}),impact:reveal})!;
    expect(porteurFlowFrame(faux,points,points,380)?.contact).toBeUndefined();
  });
  it('does not also paint a Rafale swing on the Porteur when Déchaîné is revealed',()=>{
    const raw=beat(0,{combatantId:'p',vitalityDelta:0,
      appliedEffects:[{key:'porteur.rafale.dechaine',name:'Déchaîné',kind:'Buff'}]});
    const self={...raw,impact:{targetId:'p',step:0,at:345}};
    expect(paintBattleBeat(self,[],[],true).some(t=>t.module==='arc')).toBe(false);
  });
  it('keeps canonical ripostes distinct, ignores unrelated swings',()=>{
    for(const [index,key] of [counterGuardRiposteKey,secondRiposteKey,delayedRiposteKey].entries()){
      const raw=beat();
      const f=porteurFlow({...raw,event:{...raw.event,skillKey:key},pose:{...raw.pose,porteurArt:undefined}});
      expect(f).toMatchObject({variant:'riposte',ordinal:index});
    }
    const raw=beat();
    expect(porteurFlow({...raw,event:{...raw.event,skillKey:'skill.training.sword'},pose:{...raw.pose,porteurArt:undefined}})).toBeUndefined();
  });
  it('projects a leaping ribbon toward the real target, with landing pinned after contact',()=>{
    const raw=beat();
    const jump={...raw,pose:{...raw.pose,timing:{contactMs:780,durationMs:1440},porteurArt:{variant:'bond' as const,contactIds:['enemy']}}};
    const f=porteurFlow(jump)!;
    const frame=porteurFlowFrame(f,points,points,650)!;
    expect(frame.ribbon.length).toBeGreaterThan(80);
    expect(frame.seam.length).toBeGreaterThan(60);
    expect(frame.contact).toBeUndefined();
    const landing=porteurFlowFrame(porteurFlow({...jump,impact:{targetId:'enemy',step:0,at:880}})!,points,points,940)!;
    expect(landing.ground).toEqual({x:740,y:294});
    expect(landing.contact).toBe('hit');
  });
});
