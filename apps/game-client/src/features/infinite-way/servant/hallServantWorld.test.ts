import { Group, Mesh, Points, Texture, TextureLoader } from 'three';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { HALL_SERVANT_REPORT_ARRIVAL_MS, HALL_SERVANT_REPORT_VANISH_MS } from '../hallServant';
import { createHallServantWorld } from './hallServantWorld';

afterEach(() => vi.restoreAllMocks());

function world(readiness = true) {
  const group = new Group();
  const textures: Texture[] = [];
  const load = vi.spyOn(TextureLoader.prototype, 'load').mockImplementation(() => {
    const texture = new Texture();
    if (readiness) texture.image = {};
    textures.push(texture);
    return texture;
  });
  const scene = createHallServantWorld(group, 1, vi.fn());
  const actor = group.getObjectByName('hall-servant') as Mesh;
  const butler = group.getObjectByName('hall-servant-majordome') as Mesh;
  const ash = group.getObjectByName('hall-servant-black-ash') as Points;
  const plate = group.children.find(child => child instanceof Group)!;
  return { group, scene, actor, butler, ash, plate, load, textures };
}
const point = { x: 2, z: 3 };
const camera = { x: 2, z: 8 };

describe('servant on the Hall diorama', () => {
  it('waits for the atlas, stages the fall on the floor, then hides idle props during dialogue', () => {
    const { scene, actor, plate, butler, load, textures } = world(false);
    scene.draw(camera, 0);
    expect(actor.visible).toBe(false);
    scene.set(point, 'loop', 400);
    scene.draw(camera, 401.01);
    expect(actor.visible).toBe(false);
    textures[0]!.image = {};
    scene.draw(camera, 401.01);
    expect(actor.visible).toBe(true);
    expect(plate.visible).toBe(true);
    expect(plate.position.y).toBeGreaterThan(1.035);
    scene.draw(camera, 402);
    expect(plate.position.y).toBeCloseTo(1.035);
    scene.set(point, 'dialogue', 403);
    scene.draw(camera, 403);
    expect(plate.visible).toBe(false);
    expect(butler.visible).toBe(false);
    expect(actor.position.toArray()).toEqual([2, 1, 3]);
    expect(load).toHaveBeenCalledTimes(1);
    scene.set(point, 'offstage', 403);
    scene.draw(camera, 403);
    expect(actor.visible).toBe(false);
    scene.dispose();
  });

  it('scales both characters around their feet and keeps the falling plate with the servant', () => {
    const {scene,actor,butler,plate}=world();
    scene.set(point,'loop',400);
    scene.draw(camera,402,false,()=>.8);
    expect(actor.position.toArray()).toEqual([2,1,3]);
    expect(actor.scale.x).toBe(.8);
    expect(plate.scale.x).toBe(.8);
    scene.set(point,'exchange',403);
    scene.draw(camera,403,false,()=>.8);
    expect(butler.position.y).toBe(1);
    expect(butler.scale.x).toBe(.8);
    scene.draw(camera,403,false,()=>1);
    expect(butler.scale.x).toBe(1);
    expect(actor.scale.x).toBe(1);
    scene.dispose();
  });

  it.each([2, -2])('brings the Majordome in from the center side at x=%s and unloads both atlases', x => {
    let time = 0;
    vi.spyOn(performance, 'now').mockImplementation(() => time);
    const { scene, group, actor, butler, ash, load, textures } = world();
    const position = { x, z: 3 };
    scene.set(position, 'arrival', 0);
    scene.draw(camera, 0);
    expect(butler.visible).toBe(true);
    expect(butler.position.x * Math.sign(x)).toBeLessThan(Math.abs(x));
    const startZ = butler.position.z;
    time = HALL_SERVANT_REPORT_ARRIVAL_MS / 2;
    scene.set(position, 'arrival', 0);
    scene.draw(camera, 0);
    expect(butler.position.z).toBeGreaterThan(startZ);
    time = HALL_SERVANT_REPORT_ARRIVAL_MS + 100;
    scene.draw(camera, 0);
    expect(butler.position.z).toBeCloseTo(3 - .48);
    scene.set(position, 'exchange', 0);
    scene.draw(camera, 0);
    expect(load).toHaveBeenCalledTimes(2);
    expect(ash.visible).toBe(false);
    scene.set(position, 'vanish', 0);
    time += HALL_SERVANT_REPORT_VANISH_MS / 2;
    scene.draw(camera, 0);
    expect(ash.visible).toBe(true);
    expect(ash.geometry.attributes.position!.getY(0)).toBeGreaterThan(1);
    expect((actor.material as import('three').MeshBasicMaterial).opacity).toBeCloseTo(.5);
    scene.set(position, 'done', 0);
    scene.draw(camera, 0);
    expect(ash.visible).toBe(false);
    expect(actor.visible).toBe(false);
    expect(butler.visible).toBe(true);
    const disposals = textures.map(texture => vi.spyOn(texture, 'dispose'));
    scene.dispose();
    expect(group.children).toHaveLength(0);
    disposals.forEach(dispose => expect(dispose).toHaveBeenCalledOnce());
  });
});
