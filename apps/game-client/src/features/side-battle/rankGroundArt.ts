import { BufferGeometry, DoubleSide, Group, LineBasicMaterial, LineLoop, Mesh, MeshBasicMaterial, Vector3 } from 'three';
import type { Fighter } from './battle';
import { worldRankZones } from './formation';
import { rankFadeInMs, rankFadeOutMs } from './rankBoard';
import type { CombatRank } from './ranks';

export type RankGuidesState = { visible: boolean; motion: boolean; active?: Pick<Fighter,'side'|'rank'> | null;
  legal: readonly CombatRank[]; hover?: CombatRank | null; sealed: ReadonlySet<CombatRank>; safe: ReadonlySet<CombatRank> };

export function createRankGroundArt() {
  const group = new Group();
  const tiles = worldRankZones().map(zone => {
    const plane = (y: number) => new BufferGeometry().setFromPoints(zone.corners.map(({x,z}) => new Vector3(x,y,z)));
    const fillGeometry = plane(.066).setIndex([0,1,2,0,2,3]);
    const lineGeometry = plane(.071);
    const fill = new Mesh(fillGeometry, new MeshBasicMaterial({ side: DoubleSide, transparent: true, depthWrite: false }));
    const border = new LineLoop(lineGeometry, new LineBasicMaterial({ transparent: true, depthWrite: false }));
    fill.renderOrder = 2;
    border.renderOrder = 3;
    group.add(fill, border);
    return { ...zone, fill, border };
  });
  group.visible = false;
  let state: RankGuidesState | undefined;
  let from = 0, to = 0, start = 0, duration = 0;
  function opacity(now: number) {
    const t = duration ? Math.min(1, Math.max(0, (now - start) / duration)) : 1;
    return from + (to - from) * (t * t * (3 - 2 * t));
  }
  function update(now: number) {
    const alpha = opacity(now);
    group.visible = alpha > .001;
    if (!state || !group.visible) return;
    for (const tile of tiles) {
      const active = tile.side === state.active?.side && tile.rank === state.active.rank;
      const legal = tile.side === 'ally' && state.legal.includes(tile.rank);
      const marked = tile.side === 'ally' && state.sealed.has(tile.rank);
      const safe = tile.side === 'ally' && state.safe.has(tile.rank);
      const color = legal || active ? '#ffcf76' : marked ? '#dd7cee' : safe ? '#8bffd9' : tile.side === 'ally' ? '#9ed0e6' : '#f2ad98';
      tile.fill.material.color.set(color);
      tile.border.material.color.set(color);
      tile.fill.material.opacity = alpha * (legal ? state.hover === tile.rank ? .22 : .15 : active ? .113 : .033);
      tile.border.material.opacity = alpha * (legal || active ? .87 : marked || safe ? .65 : .41);
    }
  }
  return {
    group, update,
    set(next: RankGuidesState, now: number) {
      state = next;
      const target = next.visible ? 1 : 0;
      if (target !== to || (!next.motion && duration)) {
        from = opacity(now);
        to = target;
        start = now;
        duration = next.motion ? (target ? rankFadeInMs : rankFadeOutMs) : 0;
      }
      update(now);
    },
    moving(now: number) { return now - start < duration; },
    dispose() {
      for (const { fill, border } of tiles) {
        fill.geometry.dispose(); fill.material.dispose();
        border.geometry.dispose(); border.material.dispose();
      }
    },
  };
}
