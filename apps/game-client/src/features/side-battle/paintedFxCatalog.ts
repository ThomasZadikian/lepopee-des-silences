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
export const paintedPreloadLayers = (key: string) => rows.get(key)?.variants
  .flatMap(row => row.layers.filter(id => modules[id]?.phase !== 'hold')) ?? [];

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

/** Resource cache bounded to the current combat. An unknown/failed atlas never hides legacy art. */
export function createPaintedAtlasCache(onReady: () => void) {
  const records = new Map<string, { image: HTMLImageElement; ready: boolean }>();
  let released = false;
  function load(id: string) {
    const src = paintedUrl(id), m = paintedModule(id);
    if (!src || !m || released || records.has(id) || typeof Image === 'undefined') return;
    const image = new Image();
    const record = { image, ready: false };
    records.set(id, record);
    image.decoding = 'async';
    image.onload = () => {
      if (released) return;
      const expectedRows = Math.ceil(m.frames / m.columns);
      if (image.naturalWidth !== m.columns * m.cell[0] || image.naturalHeight !== expectedRows * m.cell[1]) return;
      record.ready = true;
      onReady();
    };
    image.src = src;
  }
  return { load, ready: (id: string) => records.get(id)?.ready === true, dispose() {
    released = true;
    for (const { image } of records.values()) { image.onload = null; image.removeAttribute('src'); }
    records.clear();
  } };
}
