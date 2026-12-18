import { describe, expect, it } from 'vitest';
import { PerspectiveCamera, Vector3 } from 'three';
import { makeBattleFixture } from './battle.fixture';
import { battleCamera, battleCameraFor, combatMotion, fieldOfView, fighterPosition, projectActionFrame, projectFormation, projectRankZones, worldRankZones, projectSpellGroundWave } from './formation';
import { combatRanks } from './ranks';

const aspect = 16 / 9;
const { fighters } = makeBattleFixture();
const pilgrim = fighters[0]!, scribe = fighters[2]!, watcher = fighters[4]!;

describe('formation du combat de profil', () => {
  it('uses the moving pages rather than a lunge from the Tome pedestal', () => {
    const cue = { actor: 'tome', target: 'hero', action: 'enemy', motion: 'claw',
      message: '', tomeAction: 'tourner' } as const;
    for (const progress of [.15, .45, .70, 1]) {
      expect(combatMotion(cue, { x: 4, z: 0 }, { x: -4, z: 0 }, progress))
        .toMatchObject({ x: 0, z: 0, lift: 0, tilt: 0 });
    }
  });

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

  it('loads the lantern on the back foot and steps up without travelling across ranks', () => {
    const strike = { actor: pilgrim.id, target: watcher.id, action: 'strike', message: '', lanternStrike: true } as const;
    const pose = (t: number, x = 14) => combatMotion(strike, { x: 0, z: 0 }, { x, z: -4 }, t);
    expect(pose(.24).x).toBeLessThan(0);
    expect(pose(.54).x).toBeGreaterThan(0);
    expect(pose(.54).lift).toBeGreaterThan(0);
    expect(pose(.54, 4).x).toBeCloseTo(pose(.54).x);
    expect(pose(1).x).toBeCloseTo(0);
    expect(pose(1).lift).toBeCloseTo(0);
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

  it('puts all living units inside their mirrored tactical zones at each tested aspect', () => {
    for (const rank of combatRanks) {
      const lineup = fighters.map(fighter => ({ ...fighter, rank }));
      for (const screenAspect of [4 / 3, 16 / 9, 21 / 9]) {
        const points = projectFormation(lineup, screenAspect);
        const zones = projectRankZones(screenAspect, lineup);
        for (const f of lineup) {
          const point = points[f.id]!;
          const q = zones.find(zone => zone.side === f.side && zone.rank === rank)!.corners;
          const signs = q.map(({x,y}, index) => {
            const next = q[(index + 1) % q.length]!;
            return (next.x-x) * (point.feet-y) - (next.y-y) * (point.groundX-x);
          });
          expect(signs.every(value => value >= 0) || signs.every(value => value <= 0)).toBe(true);
          expect(point.x - point.width! / 2).toBeGreaterThan(0);
          expect(point.x + point.width! / 2).toBeLessThan(100);
        }
        for (const side of ['ally','enemy']) {
          const team = lineup.filter(f => f.side === side);
          expect(new Set(team.map(f => points[f.id]!.feet)).size).toBe(team.length);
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

  it('keeps both magnified formations separated in the native camera', () => {
    expect(battleCamera.distanceZ).toBeGreaterThan(17.6);
    expect(fighterPosition(fighters, pilgrim).scale).toBeLessThan(.85);
    expect(fighterPosition(fighters, watcher).scale).toBeLessThan(.92);
    const points = projectFormation(fighters, aspect);
    const closestAlly = Math.max(...fighters.filter(f => f.side === 'ally').map(f => points[f.id]!.x + points[f.id]!.width! / 2));
    const closestEnemy = Math.min(...fighters.filter(f => f.side === 'enemy').map(f => points[f.id]!.x - points[f.id]!.width! / 2));
    expect(closestEnemy - closestAlly).toBeGreaterThan(12);
  });

  it('leaves room for the bottom dock and separates the closest mirrored ranks', () => {
    for (const screenAspect of [4 / 3, 16 / 9, 21 / 9]) {
      const zones = projectRankZones(screenAspect, fighters);
      const ally = zones.find(z => z.side === 'ally' && z.rank === 'front')!;
      const enemy = zones.find(z => z.side === 'enemy' && z.rank === 'front')!;
      expect(Math.min(...enemy.corners.map(p => p.x)) - Math.max(...ally.corners.map(p => p.x))).toBeGreaterThan(7);
      expect(Math.max(...zones.map(z => z.label.y))).toBeLessThan(75);
    }
  });

  it('keeps the same silhouette and framing across enemy levels and rarities', () => {
    const standard = { ...watcher, level: 1, slot: 1, rarity: 'Common' as const };
    const lineup = [standard, { ...standard, id: 'enemy-far', slot: 0 }, { ...standard, id: 'enemy-middle', slot: 2 }];
    const baseline = fighterPosition(lineup, standard);
    for (const [level, rarity] of [[2, 'Rare'], [7, 'Legendary'], [21, 'Chromatic'], [null, 'Epic']] as const) {
      const enemy = { ...standard, level, rarity };
      const next = [enemy, ...lineup.slice(1)];
      expect(fighterPosition(next, enemy)).toEqual(baseline);
      expect(battleCameraFor(next)).toEqual(battleCameraFor(lineup));
      expect(projectFormation(next, aspect)).toEqual(projectFormation(lineup, aspect));
    }
  });

  it('centres a boss in a shared rank and reflows after KO and slot reuse', () => {
    const boss = { ...watcher, isBoss: true, slot: 0 };
    const near = { ...fighters[5]!, rank: boss.rank, slot: 1 };
    const far = { ...fighters[6]!, rank: boss.rank, slot: 2 };
    const lineup = [near, far, boss];
    const expected = fighterPosition(lineup, boss);
    expect(fighterPosition(lineup, near).z).toBeGreaterThan(expected.z);
    expect(fighterPosition(lineup, far).z).toBeLessThan(expected.z);
    const ko = [{ ...far, hp: 0 }, near, boss];
    expect(fighterPosition(ko, boss)).not.toEqual(expected);
    const after = [...ko, { ...far, id: 'replacement' }];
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

  it('fits a full formation and aligns its hit areas and depth lanes with Three.js', () => {
    const lineup = fighters.map(fighter => ({
      ...fighter, rank: 'back' as const,
      ...(fighter.side === 'enemy' ? { level: 7, figure: 'veilleur-tapis' } : {}),
    }));
    expect(battleCameraFor(lineup)).toEqual(battleCamera);
    for (const screenAspect of [4 / 3, 16 / 9, 21 / 9]) {
      const {height, distanceZ, aim} = battleCameraFor(lineup);
      const camera = new PerspectiveCamera(fieldOfView(screenAspect, lineup), screenAspect, .1, 55);
      camera.position.set(0, height, distanceZ);
      camera.lookAt(0, aim, 0);
      camera.updateMatrixWorld();

      const anchors = projectFormation(lineup, screenAspect);
      for (const fighter of lineup) {
        const {x, z, scale, head, width} = fighterPosition(lineup, fighter);
        const point = anchors[fighter.id]!;
        const projectedHead = new Vector3(x, head * scale, z).project(camera);
        const projectedOuterEdge = new Vector3(x + Math.sign(x) * width * scale / 2, head * scale, z).project(camera);
        expect(Math.abs(projectedOuterEdge.x)).toBeLessThan(1);
        expect(point.y).toBeCloseTo(50 - 50 * projectedHead.y, 8);
        expect(point.y).toBeGreaterThan(0);
        expect(point.feet).toBeLessThan(100);

      }
      const enemyAnchors = lineup.filter(fighter => fighter.side === 'enemy')
        .map(fighter => anchors[fighter.id]!).sort((a, b) => a.feet - b.feet);
      expect(new Set(enemyAnchors.map(anchor => anchor.feet)).size).toBe(3);
      expect(fieldOfView(screenAspect, lineup.map(fighter => ({ ...fighter, hp: 0, rank: 'front' })))).toBe(camera.fov);
    }
  });

  it('changing rank moves the character and the destination group without changing stable slots', () => {
    const initial = makeBattleFixture();
    const moved = { ...initial, fighters: initial.fighters.map(f => f.id === pilgrim.id ? { ...f, rank: 'back' as const } : f) };
    const before = fighterPosition(initial.fighters, pilgrim);
    const after = fighterPosition(moved.fighters, moved.fighters[0]!);
    expect(fighterPosition(initial.fighters, scribe)).not.toEqual(fighterPosition(moved.fighters, scribe));
    expect(moved.fighters[0]!.slot).toBe(pilgrim.slot);
    expect(after.x).toBeLessThan(before.x);
    expect(after.z).not.toBe(before.z);
  });

  it('aligns the click areas and rank guides to the perspective camera', () => {
    const {height, distanceZ, aim} = battleCamera;
    const camera = new PerspectiveCamera(fieldOfView(aspect, fighters), aspect, .1, 64);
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
    const corner = worldRankZones().find(zone => zone.side === 'enemy' && zone.rank === watcher.rank)!.corners[0]!;
    const projected = projectRankZones(aspect, fighters).find(zone => zone.side === 'enemy' && zone.rank === watcher.rank)!.corners[0]!;
    const world = new Vector3(corner.x, .05, corner.z).project(camera);
    expect(projected.x).toBeCloseTo(50 + 50 * world.x, 8);
    expect(projected.y).toBeCloseTo(50 - 50 * world.y, 8);
  });

  it('sizes spell impacts by camera depth rather than silhouette height or tactical rank', () => {
    const near = { ...pilgrim, slot: 0 };
    const far = { ...pilgrim, id: 'far', slot: 3 };
    const lineup = [near, far];
    const points = projectFormation(lineup, aspect);
    expect(points[near.id]!.fxScale).toBeGreaterThan(1.05);
    expect(points[far.id]!.fxScale).toBeLessThan(.95);
    const tall = projectFormation([{ ...near, figure:'thomas' }, far], aspect);
    expect(tall[near.id]!.fxScale).toBe(points[near.id]!.fxScale);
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
