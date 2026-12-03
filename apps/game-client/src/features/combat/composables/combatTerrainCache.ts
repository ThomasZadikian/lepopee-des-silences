/**
 * Cache de préparation, pas un second canevas : il ne retient que le dernier plan visible,
 * ses références de sprites et la révision du moteur procédural (Canvas → WebGL si disponible).
 * La géométrie projetée change d'identité après un zoom, un panoramique ou une surbrillance.
 * Aucun pixel ni effet animé n'est conservé par ce cache.
 */
export function createCombatTerrainCache<PlanEntry, Scenery, TerrainItem>() {
  type Snapshot = {
    plan: readonly PlanEntry[];
    scenery: Scenery;
    revision: number;
    terrain: readonly TerrainItem[];
  };
  let snapshot: Snapshot | undefined;

  function read(
    plan: readonly PlanEntry[],
    scenery: Scenery,
    revision: number,
    resolve: (entry: PlanEntry) => TerrainItem,
  ): readonly TerrainItem[] {
    if (snapshot?.plan === plan && snapshot.scenery === scenery && snapshot.revision === revision) {
      return snapshot.terrain;
    }

    const terrain = plan.map(resolve);
    snapshot = { plan, scenery, revision, terrain };
    return terrain;
  }

  return { read };
}

type DepthOrdered = { entry: { sortKey: number } };

/** Fusion des deux plans déjà triés. À profondeur égale, le terrain précède les unités et
 * l'ordre interne de chaque plan est préservé, comme avec l'ancien tri stable concaténé. */
export function mergeCombatDrawOrder<Terrain extends DepthOrdered, Unit extends DepthOrdered>(
  terrain: readonly Terrain[],
  units: readonly Unit[],
): readonly (Terrain | Unit)[] {
  if (units.length === 0) return terrain;
  if (terrain.length === 0) return units;

  const merged: (Terrain | Unit)[] = new Array(terrain.length + units.length);
  let terrainIndex = 0;
  let unitIndex = 0;
  let index = 0;
  while (terrainIndex < terrain.length && unitIndex < units.length) {
    const tile = terrain[terrainIndex]!;
    const unit = units[unitIndex]!;
    if (tile.entry.sortKey <= unit.entry.sortKey) {
      merged[index++] = tile;
      terrainIndex += 1;
    } else {
      merged[index++] = unit;
      unitIndex += 1;
    }
  }

  while (terrainIndex < terrain.length) merged[index++] = terrain[terrainIndex++]!;
  while (unitIndex < units.length) merged[index++] = units[unitIndex++]!;
  return merged;
}
