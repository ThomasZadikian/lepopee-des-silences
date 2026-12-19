import { describe, expect, it } from 'vitest';
import { paintedEventAssets, paintedRosterAssets } from './paintedFxPreload';
import type { Fighter } from './battle';
import type { TacticalCombatEventDto } from '../combat/types/combatContracts';

const fighter = (figure: string, spells: string[] = [], side: Fighter['side'] = 'ally'): Fighter =>
  ({ id: figure, figure, side, name: figure, rank:'front', hp:10, maxHp:10,
    spellRegisters: Object.fromEntries(spells.map(key => [key, 'Neutral'])) });
const event = (skillKey: string | null, data: Partial<TacticalCombatEventDto> = {}): TacticalCombatEventDto =>
  ({ actorId:'a', actorName:'A', kind:'Skill', skillName:skillKey, skillKey, impacts:[], ...data });

describe('painted encounter resources', () => {
  it('only warms the shared core and the assets for its participants and equipped skills', () => {
    const small = paintedRosterAssets([fighter('porteur'), fighter('porteur-plateau', [], 'enemy')]);
    expect(small).toContain('crit');
    expect(small.length).toBeLessThan(12);
    expect(small).not.toContain('wings');
    expect(small).not.toContain('gate.webp');
    expect(small).not.toContain('bear');
    const withMina = paintedRosterAssets([fighter('mina', ['skill.mina.stand-proud'])]);
    expect(withMina).toContain('bear');
    expect(withMina).toContain('echo.webp');
    expect(withMina).not.toContain('gate.webp');
  });

  it('includes exact late dependencies even when the roster did not announce the technique', () => {
    expect(paintedEventAssets(event('skill.thomas.analyst'))).toEqual(expect.arrayContaining(['letters','book']));
    expect(paintedEventAssets(event('skill.hall.sentinel.seal.release'))).toEqual(expect.arrayContaining(['gate.webp','quake']));
    expect(paintedEventAssets(event(null, {kind:'HimlitRewriteStart'}))).toEqual(expect.arrayContaining(['sigil','redbook']));
    expect(paintedEventAssets(event(null, {kind:'Move'}))).toContain('slide');
    expect(paintedEventAssets(event('unknown.custom'))).toEqual([]);
  });
});
