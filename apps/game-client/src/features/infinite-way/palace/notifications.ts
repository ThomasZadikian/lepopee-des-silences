import type { PalaceView } from './palaceLife'

export type Signal = { id:string; priority:number; text:string; offer?:string }
export function signals(view:PalaceView, instance:string, previous:PalaceView|undefined):Signal[] {
  const result:Signal[] = []
  if (!previous && view.theme !== 'ordinaire') result.push({id:instance+'.arrival',priority:1,text:view.notice})
  if (previous && view.nuance && previous.nuance!==view.nuance)
    result.push({id:instance+'.nuance.'+view.nuance,priority:1,text:'Le Palais est contrarié.'})
  const offers = view.offers.filter(o=>!previous?.offers.some(p=>p.id===o.id))
  for (const offer of offers) {
    if (offer.id.endsWith('Talk') || offer.id==='start' || offer.id==='buffet' || offer.id==='music') continue
    result.push({id:instance+'.'+offer.id,offer:offer.id,priority:offer.id==='fire'||offer.id==='vision'?3:2,text:offer.title})
  }
  if (previous && view.history.length>previous.history.length)
    result.push({id:instance+'.answer.'+view.history.length,priority:2,text:view.history.at(-1)!})
  return result
}
export function enqueue(queue:Signal[],incoming:Signal[],view:PalaceView):Signal[] {
  const active = [...queue,...incoming].filter(s=>!s.offer || view.offers.some(o=>o.id===s.offer))
  return Array.from(new Map(active.map(s=>[s.id,s])).values()).sort((a,b)=>b.priority-a.priority).slice(0,3)
}
