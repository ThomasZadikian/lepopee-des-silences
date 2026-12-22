import {expect,it} from 'vitest';
import {trailTent,campfire} from './assemblies';
import {actorOrder,assemble,blocks,foot,piece,pieceOrder} from './scenery';
import {fabricReveal,projected,viewVariables} from './projection';

it('moves and scales local polygons and ellipses along with their assemblies',()=>{
  const tent=assemble('copy',500,600,trailTent,{scale:.5})[0]!;
  expect(blocks(tent,{x:500,y:560})).toBe(true);
  expect(blocks(tent,{x:500,y:515})).toBe(false);
  expect(foot(tent)).toBe(570);
  const fire=assemble('pit',300,420,campfire,{scale:2})[0]!;
  expect(blocks(fire,{x:140,y:338})).toBe(true);
  expect(blocks(fire,{x:50,y:338})).toBe(false);
  expect(()=>assemble('broken',0,0,campfire,{scale:0})).toThrow();
});

it('corrects the depth of a single copy without altering the path or its neighbours',()=>{
  const shifted=assemble('deep',345,741,trailTent,{depthShift:8});
  const corrected=assemble('low',345,741,trailTent,{edits:{tent:{depth:-30}}});
  const base=assemble('normal',345,741,trailTent);
  expect(shifted.map(foot)).toEqual(base.map(p=>foot(p)+8));
  expect(pieceOrder(corrected[0]!)).toBeGreaterThan(actorOrder(695));
  expect(pieceOrder(base[0]!)).toBeLessThan(actorOrder(695));
  expect(corrected[0]!.footprint).toEqual(base[0]!.footprint);
  expect(foot(corrected[1]!)).toBe(foot(base[1]!));
  expect(actorOrder(681)).toBeGreaterThan(pieceOrder(base[0]!));
});

it('keeps foreground, floor, reflected footprints and reduced motion independent',()=>{
  const size={width:1672,height:941};
  const front=piece('tree','oak','foreground',100,120,90,90,{depth:'front',drift:.49,flip:true,footprint:{ellipse:[20,0,9,10]}});
  const floor=piece('floor','steps','ground',200,300,120,90,{depth:'back',relief:0});
  expect(blocks(front,{x:80,y:120})).toBe(true);
  expect(blocks(floor,{x:200,y:300})).toBe(false);
  expect(foot(front)).toBeGreaterThan(size.height);
  expect(foot(floor)).toBeLessThan(0);
  expect(projected(front,size).transform).toContain('scaleX(-1)');
  expect(projected(floor,size).transform).toBe('none');
  expect(viewVariables(2000,1100,size,true)['--view-x']).toBe(0);
  expect(viewVariables(2000,1100,size,false)['--view-x']).toBe(1.56);
});

it('limits canvas reveals to nearby actors behind a rigid cloth piece',()=>{
  const size={width:1000,height:500};
  const canvas=piece('tent','small-body','canvas',300,300,140,100,{depth:-20,fabric:true,relief:1.5});
  expect(projected(canvas,size).transform).toBe('none');
  expect(fabricReveal(canvas,{x:300,y:250},size)?.maskImage).toContain('circle at 7cqw');
  expect(fabricReveal(canvas,{x:300,y:280},size)).toBeUndefined();
  expect(fabricReveal(canvas,{x:700,y:250},size)).toBeUndefined();
  expect(fabricReveal(canvas,{x:300,y:85},size)).toBeUndefined();
});
