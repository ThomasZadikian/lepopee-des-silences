import type { BattleAnchors } from './formation';
import type { PaintedBeat } from './paintedFxTracks';
import { counterGuardRiposteKey, delayedRiposteKey, secondRiposteKey } from './porteurTalentEffects';

export type PorteurFlowVariant = 'bond' | 'rank-bond' | 'rafale' | 'riposte';
const ripostes = new Set([counterGuardRiposteKey,delayedRiposteKey,secondRiposteKey]);
const clip=(t:number)=>Math.min(1,Math.max(0,t));
const ease=(t:number)=>{const a=clip(t);return a*a*(3-2*a);};
type Result = 'hit'|'guard'|'avoid';
export function porteurFlow(beat: PaintedBeat | undefined | null) {
  if (!beat) return;
  const { event,pose,impact }=beat;
  const timing=pose.timing;
  if (!timing) return;
  const skill=event.skillKey;
  const variant:PorteurFlowVariant|undefined=pose.porteurArt?.variant
    ?? (skill && ripostes.has(skill) ? 'riposte' : undefined);
  if (!variant) return;
  const ordinal=variant === 'rafale' ? (pose.porteurArt?.beat ?? 0)
    : skill === secondRiposteKey ? 1 : skill === delayedRiposteKey ? 2 : 0;
  const asset=variant==='bond'||variant==='rank-bond' ? 'land'
    : variant==='riposte' && ordinal===2 ? 'ember'
      : (['arc','back','finish'] as const)[ordinal];
  const recipient=impact?.targetId;
  const raw=recipient?event.impacts.filter(i=>i.combatantId===recipient && recipient!==event.actorId):[];
  let result: Result|undefined;
  const landed=raw.filter(i=>!i.missed&&!i.dodged&&!i.vitalityCapacityOnly&&i.effectiveness!=='Immune'
    && !i.sharedProtectionFor?.length && !i.reflectionCues?.some(c=>c.phase==='return'));
  if (landed.some(i=>i.vitalityDelta>0)) result='hit';
  else if (landed.some(i=>(i.guardAbsorbed??0)>0)) result='guard';
  else if (raw.some(i=>i.dodged||i.missed||i.effectiveness==='Immune')) result='avoid';
  return {variant,ordinal,asset,id:beat.id,actor:event.actorId,target:pose.target,recipient,start:beat.start,
    lead:timing.contactMs, duration:timing.durationMs, result, at:impact?.at};
}
export type PorteurFlow = NonNullable<ReturnType<typeof porteurFlow>>;
type UV={x:number;y:number};
const floor=(p:BattleAnchors[string]):UV=>({x:p.groundX*10,y:p.feet*6});
const torso=(p:BattleAnchors[string]):UV=>({x:p.x*10,y:(p.feet*.48+p.y*.52)*6});
const f=(n:number)=>n.toFixed(2);
const xy=(p:UV)=>`${f(p.x)} ${f(p.y)}`;
const lerp=(a:UV,b:UV,t:number)=>({x:a.x+(b.x-a.x)*t,y:a.y+(b.y-a.y)*t});
function bez(a:UV,b:UV,c:UV,t:number){return lerp(lerp(a,b,t),lerp(b,c,t),t);}
function path(points:UV[]){return 'M'+points.map(xy).join('L');}
export function porteurFlowFrame(flow:PorteurFlow,stable:BattleAnchors,live:BattleAnchors,now:number) {
  const from=stable[flow.actor], into=stable[flow.target], actual=flow.recipient?stable[flow.recipient]:undefined;
  if (!from||!into) return;
  const a=floor(from), b=floor(into);
  const side=Math.sign(b.x-a.x)||1;
  const t=clip((now-flow.start)/Math.max(flow.lead,1));
  const body=torso(live[flow.actor]??from);
  const tail=flow.at==null?0:clip((now-flow.at)/Math.max(125,flow.duration-flow.lead));
  const charge=(1-ease((t-.39)*2.1))*ease(t*5);
  const justBefore=flow.at==null && now-flow.start<flow.lead+130;
  const vaulted=flow.variant==='bond'||flow.variant==='rank-bond';
  const center=actual ? torso(actual):torso(into);
  const depth=actual?.fxScale??into.fxScale??1;
  let ribbon='', seam='', pale='', light=0;
  if(vaulted&&justBefore){
    const fromChest={...a,y:a.y-19}, toChest={...b,x:b.x-side*30,y:b.y-22};
    const apex={x:(a.x+b.x)*.5,y:Math.min(a.y,b.y)-Math.min(168,82+Math.abs(b.x-a.x)*.20)};
    const t2=ease((t-.12)/.88);
    const t1=Math.max(0,t2-.43);
    if(t2>t1){
      const samples=Array.from({length:15},(_,i)=>bez(fromChest,apex,toChest,t1+(t2-t1)*i/14));
      ribbon=path(samples);seam=path(samples.map((q,i)=>({x:q.x,y:q.y+10*Math.sin(i*Math.PI/14)})));
      light=ease((t-.12)*4)*(1-ease((t-.86)/.24))*.88;
    }
  } else if(justBefore) {
    const tilt=[-1,1,.20][flow.ordinal]!;
    const p0={x:body.x-side*30,y:body.y+tilt*24}, p1={x:body.x+side*22,y:body.y+tilt*38};
    const p2={x:body.x+side*(42+flow.ordinal*7),y:body.y-tilt*28};
    const limit=ease((t-.40)/.55);
    if(limit>0){
      const samples=Array.from({length:12},(_,i)=>bez(p0,p1,p2,limit*i/11));
      ribbon=path(samples);light=.73*ease((t-.40)*3)*(1-ease((t-.89)/.18));
    }
  }
  const visibleContact=!!(actual&&flow.at!=null&&now>=flow.at&&tail<1&&flow.result);
  const sx=center.x,sy=center.y;
  if(visibleContact&&flow.result==='hit'){
    const scale=depth*(.72+ease(tail*2)*.50);
    const dir=flow.ordinal===1?-1:1;
    const dy=(flow.ordinal===2?18:46)*scale*dir;
    const dx=(vaulted?76:flow.ordinal===2?88:63)*scale;
    const at=(x:number,y:number)=>xy({x:sx+side*x,y:sy+y});
    pale=`M${at(-dx,dy)} Q${at(dx*.44,dy*.04)} ${at(dx,-dy)} Q${at(dx*.24,dy*.20)} ${at(-dx,dy)}Z`;
  }
  return {a,body,center,side,ribbon,seam,light,charge:justBefore?charge:0,
    contact:visibleContact?flow.result:undefined,ground:actual?floor(actual):b,
    tail,hitFade:visibleContact?1-ease(tail):0,pale};
}
