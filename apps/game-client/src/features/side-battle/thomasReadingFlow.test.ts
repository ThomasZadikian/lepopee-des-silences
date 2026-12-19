import { describe, expect, it } from 'vitest';
import type { TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';
import type { BattlePose, Fighter } from './battle';
import { paintBattleBeat, paintedPlacement } from './paintedFxTracks';
import { paintedModule } from './paintedFxCatalog';
import { readingBookAnchor, readingPacketPlacement, readingPackets } from './thomasReadingFlow';

const thomas = { id: 'thomas', name: 'Thomas', figure: 'thomas', side: 'ally', rank: 'middle', hp: 40, maxHp: 40 } as const;
const subject = (id: string): Fighter => ({ id, name: id, figure: 'veilleur-tapis', side: 'enemy', rank: 'front', hp: 44, maxHp: 50 });
const fighters = [thomas, subject('one'), subject('two'), subject('unused')];
const anchors = {
  thomas: { x: 27, y: 48, feet: 70, groundX: 26 },
  one: { x: 76, y: 39, feet: 58, groundX: 75 },
  two: { x: 72, y: 46, feet: 68, groundX: 71 },
};
const make = (key: string, target: string, impacts: TacticalImpactDto[]): { event: TacticalCombatEventDto; pose: BattlePose } => ({
  event: { kind: 'Skill', actorId: 'thomas', actorName: 'Thomas', skillKey: key, skillName: key, targetId: target, impacts },
  pose: { actor: 'thomas', target, reading: true, action: 'strike', message: key, timing: { durationMs: 760, contactMs: 420 } },
});
const analyzed = { key: 'thomas.analyzed', name: 'Analysé', kind: 'StatModifier' };
const impact = (combatantId: string, delta = 0, marked = false): TacticalImpactDto => ({
  combatantId, vitalityDelta: delta, missed: false, defeated: false, ...(marked && { appliedEffects: [analyzed] }),
});
const glyphTracks = (tracks: ReturnType<typeof paintBattleBeat>) => tracks.filter(track => track.module === 'letters');

describe('Thomas painted reading flow', () => {
  it('starts on the subject and curves to the same steady grimoire for the whole cast', () => {
    const packet = readingPackets('analyst', 1, 0, 760, true)[0]!.packet;
    const a = readingPacketPlacement(packet, anchors.thomas, anchors.one, 1280, 720, 0, true);
    const mid = readingPacketPlacement(packet, anchors.thomas, anchors.one, 1280, 720, .5, true);
    const b = readingPacketPlacement(packet, anchors.thomas, anchors.one, 1280, 720, 1, true);
    const book = readingBookAnchor(anchors.thomas, 1280, 720);
    expect(a.x).toBeGreaterThan(mid.x);
    expect(mid.x).toBeGreaterThan(b.x);
    expect(mid.y).toBeLessThan((a.y + b.y) / 2 - 20);
    expect(b.x).toBeCloseTo(book.x);
    expect(b.y).toBeCloseTo(book.y);
    expect(mid.opacity).toBeGreaterThan(.8);
    expect(b.opacity).toBe(0);
    expect(b.w).toBeLessThan(a.w);
    const opposite = { ...anchors.one, x: 12 };
    const seen = readingPacketPlacement(packet, anchors.thomas, opposite, 1920, 1080, 0, true);
    expect(seen.x).toBeLessThan(readingBookAnchor(anchors.thomas, 1920, 1080).x);
  });

  it('stays still under reduced motion and spreads distinct marks rather than stacking them', () => {
    const still = readingPackets('erudition', 2, 0, 420, false);
    expect(still.every(packet => packet.delay === 0)).toBe(true);
    const [a, b] = still.map(({ packet }) => readingPacketPlacement(packet, anchors.thomas, anchors.one, 1280, 720, .4, false));
    const aLater = readingPacketPlacement(still[0]!.packet, anchors.thomas, anchors.one, 1280, 720, .9, false);
    expect(a).toEqual(aLater);
    expect(a?.x).not.toBe(b?.x);
  });

  it.each([
    ['analyst', 'one', [impact('one', 5, true)], ['one'], 4],
    ['erudition', 'one', [impact('one', 0, true), impact('two', 0, true), impact('unused')], ['one', 'two'], 6],
    ['synthesis', 'thomas', [impact('one', 6), impact('two', 0, true), impact('unused')], ['one', 'two'], 4],
  ] as const)('uses %s participants, one book and a bounded stagger, never all scene figures', (key, target, impacts, expected, count) => {
    const beat = { id: 2, start: 100, ...make('skill.thomas.' + key, target, [...impacts]) };
    const tracks = paintBattleBeat(beat, fighters, [], true);
    const book = tracks.find(track => track.readingBook)!;
    const glyphs = glyphTracks(tracks);
    expect(tracks.filter(track => track.module === 'book')).toHaveLength(1);
    expect(book.source).toBe('thomas');
    expect(glyphs).toHaveLength(count);
    expect(new Set(glyphs.map(track => track.target))).toEqual(new Set(expected));
    expect(new Set(glyphs.map(track => track.id)).size).toBe(count);
    expect(glyphs.every(track => track.start > beat.start && track.start + track.duration <= beat.start + 760)).toBe(true);
    expect(glyphs[1]!.start).toBeGreaterThan(glyphs[0]!.start);
    expect(paintedPlacement(book, paintedModule('book')!, anchors, 1280, 720, .2)?.x)
      .toBe(paintedPlacement(book, paintedModule('book')!, anchors, 1280, 720, .8)?.x);
  });

  it('does not replace the real damage contact in Synthèse or add damage art to the newly read target', () => {
    const beat = { id: 3, start: 100, ...make('skill.thomas.synthesis', 'thomas', [impact('one', 8), impact('two', 0, true)]) };
    const tracks = (targetId: string) => paintBattleBeat({ ...beat, settled: 500, impact: { targetId, step: 0, at: 500 } }, fighters,
      [{kind:'analyst-reading', anchorId:targetId, readerId:'thomas', variant:'synthesis', id: 2}], true);
    expect(tracks('one').some(track => track.phase === 'impact' && track.module === 'confirm' && track.target === 'one')).toBe(true);
    expect(tracks('two').some(track => track.phase === 'impact' && track.module === 'confirm')).toBe(false);
    expect(tracks('two').some(track => track.phase === 'impact' && track.module === 'scan' && track.target === 'two')).toBe(true);
  });
});
