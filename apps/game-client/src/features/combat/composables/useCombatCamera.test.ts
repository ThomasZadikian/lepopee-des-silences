import { describe, expect, it } from 'vitest';

import { projectToScreenCamera } from '../../palace-map/composables/useTerrainDrawPlan';
import { COMBAT_DEFAULT_ZOOM, fitCombatOverview, frameCombatCamera, useCombatCamera } from './useCombatCamera';

describe('combat camera', () => {
  it('uses the fixed combat scale 0.55', () => {
    const camera = useCombatCamera();

    expect(COMBAT_DEFAULT_ZOOM).toBe(0.55);
    expect(camera.camera.value.zoom).toBe(0.55);
  });

  it('can focus instantly without changing the combat zoom', async () => {
    const camera = useCombatCamera();

    await camera.focusTo(7, 4, { instant: true });

    expect(camera.camera.value).toEqual({ camX: 7, camY: 4, zoom: 0.55 });
    expect(camera.isAnimating.value).toBe(false);
  });
});

const camera = { camX: 4, camY: 4, zoom: COMBAT_DEFAULT_ZOOM };
const viewport = { width: 1000, height: 700, topInset: 104, bottomInset: 165 };

describe('combat framing', () => {
  it('does not move when the caster, target and covered cells fit', () => {
    const caster = { x: 4, y: 4, above: 40 };
    const target = { x: 5, y: 5 };
    expect(frameCombatCamera(camera, viewport, [caster, target], [{ x: 5, y: 6 }])).toBeNull();
  });

  it('moves only until a covered cell clears the dock, preserving the normal zoom', () => {
    const caster = { x: 4, y: 4 };
    const target = { x: 5, y: 5 };
    const area = { x: 8, y: 8, below: 12 };
    const moved = frameCombatCamera(camera, viewport, [caster, target], [area]);
    expect(moved).not.toBeNull();
    const bumped = { ...camera, ...moved! };
    const params = { ...bumped, canvasWidth: 1000, canvasHeight: 700 };
    expect(projectToScreenCamera(area.x, area.y, params).screenY + area.below).toBeCloseTo(535);
    expect(projectToScreenCamera(caster.x, caster.y, params).screenY).toBeGreaterThan(112);
    expect(bumped.zoom).toBe(COMBAT_DEFAULT_ZOOM);
  });

  it('prefers the caster and target if an area cannot fit at normal zoom', () => {
    const caster = { x: 4, y: 4 };
    const target = { x: 5, y: 5 };
    const fullMap = [{ x: 0, y: 0 }, { x: 50, y: 50 }];
    expect(frameCombatCamera(camera, viewport, [caster, target], fullMap)).toBeNull();
  });

  it('fits a large arena only when asked, above the dock and below the timeline', () => {
    const overview = fitCombatOverview(viewport, 52, 33, 45);
    expect(overview).not.toBeNull();
    expect(overview!.zoom).toBeLessThan(COMBAT_DEFAULT_ZOOM);
    const params = { ...overview!, canvasWidth: viewport.width, canvasHeight: viewport.height };
    expect(projectToScreenCamera(51, 32, params).screenY).toBeLessThan(viewport.height - viewport.bottomInset);
    expect(projectToScreenCamera(0, 0, params).screenY).toBeGreaterThan(viewport.topInset);
  });

  it('switches zoom explicitly and restores the normal scale without changing the saved frame', () => {
    const controller = useCombatCamera();
    controller.jumpTo(6, 8);
    const savedFrame = controller.camera.value;
    controller.jumpTo(14, 15, 0.28);
    expect(controller.camera.value.zoom).toBe(0.28);
    controller.jumpTo(savedFrame.camX, savedFrame.camY, savedFrame.zoom);
    expect(controller.camera.value).toEqual({ camX: 6, camY: 8, zoom: COMBAT_DEFAULT_ZOOM });
  });
});
