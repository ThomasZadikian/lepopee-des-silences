import { afterEach, expect, it, vi } from 'vitest'
import { PerspectiveCamera, Scene, Sprite, Texture, TextureLoader } from 'three'
import { createPalaceLayer } from './palaceLayer'
import { themes } from './choreography'
import type { PalaceView } from './palaceLife'

afterEach(()=>vi.restoreAllMocks())

function setup(missing = '') {
  vi.spyOn(TextureLoader.prototype,'load').mockImplementation(url=>{
    const texture = new Texture()
    if (!missing || !url.includes(missing)) texture.image = {width:1024,height:1024}
    return texture
  })
  const camera = new PerspectiveCamera(38,16/9,.1,120)
  camera.position.set(0,20,20)
  camera.lookAt(0,0,0)
  camera.updateMatrixWorld()
  return {camera,scene:new Scene()}
}
const dto = (theme:string,intensity=4):PalaceView=>({
  version:2,theme,intensity,notice:'',name:theme,history:[],activity:'',offers:[],
})
const party = {x:0,z:7}

it('mounts, moves, freezes and frees every Hall and Palier theme and intensity',()=>{
  const {scene,camera}=setup()
  for (const palier of [true,false]) for (const theme of ['ordinaire', ...themes]) for (let level=1;level<=4;level++){
    const layer = createPalaceLayer(scene,palier,.045,()=>{})
    layer.update(dto(theme,level),[])
    const actor = scene.children.find(obj=>obj instanceof Sprite)!
    const start = actor.position.z
    layer.draw(camera,2,party,true)
    const mid = actor.position.z
    expect(mid).toBeGreaterThan(start)
    layer.draw(camera,2,party,false)
    expect(actor.position.z).toBe(mid)
    layer.draw(camera,21,party,true)
    expect(actor.position.z).toBeCloseTo(start)
    layer.dispose()
    expect(scene.children).toHaveLength(0)
  }
})
it('prevents a floating place setting when the buffet texture fails',()=>{
  const {scene,camera}=setup('reception')
  const layer=createPalaceLayer(scene,false,.045,()=>{})
  layer.update(dto('fete'),[])
  layer.draw(camera,.05,party,true)
  const elevated=scene.children.filter(obj=>obj instanceof Sprite && obj.position.y>.25)
  expect(elevated.length).toBeGreaterThan(0)
  expect(elevated.every(o=>!o.visible)).toBe(true)
  layer.update(undefined,[])
  expect(scene.children).toHaveLength(0)
})
it('keeps actors on their lanes across a full orbit and both zoom limits',()=>{
  const {scene,camera}=setup()
  const layer=createPalaceLayer(scene,true,.045,()=>{})
  const points=[{x:-8,z:-3},{x:8,z:2}]
  layer.update(dto('curieux'),points)
  for(const zoom of [.6,1.65]) for(let i=0;i<8;i++){
    camera.position.set(Math.sin(i*Math.PI/4)*24,18,Math.cos(i*Math.PI/4)*24)
    camera.zoom=zoom
    camera.lookAt(0,0,0)
    camera.updateProjectionMatrix()
    camera.updateMatrixWorld()
    layer.draw(camera,1,party,true)
    for (const obj of scene.children.filter(o=>o instanceof Sprite && o.visible)) {
      expect(points.every(p=>Math.hypot(p.x-obj.position.x,p.z-obj.position.z)>1.7)).toBe(true)
    }
  }
  layer.dispose()
})

it('keeps loaded textures during greetings and visions, rebuilding only for new props',()=>{
  const {scene,camera}=setup()
  const layer=createPalaceLayer(scene,false,.045,()=>{})
  const view=dto('deuil')
  layer.update(view,[])
  const loads=vi.mocked(TextureLoader.prototype.load)
  const initial=loads.mock.calls.length
  const actor=scene.children.find(o=>o instanceof Sprite)!
  layer.update({...view,traces:['greet','anomaly']},[])
  layer.draw(camera,1,party,true)
  const frozen=actor.position.z
  layer.draw(camera,7,party,true)
  expect(actor.position.z).toBe(frozen)
  layer.update({...view,traces:['greet']},[])
  layer.draw(camera,7,party,true)
  expect(loads.mock.calls.length).toBe(initial)
  expect(actor.position.z).not.toBe(frozen)
  layer.update({...view,traces:['greet','lily']},[])
  expect(loads.mock.calls.length).toBeGreaterThan(initial)
  layer.dispose()
})

it('softens a moving resident near the group without making them disappear', () => {
  const { scene, camera } = setup();
  const layer = createPalaceLayer(scene, false, .045, () => {});
  layer.update(dto('fete'), []);
  const resident = scene.children.find(obj => obj instanceof Sprite) as Sprite;
  layer.draw(camera, .016, party, true);
  expect(resident.visible).toBe(true);
  layer.draw(camera, .09, resident.position, true);
  expect(resident.visible).toBe(true);
  expect(resident.material.opacity).toBeLessThan(1);
  expect(resident.material.opacity).toBeGreaterThanOrEqual(.55);
  layer.draw(camera, .016, party, false);
  expect(resident.material.opacity).toBe(1);
  layer.dispose();
});

it('keeps actors and the dancer visible across an overlap while the camera turns', () => {
  const { scene, camera } = setup();
  const layer = createPalaceLayer(scene, false, .045, () => {});
  layer.update(dto('fete'), [{x: 0, z: 0}]);
  const actors = scene.children.filter(obj => obj instanceof Sprite && (obj.scale.y === 1.58 || obj.name === 'guest')) as Sprite[];
  expect(actors).toHaveLength(3);
  for (const actor of actors) {
    layer.draw(camera, .016, actor.position, false);
    expect(actor.visible).toBe(true);
    expect(actor.material.opacity).toBeCloseTo(.55);
  }
  for (let i = 0; i < 12; i++) {
    camera.position.set(Math.sin(i*Math.PI/6)*19, 9, Math.cos(i*Math.PI/6)*19);
    camera.lookAt(0,0,0);
    camera.updateMatrixWorld();
    layer.draw(camera, .06, party, true);
    for (const actor of actors) {
      expect(actor.visible).toBe(true);
      expect(actor.material.opacity).toBeGreaterThanOrEqual(.55);
    }
  }
  layer.dispose();
});

it('keeps the staffed vignette visible when a rotated camera aligns it with a node', () => {
  const { scene, camera } = setup();
  const layer = createPalaceLayer(scene, false, .045, () => {});
  // Fixed physical reservations leave the vignette room on the ground.
  // Align a marker with its centre through perspective, not by moving it.
  layer.update(dto('bienveillant'), []);
  const vignette = scene.children.find(obj => obj instanceof Sprite && obj.scale.y === 2.55) as Sprite;
  expect(vignette).toBeDefined();
  const {x,z} = vignette.position;
  camera.position.set(x + 24, 10, z + 4);
  camera.lookAt(x, 0, z);
  camera.updateMatrixWorld();
  const ratio = (10 - .595) / (10 - (.045 + 2.55 / 2));
  const point = {x: x + 24 - 24 * ratio, z: z + 4 - 4 * ratio};
  expect(Math.hypot(x - point.x, z - point.z)).toBeGreaterThan(1.76);
  layer.update(dto('bienveillant'), [point]);
  layer.draw(camera, .016, party, false);
  const projectedVignette = scene.children.find(obj => obj instanceof Sprite && obj.scale.y === 2.55) as Sprite;
  expect(projectedVignette).toBeDefined();
  expect(projectedVignette.position.x).toBeCloseTo(x);
  expect(projectedVignette.position.z).toBeCloseTo(z);
  expect(projectedVignette.visible).toBe(true);
  layer.dispose();
});

it('keeps the fixed armchair visible and opaque as the Porteur crosses the painted Hall',()=>{
  const {scene,camera}=setup()
  const layer=createPalaceLayer(scene,false,.045,()=>{},2,true)
  const view=dto('deuil',3)
  layer.update(view,[])
  const chair=scene.children.find(o=>o instanceof Sprite && o.position.x===-22.7 && o.position.z===18) as Sprite
  expect(chair).toBeDefined()
  for (const point of [{x:-19,z:18},{x:-21.25,z:18},{x:-22.2,z:16.5},{x:-19,z:18}]) {
    layer.draw(camera,.016,point,true)
    expect(chair.visible).toBe(true)
    expect(chair.material.opacity).toBe(1)
  }
  // Protected sites still win at setup time, not by making furniture blink while walking.
  layer.update(view,[{x:-22.7,z:18}])
  expect(scene.children.some(o=>o instanceof Sprite && o.position.x===-22.7 && o.position.z===18)).toBe(false)
  layer.dispose()
})

it('changes painted residents around their feet but leaves the furniture alone', () => {
  const {scene,camera}=setup();
  const layer=createPalaceLayer(scene,false,.045,()=>{},1,true);
  layer.update(dto('fete'),[]);
  const residents=scene.children.filter(obj=>obj instanceof Sprite && obj.scale.y===2.45) as Sprite[];
  const furniture=scene.children.find(obj=>obj instanceof Sprite && obj.scale.y===2.7)!;
  expect(residents).toHaveLength(2);
  const feet=residents.map(actor=>actor.position.clone());
  layer.draw(camera,0,party,false,z=>z<0?.8:1.1);
  const sizes=residents.map(actor=>actor.scale.x);
  expect(new Set(sizes).size).toBe(2);
  expect(furniture.scale.x).toBe(2.7);
  for (const [i,actor] of residents.entries()) expect(actor.position.equals(feet[i]!)).toBe(true);
  layer.draw(camera,0,party,false,()=>1);
  expect(residents.map(actor=>actor.scale.x)).toEqual([2.45,2.45]);
  layer.dispose();
});
