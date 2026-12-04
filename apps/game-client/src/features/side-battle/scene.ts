import {
  AmbientLight, CircleGeometry, DirectionalLight, Group, Mesh, MeshBasicMaterial, OrthographicCamera,
  Scene, Vector3, WebGLRenderer,
} from 'three';
import { makeConstellationArt } from './constellationArt';
import type { Battle, Fighter } from './battle';

export type BattleAnchors = Record<string, { x: number; y: number; feet: number }>;

export function fighterPosition(fighters: Fighter[], fighter: Fighter) {
  const side = fighters.filter(other => other.side === fighter.side);
  const index = side.findIndex(other => other.id === fighter.id);
  return fighter.side === 'ally'
    ? { x: ([-.88, -3.47, -5.18][index] ?? (-5.18 - (index - 2) * 1.35)), z: (index - 1) * -.23 }
    : { x: 3.42 + index * .92, z: index * -.30 };
}

export function createSideBattleScene(host: HTMLElement, onLost: () => void, onAnchors: (positions: BattleAnchors) => void) {
  const renderer = new WebGLRenderer({ antialias: true, alpha: true });
  const canvas = renderer.domElement;
  const scene = new Scene();
  const camera = new OrthographicCamera(-6, 6, 3.2, -3.2, .1, 50);
  camera.position.set(0, 3.20, 15);
  camera.lookAt(0, 1.93, 0);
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
  function project() {
    const positions: BattleAnchors = {};
    const point = new Vector3();
    for (const f of fighters) {
      const { x, z } = fighterPosition(fighters, f);
      point.set(x, f.side === 'enemy' ? 3.9 : f.id === 'pilgrim' ? 2.31 : 2.12, z).project(camera);
      positions[f.id] = { x: (point.x + 1) * 50, y: (1 - point.y) * 50,
        feet: (1 - point.set(x, .05, z).project(camera).y) * 50 };
    }
    onAnchors(positions);
  }
  function resize() {
    const { clientWidth: width, clientHeight: height } = host;
    if (!width || !height || disposed) return;
    const aspect = width / height;
    const vertical = Math.max(3.24, 6.45 / aspect);
    camera.top = vertical; camera.bottom = -vertical;
    camera.left = -vertical * aspect; camera.right = vertical * aspect;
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
      const { x, z } = fighterPosition(fighters, fighter);
      let figure = figures.get(fighter.id);
      if (!figure) {
        figure = art.figure(fighter.figure);
        figures.set(fighter.id, figure);
        scene.add(figure);
        const shadow = new Mesh(shadowGeometry, shadowMaterial);
        shadow.position.set(x, .012, z);
        shadow.rotation.x = -Math.PI / 2;
        shadow.scale.set(fighter.side === 'enemy' ? 1.9 : .8, .54, 1);
        scene.add(shadow);
      }
      figure.position.set(x, fighter.hp ? 0 : .28, z);
      figure.rotation.set(0, fighter.side === 'ally' ? -.06 : .04, fighter.hp ? 0 : -Math.PI / 2.6);
      figure.scale.setScalar(fighter.side === 'enemy' ? 1.18 : 1);
    }
    project();
    const last = battle.last;
    const swing = !!last && last !== previous && motion && ['strike', 'enemy', 'interrupt'].includes(last.action);
    previous = last;
    const attacker = swing && last ? figures.get(last.actor) : undefined;
    if (!attacker) { render(); return; }
    const origin = attacker.position.x;
    const start = performance.now();
    function animate(now: number) {
      if (!attacker || disposed) return;
      const progress = Math.min(1, (now - start) / 320);
      attacker.position.x = origin + (origin < 0 ? 1 : -1) * Math.sin(progress * Math.PI) * .55;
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
