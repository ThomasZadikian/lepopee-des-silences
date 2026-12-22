import {expect, it} from 'vitest';
import {campPieces} from './campScenery';
import {actorOrder,foot,layers,pieceOrder} from '../painted-map/scenery';
import {projected} from '../painted-map/projection';
import {toneFor} from '../painted-map/paintedTones';
import {textures} from '../painted-map/textures';
import {approach, entrance, path, ruin, walkable} from './camp';

const prop=(id:string)=>campPieces.find(p=>p.id===id)!;

it('separates the painted structures from the trail leading to the ridge',()=>{
  expect(foot(prop('ridge/tent'))).toBeLessThan(296);
  expect(foot(prop('east/awning'))).toBeGreaterThan(440);
  expect(foot(prop('east/front-left'))).toBeGreaterThan(440);
  expect(walkable({x:944,y:240})).toBe(false);
  for(const p of [{x:944,y:296},{x:1224,y:440},approach(ruin)]){
    expect(path(entrance,p).length, JSON.stringify(p)).toBeGreaterThan(0);
  }
});

it('uses all the approved pieces, with unique addresses and resolving images',()=>{
  const files=import.meta.glob('../painted-map/art/*.webp');
  expect(campPieces).toHaveLength(205);
  expect(new Set(campPieces.map(p=>p.id)).size).toBe(campPieces.length);
  expect(new Set(campPieces.map(p=>p.art)).size).toBe(90);
  for(const key of textures) expect(files).toHaveProperty(['../painted-map/art/'+key+'.webp']);
  for(const p of campPieces) expect(layers).toContain(p.layer);
});

it('orders the occupant, the desk and both support rows separately',()=>{
  const order=['east/back-left','desk/desk','desk/chart','east/front-left'].map(id=>pieceOrder(prop(id)));
  expect(order[0]).toBeLessThan(actorOrder(589));
  expect(order[1]).toBeGreaterThan(actorOrder(589));
  expect(new Set(order).size).toBe(4);
  expect(order).toEqual([...order].sort((a,b)=>a-b));
  expect(pieceOrder(prop('west-seat'))).toBeLessThan(actorOrder(572));
});

it('keeps the feet behind the tent until crossing its seam and off tools and baskets',()=>{
  const tent=pieceOrder(prop('west/tent'));
  expect(actorOrder(552)).toBeLessThan(tent);
  expect(actorOrder(760)).toBeGreaterThan(tent);
  for(const [x,y] of [[240,736],[280,736],[1040,688],[1200,624]] as const) expect(walkable({x,y})).toBe(false);
});

it('keeps every grounded Camp piece rigid and only lets floating foreground planes drift',()=>{
  const size={width:1672,height:941};
  const moving=campPieces.filter(p=>projected(p,size).transform.includes('--view-'));
  expect(moving.map(p=>p.id)).toEqual(['oak','ferns','ferns-71']);
  expect(projected(prop('west/tent'),size).zIndex).toBe(pieceOrder(prop('west/tent')));
});

it('ships the pre-baked tones for every tinted piece without replacing library originals',()=>{
  const variants=import.meta.glob('../painted-map/tones/*/*.webp');
  const tinted=campPieces.filter(p=>toneFor(p));
  expect(tinted).toHaveLength(92); // Forest tint is a separate surface.
  for(const p of tinted) expect(variants).toHaveProperty([`../painted-map/tones/${toneFor(p)}/${p.art}.webp`]);
});

it('lays the fifteen new textures around the Camp without closing the approach to the Temple',()=>{
  const additions=campPieces.filter(p=>p.id.startsWith('camp-kit/'));
  expect(new Set(additions.map(p=>p.art)).size).toBe(15);
  expect(additions.filter(p=>p.art==='camp-corde-chanvre')).toHaveLength(2);
  for(const [x,y] of [[1224,440],[1280,368],[1320,336],[1352,304],[1400,240]] as const){
    expect(path(entrance,{x,y}).length, `${x},${y}`).toBeGreaterThan(0);
  }
  expect(walkable(approach(ruin))).toBe(true);
});
