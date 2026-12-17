import hallVitraux from '../../assets/hall-combat/vitraux-de-nuit.webp';

export const hallCombatBackdropUrl = hallVitraux;

// RunPage prefetches the lazy combat module during the entry handoff and
// before Him'Lit’s introduction. Warm the same URL the stage will render.
if (typeof Image !== 'undefined') {
  const preload = new Image();
  preload.src = hallCombatBackdropUrl;
  void preload.decode?.().catch(() => { /* Keep the native Hall until the DOM image loads. */ });
}
