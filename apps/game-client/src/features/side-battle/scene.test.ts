// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { Group, Scene, type Camera } from 'three';
import { createSideBattleScene } from './scene';
import { makeBattleFixture } from './battle.fixture';
import type { Battle, BattlePose } from './battle';

const spy = vi.hoisted(() => ({
  render: vi.fn(), depth: vi.fn(), size: vi.fn(), pixelRatio: vi.fn(), rendererDispose: vi.fn(),
  decorate: vi.fn(), dim: vi.fn(), disposeDecor: vi.fn(), changeCandle: vi.fn(),
  lights: vi.fn(),
  cardReady: true, cardRefresh: undefined as (() => void) | undefined,
  cards: [] as { haloStrength: ReturnType<typeof vi.fn>; tone: ReturnType<typeof vi.fn>; protect: ReturnType<typeof vi.fn>; setPose: ReturnType<typeof vi.fn> }[],
}));
vi.mock('three', async original => ({
  ...await original<typeof import('three')>(),
  WebGLRenderer: class {
    domElement = document.createElement('canvas');
    autoClear = true;
    render = spy.render;
    clearDepth = spy.depth;
    setSize = spy.size;
    setPixelRatio = spy.pixelRatio;
    dispose = spy.rendererDispose;
  },
}));
vi.mock('./sharedHallStage', () => {
  function stage(name: string) {
    const group = new Group();
    group.name = name;
    return { group, candlePins: [], wallCandlePins: [], update: spy.decorate, setCandlesLit: spy.changeCandle, dispose: spy.disposeDecor };
  }
  return { createHallDioramaBattleStage: () => stage('diorama'), createSharedHallStage: () => stage('hall') };
});
vi.mock('../infinite-way/islandInterior', () => ({
  createIslandBattleStage: () => {
    const group = new Group();
    group.name = 'island';
    return { group, dispose: spy.disposeDecor };
  },
}));
vi.mock('../infinite-way/hallCandlelight', () => ({
  makeHallCandlelight: () => ({ scene: new Scene(), update: spy.lights, dispose: spy.dim }),
}));
vi.mock('./characterSpriteArt', () => ({
  createCharacterSpriteArt: () => ({ make: vi.fn(), dispose: vi.fn() }),
}));
vi.mock('./palierCombatFigures', () => ({
  createPalierCombatFigures: (notify: () => void) => {
    spy.cardRefresh = notify;
    return {
      make(key: string) {
        const card = new Group();
        card.name = 'illustration:' + key;
        const entry = { kind: 'illustration', card, ready: () => spy.cardReady, fade: vi.fn(), tone: vi.fn(), haloStrength: vi.fn(), protect: vi.fn(), setPose: vi.fn() };
        spy.cards.push(entry);
        return entry;
      },
      setPixelRatio: vi.fn(),
      dispose: vi.fn(),
    };
  },
}));
vi.mock('./constellationArt', () => ({
  makeConstellationArt: () => ({
    hall: () => new Group(),
    figure(figure: string) {
      const model = new Group();
      model.name = 'model:' + figure;
      if (figure !== 'mask') {
        for (const name of ['front', 'rear', 'cloth', 'gesture', 'head']) {
          const joint = new Group();
          joint.name = 'pose-' + name;
          model.add(joint);
        }
      }
      return model;
    },
    dispose: vi.fn(),
  }),
}));

let resize: () => void;
let now = 100;
let raf: FrameRequestCallback | undefined;
const releases: Array<() => void> = [];
beforeEach(() => {
  vi.clearAllMocks();
  now = 100;
  spy.cardReady = true;
  spy.cards = [];
  spy.cardRefresh = undefined;
  vi.spyOn(performance, 'now').mockImplementation(() => now);
  vi.stubGlobal('requestAnimationFrame', (call: FrameRequestCallback) => { raf = call; return 1; });
  vi.stubGlobal('cancelAnimationFrame', () => { raf = undefined; });
  vi.stubGlobal('ResizeObserver', class {
    constructor(call: () => void) { resize = call; }
    observe() {}
    disconnect() {}
  });
});
afterEach(() => {
  for (const run of releases.splice(0)) run();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});
function advance(ms: number) {
  now += ms;
  const callback = raf;
  raf = undefined;
  callback?.(now);
}
function make(room?: Parameters<typeof createSideBattleScene>[3], width = 1280) {
  const host = document.createElement('div');
  Object.defineProperties(host, {
    clientWidth: { get: () => width }, clientHeight: { get: () => 720 },
  });
  const lost = vi.fn(), project = vi.fn();
  const scene = createSideBattleScene(host, lost, project, room);
  let live = true;
  const dispose = () => { if (live) { live = false; scene.dispose(); } };
  releases.push(dispose);
  return { host, lost, project, scene, dispose };
}
function find(name: string) {
  return (spy.render.mock.calls as [Scene, Camera][]).flatMap(([s]) => {
    const node = s.getObjectByName(name);
    return node ? [node] : [];
  }).at(-1);
}

describe('combat renderer boundaries', () => {
  it.each([{ diorama: true, group: 'diorama' }, { diorama: false, group: 'hall' }])(
    'keeps live units and targets above the Hall backdrop ($group)', ({ diorama, group }) => {
      const { scene, project, host, lost, dispose } = make({ doors: [], sconcesExtinguished: false, diorama });
      const battle = makeBattleFixture();
      scene.update(battle, true);
      expect(find(group)?.visible).toBe(true);
      expect(find('illustration:porteur')?.visible).toBe(true);
      const initial = project.mock.lastCall?.[0];
      expect(initial.watcher.x).toBeGreaterThan(initial.pilgrim.x);
      expect(spy.size).toHaveBeenLastCalledWith(1280, 720, false);

      scene.setPendingSeals(new Set(['front', 'back']));
      const rendered = spy.render.mock.calls.length;
      scene.setIllustratedHall(true);
      expect(find(group)?.visible).toBe(false);
      expect(spy.render.mock.calls.length).toBeGreaterThan(rendered);
      const backdrop = (spy.render.mock.calls as [Scene][]).find(([s]) => !!s.getObjectByName(group))?.[0];
      expect(backdrop?.background).toBeNull();
      scene.setSconcesExtinguished(true);
      scene.setSconcesExtinguished(true);
      scene.setSconcesExtinguished(false);
      scene.setIllustratedHall(false);
      expect(find(group)?.visible).toBe(true);
      expect(backdrop?.background).not.toBeNull();

      scene.setUnavailable(['watcher']);
      scene.setTargetHighlight({ id: 'watcher', side: 'enemy' });
      scene.setTargetHighlight({ id: 'pilgrim', side: 'ally' });
      scene.setTargetHighlight({ id: 'pilot-missing', side: 'ally' });
      scene.setTargetHighlight(null);
      scene.setTargetHighlight(null);
      scene.setUnavailable([]);
      expect(spy.cards.some(sprite => sprite.tone.mock.calls.some(args => args[0] === true))).toBe(true);
      expect(spy.cards.some(sprite => sprite.tone.mock.calls.some(args => args[1] === 'ally'))).toBe(true);

      resize();
      const lostEvent = new Event('webglcontextlost', { cancelable: true });
      host.firstElementChild!.dispatchEvent(lostEvent);
      expect(lostEvent.defaultPrevented).toBe(true);
      expect(lost).toHaveBeenCalledOnce();
      dispose();
      resize();
      spy.cardRefresh?.();
      expect(host.childElementCount).toBe(0);
      expect(spy.rendererDispose).toHaveBeenCalledOnce();
    },
  );

  it('renders all eligible target halos and clears them without changing eligibility', () => {
    const { host, scene } = make();
    scene.update(makeBattleFixture(), true);
    const canvas = host.querySelector('canvas')!;
    scene.setTargetHighlight(null, [{ id:'pilgrim', side:'ally' }, { id:'watcher', side:'enemy' }]);
    expect(canvas.dataset.combatTargets).toBe('pilgrim:ally watcher:enemy');
    advance(700);
    expect(spy.cards[0]!.haloStrength.mock.lastCall?.[0]).toBeCloseTo(.58);
    scene.setUnavailable(['watcher']);
    expect(canvas.dataset.combatTargets).toBe('pilgrim:ally');
    scene.update(makeBattleFixture(), false);
    expect(spy.cards[0]!.haloStrength.mock.lastCall?.[0]).toBe(1);
    scene.setTargetHighlight(null);
    expect(canvas.dataset.combatTargets).toBeUndefined();
  });

  it('uses the visual roster for KO, replacements, and combat opening without changing anchors', () => {
    const { scene, project } = make({ doors: [], sconcesExtinguished: true, diorama: true });
    const battle = makeBattleFixture();
    scene.update(battle, true, now, null, true);
    expect(find('model:clay')?.parent?.visible).toBe(false);
    scene.update(battle, true, now);
    advance(180);
    const before = project.mock.lastCall?.[0];
    const changed = { ...battle, fighters: battle.fighters.map(fighter => fighter.id === 'pilgrim'
      ? { ...fighter, rank: 'back' as const, isRearProtected: true } : fighter.id === 'clay' ? { ...fighter, hp: 0 } : fighter) };
    scene.update(changed, true);
    expect(find('model:clay')?.parent?.visible).toBe(false);
    advance(160);
    advance(450);
    expect(project.mock.lastCall?.[0].pilgrim.x).toBeLessThan(before.pilgrim.x);
    expect(spy.cards.some(sprite => sprite.protect.mock.calls.some(args => args[0] === true))).toBe(true);
    scene.update({ ...changed, fighters: changed.fighters.filter(f => f.id !== 'clay') }, false);
    scene.update(battle, false);
    expect(find('model:clay')?.parent?.visible).toBe(true);
    spy.cardReady = false;
    spy.cardRefresh?.();
    expect(find('model:porteur')?.visible).toBe(true);
    expect(find('illustration:porteur')?.visible).toBe(false);
  });

  it.each([
    { action: 'strike', motion: 'leap' },
    { action: 'enemy', motion: 'spin' },
    { action: 'enemy', motion: 'back-jump' },
    { action: 'strike', flurryChain: 'middle' },
    { action: 'cover', standProud: true },
    { action: 'enemy', watcherPull: true },
    { action: 'enemy', reading: true },
  ] satisfies Partial<BattlePose>[])('advances and settles a staged ${motion} action', partial => {
    const { scene, project } = make({ doors: [], sconcesExtinguished: false, island: true });
    const battle: Battle = makeBattleFixture();
    scene.update(battle, true);
    const stable = project.mock.lastCall?.[0];
    const last: BattlePose = { action: 'strike', actor: 'pilgrim', target: 'watcher', message: '', ...partial };
    scene.update({ ...battle, last }, true);
    advance(180);
    advance(200);
    advance(450);
    advance(3000);
    expect(spy.depth).toHaveBeenCalled();
    scene.update({ ...battle, last: { ...last, action: 'pass' } }, false);
    expect(project.mock.lastCall?.[0]).toEqual(stable);
    scene.update({ ...battle, outcome: 'victory' }, true);
  });

  it.each([undefined, { doors: [], sconcesExtinguished: false, island: true }])(
    'renders the painted cast independently of the backdrop (%j)', room => {
      const { scene, host } = make(room);
      const battle = makeBattleFixture();
      scene.update(battle, false);
      expect(find('illustration:porteur')?.visible).toBe(true);
      expect(find('model:porteur')?.visible).toBe(false);
      expect(find('illustration:veilleur-tapis')?.visible).toBe(true);
      expect((host.firstChild as HTMLCanvasElement).dataset.combatFigures).toContain('watcher:veilleur-tapis');
    },
  );

  it('does not replace a non-Hall backdrop, including a zero-size initial host', () => {
    const { scene, project } = make(undefined, 0);
    expect(spy.size).not.toHaveBeenCalled();
    scene.setIllustratedHall(true);
    scene.setSconcesExtinguished(true);
    expect(spy.render).not.toHaveBeenCalled();
    scene.update(makeBattleFixture(), false);
    expect(project).toHaveBeenCalledOnce();
  });
});
