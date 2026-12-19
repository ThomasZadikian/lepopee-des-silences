import { animationKey } from './combatAnimationKey';
import manifest from '../../assets/combat-fx/manifest.json';

export type PaintedFxModule = {
  file: string;
  color?: string;
  phase: 'cast' | 'travel' | 'impact' | 'hold' | 'release' | 'ground';
  layer: 'ground' | 'mid' | 'foreground';
  mode: string;
  anchor: 'source' | 'target' | 'shoulder' | 'feet' | 'stage' | 'segment' | 'path';
  cell: readonly [number, number];
  columns: number;
  frames: number;
  fps: number;
  pivot: readonly [number, number];
  widthInHeights: number;
  contactFrame: number | null;
  loopStart?: number;
  loopEnd?: number;
};
type Entry = { id: number; skillKey: string | null; variants: { variant: string; layers: string[] }[] };
const modules = manifest.modules as unknown as Readonly<Record<string, PaintedFxModule>>;
const entries = manifest.actions as Entry[];
const rows = new Map<number | string, Entry>(entries.flatMap<[number | string, Entry]>(row =>
  row.skillKey ? [[row.id, row], [row.skillKey, row]] : [[row.id, row]]));
const urls = import.meta.glob<string>('../../assets/combat-fx/png/*.png', {
  import: 'default', query: '?url', eager: true,
});
export const paintedModule = (id: string): PaintedFxModule | undefined => modules[id];
export const paintedUrl = (id: string) => urls[`../../assets/combat-fx/${modules[id]?.file}`];
export const paintedLayers = (key: number | string, variant?: string): readonly string[] =>
  rows.get(key)?.variants.find(row => row.variant === variant)?.layers ?? [];
export function paintedPreloadLayers(key: string) {
  const skill = animationKey(key);
  const primary = skill === 'skill.hall.plateau.service' ? 'skill.hall.plateau.grand-service' : skill;
  return rows.get(primary)?.variants.flatMap(row => row.layers) ?? [];
}

export function paintedFrame(id: string, elapsed: number, reduced: boolean,
  options: { loop?: boolean; contact?: boolean; approach?: boolean } = {}) {
  const m = modules[id];
  if (!m || elapsed < 0) return -1;
  const raw = Math.floor(elapsed * m.fps / 1000) + (options.contact ? m.contactFrame ?? 0 : 0);
  if (reduced) return Math.min(m.frames - 1, options.approach
    ? Math.max(0, (m.contactFrame ?? Math.ceil(m.frames / 2)) - 1) : m.contactFrame ?? Math.floor(m.frames / 2));
  if (options.loop && m.loopStart != null && m.loopEnd != null && raw > m.loopEnd)
    return m.loopStart + (raw - m.loopStart) % (m.loopEnd - m.loopStart + 1);
  if (options.approach && m.contactFrame != null) return Math.min(raw, m.contactFrame - 1);
  return raw < m.frames ? raw : -1;
}

/** Resource cache bounded to the current combat. Absence of art never blocks game resolution. */
export function createPaintedAtlasCache(onReady: () => void, resolveUrl = paintedUrl, art: Readonly<Record<string, string>> = {}, onError?: (id: string) => void) {
  type Record = {
    image: HTMLImageElement; ready: boolean; failed: boolean;
    loaded: Promise<void>; finish: () => void;
  };
  const records = new Map<string, Record>();
  let released = false;
  function load(id: string) {
    const src = art[id] ?? resolveUrl(id), m = paintedModule(id);
    if (!src || (!m && !art[id]) || released || records.has(id) || typeof Image === 'undefined') return;
    const image = new Image();
    let finish!: () => void;
    const loaded = new Promise<void>(resolve => { finish = resolve; });
    const record = { image, ready: false, failed: false, loaded, finish };
    records.set(id, record);
    image.decoding = 'async';
    const fail = () => { record.failed = true; finish(); if (!released) onError?.(id); };
    image.onerror = fail;
    image.onload = () => {
      if (released || record.failed) return;
      if (m && (image.naturalWidth !== m.columns * m.cell[0]
        || image.naturalHeight !== Math.ceil(m.frames / m.columns) * m.cell[1])) {
        fail();
        return;
      }
      record.ready = true;
      finish();
      onReady();
    };
    image.src = src;
  }
  // Start the replay clock only after the required layers are available.
  // Never block combat indefinitely on a stalled asset.
  function prepare(ids: readonly string[], budgetMs = 650): Promise<void> | undefined {
    const pending: Promise<void>[] = [];
    for (const id of new Set(ids)) {
      if (records.get(id)?.failed) records.delete(id);
      load(id);
      const record = records.get(id);
      if (!record || record.ready) continue;
      record.image.fetchPriority = 'high';
      pending.push(record.loaded);
    }
    if (!pending.length) return;
    return new Promise<void>(resolve => {
      const timeout = setTimeout(resolve, budgetMs);
      void Promise.all(pending).then(() => { clearTimeout(timeout); resolve(); });
    });
  }
  const ready = (id: string) => records.get(id)?.ready === true;
  function snapshot() {
    return new Set([...records.keys()].filter(ready));
  }
  return { load, ready, prepare, snapshot, dispose() {
    released = true;
    for (const { image, finish } of records.values()) {
      image.onload = image.onerror = null;
      image.removeAttribute('src');
      finish();
    }
    records.clear();
  } };
}
