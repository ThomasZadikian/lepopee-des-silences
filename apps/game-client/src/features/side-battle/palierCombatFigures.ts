import { hallCombatSheet } from './hallPixelMotion';
import { NearestFilter, CanvasTexture, Group, LinearFilter, LinearMipmapLinearFilter, Mesh, PlaneGeometry, SRGBColorSpace, TextureLoader, type Texture } from 'three';
import type { Fighter } from './battle';
import { illustratedCombat, type BattleIllustrationPose } from './illustratedCombat';
import { createIllustratedCombatMaterial } from './illustratedCombatMaterial';
import { TOME_FIGURE } from './palierCombatArt';
import { createPalierTome, disposePalierTomeTextures, loadPalierTomeTextures,
  type PalierTomeAction, type PalierTomeTextures } from './palierTome';

export const tomeClosedHeight = 1.28;
type Look = Fighter['side'] | undefined;
type TomeMaskPose = 'face' | 'ferme' | 'dos';

const tomeMaskSize = [1, 1.44] as const;
const tomeMaskBooks = {
  face: [1, 338 / 485, .69 + .249],
  ferme: [.62, .608, .69 + .23],
  dos: [.95, .9, .69 + .28],
} as const;

/** Composite only the visible alpha of the independent book and pedestal for
 * the focus filter; the actual book, paper and ink still render normally. */
function tomeFocusMask(textures: PalierTomeTextures, pose: TomeMaskPose) {
  const canvas = document.createElement('canvas');
  canvas.width = 512;
  canvas.height = Math.round(canvas.width * tomeMaskSize[1]);
  const ctx = canvas.getContext('2d');
  if (!ctx) return undefined;
  const draw = (key: TomeMaskPose | 'pupitre', width: number, height: number, center: number) => {
    const resolution = canvas.width;
    ctx.drawImage(textures[key].image as CanvasImageSource, (1 - width) / 2 * resolution,
      canvas.height - (center + height / 2) * resolution, width * resolution, height * resolution);
  };
  draw('pupitre', .69, .82, .41);
  const [bookWidth, bookHeight, bookCenter] = tomeMaskBooks[pose];
  draw(pose, bookWidth, bookHeight, bookCenter);
  return new CanvasTexture(canvas);
}

/** Shared texture per card, with per-fighter materials and an independently animated Tome. */
export function createPalierCombatFigures(onReady: () => void) {
  const loader = new TextureLoader();
  const geometry = new PlaneGeometry(1, 1);
  const materials: ReturnType<typeof createIllustratedCombatMaterial>[] = [];
  const tomes: ReturnType<typeof createPalierTome>[] = [];
  const tomeMasks = new Map<TomeMaskPose, Texture>();
  const cards = new Map<string, { texture: Texture; ready: boolean }>();
  let boxTextures: Promise<PalierTomeTextures> | undefined;
  let loadedTomeTextures: PalierTomeTextures | undefined;
  let disposed = false;
  let pixelRatio = 1;

  function getTexture(url: string) {
    const cached = cards.get(url);
    if (cached) return cached;
    const loaded = { ready: false, texture: loader.load(url, () => {
      if (disposed) return;
      loaded.ready = true;
      onReady();
    }) };
    loaded.texture.colorSpace = SRGBColorSpace;
    loaded.texture.minFilter = LinearMipmapLinearFilter;
    loaded.texture.magFilter = LinearFilter;
    cards.set(url, loaded);
    return loaded;
  }

  function make(figure: string, side: Fighter['side'], localHeight: number, canUseTome = false, pixelArt = false) {
    const card = new Group();
    card.name = `battle-illustration-${figure}`;
    if (canUseTome && figure === TOME_FIGURE && side === 'enemy') {
      let tome: ReturnType<typeof createPalierTome> | undefined;
      let look: readonly [boolean, Look] = [false, undefined];
      let pose: TomeMaskPose = 'face';
      let halo: Mesh | undefined;
      let strength = 1;
      let haloBrush: ReturnType<typeof createIllustratedCombatMaterial> | undefined;
      function syncLook() {
        tome?.tone(look[0]);
        if (tome && loadedTomeTextures && !look[0] && look[1]) {
          let map = tomeMasks.get(pose);
          if (!map) {
            map = tomeFocusMask(loadedTomeTextures, pose);
            if (map) tomeMasks.set(pose, map);
          }
          if (map) {
            if (!halo) {
              haloBrush = createIllustratedCombatMaterial(map, true);
              haloBrush.setPixelRatio(pixelRatio);
              materials.push(haloBrush);
              halo = new Mesh(geometry, haloBrush.material);
              halo.scale.set(tomeMaskSize[0] * 2, tomeMaskSize[1] * 2, 1);
              halo.position.set(0, tomeMaskSize[1] / 2, -.018);
              tome.root.add(halo);
            }
            if (haloBrush) {
              haloBrush.material.map = map;
              haloBrush.tone(false, look[1]);
              haloBrush.haloStrength(strength);
            }
          }
        }
        if (halo) halo.visible = !look[0] && Boolean(look[1]);
      }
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
        syncLook();
        card.add(tome.root);
        tomes.push(tome);
        onReady();
      }).catch(() => { /* Keep the procedural stand-in if the art cannot load. */ });
      return { kind: 'tome', card, ready: () => !!tome, tone(muted: boolean, highlight?: Look) {
        look = [muted, highlight];
        syncLook();
      }, haloStrength(next: number) {
        strength = next;
        haloBrush?.haloStrength(next);
      }, update(action: PalierTomeAction, seconds: number, sway = 0) {
        if (!tome) return;
        tome.book.position.y = .69 + sway;
        tome.update(action, seconds);
        const next = action === 'dos' || action === 'ferme' ? action : 'face';
        if (pose !== next) { pose = next; syncLook(); }
      } } as const;
    }

    const base = illustratedCombat(figure, side);
    if (!base) return undefined;
    const sheet = pixelArt ? hallCombatSheet(figure) : undefined;
    const entry = getTexture(sheet?.url ?? base.combatUrl);
    if (sheet) {
      entry.texture.minFilter = entry.texture.magFilter = NearestFilter;
      entry.texture.generateMipmaps = false;
    }
    const brush = createIllustratedCombatMaterial(entry.texture);
    brush.setPixelRatio(pixelRatio);
    const picture = new Mesh(geometry, brush.material);
    materials.push(brush);
    card.add(picture);
    let pose: BattleIllustrationPose | undefined;

    if (sheet) {
      // The material pads the quad on all four sides for the targeting halo.
      const unit = localHeight / sheet.height;
      picture.scale.set(384 * unit, 288 * unit, 1);
      picture.position.y = 60 * unit;
      brush.setFrame(0);
    }
    function syncPose() {
      if (sheet) {
        if (pose) card.userData.pose = pose;
        else delete card.userData.pose;
        return;
      }
      const proposed = illustratedCombat(figure, side, pose);
      const variant = proposed && proposed !== base ? proposed : undefined;
      const swap = variant ? cards.get(variant.combatUrl) : undefined;
      const displayed = variant && swap?.ready ? variant : base!;
      const visibleHeight = localHeight * displayed.height / base!.height;
      picture.material.map = swap?.ready ? swap.texture : entry.texture;
      picture.scale.set(visibleHeight * displayed.aspect * 2, visibleHeight * 2, 1);
      picture.position.y = visibleHeight / 2;
      if (pose && displayed === variant) card.userData.pose = pose;
      else delete card.userData.pose;
    }

    const reverence = illustratedCombat(figure, side, 'majordome-reverence');
    if (!sheet && reverence && reverence !== base) getTexture(reverence.combatUrl);
    syncPose();
    return { kind: 'illustration', card, ready: () => entry.ready,
      tone(muted: boolean, highlight?: Look) { brush.tone(muted, highlight); },
      haloStrength(strength: number) { brush.haloStrength(strength); },
      fade(alpha: number) { brush.material.opacity = alpha; },
      protect(enabled: boolean) { brush.protect(enabled); },
      setFrame: sheet ? brush.setFrame : undefined,
      setPose(next?: BattleIllustrationPose) { pose = next; syncPose(); },
    } as const;
  }

  return { make, setPixelRatio(dpr: number) {
    pixelRatio = dpr;
    for (const material of materials) material.setPixelRatio(dpr);
  }, dispose() {
    disposed = true;
    for (const { texture } of cards.values()) texture.dispose();
    for (const mask of tomeMasks.values()) mask.dispose();
    for (const { material } of materials) material.dispose();
    geometry.dispose();
    for (const tome of tomes) tome.dispose();
    if (loadedTomeTextures) disposePalierTomeTextures(loadedTomeTextures);
    cards.clear();
  } };
}
