import { onMounted, watch, type Ref } from 'vue';
import type { HospitalSpriteKey } from './hospitalScene';
import type { createHospitalSprites } from './bakeHospitalSprites';

export interface PalaceScenery {
  (key: HospitalSpriteKey): HTMLCanvasElement | null;
  ground?: (key: HospitalSpriteKey) => HTMLCanvasElement | null;
  material?: (original: HTMLCanvasElement) => HTMLCanvasElement;
}

/** One context per scene: native models, native ground, and shaded authored silhouettes. */
export function useHospitalScenery(theme: Readonly<Ref<string>>, repaint: () => void): PalaceScenery {
  let sprites: ReturnType<typeof createHospitalSprites> = null;

  onMounted(() => {
    watch(theme, (value, _previous, onCleanup) => {
      if (!value || typeof WebGL2RenderingContext === 'undefined') return;
      let active = true;
      onCleanup(() => {
        active = false;
        sprites?.dispose();
        sprites = null;
      });
      // Keep Three.js out of the initial bundle and never block the native map.
      void import('./bakeHospitalSprites').then(({ createHospitalSprites }) => {
        if (!active) return;
        sprites = createHospitalSprites();
        if (sprites) repaint();
      }).catch(() => { /* Canvas remains the renderer if WebGL or the module is unavailable. */ });
    }, { immediate: true });
  });

  return Object.assign(
    (key: HospitalSpriteKey) => sprites?.getSprite(key) ?? null,
    {
      ground: (key: HospitalSpriteKey) => sprites?.getGround(key) ?? null,
      material: (original: HTMLCanvasElement) => sprites?.relight(original) ?? original,
    },
  );
}
