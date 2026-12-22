import { ref } from 'vue';
import { expect, it } from 'vitest';
import { usePrologueCamera, walkFacing } from './prologueMotion';

it('interpolates only the zoom and tracks the current position without lag',()=>{
  const player=ref({x:50,y:50});
  const camera=usePrologueCamera(player,100,100,{matches:false});
  expect(camera.style.value.transform).toBe('translate(0%,0%) scale(1)');
  camera.toggle(100);
  camera.advance(260);
  expect(camera.style.value.transform).toContain('scale(1.24)');
  camera.advance(420);
  player.value={x:100,y:0};
  expect(camera.style.value.transform).toBe('translate(-48%,0%) scale(1.48)');
  player.value={x:50,y:50};
  expect(camera.style.value.transform).toBe('translate(-24%,-24%) scale(1.48)');
});

it('reverses a zoom without a jump and skips the tween in reduced motion',()=>{
  const reduced={matches:false};
  const camera=usePrologueCamera(ref({x:50,y:50}),100,100,reduced);
  camera.toggle(100);
  camera.advance(230);
  const midZoom=camera.style.value.transform;
  camera.toggle(230);
  expect(camera.style.value.transform).toBe(midZoom);
  camera.advance(550);
  expect(camera.style.value.transform).toContain('scale(1)');
  reduced.matches=true;
  camera.toggle(600);
  expect(camera.style.value.transform).toContain('scale(1.48)');
});

it('attaches atmosphere to the bounded camera rather than the actor',()=>{
  const player=ref({x:50,y:50});
  const reduced={matches:false};
  const camera=usePrologueCamera(player,100,100,reduced);
  expect(camera.atmosphere.value).toEqual({x:0,z:0});
  camera.toggle(100);
  camera.advance(420);
  player.value={x:90,y:100};
  const edge=camera.atmosphere.value;
  expect(edge.x).toBeGreaterThan(0);
  expect(edge.z).toBeGreaterThan(0);
  player.value={x:100,y:98};
  expect(camera.atmosphere.value).toEqual(edge);
  reduced.matches=true;
  camera.toggle(500);
  camera.toggle(501);
  expect(camera.atmosphere.value).toEqual({x:0,z:0});
});

it('keeps the existing directional rows',()=>{
  expect(walkFacing(0,-1)).toEqual({row:3,flip:false});
  expect(walkFacing(-1,0)).toEqual({row:2,flip:true});
});
