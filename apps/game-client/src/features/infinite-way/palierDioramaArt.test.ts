// @vitest-environment jsdom
import { BoxGeometry, Group, Mesh, MeshBasicMaterial, PerspectiveCamera, Texture, TextureLoader } from 'three';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { loadPalierDioramaArt } from './palierDioramaArt';

function cameraFrom(x: number, y: number, z: number) {
  const camera = new PerspectiveCamera();
  camera.position.set(x, y, z);
  camera.lookAt(0, 0, 0);
  camera.updateMatrixWorld(true);
  return camera;
}

describe('the Palier diorama', () => {
  const loaded: Texture[] = [];
  const dispose = vi.fn();

  beforeEach(() => {
    loaded.length = 0;
    dispose.mockClear();
    vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue(null);
    vi.spyOn(TextureLoader.prototype, 'loadAsync').mockImplementation(async () => {
      const texture = new Texture({ width: 256, height: 128 });
      texture.addEventListener('dispose', dispose);
      loaded.push(texture);
      return texture;
    });
  });
  afterEach(() => vi.restoreAllMocks());

  it('builds the authored room, opens each door independently, and respects lighting and camera direction', async () => {
    const art = await loadPalierDioramaArt();
    const scene = new Group();
    scene.add(art.group);
    const doors = art.group.getObjectByName('portes')!;
    const flames = art.group.getObjectByName('flammes')!;
    expect(doors.children).toHaveLength(2);
    expect(art.group.getObjectByName('sol')?.children.length).toBeGreaterThan(10);
    expect(art.tomeRoot.parent?.name).toBe('tome');

    const front = cameraFrom(0, 5, 15);
    art.update(front, 0, .5, true, [1, 0], []);
    expect(doors.visible).toBe(true);
    expect(flames.visible).toBe(true);
    expect(doors.children[0]!.children[0]!.rotation.y).toBeCloseTo(-1.46);
    expect(doors.children[0]!.children[1]!.rotation.y).toBeCloseTo(1.46);
    expect(doors.children[1]!.children[1]!.rotation.y).toBeCloseTo(0);

    const pillar = art.group.getObjectByName('pilier-0--1')!;
    const panel = pillar.children.find(child => child instanceof Mesh) as Mesh;
    const material = Array.isArray(panel.material) ? panel.material[0]! : panel.material;
    expect(material.opacity).toBe(1);

    art.update(front, .15, 1, false, [0, 1], []);
    expect(flames.visible).toBe(false);
    expect(doors.children[0]!.children[1]!.rotation.y).toBeLessThan(1.46);
    expect(doors.children[1]!.children[1]!.rotation.y).toBeGreaterThan(0);

    art.update(cameraFrom(0, 5, -15), 0, 2, false, [0, 1], []);
    expect(doors.visible).toBe(false);
    art.dispose();
    art.dispose();
    art.update(front, 0, 2, true, [1, 1], []);
    expect(scene.children).toHaveLength(0);
    expect(art.group.children).toHaveLength(0);
    expect(dispose).toHaveBeenCalledTimes(loaded.length);
  });

  it('keeps the dedicated reading lamp supports in the room when their lights go out', async () => {
    const art = await loadPalierDioramaArt();
    const mounts = art.group.getObjectByName('mobilier')!.children
      .filter(child => child.name === 'palier-reading-lamp');
    expect(mounts.map(mount => mount.position.toArray())).toEqual([
      [-4.68, .025, -8.35], [4.68, .025, -8.35],
    ]);
    const light = (mount: typeof mounts[number]) => mount.getObjectByName('palier-reading-lamp-light')!;
    const front = cameraFrom(0, 5, 15);
    art.update(front, 0, .5, false, [0, 0], []);
    for (const mount of mounts) {
      expect(mount.visible).toBe(true);
      expect(mount.children[0]).toBeInstanceOf(Mesh);
      expect(light(mount).visible).toBe(false);
    }
    art.update(cameraFrom(12, 5, 15), 0, 1, true, [0, 0], []);
    expect(mounts.every(mount => light(mount).visible && mount.rotation.y > 0)).toBe(true);
    expect(mounts.map(mount => mount.children[0]!.scale.x)).toEqual([1, -1]);
    art.dispose();
  });

  it('wraps all eleven existing step volumes in painted faces and preserves their footprint', async () => {
    const art = await loadPalierDioramaArt();
    const steps = art.group.getObjectByName('marches')!.children as Mesh[];
    expect(steps).toHaveLength(11);
    for (const step of steps) {
      expect(step.name).toBe('palier-painted-step');
      expect(step.geometry).toBeInstanceOf(BoxGeometry);
      const surfaces = step.material as MeshBasicMaterial[];
      expect(new Set(surfaces.map(surface => surface.map)).size).toBe(3);
      expect(surfaces[4]?.map).not.toBe(surfaces[5]?.map);
    }
    expect(steps[0]!.position.toArray()).toEqual([0, -.13, 10.16]);
    expect(steps[0]!.scale.toArray()).toEqual([6, .25, .385]);
    expect(steps[7]!.position.z).toBeCloseTo(12.68);
    expect(steps[10]!.position.y).toBeCloseTo(.5);
    art.dispose();
  });

  it('keeps new portal trim separate from the original doors and maintains column cutaways', async () => {
    const art = await loadPalierDioramaArt();
    const entourages: string[] = [];
    art.group.traverse(object => {
      if (object.name.startsWith('palier-door-painted-')) entourages.push(object.name);
    });
    expect(entourages.filter(name => name.endsWith('jamb'))).toHaveLength(4);
    expect(entourages.filter(name => name.endsWith('lintel'))).toHaveLength(2);
    const doors = art.group.getObjectByName('portes')!;
    expect(doors.children.map(door => door.children.length)).toEqual([2, 2]);
    art.update(cameraFrom(0, 5, 15), 0, 0, true, [0, 1], []);
    expect(doors.children[0]!.children[0]!.rotation.y).toBeCloseTo(0);
    expect(doors.children[1]!.children[1]!.rotation.y).toBeCloseTo(1.46);

    const column = art.group.getObjectByName('pilier-0--1')!;
    const capital = column.getObjectByName('palier-column-chapiteau') as Mesh;
    const base = column.getObjectByName('palier-column-socle') as Mesh;
    expect(capital.parent).toBe(base.parent);
    expect(base.position.y).toBeLessThan(capital.position.y);
    expect(column.parent?.visible).toBe(true);
    art.update(cameraFrom(0, 5, -15), 0, 0, true, [0, 0], []);
    expect(column.parent?.visible).toBe(false);
    art.dispose();
  });

  it('shares one flame atlas, keeping fire still with reduced motion and keeping the fixture in darkness', async () => {
    const art = await loadPalierDioramaArt();
    const hanging = art.group.getObjectByName('palier-hanging-lamp')!;
    const entrance = art.group.getObjectByName('palier-entrance-lantern')!;
    const ember = (lamp: typeof hanging) => lamp.getObjectByName('palier-light-ember')!;
    const map = (fixture: typeof hanging) => ((ember(fixture).children[0] as Mesh).material as MeshBasicMaterial).map!;
    expect(map(hanging)).toBe(map(entrance));
    expect(map(hanging).offset.x).toBe(0);
    expect(map(hanging).repeat.x).toBe(.25);
    const camera = cameraFrom(0, 5, 15);
    art.update(camera, .16, 1, true, [0, 0], []);
    expect(map(hanging).offset.x).toBe(.25);
    art.update(camera, 0, 100, false, [0, 0], []);
    expect(map(hanging).offset.x).toBe(.25);
    expect(ember(hanging).visible).toBe(false);
    expect(ember(entrance).visible).toBe(false);
    expect(hanging.children[0]?.visible).toBe(true);
    expect(entrance.children[0]?.visible).toBe(true);
    art.dispose();
  });

  it('rejects a missing room texture and frees every texture already obtained', async () => {
    const failure = new Error('missing room asset');
    vi.mocked(TextureLoader.prototype.loadAsync).mockRejectedValueOnce(failure);
    await expect(loadPalierDioramaArt()).rejects.toBe(failure);
    expect(loaded.length).toBeGreaterThan(0);
    expect(dispose).toHaveBeenCalledTimes(loaded.length);
  });

  it('rejects a missing Tome texture without keeping the room textures loaded', async () => {
    const failure = new Error('missing Tome asset');
    const load = vi.mocked(TextureLoader.prototype.loadAsync);
    const defaultLoad = load.getMockImplementation()!;
    load.mockImplementation(async (url, progress) => {
      if (url.includes('/tome/')) throw failure;
      return defaultLoad(url, progress);
    });
    await expect(loadPalierDioramaArt()).rejects.toBe(failure);
    expect(loaded.length).toBeGreaterThan(0);
    expect(dispose).toHaveBeenCalledTimes(loaded.length);
  });
});
