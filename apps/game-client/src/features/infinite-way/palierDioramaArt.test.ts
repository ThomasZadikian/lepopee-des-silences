// @vitest-environment jsdom
import { Group, Mesh, PerspectiveCamera, Texture, TextureLoader } from 'three';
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
