import {expect, it} from 'vitest';
import {entrance,sites,approach,path,walkable,distance} from './camp';
it('reaches every interaction and returns around obstacles',()=>{
  const points=[entrance,...sites.map(approach),{x:944,y:296},{x:160,y:840}];
  for(const a of points) for(const b of points){
    if(a===b) continue;
    const steps=path(a,b);
    expect(steps.length,JSON.stringify([a,b])).toBeGreaterThan(0);
    expect(steps.every(walkable)).toBe(true);
    expect(distance(steps.at(-1)!,b)).toBeLessThan(6);
  }
});
it('keeps actors off the fire, tents, stalls and rock faces',()=>{
  for (const [x,y] of [[830,520],[241,331],[1340,558],[1070,282],[930,500],[-1,780]] as const)
    expect(path(entrance,{x,y})).toEqual([]);
});
it('offers a clear approach throughout the basket route',()=>{
  for(let i=0;i<=150;i++){
    const trail={x:1130+i,y:415-i*94/150};
    expect(walkable(trail),JSON.stringify(trail)).toBe(true);
    expect(walkable({x:trail.x-74,y:trail.y+49}),JSON.stringify(trail)).toBe(true);
  }
});
