import { DoubleSide, Group, Mesh, MeshBasicMaterial, PlaneGeometry, SRGBColorSpace, TextureLoader, type Texture } from 'three';
import type { Fighter } from './battle';
import { palierEnemyVisual, TOME_FIGURE } from './palierCombatArt';
import { createPalierTome, disposePalierTomeTextures, loadPalierTomeTextures,
  type PalierTomeAction, type PalierTomeTextures } from './palierTome';

export const tomeClosedHeight = 1.28;
type Look = Fighter['side'] | undefined;

/** Shared texture per card, with per-fighter materials and an independently animated Tome. */
export function createPalierCombatFigures(onReady: () => void) {
  const loader = new TextureLoader();
  const materials: MeshBasicMaterial[] = [];
  const geometries: PlaneGeometry[] = [];
  const tomes: ReturnType<typeof createPalierTome>[] = [];
  const cards = new Map<string, { texture: Texture; ready: boolean }>();
  let boxTextures: Promise<PalierTomeTextures> | undefined;
  let loadedTomeTextures: PalierTomeTextures | undefined;
  let disposed = false;

  function make(figure: string, localHeight: number) {
    const card = new Group();
    card.name = `palier-${figure}`;
    if (figure === TOME_FIGURE) {
      let tome: ReturnType<typeof createPalierTome> | undefined;
      let look: readonly [boolean, Look] = [false, undefined];
      boxTextures ??= loadPalierTomeTextures();
      void boxTextures.then(textures => {
        if (disposed) {
          if (!loadedTomeTextures) disposePalierTomeTextures(textures);
          loadedTomeTextures = textures;
          return;
        }
        loadedTomeTextures = textures;
        tome = createPalierTome(textures);
        tome.root.scale.setScalar(localHeight / tomeClosedHeight);
        tome.tone(...look);
        card.add(tome.root);
        tomes.push(tome);
        onReady();
      }).catch(() => { /* Keep the procedural stand-in if the art cannot load. */ });
      return { card, ready: () => !!tome, tone(muted: boolean, highlight?: Look) {
        look = [muted, highlight];
        tome?.tone(...look);
      }, update(action: PalierTomeAction, seconds: number, sway = 0) {
        if (!tome) return;
        tome.book.position.y = .69 + sway;
        tome.update(action, seconds);
      } };
    }

    const visual = palierEnemyVisual(figure);
    if (!visual) return undefined;
    let entry = cards.get(visual.combatUrl);
    if (!entry) {
      const loaded = { ready: false, texture: loader.load(visual.combatUrl, () => {
        if (disposed) return;
        loaded.ready = true;
        onReady();
      }) };
      loaded.texture.colorSpace = SRGBColorSpace;
      cards.set(visual.combatUrl, loaded);
      entry = loaded;
    }
    const geometry = new PlaneGeometry(localHeight * visual.aspect, localHeight);
    const material = new MeshBasicMaterial({
      map: entry.texture, side: DoubleSide, alphaTest: .18, toneMapped: false,
    });
    geometries.push(geometry);
    materials.push(material);
    const picture = new Mesh(geometry, material);
    picture.position.y = localHeight / 2;
    card.add(picture);
    return { card, ready: () => entry.ready, tone(muted: boolean, highlight?: Look) {
      material.color.set(muted ? '#9a969f' : highlight === 'enemy' ? '#ffc6c6' : '#ffffff');
    }, update(_action: PalierTomeAction, _seconds: number, _sway?: number) { /* Static supplied card. */ } };
  }

  return { make, dispose() {
    disposed = true;
    for (const { texture } of cards.values()) texture.dispose();
    for (const material of materials) material.dispose();
    for (const geometry of geometries) geometry.dispose();
    for (const tome of tomes) tome.dispose();
    if (loadedTomeTextures) disposePalierTomeTextures(loadedTomeTextures);
    cards.clear();
  } };
}
