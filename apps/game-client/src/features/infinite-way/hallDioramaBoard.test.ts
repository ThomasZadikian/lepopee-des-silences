// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from 'vitest';
import { Group, Mesh, Scene, Texture, TextureLoader } from 'three';
import { createHallDioramaBoard, hallDioramaSpriteFace, type DioramaState, type HallSpatialPreview } from './hallDioramaBoard';
import { roomVisualProfile } from './roomVisualProfile';
import type { PalierDioramaArt } from './palierDioramaArt';
import type { RunPartyMemberDto } from '../runs/types/runTypes';

const render = vi.hoisted(() => ({ draw: vi.fn(), size: vi.fn(), release: vi.fn(), lose: vi.fn() }));
vi.mock('three', async (importOriginal) => {
  const actual = await importOriginal<typeof import('three')>();
  // Real Three.js scene, camera, textures, projection and orbit input. The test
  // substitutes only the GPU drawing boundary; Chromium tests exercise WebGL.
  return { ...actual, WebGLRenderer: class {
    domElement = document.createElement('canvas');
    setClearColor() {}
    setPixelRatio() {}
    render = render.draw;
    setSize = render.size;
    dispose = render.release;
    forceContextLoss = render.lose;
  } };
});

const member = (id: string, definitionKey: string, isDefeated = false) =>
  ({ id, definitionKey, isDefeated }) as RunPartyMemberDto;

const basic: DioramaState = { party: [], merchant: false, motion: false, lit: true };
const palierArt = () => ({ group: new Group(), dispose: vi.fn(), update: vi.fn() }) as unknown as PalierDioramaArt;
const scenes: Array<ReturnType<typeof createHallDioramaBoard>> = [];
afterEach(() => {
  scenes.splice(0).forEach(scene => scene.dispose());
  document.body.replaceChildren();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
  vi.clearAllMocks();
});

function mount({ room = 'room.halldentree', art, sandbox = false }: { room?: string; art?: PalierDioramaArt; sandbox?: boolean } = {}) {
  const host = document.createElement('div'), surface = document.createElement('div');
  surface.append(host);
  document.body.append(surface);
  Object.defineProperties(host, { clientWidth: { value: 1000 }, clientHeight: { value: 800 } });
  vi.spyOn(document, 'hidden', 'get').mockReturnValue(false);
  const frames = new Map<number, FrameRequestCallback>();
  let seq = 0;
  vi.stubGlobal('requestAnimationFrame', (cb: FrameRequestCallback) => { frames.set(++seq, cb); return seq; });
  vi.stubGlobal('cancelAnimationFrame', (id: number) => frames.delete(id));
  vi.stubGlobal('ResizeObserver', class { observe() {} disconnect() {} });
  const scans: Array<() => void> = [];
  const fail: Array<() => void> = [];
  vi.spyOn(TextureLoader.prototype, 'load').mockImplementation((_url, done, _progress, error) => {
    const t = new Texture({ width: 128, height: 128 });
    if (done) scans.push(() => done(t));
    if (error) fail.push(() => error(new Error('Texture unavailable')));
    return t;
  });
  const profile = roomVisualProfile(room).exploration;
  if (profile.mode !== 'diorama') throw new Error('Expected an authored diorama');
  const entry = profile.entry;
  const poses = [{ ...entry, x: 0, z: 1, heading: 0, walking: true }] as ReturnType<HallSpatialPreview['frame']>;
  const onGround = vi.fn(), onProjection = vi.fn(), onPresented = vi.fn(), onContextLoss = vi.fn();
  const frame = vi.fn<HallSpatialPreview["frame"]>(() => poses);
  const destination = vi.fn<HallSpatialPreview['destination']>();
  const board = createHallDioramaBoard(host, surface, room + sandbox, onProjection, onContextLoss, true, art, onPresented, profile, {
    onGround, destination, frame,
    interests: sandbox ? { servant: { x: 0, z: 0 }, console: { x: 2, z: 0 } } : undefined,
  });
  scenes.push(board);
  const canvas = host.querySelector('canvas')!;
  vi.spyOn(canvas, 'getBoundingClientRect').mockReturnValue({ x: 0, y: 0, left: 0, top: 0, right: 1000, bottom: 800, width: 1000, height: 800, toJSON: () => ({}) });
  const clickFloor = (button = 0) => canvas.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true, button, clientX: 500, clientY: 400 }));
  const flush = (time = 100) => {
    const callbacks = [...frames.values()];
    frames.clear();
    callbacks.forEach(callback => callback(time));
  };
  return { frame, board, canvas, surface, flush, scans, fail, onGround, onProjection, onPresented, onContextLoss, clickFloor, destination };
}

describe('the spatial Hall and Palier board', () => {
  it('only accepts a genuine floor click after the art is present; orbit, zoom and a context loss do not move the party', () => {
    const view = mount();
    view.board.update(basic);
    view.flush();
    view.clickFloor();
    expect(view.onGround).not.toHaveBeenCalled();
    view.scans.forEach(finish => finish());
    view.flush(220);
    expect(view.onPresented).toHaveBeenCalledOnce();
    view.board.turn(1);
    view.board.zoomBy(1.2);
    view.board.preset('follow');
    view.flush(320);
    view.surface.dispatchEvent(new MouseEvent('click', { bubbles: true }));
    view.clickFloor(2);
    expect(view.onGround).not.toHaveBeenCalled();
    view.clickFloor();
    expect(view.onGround).toHaveBeenCalledExactlyOnceWith({ x: expect.any(Number), z: expect.any(Number) });
    expect(view.onProjection).toHaveBeenCalled();
    view.canvas.dispatchEvent(new Event('webglcontextlost', { cancelable: true }));
    view.canvas.dispatchEvent(new Event('webglcontextlost', { cancelable: true }));
    expect(view.onContextLoss).toHaveBeenCalledOnce();
  });

  it('keeps elapsed travel time after a slow frame and forwards sprint on double click', () => {
    const view = mount();
    view.board.update({ ...basic, motion: true });
    view.scans.forEach(finish => finish());
    view.flush(100);
    view.flush(550);
    expect(view.frame).toHaveBeenLastCalledWith(.45, true);
    view.canvas.dispatchEvent(new MouseEvent('click', { bubbles: true, detail: 2, clientX: 500, clientY: 400 }));
    expect(view.onGround).toHaveBeenCalledWith({ x: expect.any(Number), z: expect.any(Number) }, true);
  });

  it('retires an incomplete Hall instead of making an invisible scene interactive', async () => {
    const view = mount();
    view.board.update(basic);
    view.fail[0]!();
    await Promise.resolve();
    view.scans.forEach(finish => finish());
    view.flush();
    view.clickFloor();
    expect(view.onContextLoss).toHaveBeenCalledOnce();
    expect(view.onPresented).not.toHaveBeenCalled();
    expect(view.onGround).not.toHaveBeenCalled();
  });

  it('projects only visible server-published interests, keeps a spent camp and removes the destination glow after arrival', () => {
    const view = mount({ sandbox: true });
    const close = { x: 0, z: 0 }, distant = { x: 200, z: 0 };
    const state: DioramaState = { ...basic, motion: true, party: [
      member('p', 'character.player.self'), member('m', 'character.mina'),
      member('t', 'character.thomas', true), member('m2', 'character.mane'),
    ], spatialEncounter: { id: 'enemy', enemyKey: 'canon.enemy.veilleur-tapis', approach: close },
    spatialMerchant: { id: 'counter', approach: close }, spatialRest: { id: 'rest', approach: close, used: false },
    spatialGate: [{ id: 'threshold', approach: close }, { id: 'far', approach: distant }],
    spatialCaches: [{ id: 'cache', point: close }, { id: 'far', point: distant }],
    spatialEcho: [{ id: 'ledger', point: close }, { id: 'far', point: distant }] };
    view.destination.mockReturnValue(close);
    view.board.update(state);
    view.scans.forEach(finish => finish());
    view.flush();
    expect(view.onProjection.mock.lastCall?.[0]).toMatchObject({
      spatialMerchant: expect.any(Object), spatialEncounter: { id: 'enemy' }, spatialRest: { id: 'rest' },
      spatialGate: { threshold: expect.any(Object) }, spatialCaches: { cache: expect.any(Object) },
      spatialEcho: { ledger: expect.any(Object) }, spatialInterests: { servant: expect.any(Object), console: expect.any(Object) },
    });
    const first = view.onProjection.mock.lastCall?.[0];
    for (const kind of ['spatialGate', 'spatialCaches', 'spatialEcho']) expect(first[kind]).not.toHaveProperty('far');
    const scene = render.draw.mock.lastCall?.[0] as Scene;
    const glows = () => {
      const shown: Mesh[] = [];
      scene.traverse(object => {
        if (object instanceof Mesh && object.geometry.parameters?.width === 2.1 && object.visible
          && object.parent === scene.children[1]) shown.push(object);
      });
      return shown.length;
    };
    const before = glows();
    expect(before).toBeGreaterThanOrEqual(3);
    view.destination.mockReturnValue(undefined);
    view.board.update({ ...state, spatialRest: { ...state.spatialRest!, used: true }, spatialCaches: [] });
    view.flush(200);
    expect(view.onProjection.mock.lastCall?.[0]).toMatchObject({ spatialRest: { id: 'rest' }, spatialCaches: {} });
    expect(glows()).toBeLessThan(before);
  });

  it('keeps actors attached to the server poses through a camera turn and removes an ally when the party changes', () => {
    const view = mount();
    const porteur = member('p', 'character.player.self');
    const mina = member('m', 'character.mina');
    const thomas = member('t', 'character.thomas');
    view.board.update({ ...basic, party: [porteur, mina], partyPresentation: 'group' });
    view.scans.forEach(finish => finish());
    view.flush();
    const scene = render.draw.mock.lastCall?.[0] as Scene;
    const player = scene.getObjectByName('hall-pixel-porteur')!;
    const original = scene.getObjectByName('hall-pixel-mina')!;
    expect(player.position.x).toBe(0);
    expect(player.position.z).toBe(1);
    expect(original.visible).toBe(true);
    const bearing = player.rotation.y;
    view.board.turn(2);
    view.flush(220);
    expect(player.rotation.y).not.toBe(bearing);
    expect(player.position.x).toBe(0);
    expect(player.position.z).toBe(1);
    view.board.update({ ...basic, party: [porteur, thomas], partyPresentation: 'group' });
    view.flush(320);
    expect(scene.getObjectByName('hall-pixel-mina')).toBeUndefined();
    expect(scene.getObjectByName('hall-pixel-thomas')?.visible).toBe(true);
    view.board.update({ ...basic, party: [porteur, { ...thomas, isDefeated: true }], partyPresentation: 'group' });
    view.flush(420);
    expect(scene.getObjectByName('hall-pixel-thomas')?.visible).toBe(false);
  });

  it('shows only the leader in free movement and restores the group for an event', () => {
    const view = mount();
    const party = [member('p', 'character.player.self'), member('m', 'character.mina')];
    view.board.update({ ...basic, party: [...party].reverse() });
    view.scans.forEach(finish => finish());
    view.flush();
    const scene = render.draw.mock.lastCall?.[0] as Scene;
    expect(scene.getObjectByName('hall-pixel-porteur')?.visible).toBe(true);
    expect(scene.getObjectByName('hall-pixel-mina')?.visible).not.toBe(true);
    view.board.update({ ...basic, party, spatialTray: { id: 'tray', approach: { x: 0, z: 0 }, cue: 'dialogue' } });
    view.flush(220);
    expect(scene.getObjectByName('hall-pixel-mina')?.visible).toBe(true);
    view.board.update({ ...basic, party: [party[1]!], partyPresentation: 'leader' });
    view.flush(320);
    expect(scene.getObjectByName('hall-pixel-mina')?.visible).toBe(false);
    expect(scene.getObjectByName('hall-pixel-porteur')?.visible).toBe(true);
  });

  it('reuses the Palier scene and its depth occlusion without leaking Hall-only markers', () => {
    const art = palierArt();
    const view = mount({ room: 'room.palier', art });
    const point = { x: 0, z: 0 };
    view.board.update({ ...basic, lit: false, merchant: true, spatialMerchant: { id: 'cart', approach: point },
      spatialTray: { id: 'tray', approach: point, cue: 'arrival' }, spatialRest: { id: 'fire', approach: point, used: false },
      spatialEncounter: { id: 'hall-only', enemyKey: 'canon.enemy.veilleur-tapis', approach: point },
      spatialCaches: [{ id: 'cache', point }], spatialGate: [{ id: 'hall-door', approach: point }],
      spatialEcho: [{ id: 'tome', point }],
    });
    view.scans.forEach(finish => finish());
    view.flush();
    const projected = view.onProjection.mock.lastCall?.[0];
    for (const name of ['spatialMerchant', 'spatialTray', 'spatialRest', 'spatialEncounter', 'spatialGate']) expect(projected).not.toHaveProperty(name);
    expect(projected).toMatchObject({ spatialCaches: {}, spatialEcho: { tome: expect.any(Object) } });
    expect(art.update).toHaveBeenCalledWith(expect.anything(), 0, 0, false, [0, 0], [
      expect.objectContaining({ y: 1.15 }), expect.objectContaining({ y: .55 }), expect.objectContaining({ y: .55 }),
    ]);
  });

  it('preserves left and right sprite orientations without flickering at an orbital angle boundary', () => {
    expect([0, .8, -.8, 1.8, -1.8, Math.PI].map(yaw => hallDioramaSpriteFace(yaw)))
      .toEqual(['S', 'SE', 'SW', 'E', 'W', 'N']);
    expect(hallDioramaSpriteFace(.40, 'S')).toBe('S');
    expect(hallDioramaSpriteFace(.52, 'S')).toBe('SE');
  });
});
