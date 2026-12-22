import {expect, it} from 'vitest';
import {closeViewObjects,companions,siblings,hizumi,ruin,people,entrance,sites,approach,path,walkable,distance} from './camp';
import {createFormation} from './formation';
it('reaches every interaction and returns around obstacles',()=>{
  const points=[entrance,...sites.map(approach),{x:944,y:296},{x:160,y:840}];
  for(const a of points) for(const b of points){
    if(distance(a,b)===0) continue;
    const steps=path(a,b);
    expect(steps.length,JSON.stringify([a,b])).toBeGreaterThan(0);
    expect(steps.every(walkable)).toBe(true);
    expect(distance(steps.at(-1)!,b)).toBeLessThan(6);
  }
});
it('places each close-view detail on reachable ground',()=>{
  for (const object of closeViewObjects)
    expect(path(entrance,object).length,object.id).toBeGreaterThan(0);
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


it.each([[siblings,hizumi],[hizumi,siblings]])('forms the party starting with $id', (first,last)=>{
  const group=createFormation();
  group.recruit(people[0],entrance);
  expect(group.members).toHaveLength(0);
  for(const hero of companions) expect(walkable(hero),hero.name).toBe(true);
  for(const site of [first,last]){
    const player=approach(site);
    group.recruit(site,player);
    group.recruit(site,player);
    expect(group.ready).toBe(site===last);
    expect(group.members.length).toBe(site===last?3:first===siblings?2:1);
    for(const p of path(player,approach(site===first?last:ruin))){
      group.advance(p,0.06);
      expect(group.members.every(walkable)).toBe(true);
    }
  }
  expect(group.members.map(m=>m.id).sort()).toEqual(['mane','mina','thomas']);
  for(let i=0;i<200;i++) group.advance(approach(ruin),0.05);
  expect(group.members.every(m=>distance(m,approach(ruin))<240)).toBe(true);
});

it('opens a passage behind the left tent without making canvas or crates walkable',()=>{
  const behind = {x:368,y:552};
  const leftOfTent = {x:152,y:600};
  const clearing = {x:520,y:536};
  for (const [a,b] of [[entrance,leftOfTent],[leftOfTent,behind],[behind,clearing],[clearing,entrance]] as const) {
    expect(path(a,b).length, JSON.stringify([a,b])).toBeGreaterThan(0);
  }
  for (const point of [{x:328,y:675},{x:500,y:656},{x:624,y:679},{x:230,y:478},{x:74,y:621}]) {
    expect(walkable(point), JSON.stringify(point)).toBe(false);
  }
});

it('laisse approcher les paniers et la corniche sans suivre leurs contours projetés',()=>{
  for (const point of [{x:1016,y:632},{x:1040,y:632},{x:544,y:736},{x:720,y:752}]) {
    expect(path(entrance,point).length, JSON.stringify(point)).toBeGreaterThan(0);
  }
  for (const point of [{x:1040,y:680},{x:1200,y:628},{x:534,y:800}]) {
    expect(walkable(point),JSON.stringify(point)).toBe(false);
  }
});
