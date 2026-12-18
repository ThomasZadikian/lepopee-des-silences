import { targetHaloStrength, type TargetHalo } from './targetHalo';
import {
  AmbientLight, CircleGeometry, Color, DirectionalLight, Fog, Group, Mesh, MeshBasicMaterial, PerspectiveCamera,
  Scene, WebGLRenderer,
} from 'three';
import { createHallDioramaBattleStage, createSharedHallStage } from './sharedHallStage';
import { createIslandBattleStage } from '../infinite-way/islandInterior';
import { ISLAND_PALETTE as islandPalette } from '../infinite-way/islandDecor';
import { makeHallCandlelight } from '../infinite-way/hallCandlelight';
import type { HallDoorAnchor } from '../infinite-way/hallDecor';
import { makeConstellationArt } from './constellationArt';
import { characterSpriteFor, characterSpritesEnabled, combatSpriteView } from './characterSprites';
import { createCharacterSpriteArt } from './characterSpriteArt';
import { createPalierCombatFigures } from './palierCombatFigures';
import { fighterIllustration, type BattleIllustrationPose } from './illustratedCombat';
import { palierEnemyVisual, TOME_FIGURE } from './palierCombatArt';
import { palierTomeDuration } from './palierTome';
import { createFigureTone } from './figureTone';
import { battleFigureMetrics } from './battleArtRegistry';
import { createSuspensionClock } from './minaTimeSuspension';
import { hasAllyProtectionAura, type Battle, type BattlePose, type Fighter } from './battle';
import { createRearProtectionOutline } from './rearProtectionOutline';
import { createSentinelFloorCracks } from './sentinelFloorCrack';
import type { CombatRank } from './ranks';
import { himlitDuelPosition } from './himlitDuel';
import { formationKey, formationMotion, sampleFormationMotion } from './tacticalFormation';
import { rankSlideMs } from './rankBoard';
import { allyFloorRankCenters, battleCameraFor, combatMotion, counterGuardOffset, fieldOfView, fighterPosition, projectFormation, type BattleAnchors, type StageOffsets } from './formation';
import { defeatDuration, motionCueDuration, motionCueProgress, keepsMotionPose, createInterposeTracker, entranceDuration, entrancePose, foregroundFighterIds, idleFrameInterval, idlePose, joints, type Joint } from './poses';

type Rig = {
  root: Group;
  shadow: Mesh;
  model: Group;
  sprite?: ReturnType<ReturnType<typeof createCharacterSpriteArt>['make']>;
  palierVisual?: ReturnType<ReturnType<typeof createPalierCombatFigures>['make']>;
  mute: (muted: boolean, highlight?: Fighter['side']) => void;
  setProtectionAura: (visible: boolean) => void;
  joints: Partial<Record<Joint, { node: Group; x: number; y: number }>>;
};

export function createSideBattleScene(host: HTMLElement, onLost: () => void, onAnchors: (positions: BattleAnchors) => void,
  room?: { doors: HallDoorAnchor[]; sconcesExtinguished: boolean; island?: boolean; diorama?: boolean; palier?: boolean }) {
  const renderer = new WebGLRenderer({ antialias: true, alpha: true });
  const canvas = renderer.domElement;
  const scene = new Scene();
  const units = new Scene();
  const foreground = new Scene();
  const lifted = new Set<string>();
  const camera = new PerspectiveCamera(fieldOfView(16 / 9), 16 / 9, .1, 55);
  const art = makeConstellationArt();
  const island = room?.island ? createIslandBattleStage(room.doors) : undefined;
  let canRenderDiorama = false;
  const diorama = room?.diorama && !island ? createHallDioramaBattleStage(() => {
    if (canRenderDiorama) render();
  }) : undefined;
  const hall = room && !room.palier && !island && !diorama ? createSharedHallStage(room.doors) : undefined;
  if (island) {
    scene.background = new Color(islandPalette.sky);
    scene.fog = units.fog = foreground.fog = new Fog(islandPalette.haze, 29, 68);
  }
  if (hall) {
    scene.background = new Color('#221f2a');
    scene.fog = new Fog('#372e3e', 29, 68);
  }
  if (diorama) scene.background = new Color('#191126');
  const originalBackground = scene.background;
  let illustratedHall = false;
  const lights = hall ? makeHallCandlelight(hall.candlePins, hall.wallCandlePins, true) : undefined;
  let candlesLit = !room?.sconcesExtinguished;
  const ambient = new AmbientLight(hall || diorama ? '#d9deef' : '#cfebed', candlesLit ? 1.25 : .78);
  hall?.setCandlesLit(candlesLit);
  const figures = new Map<string, Rig>();
  const allowSprites = characterSpritesEnabled();
  const spriteArt = allowSprites ? createCharacterSpriteArt(() => {
    if (disposed) return;
    for (const rig of figures.values()) syncSprite(rig);
    render();
  }) : undefined;
  const palierArt = createPalierCombatFigures(() => {
    if (disposed) return;
    for (const rig of figures.values()) syncSprite(rig);
    render();
  });
  type IllustratedPose = { id: string; pose: BattleIllustrationPose };
  let illustratedPose: IllustratedPose | null = null;
  function syncSprite(rig: Rig) {
    const visual = rig.palierVisual ?? rig.sprite;
    if (!visual) return;
    rig.model.visible = !visual.ready();
    visual.card.visible = !rig.model.visible;
  }
  function syncIllustratedPoses() {
    for (const [id, rig] of figures) {
      if (rig.palierVisual?.kind === 'illustration') rig.palierVisual.setPose(
        illustratedPose?.id === id && fighters.some(fighter => fighter.id === id && fighter.hp)
          ? illustratedPose.pose : undefined);
      syncSprite(rig);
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
  const tone = createFigureTone();
  const rearProtection = createRearProtectionOutline();
  let muted = new Set<string>();
  let highlighted: TargetHalo | null = null;
  let candidates = new Map<string, Fighter['side']>();
  let haloPulseAt = 0;
  const targetSide = (id: string) => candidates.get(id) ?? (highlighted?.id === id ? highlighted.side : undefined);
  const shadowGeometry = new CircleGeometry(.62, 18);
  const shadowMaterial = new MeshBasicMaterial({ color: room?.palier ? '#090608' : '#143348', transparent: true, opacity: .43, depthWrite: false });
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
  let previousDioramaFrame = 0;
  let dioramaTime = 0;
  let fighters: Battle['fighters'] = [];
  const floorCracks = createSentinelFloorCracks(allyFloorRankCenters);
  if (!room?.palier) scene.add(diorama?.group ?? hall?.group ?? island?.group ?? art.hall());
  scene.add(floorCracks.group);
  const key = new DirectionalLight(hall || diorama ? '#ffe4be' : '#fff0c4', 2.25);
  key.position.set(-5, 6, 6);
  const rim = new DirectionalLight('#f89189', .5);
  rim.position.set(3, 5, -4);
  // The diorama owns its lighting; the unchanged rig lights still run in the
  // other two passes below, with the same targeting and overpaint behavior.
  if (!diorama) scene.add(ambient, key, rim);
  const foregroundAmbient = ambient.clone();
  const unitsAmbient = ambient.clone();
  units.add(unitsAmbient, key.clone(), rim.clone());
  foreground.add(foregroundAmbient, key.clone(), rim.clone());

  function render() {
    if (disposed) return;
    syncIllustratedPoses();
    const now = performance.now();
    const glow = idle ? targetHaloStrength(now - haloPulseAt) : 1;
    for (const [id, rig] of figures) rig.palierVisual?.haloStrength(candidates.has(id) ? glow : 1);
    if (floorCracks.group.visible) floorCracks.pulse(now, idle);
    if (diorama && !illustratedHall) {
      const animate = idle && !portraitsCoverStage && previousDioramaFrame > 0;
      const dt = animate ? Math.min(.1, Math.max(0, (now - previousDioramaFrame) / 1000)) : 0;
      previousDioramaFrame = now;
      dioramaTime += dt;
      diorama.update(camera, dt, dioramaTime, candlesLit);
    }
    renderer.render(scene, camera);
    renderer.autoClear = false;
    try {
      if (lights && candlesLit && !illustratedHall) {
        lights.update(now, idle);
        renderer.render(lights.scene, camera);
      }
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
  }

  function setIllustratedHall(ready: boolean) {
    const decor = diorama ?? hall;
    if (!decor || ready === illustratedHall) return;
    illustratedHall = ready;
    decor.group.visible = !ready;
    scene.background = ready ? null : originalBackground;
    shadowMaterial.color.set(ready ? '#03040b' : '#143348');
    previousDioramaFrame = 0;
    render();
  }

  function setSconcesExtinguished(extinguished: boolean) {
    if ((!hall && !diorama) || candlesLit === !extinguished) return;
    candlesLit = !extinguished;
    ambient.intensity = unitsAmbient.intensity = foregroundAmbient.intensity = candlesLit ? 1.25 : .78;
    hall?.setCandlesLit(candlesLit);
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
    rearProtection.resize(width, height);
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
      const direction = fighter.side === 'enemy' ? -1 : 1;
      const idleNow = suspensionClock.at(fighter, now);
      const waiting = motion && idle && opening === null && fighter.hp
        ? idlePose(fighter.id, idleNow / 1000 + index * .37) : { lean: 0, cloth: 0, gesture: 0 };
      const swing = isAttacking ? offsets.swing : 0;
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
      rig.root.scale.setScalar(pos.scale * (1 - dissolve * (illustration?.ready() ? .075 : 1)));
      if (fade > .45) rig.shadow.visible = false;
      const bracing = fighter.id === interpose?.id && active?.action.motion !== 'riposte';
      const lift = isAttacking ? offsets.lift : 0;
      rig.root.position.set(pos.x + step + hit + shiftX + (entry?.x ?? 0),
        pos.lift + (entry?.lift ?? 0) + lift, pos.z + depth + shiftZ + (entry?.z ?? 0));
      rig.root.rotation.y = (fighter.side === 'ally' ? -.06 : .04) + (isAttacking ? offsets.rotation : 0);
      // Keep the feet on the animated rig and use the exact directional pixels.
      if (rig.sprite) {
        syncSprite(rig);
        const turn = isAttacking ? offsets.rotation : 0;
        rig.sprite.face(combatSpriteView(fighter.side, Math.cos(turn) < 0));
        rig.sprite.card.rotation.y = -rig.root.rotation.y;
      }
      rig.root.rotation.z = (rig.palierVisual?.ready() ? 0 : waiting.lean) + (isAttacking ? offsets.tilt : 0) + (bracing ? .07 : 0) - hit * .36 + (entry?.lean ?? 0);
      if (rig.palierVisual) {
        syncSprite(rig);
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
      for (const joint of joints) {
        const part = rig.joints[joint];
        if (!part) continue;
        part.node.rotation.z = joint === 'cloth' ? waiting.cloth - direction * swing * .13
          : joint === 'gesture' ? waiting.gesture + direction * (swing * (fighter.side === 'enemy' ? .63 : .48) - (bracing ? .42 : 0))
          : entry ? entry[joint] : isAttacking ? direction * offsets[joint] : 0;
        part.node.position.x = part.x + (joint === 'gesture' && isAttacking ? direction * offsets.hand : 0);
        part.node.position.y = part.y + (joint === 'front' && isAttacking ? .29 * Math.abs(offsets.front) : 0);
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
    if (room?.palier) {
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
      const model = art.figure(fighter.figure);
      const root = new Group();
      root.add(model);
      const spriteKey = characterSpriteFor(fighter, allowSprites);
      const head = battleFigureMetrics(fighter.figure, fighter.side).head;
      const isTome = fighter.side === 'enemy' && fighter.figure === TOME_FIGURE;
      const illustration = fighterIllustration(fighter);
      const palierVisual = illustration || isTome ? palierArt.make(fighter.figure, fighter.side, head, isTome) : undefined;
      const sprite = !palierVisual && spriteKey
        ? spriteArt?.make(spriteKey, head, combatSpriteView(fighter.side, false)) : undefined;
      if (palierVisual) root.add(palierVisual.card);
      else if (sprite) root.add(sprite.card);
      root.rotation.y = fighter.side === 'ally' ? -.06 : .04;
      root.scale.setScalar(scale);
      const shadow = new Mesh(shadowGeometry, shadowMaterial);
      shadow.rotation.x = -Math.PI / 2;
      shadow.scale.set(1.02 * scale, .64 * scale, 1);
      scene.add(shadow);
      units.add(root);
      const pivots: Rig['joints'] = {};
      for (const joint of joints) {
        const node = root.getObjectByName('pose-' + joint);
        if (node instanceof Group) pivots[joint] = {node, x: node.position.x, y: node.position.y};
      }
      const muteModel = tone.register(model);
      const mute: Rig['mute'] = (unavailable, highlight) => {
        muteModel(unavailable, highlight);
        sprite?.tone(unavailable, highlight);
        palierVisual?.tone(unavailable, highlight);
      };
      mute(muted.has(fighter.id), targetSide(fighter.id));
      const protectModel = rearProtection.register(model);
      const setProtectionAura = (visible: boolean) => {
        protectModel(visible);
        sprite?.protect(visible);
        if (palierVisual?.kind === 'illustration') palierVisual.protect(visible);
      };
      setProtectionAura(hasAllyProtectionAura(fighter));
      figures.set(fighter.id, { root, model, sprite, palierVisual, shadow, joints: pivots, mute, setProtectionAura });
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

  function setPendingSeals(ranks: ReadonlySet<CombatRank>) {
    floorCracks.setRanks(ranks);
    render();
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

  canRenderDiorama = true;
  resize();
  return { update, setIllustratedHall, setPendingSeals, setUnavailable, setTargetHighlight, setIllustratedPose, setSconcesExtinguished, dispose() {
    disposed = true;
    canRenderDiorama = false;
    cancelAnimationFrame(frame);
    observer.disconnect();
    canvas.removeEventListener('webglcontextlost', contextLost);
    canvas.remove();
    tone.dispose();
    spriteArt?.dispose();
    palierArt.dispose();
    rearProtection.dispose();
    floorCracks.dispose();
    lights?.dispose();
    hall?.dispose();
    diorama?.dispose();
    island?.dispose();
    art.dispose();
    shadowGeometry.dispose();
    shadowMaterial.dispose();
    renderer.dispose();
  } };
}
