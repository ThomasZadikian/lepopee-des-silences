import {expect, it} from 'vitest';
import {campOccluders} from './campScenery';
import {approach, entrance, path, ruin, walkable} from './camp';

it('separates the painted structures from the trail leading to the ridge',()=>{
  const northTent=campOccluders.find(prop=>prop.id==='ridge-tent');
  const canopy=campOccluders.find(prop=>prop.id==='east-awning');
  const pole=campOccluders.find(prop=>prop.id==='east-awning-lantern');
  expect(northTent?.foot).toBeLessThan(296);
  expect(canopy?.foot).toBeGreaterThan(440);
  expect(pole?.foot).toBeGreaterThan(440);
  expect(walkable({x:944,y:240})).toBe(false);
  for(const p of [{x:944,y:296},{x:1224,y:440},approach(ruin)]){
    expect(path(entrance,p).length, JSON.stringify(p)).toBeGreaterThan(0);
  }
});
