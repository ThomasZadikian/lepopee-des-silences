import { computed, ref, type ComputedRef } from 'vue';

import {
  cameraTileUnit,
  projectToScreenCamera,
  type CameraParams,
} from '../../palace-map/composables/useTerrainDrawPlan';

/**
 * Échelle visuelle du combat. Contrairement à l'ancien fit-to-grid, elle ne dépend jamais de
 * la taille de l'arène : une carte 12×12 et une carte 50×50 gardent des cases de même taille.
 */
export const COMBAT_DEFAULT_ZOOM = 0.55;

/** Durée nominale d'un recentrage court. La distance allonge légèrement ce temps. */
const CAMERA_FOCUS_BASE_MS = 260;
const CAMERA_FOCUS_MAX_MS = 620;
const CAMERA_FOCUS_MS_PER_CELL = 34;

/** Vitesse de rattrapage pendant qu'une unité marche. Élevée pour que la caméra reste au contact
 * de l'unité et n'ait pas à effectuer un second recentrage perceptible à la fin du trajet. */
const CAMERA_FOLLOW_SPEED = 16;

export type CombatCameraFocusOptions = {
  instant?: boolean;
  durationMs?: number;
};

export type CombatCameraController = {
  camera: ComputedRef<CameraParams>;
  isAnimating: ComputedRef<boolean>;
  jumpTo: (x: number, y: number, zoom?: number) => void;
  focusTo: (x: number, y: number, options?: CombatCameraFocusOptions) => Promise<void>;
  follow: (x: number, y: number, deltaSeconds: number) => void;
  cancel: () => void;
};

export type CombatCameraViewport = {
  width: number;
  height: number;
  /** Fixed Signal reserves, separate from the visibility/content of the HUD. */
  topInset?: number;
  bottomInset?: number;
  sideInset?: number;
  rightInset?: number;
};

export type CombatCameraPoint = {
  x: number;
  y: number;
  lift?: number;
  halfWidth?: number;
  above?: number;
  below?: number;
};

type ScreenRect = { left: number; top: number; right: number; bottom: number };
type CameraPosition = Pick<CameraParams, 'camX' | 'camY'>;
const COMBAT_PAN_EPSILON_PX = 0.5;
const OVERVIEW_MIN_ZOOM = 0.06;

function safeFrame({
  width, height, sideInset = 0, rightInset = sideInset, topInset = 0, bottomInset = 0,
}: CombatCameraViewport): ScreenRect {
  const horizontal = Math.min(width * 0.42, Math.max(width * 0.14, sideInset));
  return {
    left: horizontal,
    right: width - Math.min(width * 0.42, Math.max(width * 0.14, rightInset)),
    top: Math.min(height * 0.42, Math.max(height * 0.16, topInset)),
    bottom: height - Math.min(height * 0.42, Math.max(height * 0.16, bottomInset)),
  };
}

function screenBounds(
  points: readonly CombatCameraPoint[],
  params: Parameters<typeof projectToScreenCamera>[2],
): ScreenRect {
  const bounds = { left: Infinity, top: Infinity, right: -Infinity, bottom: -Infinity };
  for (const point of points) {
    const { screenX, screenY } = projectToScreenCamera(point.x, point.y, params);
    const y = screenY - (point.lift ?? 0);
    const halfWidth = point.halfWidth ?? 0;
    bounds.left = Math.min(bounds.left, screenX - halfWidth);
    bounds.right = Math.max(bounds.right, screenX + halfWidth);
    bounds.top = Math.min(bounds.top, y - (point.above ?? 0));
    bounds.bottom = Math.max(bounds.bottom, y + (point.below ?? 0));
  }
  return bounds;
}

function smallestShift(start: number, end: number, safeStart: number, safeEnd: number): number | null {
  const min = safeStart - start;
  const max = safeEnd - end;
  return min <= max ? Math.max(min, Math.min(0, max)) : null;
}

function axisShift(
  safeStart: number, safeEnd: number,
  fullStart: number, fullEnd: number,
  primaryStart: number, primaryEnd: number,
  fallbackCenter: number,
): number {
  return smallestShift(fullStart, fullEnd, safeStart, safeEnd)
    ?? smallestShift(primaryStart, primaryEnd, safeStart, safeEnd)
    ?? smallestShift(fallbackCenter, fallbackCenter, safeStart, safeEnd)
    ?? 0;
}

/**
 * Translate only as far as necessary, without changing zoom. If a map-wide zone exceeds
 * the safe area, prefer the actor and target; if even that pair does not fit, prefer the
 * last primary point (the target of an action, or the actor for movement).
 */
export function frameCombatCamera(
  camera: CameraParams,
  viewport: CombatCameraViewport,
  primary: readonly CombatCameraPoint[],
  extra: readonly CombatCameraPoint[] = [],
): CameraPosition | null {
  const fallback = primary.at(-1);
  if (!fallback || viewport.width <= 0 || viewport.height <= 0 || camera.zoom <= 0) return null;
  const frame = safeFrame(viewport);
  const params = { ...camera, canvasWidth: viewport.width, canvasHeight: viewport.height };
  const main = screenBounds(primary, params);
  const all = extra.length > 0 ? screenBounds([...primary, ...extra], params) : main;
  const { screenX, screenY } = projectToScreenCamera(fallback.x, fallback.y, params);
  const dx = axisShift(frame.left, frame.right, all.left, all.right, main.left, main.right, screenX);
  const dy = axisShift(
    frame.top, frame.bottom, all.top, all.bottom, main.top, main.bottom, screenY - (fallback.lift ?? 0),
  );
  if (Math.abs(dx) < COMBAT_PAN_EPSILON_PX && Math.abs(dy) < COMBAT_PAN_EPSILON_PX) return null;

  const { isoUnitX, isoUnitY } = cameraTileUnit(camera);
  const diff = dx / isoUnitX;
  const sum = -dy / isoUnitY;
  return { camX: camera.camX + (sum + diff) / 2, camY: camera.camY + (sum - diff) / 2 };
}

/** Fit all four grid extremes including tile/relief margins, for the explicit overview only. */
export function fitCombatOverview(
  viewport: CombatCameraViewport,
  width: number,
  height: number,
  reliefAtUnitScale: number,
): CameraParams | null {
  if (viewport.width <= 0 || viewport.height <= 0 || width < 1 || height < 1) return null;
  const frame = safeFrame(viewport);
  const unit = cameraTileUnit({ camX: 0, camY: 0, zoom: 1 });
  const span = width + height;
  const zoom = Math.max(OVERVIEW_MIN_ZOOM, Math.min(
    COMBAT_DEFAULT_ZOOM,
    (frame.right - frame.left) / (span * unit.isoUnitX),
    (frame.bottom - frame.top) / (span * unit.isoUnitY + Math.max(0, reliefAtUnitScale)),
  ));
  const camera = { camX: (width - 1) / 2, camY: (height - 1) / 2, zoom };
  const edge = (x: number, y: number): CombatCameraPoint => ({
    x,
    y,
    halfWidth: unit.isoUnitX * zoom,
    above: (unit.isoUnitY + Math.max(0, reliefAtUnitScale)) * zoom,
    below: unit.isoUnitY * zoom,
  });
  const corners = [edge(0, 0), edge(width - 1, 0), edge(0, height - 1), edge(width - 1, height - 1)];
  return { ...camera, ...frameCombatCamera(camera, viewport, corners) };
}

function easeInOutCubic(t: number): number {
  return t < 0.5
    ? 4 * t * t * t
    : 1 - (Math.pow(-2 * t + 2, 3) / 2);
}

function focusDuration(distance: number): number {
  return Math.min(
    CAMERA_FOCUS_MAX_MS,
    CAMERA_FOCUS_BASE_MS + (distance * CAMERA_FOCUS_MS_PER_CELL),
  );
}

/**
 * Caméra dédiée au combat tactique.
 *
 * Deux mouvements sont distingués :
 * - `focusTo` est une animation bloquante, utilisée entre deux séquences de combat. Son
 *   Promise ne se résout qu'une fois la caméra arrivée : un sort ne peut donc pas démarrer
 *   pendant un recentrage ;
 * - `follow` accompagne la marche déjà en cours. Ce suivi fait partie de la même animation de
 *   déplacement et n'introduit pas une seconde séquence indépendante.
 */
export function useCombatCamera(): CombatCameraController {
  const camX = ref(0);
  const camY = ref(0);
  const zoom = ref(COMBAT_DEFAULT_ZOOM);
  const animating = ref(false);

  let frameHandle = 0;
  let animationToken = 0;
  let pendingResolve: (() => void) | null = null;

  const camera = computed<CameraParams>(() => ({
    camX: camX.value,
    camY: camY.value,
    zoom: zoom.value,
  }));

  function finishPendingAnimation(): void {
    if (frameHandle) {
      globalThis.cancelAnimationFrame(frameHandle);
      frameHandle = 0;
    }
    animating.value = false;
    const resolve = pendingResolve;
    pendingResolve = null;
    resolve?.();
  }

  function cancel(): void {
    animationToken += 1;
    finishPendingAnimation();
  }

  function jumpTo(x: number, y: number, nextZoom = zoom.value): void {
    cancel();
    camX.value = x;
    camY.value = y;
    zoom.value = nextZoom;
  }

  function focusTo(
    x: number,
    y: number,
    options: CombatCameraFocusOptions = {},
  ): Promise<void> {
    const startX = camX.value;
    const startY = camY.value;
    const distance = Math.hypot(x - startX, y - startY);

    if (options.instant || distance < 0.001) {
      jumpTo(x, y);
      return Promise.resolve();
    }

    cancel();

    const token = ++animationToken;
    const duration = Math.max(1, options.durationMs ?? focusDuration(distance));
    const startedAt = performance.now();
    animating.value = true;

    return new Promise<void>((resolve) => {
      pendingResolve = resolve;

      const step = (timestamp: number) => {
        if (token !== animationToken) return;

        const progress = Math.min(1, Math.max(0, (timestamp - startedAt) / duration));
        const eased = easeInOutCubic(progress);
        camX.value = startX + ((x - startX) * eased);
        camY.value = startY + ((y - startY) * eased);

        if (progress >= 1) {
          camX.value = x;
          camY.value = y;
          frameHandle = 0;
          animating.value = false;
          pendingResolve = null;
          resolve();
          return;
        }

        frameHandle = globalThis.requestAnimationFrame(step);
      };

      frameHandle = globalThis.requestAnimationFrame(step);
    });
  }

  function follow(x: number, y: number, deltaSeconds: number): void {
    if (animating.value) return;

    const dt = Math.max(0, Math.min(0.1, deltaSeconds));
    const t = 1 - Math.exp(-CAMERA_FOLLOW_SPEED * dt);
    camX.value += (x - camX.value) * t;
    camY.value += (y - camY.value) * t;
  }

  return {
    camera,
    isAnimating: computed(() => animating.value),
    jumpTo,
    focusTo,
    follow,
    cancel,
  };
}
