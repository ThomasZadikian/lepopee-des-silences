import { hallCombatFrame } from './hallPixelMotion';
import { targetHaloStrength, type TargetHalo } from './targetHalo';
import {
  AmbientLight, CircleGeometry, Color, DirectionalLight, Fog, Group, Mesh, MeshBasicMaterial, PerspectiveCamera,
  Scene, WebGLRenderer,
} from 'three';
import { createIslandBattleStage } from '../infinite-way/islandInterior';
import { ISLAND_PALETTE as islandPalette } from '../infinite-way/islandDecor';
import type { HallDoorAnchor } from '../infinite-way/hallDecor';
import { makeConstellationArt } from './constellationArt';
import { createPalierCombatFigures } from './palierCombatFigures';
import { fighterIllustration, type BattleIllustrationPose } from './illustratedCombat';
import { palierEnemyVisual, TOME_FIGURE } from './palierCombatArt';
import { palierTomeDuration } from './palierTome';
import { battleFigureMetrics } from './battleArtRegistry';
import { createSuspensionClock } from './minaTimeSuspension';
import { hasAllyProtectionAura, type Battle, type BattlePose, type Fighter } from './battle';
import { himlitDuelPosition } from './himlitDuel';
import { formationKey, formationMotion, sampleFormationMotion } from './tacticalFormation';
import { rankSlideMs } from './rankBoard';
import { battleCameraFor, combatMotion, counterGuardOffset, fieldOfView, fighterPosition, projectFormation, type BattleAnchors, type StageOffsets } from './formation';
import { defeatDuration, motionCueDuration, motionCueProgress, keepsMotionPose, createInterposeTracker, entranceDuration, entrancePose, foregroundFighterIds, idleFrameInterval } from './poses';

type Rig = {
  hitAt?: number;
  root: Group;
  shadow: Mesh;
  palierVisual?: ReturnType<ReturnType<typeof createPalierCombatFigures>['make']>;
  mute: (muted: boolean, highlight?: Fighter['side']) => void;
  setProtectionAura: (visible: boolean) => void;
};

export function createSideBattleScene(host: HTMLElement, onLost: () => void, onAnchors: (positions: BattleAnchors) => void,
  room?: { doors: HallDoorAnchor[]; sconcesExtinguished: boolean; backdrop: 'hall'|'island'|'palier'|'classic' }, onPresented?: () => void) {
  const renderer = new WebGLRenderer({ antialias: true, alpha: true });
  const canvas = renderer.domElement;
  const scene = new Scene();
  const units = new Scene();
  const foreground = new Scene();
  const lifted = new Set<string>();
  const camera = new PerspectiveCamera(fieldOfView(16 / 9), 16 / 9, .1, 55);
  const authoredBackdrop = room?.backdrop === 'hall' || room?.backdrop === 'palier';
  const art = !room || room.backdrop === 'classic' ? makeConstellationArt() : undefined;
  const island = room?.backdrop === 'island' ? createIslandBattleStage(room.doors) : undefined;
  if (island) {
    scene.background = new Color(islandPalette.sky);
    scene.fog = units.fog = foreground.fog = new Fog(islandPalette.haze, 29, 68);
  }
  let candlesLit = !room?.sconcesExtinguished;
  const ambient = new AmbientLight(authoredBackdrop ? '#d9deef' : '#cfebed', candlesLit ? 1.25 : .78);
  const figures = new Map<string, Rig>();
  const palierArt = createPalierCombatFigures(() => {
    if (disposed) return;
    for (const rig of figures.values()) syncIllustration(rig);
    render();
  });
  type IllustratedPose = { id: string; pose: BattleIllustrationPose };
  let illustratedPose: IllustratedPose | null = null;
  function syncIllustration(rig: Rig) {
    if (rig.palierVisual) rig.palierVisual.card.visible = rig.palierVisual.ready();
  }
  function syncIllustratedPoses() {
    for (const [id, rig] of figures) {
      if (rig.palierVisual?.kind === 'illustration') rig.palierVisual.setPose(
        illustratedPose?.id === id && fighters.some(fighter => fighter.id === id && fighter.hp)
          ? illustratedPose.pose : undefined);
      syncIllustration(rig);
    }
    const shown = fighters.flatMap(fighter => {
      const visual = figures.get(fighter.id)?.palierVisual;
      return fighter.hp && visual?.kind === 'illustration' && visual.ready()
        ? [`${fighter.id}:${visual.card.userData.pose ?? fighter.figure}`] : [];
    });
    canvas.dataset.combatFigures = shown.join(' ');
    if (highlighted && figures.get(highlighted.id)?.palierVisual?.ready() && !muted.has(highlighted.id)) {
      canvas.dataset.combatFocus = highlighted.id;
    } else delete canvas.dataset.combatFocus;
    const legal = fighters.filter(unit => candidates.has(unit.id) && unit.hp > 0 && !muted.has(unit.id));
    if (legal.length) canvas.dataset.combatTargets = legal.map(unit => `${unit.id}:${unit.side}`).join(' ');
    else delete canvas.dataset.combatTargets;
  }
  let muted = new Set<string>();
  let highlighted: TargetHalo | null = null;
  let candidates = new Map<string, Fighter['side']>();
  let haloPulseAt = 0;
  const targetSide = (id: string) => candidates.get(id) ?? (highlighted?.id === id ? highlighted.side : undefined);
  const shadowGeometry = new CircleGeometry(.62, 18);
  const shadowMaterial = new MeshBasicMaterial({ color: authoredBackdrop ? '#090608' : '#143348', transparent: true, opacity: .43, depthWrite: false });
  let frame = 0;
  let previous: Battle['last'];
  let lastTomeCue: BattlePose | null = null;
  let tomeStarted = 0;
  const counterGuard = createInterposeTracker();
  let movedAnchor = false;
  let movingFormation: ReturnType<typeof formationMotion>;
  const formationMoving = (now: number) => movingFormation != null && now - movingFormation.start < rankSlideMs;
  let lastRender = Number.NaN;
  let action: { action: NonNullable<Battle['last']>; start: number } | undefined;
  let idle = false;
  let openingAt: number | null = null;
  let portraitsCoverStage = false;
  let disposed = false;
  let fighters: Battle['fighters'] = [];
  if (island) scene.add(island.group);
  else if (art) scene.add(art.hall());
  const key = new DirectionalLight(authoredBackdrop ? '#ffe4be' : '#fff0c4', 2.25);
  key.position.set(-5, 6, 6);
  const rim = new DirectionalLight('#f89189', .5);
  rim.position.set(3, 5, -4);
  scene.add(ambient, key, rim);
  const foregroundAmbient = ambient.clone();
  const unitsAmbient = ambient.clone();
  units.add(unitsAmbient, key.clone(), rim.clone());
  foreground.add(foregroundAmbient, key.clone(), rim.clone());

  let renderedAtViewportSize = false;
  let firstFrameReported = false;
  function render() {
    if (disposed) return;
    syncIllustratedPoses();
    const now = performance.now();
    const glow = idle ? targetHaloStrength(now - haloPulseAt) : 1;
    for (const [id, rig] of figures) rig.palierVisual?.haloStrength(candidates.has(id) ? glow : 1);
    renderer.render(scene, camera);
    renderer.autoClear = false;
    try {
      // Discard only the decor's depth: all units stay above its geometry.
      renderer.clearDepth();
      renderer.render(units, camera);
      if (lifted.size) {
        // Keep the room's color, but let the moving figures win against its
        // depth and the idle figures. Participants still occlude one another naturally.
        renderer.clearDepth();
        renderer.render(foreground, camera);
      }
    } finally { renderer.autoClear = true; }
    if (onPresented && !firstFrameReported && renderedAtViewportSize && fighters.length
      && fighters.every(fighter => {
        const rig = figures.get(fighter.id);
        const visual = rig?.palierVisual;
        return !fighter.hp || !!rig && (!visual || visual.ready());
      })) {
      firstFrameReported = true;
      onPresented();
    }
  }

  function setSconcesExtinguished(extinguished: boolean) {
    if (room?.backdrop !== 'hall' || candlesLit === !extinguished) return;
    candlesLit = !extinguished;
    ambient.intensity = unitsAmbient.intensity = foregroundAmbient.intensity = candlesLit ? 1.25 : .78;
    render();
  }
  function project(offsets?: StageOffsets, now?: number) { onAnchors(projectFormation(fighters, camera.aspect, offsets, now, true)); }
  function configureCamera() {
    const { height, distanceZ, aim } = battleCameraFor(fighters);
    camera.position.set(0, height, distanceZ);
    camera.lookAt(0, aim, 0);
    camera.fov = fieldOfView(camera.aspect, fighters, true);
    camera.updateMatrixWorld();
    camera.updateProjectionMatrix();
  }
  configureCamera();
  function resize() {
    const { clientWidth: width, clientHeight: height } = host;
    if (!width || !height || disposed) return;
    camera.aspect = width / height;
    configureCamera();
    const pixelRatio = Math.min(window.devicePixelRatio || 1, 1.5);
    renderer.setPixelRatio(pixelRatio);
    palierArt.setPixelRatio(pixelRatio);
    renderer.setSize(width, height, false);
    renderedAtViewportSize = true;
    project();
    render();
  }
  const observer = new ResizeObserver(resize);
  function contextLost(event: Event) { event.preventDefault(); onLost(); }
  canvas.addEventListener('webglcontextlost', contextLost);
  host.appendChild(canvas);
  observer.observe(host);

  const suspensionClock = createSuspensionClock();
  function pose(now: number, motion: boolean) {
    const opening = motion && openingAt !== null ? now - openingAt : null;
    const active = motion && opening === null ? action : undefined;
    const progress = active ? motionCueProgress(active.action, now - active.start) : 1;
    const interpose = motion ? counterGuardOffset(fighters, counterGuard.sample(now), true) : undefined;
    const shifting = motion ? sampleFormationMotion(movingFormation, now) : {};
    const front = new Set(foregroundFighterIds(progress < 1 || keepsMotionPose(active?.action) ? active?.action : null, interpose?.id));
    for (const id of lifted) {
      if (front.has(id)) continue;
      const rig = figures.get(id);
      if (rig) units.add(rig.root);
      lifted.delete(id);
    }
    for (const id of front) {
      const rig = figures.get(id);
      if (!rig || lifted.has(id)) continue;
      foreground.add(rig.root);
      lifted.add(id);
    }
    const source = active && fighters.find(f => f.id === active.action.actor);
    const target = active && fighters.find(f => f.id === active.action.target);
    function visualPosition(fighter: Fighter) {
      const world = fighterPosition(fighters, fighter, true);
      const base = { ...world, ...himlitDuelPosition(fighter, world.x, world.z, now) };
      return interpose?.id === fighter.id
        ? { ...base, x: base.x + interpose.x, z: base.z + interpose.z }
        : base;
    }
    const offsets = active && source && target
      ? combatMotion(active.action, visualPosition(source), visualPosition(target), progress)
      : undefined;
    let displaced: Record<string, StageOffsets[string]> | undefined;
    for (const [index, fighter] of fighters.entries()) {
      const rig = figures.get(fighter.id);
      if (!rig) continue;
      const pos = visualPosition(fighter);
      const isAttacking = !!offsets && fighter.id === source?.id && !active?.action.standProud;
      const isTarget = !!offsets && fighter.id === target?.id && fighter.id !== source?.id;
      const idleNow = suspensionClock.at(fighter, now);
      const hit = isTarget ? offsets.recoil : 0;
      const step = isAttacking ? offsets.x : 0;
      const depth = isAttacking ? offsets.z : 0;
      const shiftX = shifting[fighter.id]?.x ?? 0;
      const shiftZ = shifting[fighter.id]?.z ?? 0;
      const entry = opening !== null && fighter.hp
        ? entrancePose(fighter.side, fighter.slot ?? index, opening, fighter.figure) : undefined;
      rig.root.visible = rig.shadow.visible = fighter.hp > 0 && !portraitsCoverStage;
      const fade = fighter.defeatAt == null ? 0 : Math.min(1, Math.max(0, (now - fighter.defeatAt) / defeatDuration));
      const dissolve = fade * fade * (3 - 2 * fade);
      const illustration = rig.palierVisual?.kind === 'illustration' ? rig.palierVisual : undefined;
      illustration?.fade(1 - dissolve);
      if (illustration?.setFrame) {
        if (!motion || opening !== null) rig.hitAt = undefined;
        const age = rig.hitAt === undefined ? Infinity : now - rig.hitAt;
        const frameIndex = motion && opening === null ? hallCombatFrame(fighter.figure, idleNow / 1000 + index * .43,
          fighter.id === source?.id ? active?.action : undefined, progress, age) : 0;
        illustration.setFrame(frameIndex);
        // Keep the pivot planted between hand-drawn poses.
        const rest = motion && opening === null && !isAttacking && !isTarget && !fighter.defeatAt;
        const breath = rest ? Math.sin(idleNow * .003 + index * 1.9) * .012 : 0;
        const compression = motion && rig.hitAt !== undefined ? .04 * Math.sin(Math.PI * Math.min(1, Math.max(0, now - rig.hitAt) / 175)) : 0;
        illustration.card.scale.set(1 - breath * .45 + compression * .5, 1 + breath - compression, 1);
      }
      rig.root.scale.setScalar(pos.scale * (1 - dissolve * (illustration?.ready() ? .075 : 1)));
      if (fade > .45) rig.shadow.visible = false;
      const bracing = fighter.id === interpose?.id && active?.action.motion !== 'riposte';
      const lift = isAttacking ? offsets.lift : 0;
      rig.root.position.set(pos.x + step + hit + shiftX + (entry?.x ?? 0),
        pos.lift + (entry?.lift ?? 0) + lift, pos.z + depth + shiftZ + (entry?.z ?? 0));
      rig.root.rotation.y = (fighter.side === 'ally' ? -.06 : .04) + (isAttacking ? offsets.rotation : 0);
      rig.root.rotation.z = (isAttacking ? offsets.tilt : 0) + (bracing ? .07 : 0) - hit * .36 + (entry?.lean ?? 0);
      if (rig.palierVisual) {
        syncIllustration(rig);
        rig.palierVisual.card.rotation.y = -rig.root.rotation.y;
        const t = idleNow / 1000 + index * .43;
        const idle = motion && opening === null && !!fighter.hp && !isAttacking && !isTarget;
        const mode = idle && rig.palierVisual.kind === 'illustration'
          ? fighterIllustration(fighter)?.idle : undefined;
        rig.palierVisual.card.position.y = mode === 'flutter' ? .07 + .075 * Math.sin(t * 2.3) + .043 * Math.sin(t * 3.14)
          : mode === 'drift' ? .055 + .045 * Math.sin(t * 1.5) : 0;
        rig.palierVisual.card.rotation.z = mode === 'drift' ? .015 * Math.sin(t * 1.17) : 0;
        if (rig.palierVisual.kind === 'tome') {
          const cue = motion && lastTomeCue?.actor === fighter.id && fighter.hp ? lastTomeCue : null;
          const readyAction = cue?.tomeAction ?? 'face';
          const duration = readyAction === 'ecrire' || readyAction === 'raturer' || readyAction === 'tourner'
            ? palierTomeDuration[readyAction] : 0;
          const elapsed = cue ? duration * motionCueProgress(cue, now - tomeStarted) : 0;
          rig.palierVisual.update(readyAction, elapsed, idle && !cue ? .006 * Math.sin(t * 1.6) : 0);
        }
      }
      rig.shadow.position.set(pos.x + step + hit + shiftX + (entry?.x ?? 0), .012, pos.z + depth + shiftZ + (entry?.z ?? 0));
      const isInterposed = fighter.id === interpose?.id;
      const followsActor = isAttacking && (active?.action.motion === 'leap' || active?.action.motion?.startsWith('spin') || active?.action.motion === 'back-jump' || active?.action.watcherPull || active?.action.riposteChain || active?.action.flurryChain)
        && (progress < 1 || keepsMotionPose(active?.action));
      if (isInterposed || followsActor || shifting[fighter.id]) {
        displaced ??= {};
        displaced[fighter.id] = { x: (isInterposed ? interpose.x : 0) + step + hit + shiftX,
          z: (isInterposed ? interpose.z : 0) + depth + shiftZ, lift };
      }
    }
    if (displaced || movedAnchor || fighters.some(fighter => fighter.himlitDuelPose)) project(displaced, now);
    movedAnchor = Boolean(displaced);
    if (progress === 1 && !keepsMotionPose(active?.action)) action = undefined;
  }

  function tick(now: number) {
    if (disposed) return;
    const entering = openingAt !== null && now - openingAt < entranceDuration;
    if (action || entering || formationMoving(now) || movedAnchor || counterGuard.moving(now) || !Number.isFinite(lastRender) || now - lastRender >= idleFrameInterval - 1) {
      lastRender = now;
      pose(now, true);
      render();
    }
    if (action && now < action.start + motionCueDuration(action.action) || idle || entering || formationMoving(now) || movedAnchor || counterGuard.moving(now)) frame = requestAnimationFrame(tick);
  }

  function update(battle: Battle, motion: boolean, startEntranceAt: number | null = null, cue: BattlePose | null = null, hideSubjects = false) {
    cancelAnimationFrame(frame);
    const last = battle.last;
    const now = performance.now();
    const rosterChanged = formationKey(fighters) !== formationKey(battle.fighters);
    if (!motion || hideSubjects || !fighters.length) movingFormation = undefined;
    else if (rosterChanged) movingFormation = formationMotion(fighters, battle.fighters, now, movingFormation);
    fighters = battle.fighters;
    suspensionClock.retain(fighters);
    // A replacement may remove its predecessor from the latest snapshot.
    const rosterIds = new Set(fighters.map(fighter => fighter.id));
    for (const [id, rig] of figures) {
      if (!rosterIds.has(id)) rig.root.visible = rig.shadow.visible = false;
    }
    portraitsCoverStage = hideSubjects;
    openingAt = motion ? startEntranceAt : null;
    idle = motion && battle.outcome === 'active';
    const tomeCue = motion && cue?.tomeAction ? cue : null;
    if (lastTomeCue !== tomeCue) {
      lastTomeCue = tomeCue;
      tomeStarted = now;
    }
    if (!motion || hideSubjects || battle.outcome !== 'active') illustratedPose = null;
    if (room?.backdrop === 'palier') {
      canvas.dataset.palierFoes = fighters.filter(fighter => fighter.hp && palierEnemyVisual(fighter.figure))
        .map(fighter => fighter.figure).join(' ');
    }
    if (fighters.some(fighter => fighter.hp && fighter.side === 'enemy' && fighter.figure === TOME_FIGURE)) {
      canvas.dataset.palierTome = tomeCue?.tomeAction ?? 'face';
    } else delete canvas.dataset.palierTome;
    for (const fighter of fighters) {
      const existing = figures.get(fighter.id);
      if (existing) {
        existing.setProtectionAura(hasAllyProtectionAura(fighter));
        continue;
      }
      const { scale } = fighterPosition(fighters, fighter, true);
      const root = new Group();
      const head = battleFigureMetrics(fighter.figure, fighter.side).head;
      const isTome = fighter.side === 'enemy' && fighter.figure === TOME_FIGURE;
      const illustration = fighterIllustration(fighter);
      const palierVisual = illustration || isTome ? palierArt.make(fighter.figure, fighter.side, head, isTome, room?.backdrop === 'hall') : undefined;
      if (palierVisual) root.add(palierVisual.card);
      root.rotation.y = fighter.side === 'ally' ? -.06 : .04;
      root.scale.setScalar(scale);
      const shadow = new Mesh(shadowGeometry, shadowMaterial);
      shadow.rotation.x = -Math.PI / 2;
      shadow.scale.set(1.02 * scale, .64 * scale, 1);
      scene.add(shadow);
      units.add(root);
      const mute: Rig['mute'] = (unavailable, highlight) => palierVisual?.tone(unavailable, highlight);
      mute(muted.has(fighter.id), targetSide(fighter.id));
      const setProtectionAura = (visible: boolean) => {
        if (palierVisual?.kind === 'illustration') palierVisual.protect(visible);
      };
      setProtectionAura(hasAllyProtectionAura(fighter));
      figures.set(fighter.id, { root, palierVisual, shadow, mute, setProtectionAura });
    }
    counterGuard.update(cue, now, motion);
    if (!motion || !last || last.action === 'pass') {
      action = undefined;
    } else if (last !== previous) {
      action = { action: last, start: now };
    }
    previous = last;
    configureCamera();
    project(sampleFormationMotion(movingFormation, now), now);
    pose(now, motion);
    render();
    lastRender = now;
    // The full-screen portraits cover our actors. Keep a single decor frame
    // instead of competing with the CSS entrance on slow GPUs.
    if (!portraitsCoverStage && (idle || action || openingAt !== null || formationMoving(now) || counterGuard.moving(now)))
      frame = requestAnimationFrame(tick);
  }

  function setUnavailable(ids: readonly string[]) {
    const next = new Set(ids);
    for (const [id, rig] of figures)
      if (next.has(id) !== muted.has(id)) rig.mute(next.has(id), targetSide(id));
    muted = next;
    render();
  }

  function setIllustratedPose(next: IllustratedPose | null) {
    if (next?.id === illustratedPose?.id && next?.pose === illustratedPose?.pose) return;
    illustratedPose = next;
    render();
  }

  function setTargetHighlight(next: TargetHalo | null, eligible: readonly TargetHalo[] = []) {
    const nextCandidates = new Map(eligible.map(({id, side}) => [id, side]));
    const changed = nextCandidates.size !== candidates.size
      || Array.from(nextCandidates).some(([id, side]) => candidates.get(id) !== side);
    if (!changed && next?.id === highlighted?.id && next?.side === highlighted?.side) return;
    const touched = new Set([...candidates.keys(), ...nextCandidates.keys()]);
    if (highlighted) touched.add(highlighted.id);
    if (next) touched.add(next.id);
    if (changed) haloPulseAt = performance.now();
    highlighted = next;
    candidates = nextCandidates;
    for (const id of touched) figures.get(id)?.mute(muted.has(id), targetSide(id));
    render();
  }

  resize();
  function receiveHit(id: string) {
    const rig = figures.get(id);
    if (!idle || !rig || room?.backdrop !== 'hall') return;
    rig.hitAt = performance.now();
    lastRender = Number.NaN;
  }

  return { update, receiveHit, setUnavailable, setTargetHighlight, setIllustratedPose, setSconcesExtinguished, dispose() {
    disposed = true;
    cancelAnimationFrame(frame);
    observer.disconnect();
    canvas.removeEventListener('webglcontextlost', contextLost);
    canvas.remove();
    palierArt.dispose();
    island?.dispose();
    art?.dispose();
    shadowGeometry.dispose();
    shadowMaterial.dispose();
    renderer.dispose();
  } };
}
