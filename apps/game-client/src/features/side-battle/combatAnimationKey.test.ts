import { afterEach, describe, expect, it, vi } from 'vitest';
import type { TacticalCombatEventDto } from '../combat/types/combatContracts';
import manifest from '../../assets/combat-fx/manifest.json';
import { animationEvent, animationKey } from './combatAnimationKey';
import { createPaintedAtlasCache, paintedModule, paintedPreloadLayers } from './paintedFxCatalog';
import { paintBattleBeat, type PaintedBeat } from './paintedFxTracks';

function action(skillKey: string): TacticalCombatEventDto {
  return { kind:'Skill', skillKey, actorId:'a', actorName:'Mina', targetId:'b', skillName:'Rémanence',
    impacts:[{ combatantId:'b', vitalityDelta:10, missed:false, defeated:false }] };
}

describe('combat animation identity', () => {
  it('uses the same artwork across display names and power changes for every catalog key', () => {
    for (const { skillKey } of manifest.actions) {
      if (!skillKey) continue;
      const base = action(skillKey);
      const variant = { ...base, skillName:'Renforcé', skillKey:' '+skillKey.toUpperCase()+' ', impacts:[] };
      expect(animationEvent(variant).skillKey).toBe(animationEvent(base).skillKey);
      expect(paintedPreloadLayers(variant.skillKey)).toEqual(paintedPreloadLayers(skillKey));
      expect(variant.skillKey).not.toBe(skillKey);
    }
    expect(animationKey('skill.basic.strike')).toBe('action.basic.attack');
    expect(animationKey('skill.hall.sentinel.gate.release')).not.toBe(animationKey('skill.hall.sentinel.gate'));
    expect(animationKey('skill.hall.sentinel.gate.unknown')).toBe('skill.hall.sentinel.gate.unknown');
  });

  it('retains the local apparition after a rank upgrade and an extra recipient', () => {
    const event = action('skill.mina.stand-proud');
    const upgraded = { ...event, skillName:'Rémanence II', impacts:[
      {...event.impacts[0]!,vitalityDelta:25}, {...event.impacts[0]!,combatantId:'c'},
    ]};
    const tracks = (value: TacticalCombatEventDto) => {
      const beat: PaintedBeat = { id:1,start:0,event:animationEvent(value),pose:{
        actor:'a',target:'b',action:'strike',message:'',standProud:'strike',
      }};
      return paintBattleBeat(beat,[],[],true).map(t=>[t.module,t.target]);
    };
    expect(tracks(event)).toContainEqual(['bear','b']);
    expect(tracks(upgraded)).toEqual(tracks(event));
  });
});

describe('illustrations on a fresh run', () => {
  afterEach(() => { vi.unstubAllGlobals(); vi.useRealTimers(); });
  function setup() {
    vi.useFakeTimers();
    const images: HTMLImageElement[] = [];
    const m = paintedModule('bear')!;
    vi.stubGlobal('Image', class {
      naturalWidth = m.columns * m.cell[0];
      naturalHeight = Math.ceil(m.frames / m.columns) * m.cell[1];
      constructor() { images.push(this as unknown as HTMLImageElement); }
      removeAttribute() {}
    });
    const cache = createPaintedAtlasCache(()=>{}, id=>id+'.png');
    return { cache, images };
  }
  it('waits once for a cold cast, reuses loaded art and clears all pending requests on exit', async () => {
    for (let run=0;run<2;run++) {
      const {cache,images}=setup();
      cache.load('bear');
      const started = vi.fn();
      const pending = cache.prepare(['bear','bear'])!.then(started);
      await vi.advanceTimersByTimeAsync(315);
      expect(started).not.toHaveBeenCalled();
      expect(images).toHaveLength(1);
      images[0]!.onload!(new Event('load'));
      await pending;
      expect(cache.prepare(['bear'])).toBeUndefined();
      const cancelled = cache.prepare(['help']);
      cache.dispose();
      await cancelled;
      expect(cache.ready('bear')).toBe(false);
      expect(vi.getTimerCount()).toBe(0);
    }
  });
  it('retries failed preloads, bounds the wait and defers late textures to the next cast', async () => {
    const {cache,images}=setup();
    cache.load('bear');
    images[0]!.onerror!(new Event('error'));
    const pending = cache.prepare(['bear']);
    expect(images).toHaveLength(2);
    await vi.advanceTimersByTimeAsync(651);
    await pending;
    const cast = cache.snapshot();
    images[1]!.onload!(new Event('load'));
    expect(cast.has('bear')).toBe(false);
    expect(cache.snapshot().has('bear')).toBe(true);
    cache.dispose();
  });
});
