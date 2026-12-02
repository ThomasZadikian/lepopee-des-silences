import { onMounted, watch, type Ref } from 'vue';
import { HOSPITAL_ROOM } from './hospitalTheme';
import type { HospitalSpriteKey } from './hospitalScene';
import type { createHospitalSprites } from './bakeHospitalSprites';

export function useHospitalScenery(theme: Readonly<Ref<string>>, repaint: () => void) {
  let sprites: ReturnType<typeof createHospitalSprites> = null;

  onMounted(() => {
    watch(theme, (value, _previous, onCleanup) => {
      if (value !== HOSPITAL_ROOM || typeof WebGL2RenderingContext === 'undefined') return;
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

  return (key: HospitalSpriteKey) => sprites?.getSprite(key) ?? null;
}
