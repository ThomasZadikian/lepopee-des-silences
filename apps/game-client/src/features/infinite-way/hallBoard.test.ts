// @vitest-environment jsdom
import { Group, Points, ShaderMaterial, type Scene } from 'three';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { createHallBoard, type HallPosition } from './hallBoard';

const backdrop = vi.hoisted(() => ({
  figure: vi.fn(),
  setTrail: vi.fn(),
  setTreasures: vi.fn(),
  render: vi.fn(),
  resize: vi.fn(),
  dispose: vi.fn(),
}));
const renderer = vi.hoisted(() => ({
  target: null as Scene | null,
  render: vi.fn(),
  setSize: vi.fn(),
  setDrawingBufferSize: vi.fn(),
  setClearColor: vi.fn(),
  setPixelRatio: vi.fn(),
  forceContextLoss: vi.fn(),
  dispose: vi.fn(),
}));
vi.mock('./hallProjectionArt', () => ({ createHallProjectionArt: () => backdrop }));
vi.mock('./islandProjectionArt', () => ({ createIslandProjectionArt: () => backdrop }));
vi.mock('three', async importOriginal => {
  const three = await importOriginal<typeof import('three')>();
  class MockRenderer {
    domElement = document.createElement('canvas');
    autoClear = true;
    setSize = renderer.setSize;
    setDrawingBufferSize = renderer.setDrawingBufferSize;
    setClearColor = renderer.setClearColor;
    setPixelRatio = renderer.setPixelRatio;
    forceContextLoss = renderer.forceContextLoss;
    dispose = renderer.dispose;
    render(scene: Scene) { renderer.target = scene; renderer.render(scene); }
  }
  return { ...three, WebGLRenderer: MockRenderer };
});

const positions: HallPosition[] = [
  { id: 'memory', x: 30, y: 62, asset: 'registre', miniatureScale: .7 },
  { id: 'rest', x: 50, y: 64, asset: 'the' },
  { id: 'merchant', x: 65, y: 59, asset: 'salon' },
  { id: 'rug', x: 27, y: 54, asset: 'tapis' },
  { id: 'npc', x: 45, y: 57, asset: 'majordome' },
  { id: 'comb', x: 75, y: 58, asset: 'veilleur' },
  { id: 'unknown', x: 84, y: 60 },
  { id: 'exit', x: 64, y: 41, door: true },
];

describe('plateau de projection Infinite Way', () => {
  let host: HTMLElement;
  let board: ReturnType<typeof createHallBoard> | undefined;
  let size: { width: number; height: number };
  let resize: () => void;
  let hidden: boolean;
  let sequence: number;
  let frames: Map<number, FrameRequestCallback>;
  const disconnect = vi.fn();

  beforeEach(() => {
    vi.clearAllMocks();
    backdrop.figure.mockReset();
    renderer.target = null;
    host = document.createElement('div');
    size = { width: 1366, height: 575 };
    Object.defineProperties(host, {
      clientWidth: { get: () => size.width },
      clientHeight: { get: () => size.height },
    });
    hidden = false;
    vi.spyOn(document, 'hidden', 'get').mockImplementation(() => hidden);
    frames = new Map();
    sequence = 0;
    vi.stubGlobal('requestAnimationFrame', (call: FrameRequestCallback) => { frames.set(++sequence, call); return sequence; });
    vi.stubGlobal('cancelAnimationFrame', (id: number) => frames.delete(id));
    vi.stubGlobal('ResizeObserver', class {
      constructor(cb: () => void) { resize = cb; }
      observe() {}
      disconnect = disconnect;
    });
  });
  afterEach(() => {
    board?.dispose();
    board = undefined;
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
  });
  function nextFrame(time: number) {
    const callbacks = [...frames.values()];
    frames.clear();
    callbacks.forEach(callback => callback(time));
  }
  const anchors = () => renderer.target?.children.filter(child => child instanceof Group) ?? [];

  it('shows no Hall node overlays and forwards only the hovered destination to the backdrop', () => {
    board = createHallBoard(host, positions, vi.fn(), 'Seuil', { hall: true });
    expect(host.querySelector('canvas')).not.toBeNull();
    expect(renderer.setDrawingBufferSize).toHaveBeenLastCalledWith(1366, 575, 1);
    expect(backdrop.resize).toHaveBeenCalledTimes(1);
    expect(backdrop.figure).not.toHaveBeenCalled();
    expect(anchors()).toHaveLength(0);

    const treasures = [{ nodeId: 'comb', x: .86, z: -2, canClaim: false }];
    board.update({ current: 'memory', reachable: ['rest'], preview: ['comb'], hovered: 'rest', motion: true, treasures });
    expect(backdrop.setTreasures).toHaveBeenLastCalledWith(treasures);
    expect(backdrop.setTrail).toHaveBeenLastCalledWith(expect.objectContaining({ hovered: 'rest', preview: ['comb'] }));
    const old = renderer.render.mock.calls.length;
    nextFrame(100);
    nextFrame(105);
    expect(renderer.render).toHaveBeenCalledTimes(old + 1);
    expect(backdrop.render).toHaveBeenLastCalledWith(expect.anything(), 100, true, true);

    board.update({ current: 'rest', reachable: ['merchant'], motion: true, suspend: true });
    expect(frames.size).toBe(0);
    expect(renderer.render).toHaveBeenCalledTimes(old + 1);
    board.update({ current: 'rest', reachable: ['merchant'], motion: false });
    expect(backdrop.setTrail).toHaveBeenLastCalledWith(expect.objectContaining({ hovered: undefined }));
    expect(backdrop.render).toHaveBeenLastCalledWith(expect.anything(), 0, false, true);
    expect(renderer.target?.children.find(child => child instanceof Points)?.visible).toBe(false);
    expect(frames.size).toBe(0);
  });

  it('matches Hall raster detail to the committed zoom without allocating on hover or per travel frame', () => {
    board = createHallBoard(host, positions, vi.fn(), 'Seuil', { hall: true });
    const base = { current: 'memory', reachable: ['rest'], motion: false };
    board.update({ ...base, zoom: 1.55, suspend: true });
    expect(renderer.setDrawingBufferSize).toHaveBeenCalledTimes(1);
    board.update({ ...base, zoom: 1.55 });
    expect(renderer.setDrawingBufferSize).toHaveBeenLastCalledWith(1366, 575, 1.55);
    expect(backdrop.resize).toHaveBeenLastCalledWith(expect.anything(), 1366, 575, 1.55);
    board.update({ ...base, zoom: 1.55, hovered: 'rest' });
    expect(renderer.setDrawingBufferSize).toHaveBeenCalledTimes(2);
    board.update({ ...base, zoom: 1 });
    expect(renderer.setDrawingBufferSize).toHaveBeenLastCalledWith(1366, 575, 1);
  });

  it('bounds extra Hall pixels on wide HiDPI screens', () => {
    vi.stubGlobal('devicePixelRatio', 2);
    size = { width: 2560, height: 1080 };
    board = createHallBoard(host, positions, vi.fn(), 'Seuil', { hall: true });
    board.update({ current: 'memory', reachable: [], motion: false, zoom: 1.55 });
    const [w, h, ratio] = renderer.setDrawingBufferSize.mock.lastCall!;
    expect(ratio).toBeGreaterThan(1);
    expect(Math.floor(w * ratio) * Math.floor(h * ratio)).toBeLessThanOrEqual(3_200_000);
    expect(renderer.setDrawingBufferSize).toHaveBeenCalledOnce();
  });

  it('animates the detail of visible props and drifts the motes in a single fixed buffer on the island', () => {
    board = createHallBoard(host, positions, vi.fn(), 'Seuil', { island: true });
    const page = renderer.target!.getObjectByName('page')!;
    const vapor = renderer.target!.getObjectByName('vapeur-1')!;
    const lid = renderer.target!.getObjectByName('couvercle')!;
    const points = renderer.target!.children.find(child => child instanceof Points)!;
    const material = points.material as ShaderMaterial;
    const coordinates = points.geometry.getAttribute('position');

    board.update({ current: 'memory', reachable: ['rest', 'merchant'], motion: true });
    nextFrame(1000);
    const first = [page.rotation.z, vapor.position.y, lid.rotation.x];
    nextFrame(2100);
    for (const [i, second] of [page.rotation.z, vapor.position.y, lid.rotation.x].entries())
      expect(second).not.toBeCloseTo(first[i]!, 4);
    expect(material.uniforms.seconds?.value).toBe(2.1);
    expect(points.geometry.getAttribute('position')).toBe(coordinates);
    expect(coordinates.count).toBe(42);

    board.update({ current: 'memory', reachable: ['rest', 'merchant'], motion: false });
    expect(vapor.visible).toBe(false);
    expect(page.rotation.z).toBe(.21);
    expect(lid.rotation.x).toBe(-.09);
    expect(points.visible).toBe(false);
    expect(frames.size).toBe(0);
  });

  it('pauses frames in a hidden tab and releases the canvas and listener when WebGL is lost', () => {
    const lost = vi.fn();
    board = createHallBoard(host, positions, lost, 'Rupture');
    const canvas = host.querySelector('canvas')!;
    expect(backdrop.resize).not.toHaveBeenCalled();
    board.update({ current: 'memory', reachable: ['rest'], preview: ['comb'], motion: true });
    const ordinaryRoomNodes = anchors().slice(1);
    expect(ordinaryRoomNodes[5]?.children[0]?.visible).toBe(false);
    hidden = true;
    document.dispatchEvent(new Event('visibilitychange'));
    expect(frames.size).toBe(0);
    hidden = false;
    document.dispatchEvent(new Event('visibilitychange'));
    expect(frames.size).toBe(1);

    size.width = 0;
    resize();
    expect(renderer.setSize).toHaveBeenCalledTimes(1);
    size.width = 1024;
    resize();
    expect(renderer.setSize).toHaveBeenLastCalledWith(1024, 575, false);
    canvas.dispatchEvent(new Event('webglcontextlost'));
    expect(lost).toHaveBeenCalledOnce();
    expect(frames.size).toBe(0);
    resize();
    expect(renderer.setSize).toHaveBeenCalledTimes(2);
    board.dispose();
    board = undefined;
    expect(renderer.dispose).toHaveBeenCalledOnce();
    expect(renderer.forceContextLoss).toHaveBeenCalledOnce();
    expect(disconnect).toHaveBeenCalledOnce();
    expect(host.querySelector('canvas')).toBeNull();
    canvas.dispatchEvent(new Event('webglcontextlost'));
    expect(lost).toHaveBeenCalledOnce();
  });
});
