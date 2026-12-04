import {
  AmbientLight, CircleGeometry, DirectionalLight, Group, Mesh, MeshBasicMaterial, PerspectiveCamera,
  Scene, WebGLRenderer,
} from 'three';
import { makeConstellationArt } from './constellationArt';
import type { Battle } from './battle';
import { actionDuration, cameraAim, cameraDistance, cameraHeight, combatMotion, fieldOfView, fighterPosition, projectFormation,
  type BattleAnchors } from './formation';

export function createSideBattleScene(host: HTMLElement, onLost: () => void, onAnchors: (positions: BattleAnchors) => void) {
  const renderer = new WebGLRenderer({ antialias: true, alpha: true });
  const canvas = renderer.domElement;
  const scene = new Scene();
  const camera = new PerspectiveCamera(fieldOfView(16 / 9), 16 / 9, .1, 50);
  camera.position.set(0, cameraHeight, cameraDistance);
  camera.lookAt(0, cameraAim, 0);
  camera.updateMatrixWorld();
  const art = makeConstellationArt();
  const figures = new Map<string, Group>();
  const shadowGeometry = new CircleGeometry(.62, 18);
  const shadowMaterial = new MeshBasicMaterial({ color: '#143348', transparent: true, opacity: .43, depthWrite: false });
  let frame = 0;
  let previous: Battle['last'];
  let disposed = false;
  let fighters: Battle['fighters'] = [];
  scene.add(art.hall(), new AmbientLight('#cfebed', 1.25));
  const key = new DirectionalLight('#fff0c4', 2.25);
  key.position.set(-5, 6, 6);
  const rim = new DirectionalLight('#f89189', .5);
  rim.position.set(3, 5, -4);
  scene.add(key, rim);

  function render() { if (!disposed) renderer.render(scene, camera); }
  function project() { onAnchors(projectFormation(fighters, camera.aspect)); }
  function resize() {
    const { clientWidth: width, clientHeight: height } = host;
    if (!width || !height || disposed) return;
    camera.aspect = width / height;
    camera.fov = fieldOfView(camera.aspect);
    camera.updateProjectionMatrix();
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

  function update(battle: Battle, motion: boolean) {
    cancelAnimationFrame(frame);
    fighters = battle.fighters;
    for (const fighter of fighters) {
      const { x, z, scale } = fighterPosition(fighters, fighter);
      let figure = figures.get(fighter.id);
      if (!figure) {
        figure = art.figure(fighter.figure);
        figures.set(fighter.id, figure);
        scene.add(figure);
        const shadow = new Mesh(shadowGeometry, shadowMaterial);
        shadow.position.set(x, .012, z);
        shadow.rotation.x = -Math.PI / 2;
        shadow.scale.set(fighter.side === 'enemy' ? 1.8 : .66, .54, 1);
        scene.add(shadow);
      }
      figure.position.set(x, fighter.hp ? 0 : .28, z);
      figure.rotation.set(0, fighter.side === 'ally' ? -.06 : .04, fighter.hp ? 0 : -Math.PI / 2.6);
      figure.scale.setScalar(scale);
    }
    project();
    const last = battle.last;
    const animated = motion && last && last !== previous && last.action !== 'pass';
    previous = last;
    const attacker = animated ? figures.get(last.actor) : undefined;
    const target = animated ? figures.get(last.target) : undefined;
    if (!attacker || !target) { render(); return; }
    const origin = attacker.position.clone();
    const destination = target.position.clone();
    const start = performance.now();
    function animate(now: number) {
      if (!attacker || !target || disposed) return;
      const progress = Math.min(1, (now - start) / actionDuration);
      const offsets = combatMotion(last, origin, destination, progress);
      attacker.position.x = origin.x + offsets.x;
      attacker.position.z = origin.z + offsets.z;
      attacker.rotation.z = offsets.tilt;
      if (target !== attacker) target.position.x = destination.x + offsets.recoil;
      render();
      if (progress < 1) frame = requestAnimationFrame(animate);
    }
    frame = requestAnimationFrame(animate);
  }

  resize();
  return { update, dispose() {
    disposed = true;
    cancelAnimationFrame(frame);
    observer.disconnect();
    canvas.removeEventListener('webglcontextlost', contextLost);
    canvas.remove();
    art.dispose();
    shadowGeometry.dispose();
    shadowMaterial.dispose();
    renderer.dispose();
  } };
}
