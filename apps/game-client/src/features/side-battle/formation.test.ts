import { describe, expect, it } from 'vitest';
import { PerspectiveCamera, Vector3 } from 'three';
import { makeBattleFixture } from './battle.fixture';
import { battleCamera, battleCameraFor, combatMotion, fieldOfView, fighterPosition, projectActionFrame, projectFormation, projectRankLanes, projectSpellGroundWave } from './formation';
import { combatRanks } from './ranks';

const aspect = 16 / 9;
const { fighters } = makeBattleFixture();
const pilgrim = fighters[0]!, scribe = fighters[2]!, watcher = fighters[4]!;

describe('formation du combat de profil', () => {
  it('moves a Bond animation across the arena in an arc and returns to the original rank', () => {
    const source = { x: -9, z: 2 };
    const target = { x: 6, z: -2 };
    const leap = { actor: 'porteur', target: 'enemy', action: 'strike', message: '', motion: 'leap' } as const;
    const rising = combatMotion(leap, source, target, .35);
    expect(rising.lift).toBeGreaterThan(1.3);
    const landing = combatMotion(leap, source, target, .54);
    expect(landing.x).toBeGreaterThan(13);
    expect(landing.z).toBeLessThan(-3);
    expect(landing.lift).toBeLessThan(.25);
    expect(combatMotion({ ...leap, motion: 'sword' }, source, target, .53).x).toBeLessThan(2);
    expect(combatMotion(leap, source, target, 1)).toMatchObject({ x: 0, z: -0, lift: 0 });
    const home = projectFormation(fighters, aspect);
    const result = projectActionFrame(fighters, aspect, { ...leap, actor: pilgrim.id, target: watcher.id }, 1);
    expect(result.points[pilgrim.id]).toEqual(home[pilgrim.id]);
  });

  it('holds the summoner on her rank while the target recoils', () => {
    const home = projectFormation(fighters, aspect);
    const summon = { actor: pilgrim.id, target: watcher.id, action: 'strike',
      message: '', motion: 'fist', standProud: 'strike' } as const;
    for (const aspect of [4 / 3, 16 / 9, 21 / 9]) {
      const lineup = projectFormation(fighters, aspect);
      const frame = projectActionFrame(fighters, aspect, summon, .62);
      expect(frame.points[pilgrim.id]).toEqual(lineup[pilgrim.id]);
      expect(frame.points[watcher.id]).not.toEqual(lineup[watcher.id]);
      expect(frame.pose).toMatchObject({ x: 0, z: 0, front: 0, rear: 0, lift: 0, swing: 0 });
    }
    expect(projectActionFrame(fighters, aspect, summon, 1).points).toEqual(home);
  });

  it('projects both riposte swings without returning to the slot or replaying the guard pose', () => {
    const home = projectFormation(fighters, aspect);
    for (const interpose of [undefined, { protectorId: pilgrim.id, protectedId: scribe.id, factor: 1 }]) {
      const first = { actor: pilgrim.id, target: watcher.id, action: 'strike', message: '', motion: 'riposte',
        riposteChain: 'opening' } as const;
      const second = { ...first, riposteChain: 'closing' } as const;
      const before = projectActionFrame(fighters, aspect, first, 1, interpose);
      const after = projectActionFrame(fighters, aspect, second, 0, interpose);
      expect(before.points[pilgrim.id]).toEqual(after.points[pilgrim.id]);
      expect(before.pose).toEqual(after.pose);
      expect(before.points[pilgrim.id]).not.toEqual(home[pilgrim.id]);
      const firstHit = projectActionFrame(fighters, aspect, first, .54, interpose);
      const secondHit = projectActionFrame(fighters, aspect, second, .54, interpose);
      expect(firstHit.pose?.contact).toBeGreaterThan(0);
      expect(secondHit.pose?.contact).toBeGreaterThan(0);
      expect(projectActionFrame(fighters, aspect, second, 1).points).toEqual(home);
    }
  });

  it('keeps the Rafale silhouette and stance continuous through all three impacts', () => {
    const stationary = projectFormation(fighters, aspect);
    const cue = { actor: pilgrim.id, target: watcher.id, action: 'strike', message: '', motion: 'flurry' } as const;
    const first = { ...cue, flurryChain: 'opening' } as const;
    const second = { ...cue, flurryChain: 'middle' } as const;
    const third = { ...cue, flurryChain: 'closing' } as const;
    const openingHandOff = projectActionFrame(fighters, aspect, first, 1);
    const middleHandOff = projectActionFrame(fighters, aspect, second, 1);
    expect(openingHandOff).toEqual(projectActionFrame(fighters, aspect, second, 0));
    expect(middleHandOff).toEqual(projectActionFrame(fighters, aspect, third, 0));
    expect(openingHandOff.points[pilgrim.id]).not.toEqual(stationary[pilgrim.id]);
    expect(projectActionFrame(fighters, aspect, third, 1).points).toEqual(stationary);
  });

  it('uses the same straight ground lane for any fighter at the same rank', () => {
    for (const rank of combatRanks) {
      const lineup = fighters.map(fighter => ({ ...fighter, rank }));
      const ally = lineup.filter(f => f.side === 'ally').map(f => fighterPosition(lineup, f));
      const enemy = lineup.filter(f => f.side === 'enemy').map(f => fighterPosition(lineup, f));
      expect(new Set(ally.map(p => p.x)).size).toBe(1);
      expect(new Set(enemy.map(p => p.x)).size).toBe(1);
      expect(ally[0]!.x).toBe(-enemy[0]!.x);
      expect(new Set(ally.map(p => p.z)).size).toBe(4);
      expect(new Set(enemy.map(p => p.z)).size).toBe(3);
      for (const screenAspect of [4 / 3, 16 / 9, 21 / 9]) {
        const points = projectFormation(lineup, screenAspect);
        for (const f of lineup) {
          const point = points[f.id]!;
          const {near, far} = projectRankLanes(screenAspect).find(lane => lane.side === f.side && lane.rank === rank)!;
          const groundX = far.x + (near.x - far.x) * (point.feet - far.y) / (near.y - far.y);
          expect(point.groundX).toBeCloseTo(groundX, 8);
          expect(point.x - point.width! / 2).toBeGreaterThan(0);
          expect(point.x + point.width! / 2).toBeLessThan(100);
          expect(point.y).toBeGreaterThan(0);
          expect(point.feet).toBeLessThan(100);
        }
        for (const side of ['ally', 'enemy']) {
          const slots = lineup.filter(f => f.side === side).map(f => points[f.id]!).sort((a, b) => a.feet - b.feet);
          slots.slice(1).forEach((slot, i) => expect(slot.y).toBeGreaterThan(slots[i]!.feet));
        }
      }
    }
  });

  it('projects the impact close to the protected ally without changing either rank', () => {
    const allies = [{ ...pilgrim, rank: 'back' as const }, { ...scribe, rank: 'front' as const }];
    const lineup = [...allies, watcher];
    const home = projectFormation(lineup, aspect);
    const guard = { protectorId: pilgrim.id, protectedId: scribe.id, factor: 1 };
    const cue = { actor: watcher.id, target: pilgrim.id, action: 'enemy' as const, motion: 'sword' as const, message: '' };
    const impact = projectActionFrame(lineup, aspect, cue, .54, guard).points;
    expect(impact[scribe.id]).toEqual(home[scribe.id]);
    expect(Math.abs(impact[pilgrim.id]!.x - home[scribe.id]!.x))
      .toBeLessThan(Math.abs(home[pilgrim.id]!.x - home[scribe.id]!.x));
    expect(Math.abs(impact[pilgrim.id]!.feet - home[scribe.id]!.feet)).toBeLessThan(3);
    const returned = projectActionFrame(lineup, aspect, null, 1).points;
    expect(returned).toEqual(home);
    expect(allies.map(fighter => fighter.rank)).toEqual(['back', 'front']);
  });

  it('frames both teams with a more distant camera and smaller models', () => {
    expect(battleCamera.distanceZ).toBeGreaterThan(17.6);
    expect(fighterPosition(fighters, pilgrim).scale).toBeLessThan(.61);
    expect(fighterPosition(fighters, watcher).scale).toBeLessThan(.92);
    const points = projectFormation(fighters, aspect);
    const closestAlly = Math.max(...fighters.filter(f => f.side === 'ally').map(f => points[f.id]!.x + points[f.id]!.width! / 2));
    const closestEnemy = Math.min(...fighters.filter(f => f.side === 'enemy').map(f => points[f.id]!.x - points[f.id]!.width! / 2));
    expect(closestEnemy - closestAlly).toBeGreaterThan(17);
  });

  it('adds ten percentage points of base size per enemy level, independent of rarity or rank', () => {
    const standard = { ...watcher, level: 1, slot: 1 };
    const baseline = fighterPosition([standard], standard).scale;
    for (const [level, multiplier] of [[1, 1], [2, 1.1], [3, 1.2], [7, 1.6]] as const) {
      const enemy = { ...standard, rank: 'front' as const, level, rarity: 'Rare' };
      expect(fighterPosition([enemy], enemy).scale).toBeCloseTo(multiplier * baseline);
    }
    const withoutLevel = { ...standard, level: null, rarity: 'Rare' };
    const highLevelAlly = { ...pilgrim, level: 7 };
    expect(fighterPosition([withoutLevel], withoutLevel).scale).toBe(baseline);
    expect(fighterPosition([highLevelAlly], highLevelAlly).scale).toBe(fighterPosition([pilgrim], pilgrim).scale);
  });

  it('centres the boss between both escorts without affecting ranks or moving them on KO and slot reuse', () => {
    const boss = { ...watcher, isBoss: true, slot: 0 };
    const near = { ...fighters[5]!, slot: 1 };
    const far = { ...fighters[6]!, slot: 2 };
    const lineup = [near, far, boss]; // Deliberately not ordered by visual slot.
    const expected = fighterPosition(lineup, boss);
    expect(expected.z).toBe(0);
    expect(expected.x).toBe(fighterPosition(lineup, { ...boss, isBoss: false }).x);
    expect(fighterPosition(lineup, near).z).toBeGreaterThan(0);
    expect(fighterPosition(lineup, far).z).toBeLessThan(0);
    expect(fighterPosition([boss], boss).z).toBe(0);
    const after = [{ ...far, hp: 0 }, near, boss, { ...far, id: 'replacement' }];
    expect(fighterPosition(after, boss)).toEqual(expected);
    expect(fighterPosition(after, after[3]!).z).toBe(fighterPosition(lineup, far).z);
  });

  it('keeps low-level boss escorts away from the bottom of the arena without scaling down their models', () => {
    const boss = { ...watcher, figure: 'grand-mannequin', isBoss: true, level: 7, slot: 0, rank: 'front' as const };
    const closeEscort = { ...fighters[5]!, figure: 'training-dummy', level: 1, slot: 1 };
    const farEscort = { ...closeEscort, id: 'far', slot: 2 };
    const lineup = [...fighters.filter(f => f.side === 'ally'), boss, closeEscort, farEscort];
    const position = fighterPosition(lineup, closeEscort);
    expect(position.z).toBeLessThan(5.2);
    expect(position.scale).toBe(fighterPosition([closeEscort], closeEscort).scale);
    for (const aspect of [4 / 3, 16 / 9, 21 / 9]) {
      const points = projectFormation(lineup, aspect);
      expect(points[closeEscort.id]!.feet).toBeLessThan(84);
      expect(points[farEscort.id]!.feet).toBeLessThan(points[boss.id]!.feet);
      expect(points[boss.id]!.feet).toBeLessThan(points[closeEscort.id]!.feet);
    }
  });

  it('fits a full level-seven formation and aligns its hit areas and depth lanes with Three.js', () => {
    const lineup = fighters.map(fighter => ({
      ...fighter, rank: 'back' as const,
      ...(fighter.side === 'enemy' ? { level: 7, figure: 'veilleur-tapis' } : {}),
    }));
    expect(battleCameraFor(lineup).height).toBeGreaterThan(battleCamera.height);
    for (const screenAspect of [4 / 3, 16 / 9, 21 / 9]) {
      const {height, distanceZ, aim} = battleCameraFor(lineup);
      const camera = new PerspectiveCamera(fieldOfView(screenAspect, lineup), screenAspect, .1, 55);
      camera.position.set(0, height, distanceZ);
      camera.lookAt(0, aim, 0);
      camera.updateMatrixWorld();

      const anchors = projectFormation(lineup, screenAspect);
      const backLane = projectRankLanes(screenAspect, lineup).find(lane => lane.side === 'enemy' && lane.rank === 'back')!;
      for (const fighter of lineup) {
        const {x, z, scale, head, width} = fighterPosition(lineup, fighter);
        const point = anchors[fighter.id]!;
        const projectedHead = new Vector3(x, head * scale, z).project(camera);
        const projectedOuterEdge = new Vector3(x + Math.sign(x) * width * scale / 2, head * scale, z).project(camera);
        expect(Math.abs(projectedOuterEdge.x)).toBeLessThan(1);
        expect(point.y).toBeCloseTo(50 - 50 * projectedHead.y, 8);
        expect(point.y).toBeGreaterThan(0);
        expect(point.feet).toBeLessThan(100);
        if (fighter.side === 'enemy') {
          const {near, far} = backLane;
          const groundX = far.x + (near.x - far.x) * (point.feet - far.y) / (near.y - far.y);
          expect(point.groundX).toBeCloseTo(groundX, 8);
        }
      }
      const enemyAnchors = lineup.filter(fighter => fighter.side === 'enemy')
        .map(fighter => anchors[fighter.id]!).sort((a, b) => a.feet - b.feet);
      enemyAnchors.slice(1).forEach((anchor, index) => expect(anchor.y).toBeGreaterThan(enemyAnchors[index]!.feet));
      expect(fieldOfView(screenAspect, lineup.map(fighter => ({ ...fighter, hp: 0, rank: 'front' })))).toBe(camera.fov);
    }
  });

  it('changing rank moves the character to a different lane without changing depth slot', () => {
    const initial = makeBattleFixture();
    const moved = { ...initial, fighters: initial.fighters.map(f => f.id === pilgrim.id ? { ...f, rank: 'back' as const } : f) };
    const before = fighterPosition(initial.fighters, pilgrim);
    const after = fighterPosition(moved.fighters, moved.fighters[0]!);
    expect(after.x).toBe(fighterPosition(moved.fighters, scribe).x);
    expect(after.x).toBeLessThan(before.x);
    expect(after.z).toBe(before.z);
  });

  it('aligns the click areas and rank guides to the perspective camera', () => {
    const {height, distanceZ, aim} = battleCamera;
    const camera = new PerspectiveCamera(fieldOfView(aspect), aspect, .1, 64);
    camera.position.set(0, height, distanceZ);
    camera.lookAt(0, aim, 0);
    camera.updateMatrixWorld();
    const points = projectFormation(fighters, aspect);
    for (const f of fighters) {
      const {x, z, scale, head} = fighterPosition(fighters, f);
      const screen = (y: number) => 50 - 50 * new Vector3(x, y, z).project(camera).y;
      expect(points[f.id]!.y).toBeCloseTo(screen(head * scale), 8);
      expect(points[f.id]!.feet).toBeCloseTo(screen(.05), 8);
    }
    const lane = projectRankLanes(aspect).find(l => l.side === 'enemy' && l.rank === watcher.rank)!;
    const world = new Vector3(fighterPosition(fighters, watcher).x, .05, 5.85).project(camera);
    expect(lane.near.x).toBeCloseTo(50 + 50 * world.x, 8);
    expect(lane.near.y).toBeCloseTo(50 - 50 * world.y, 8);
  });

  it('sizes spell impacts by camera depth rather than silhouette height or tactical rank', () => {
    const near = { ...pilgrim, slot: 0 };
    const far = { ...pilgrim, id: 'far', slot: 3 };
    const lineup = [near, far];
    const points = projectFormation(lineup, aspect);
    expect(points[near.id]!.fxScale).toBeGreaterThan(1.1);
    expect(points[far.id]!.fxScale).toBeLessThan(.95);
    const moved = projectFormation([{ ...near, rank: 'back' }, far], aspect);
    expect(moved[near.id]!.fxScale).toBe(points[near.id]!.fxScale);
  });

  it('projects a floor wave from the caster, with a larger foreground crest and stable path topology', () => {
    const wave = projectSpellGroundWave(fighters, aspect, pilgrim.id)!;
    expect(projectSpellGroundWave(fighters, aspect, 'missing')).toBeUndefined();
    expect(wave.frames).toHaveLength(10);
    expect(wave.frames.at(-1)?.curl).not.toBe(wave.frames[0]?.curl);
    expect(wave.frames.some(frame => /NaN|Infinity/.test(Object.values(frame).join('')))).toBe(false);
    const topology = (path: string) => path.match(/[MLlZ]/g);
    expect(topology(wave.frames[0]!.curl)).toEqual(topology(wave.frames.at(-1)!.curl));
    expect(topology(wave.frames[0]!.motes)).toEqual(topology(wave.frames.at(-1)!.motes));
    const numbers = (path: string) => path.match(/-?\d+\.\d+/g)!.map(Number);
    const ground = projectFormation(fighters, aspect)[pilgrim.id]!.feet * 6;
    const front = numbers(wave.still.reflection).filter((_, index) => index % 2);
    const back = numbers(wave.still.rear).filter((_, index) => index % 2);
    expect(Math.max(...front)).toBeGreaterThan(ground);
    expect(Math.min(...back)).toBeLessThan(ground);
    const narrower = projectSpellGroundWave(fighters, 4 / 3, pilgrim.id)!;
    expect(narrower.origin).not.toBe(wave.origin);
  });

  it('keeps the reader on the same spot while they raise the grimoire', () => {
    const cue = { actor: pilgrim.id, target: watcher.id, action: 'strike', message: '',
      reading: true, motion: 'grimoire' } as const;
    const frame = combatMotion(cue, fighterPosition(fighters, pilgrim), fighterPosition(fighters, watcher), .48);
    expect(frame).toMatchObject({ x: 0, z: 0, lift: 0, recoil: 0, tilt: 0 });
    expect(frame.swing).not.toBe(0);
  });

  it('lunges into the target’s depth, recoils after contact and returns to rest', () => {
    const action = { actor: pilgrim.id, target: watcher.id, action: 'strike' as const, message: '' };
    const origin = fighterPosition(fighters, pilgrim), target = fighterPosition(fighters, watcher);
    const lunge = combatMotion(action, origin, target, .42);
    expect(lunge.x).toBeGreaterThan(.8);
    expect(lunge.z).toBeLessThan(0);
    expect(lunge.recoil).toBe(0);
    expect(combatMotion(action, origin, target, .72).recoil).toBeGreaterThan(0);
    const rest = combatMotion(action, origin, target, 1);
    expect(Math.abs(rest.x) + Math.abs(rest.z) + Math.abs(rest.tilt) + Math.abs(rest.recoil)).toBe(0);
    const cover = combatMotion({actor:'guardian',target:'pilgrim',action:'cover',message:''}, origin, target, .5);
    expect(cover.x).toBe(0);
    expect(cover.tilt).toBeLessThan(0);
  });
});
