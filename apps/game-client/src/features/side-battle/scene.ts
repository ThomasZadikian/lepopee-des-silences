import {
  AmbientLight, CircleGeometry, DirectionalLight, Group, Mesh, MeshBasicMaterial, PerspectiveCamera,
  Scene, WebGLRenderer,
} from 'three';
import { makeConstellationArt } from './constellationArt';
import { createFigureTone } from './figureTone';
import type { Battle, Fighter } from './battle';
import { cameraFor, combatMotion, defaultEnemyFormation, fieldOfView, fighterPosition, projectFormation,
  type BattleAnchors, type EnemyFormation } from './formation';
import { actionDuration, idleFrameInterval, idlePose, joints, type Joint } from './poses';

type Rig = {
  root: Group;
  shadow: Mesh;
  mute: (muted: boolean) => void;
  joints: Partial<Record<Joint, { node: Group; y: number }>>;
};

export function createSideBattleScene(host: HTMLElement, onLost: () => void, onAnchors: (positions: BattleAnchors) => void, initialFormation: EnemyFormation = defaultEnemyFormation) {
  const renderer = new WebGLRenderer({ antialias: true, alpha: true });
  const canvas = renderer.domElement;
  const scene = new Scene();
  const camera = new PerspectiveCamera(fieldOfView(16 / 9, initialFormation), 16 / 9, .1, 55);
  const art = makeConstellationArt();
  const figures = new Map<string, Rig>();
  const tone = createFigureTone();
  let muted = new Set<string>();
  const shadowGeometry = new CircleGeometry(.62, 18);
  const shadowMaterial = new MeshBasicMaterial({ color: '#143348', transparent: true, opacity: .43, depthWrite: false });
  let frame = 0;
  let previous: Battle['last'];
  let lastRender = Number.NaN;
  let action: { action: NonNullable<Battle['last']>; start: number; knockOut: boolean; previousFighter?: Fighter } | undefined;
  let idle = false;
  let currentMotion = false;
  let formation = initialFormation;
  let disposed = false;
  let fighters: Battle['fighters'] = [];
  scene.add(art.hall(), new AmbientLight('#cfebed', 1.25));
  const key = new DirectionalLight('#fff0c4', 2.25);
  key.position.set(-5, 6, 6);
  const rim = new DirectionalLight('#f89189', .5);
  rim.position.set(3, 5, -4);
  scene.add(key, rim);

  function render() { if (!disposed) renderer.render(scene, camera); }
  function project() { onAnchors(projectFormation(fighters, camera.aspect, formation)); }
  function configureCamera() {
    const { height, distanceZ, aim } = cameraFor(formation);
    camera.position.set(0, height, distanceZ);
    camera.lookAt(0, aim, 0);
    camera.fov = fieldOfView(camera.aspect, formation);
    camera.updateMatrixWorld();
    camera.updateProjectionMatrix();
  }
  configureCamera();
  function resize() {
    const { clientWidth: width, clientHeight: height } = host;
    if (!width || !height || disposed) return;
    camera.aspect = width / height;
    configureCamera();
    renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 1.5));
    renderer.setSize(width, height, false);
    project();
    render();
  }
  const observer = new ResizeObserver(resize);
  function contextLost(event: Event) { event.preventDefault(); onLost(); }
  canvas.addEventListener('webglcontextlost', contextLost);
  host.appendChild(canvas);
  observer.observe(host);

  function pose(now: number, motion: boolean) {
    const active = motion ? action : undefined;
    const progress = active ? Math.min(1, (now - active.start) / actionDuration) : 1;
    const source = active && fighters.find(f => f.id === active.action.actor);
    const target = active && fighters.find(f => f.id === active.action.target);
    const offsets = active && source && target
      ? combatMotion(active.action, fighterPosition(fighters, source, formation), fighterPosition(fighters, target, formation), progress)
      : undefined;
    for (const [index, fighter] of fighters.entries()) {
      const rig = figures.get(fighter.id);
      if (!rig) continue;
      const pos = fighterPosition(fighters, fighter, formation);
      const isAttacking = !!offsets && fighter.id === source?.id;
      const isTarget = !!offsets && fighter.id === target?.id && !isAttacking;
      const direction = fighter.side === 'enemy' ? -1 : 1;
      const fall = !fighter.hp
        ? active?.knockOut && isTarget ? Math.max(0, (progress - .52) / .48) : 1
        : 0;
      const waiting = motion && idle && (fighter.hp || (isTarget && fall === 0))
        ? idlePose(fighter.id, now / 1000 + index * .37) : { lean: 0, cloth: 0, gesture: 0 };
      const swing = isAttacking ? offsets.swing : 0;
      const hit = isTarget ? offsets.recoil : 0;
      const step = isAttacking ? offsets.x : 0;
      const depth = isAttacking ? offsets.z : 0;
      const before = active?.previousFighter && isAttacking
        ? fighterPosition(fighters, active.previousFighter, formation) : undefined;
      const settle = 1 - progress * progress * (3 - 2 * progress);
      const shiftX = before ? (before.x - pos.x) * settle : 0;
      const shiftZ = before ? (before.z - pos.z) * settle : 0;
      rig.root.scale.setScalar(pos.scale);
      if (fighter.id === 'watcher') rig.shadow.scale.x = 1.19 * pos.scale / .66;
      rig.root.position.set(pos.x + step + hit + shiftX, .26 * fall, pos.z + depth + shiftZ);
      rig.root.rotation.z = waiting.lean + (isAttacking ? offsets.tilt : 0) - hit * .36 - Math.PI / 2.6 * fall;
      rig.shadow.position.set(pos.x + step + hit + shiftX, .012, pos.z + depth + shiftZ);
      for (const joint of joints) {
        const part = rig.joints[joint];
        if (!part) continue;
        part.node.rotation.z = joint === 'cloth' ? waiting.cloth - direction * swing * .13
          : joint === 'gesture' ? waiting.gesture + direction * swing * (fighter.side === 'enemy' ? .63 : .48)
          : isAttacking ? direction * offsets[joint] : 0;
        part.node.position.y = part.y + (joint === 'front' && isAttacking ? .29 * Math.abs(offsets.front) : 0);
      }
    }
    if (progress === 1) action = undefined;
  }

  function tick(now: number) {
    if (disposed) return;
    if (action || !Number.isFinite(lastRender) || now - lastRender >= idleFrameInterval - 1) {
      lastRender = now;
      pose(now, true);
      render();
    }
    if (action || idle) frame = requestAnimationFrame(tick);
  }

  function update(battle: Battle, motion: boolean) {
    cancelAnimationFrame(frame);
    const last = battle.last;
    const wasAlive = fighters.some(f => f.id === last?.target && f.hp > 0);
    const previousFighter = last?.action === 'move' ? fighters.find(f => f.id === last.actor) : undefined;
    fighters = battle.fighters;
    currentMotion = motion;
    idle = motion && battle.outcome === 'active';
    for (const fighter of fighters) {
      if (figures.has(fighter.id)) continue;
      const { scale } = fighterPosition(fighters, fighter, formation);
      const root = art.figure(fighter.figure);
      root.rotation.y = fighter.side === 'ally' ? -.06 : .04;
      root.scale.setScalar(scale);
      const shadow = new Mesh(shadowGeometry, shadowMaterial);
      shadow.rotation.x = -Math.PI / 2;
      shadow.scale.set(fighter.id === 'watcher' ? 1.19 : fighter.id === 'clay' ? .85 : .58, .48, 1);
      scene.add(root, shadow);
      const pivots: Rig['joints'] = {};
      for (const joint of joints) {
        const node = root.getObjectByName('pose-' + joint);
        if (node instanceof Group) pivots[joint] = {node, y: node.position.y};
      }
      const mute = tone.register(root);
      if (muted.has(fighter.id)) mute(true);
      figures.set(fighter.id, { root, shadow, joints: pivots, mute });
    }
    const now = performance.now();
    action = motion && last && last !== previous && last.action !== 'pass'
      ? { action: last, start: now, previousFighter, knockOut: wasAlive && fighters.some(f => f.id === last.target && !f.hp) } : undefined;
    previous = last;
    project();
    pose(now, motion);
    render();
    lastRender = now;
    if (idle || action) frame = requestAnimationFrame(tick);
  }

  function setUnavailable(ids: readonly string[]) {
    const next = new Set(ids);
    for (const [id, rig] of figures)
      if (next.has(id) !== muted.has(id)) rig.mute(next.has(id));
    muted = next;
    render();
  }

  function setFormation(next: EnemyFormation) {
    formation = next;
    configureCamera();
    project();
    pose(performance.now(), currentMotion);
    render();
  }

  resize();
  return { update, setFormation, setUnavailable, dispose() {
    disposed = true;
    cancelAnimationFrame(frame);
    observer.disconnect();
    canvas.removeEventListener('webglcontextlost', contextLost);
    canvas.remove();
    tone.dispose();
    art.dispose();
    shadowGeometry.dispose();
    shadowMaterial.dispose();
    renderer.dispose();
  } };
}
