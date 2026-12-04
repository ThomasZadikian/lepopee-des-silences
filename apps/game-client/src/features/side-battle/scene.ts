import {
  AmbientLight, BoxGeometry, CylinderGeometry, DirectionalLight, Group, Mesh, MeshStandardMaterial,
  OrthographicCamera, Scene, TorusGeometry, WebGLRenderer,
} from 'three';
import { applyCelLighting } from '../palace-map/procedural/celLighting';
import { makeHospitalCharacters } from '../palace-map/procedural/hospitalCharacters';
import type { Battle, Fighter } from './battle';

export function fighterPosition(fighters: Fighter[], fighter: Fighter) {
  const side = fighters.filter(other => other.side === fighter.side);
  const index = side.findIndex(other => other.id === fighter.id);
  const sign = fighter.side === 'ally' ? -1 : 1;
  return { x: sign * (2.05 + index * 1.15), z: -.25 + index * .42 };
}

export function createSideBattleScene(host: HTMLElement, onLost: () => void) {
  const renderer = new WebGLRenderer({ antialias: true, alpha: true });
  const canvas = renderer.domElement;
  const scene = new Scene();
  const camera = new OrthographicCamera(-6, 6, 3.2, -3.2, .1, 50);
  camera.position.set(0, 3.2, 13);
  camera.lookAt(0, 1.65, 0);
  const stage = new Group();
  const characters = makeHospitalCharacters();
  const figures = new Map<string, Group>();
  const cube = new BoxGeometry();
  const column = new CylinderGeometry(.29, .33, 3.15, 8);
  const arch = new TorusGeometry(.9, .14, 7, 24, Math.PI);
  const rock = new MeshStandardMaterial({ color: '#453e59' });
  const brass = new MeshStandardMaterial({ color: '#987451' });
  const floor = new MeshStandardMaterial({ color: '#61536a' });
  let frame = 0;
  let previous: Battle['last'];
  let disposed = false;
  function block(geometry: BoxGeometry | CylinderGeometry | TorusGeometry, material: MeshStandardMaterial,
    x: number, y: number, z: number, sx = 1, sy = 1, sz = 1) {
    const mesh = new Mesh(geometry, material);
    mesh.position.set(x, y, z);
    mesh.scale.set(sx, sy, sz);
    stage.add(mesh);
  }
  block(cube, floor, 0, -.16, 0, 12.6, .3, 5);
  block(cube, rock, 0, .45, -2.25, 12.6, 1.1, .2);
  for (const x of [-4.7, -2.9, -.9, .9, 2.9, 4.7]) {
    block(column, rock, x, 1.55, -2.15);
    block(cube, brass, x, .12, -2.15, .87, .23, .79);
    block(cube, brass, x, 3.11, -2.15, .87, .23, .79);
  }
  for (const x of [-3.8, 0, 3.8]) block(arch, rock, x, 2.84, -2.15);
  for (let i = -5; i <= 5; i++) block(cube, brass, i * 1.17, .003, 1.9, .22, .024, .17);
  scene.add(stage, new AmbientLight('#b8b2e8', 1.35));
  const key = new DirectionalLight('#ffe4b9', 2.45);
  key.position.set(-3, 5, 5);
  scene.add(key);
  applyCelLighting(stage);

  function render() { if (!disposed) renderer.render(scene, camera); }
  function resize() {
    const { clientWidth: width, clientHeight: height } = host;
    if (!width || !height || disposed) return;
    const aspect = width / height;
    const vertical = Math.max(2.4, 6 / aspect);
    camera.top = vertical; camera.bottom = -vertical;
    camera.left = -vertical * aspect; camera.right = vertical * aspect;
    camera.updateProjectionMatrix();
    renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 1.6));
    renderer.setSize(width, height, false);
    render();
  }
  const observer = new ResizeObserver(resize);
  function contextLost(event: Event) { event.preventDefault(); onLost(); }
  canvas.addEventListener('webglcontextlost', contextLost);
  host.appendChild(canvas);
  observer.observe(host);

  function update(battle: Battle, motion: boolean) {
    cancelAnimationFrame(frame);
    for (const fighter of battle.fighters) {
      let figure = figures.get(fighter.id);
      if (!figure) {
        const model = characters.build(fighter.figure);
        if (!model) continue;
        figure = model;
        applyCelLighting(figure);
        figures.set(fighter.id, figure);
        scene.add(figure);
      }
      const { x, z } = fighterPosition(battle.fighters, fighter);
      figure.position.set(x, 0, z);
      figure.rotation.set(0, fighter.side === 'ally' ? 1.02 : -1.02, fighter.hp ? 0 : -Math.PI / 2.6);
      if (!fighter.hp) figure.position.y = .3;
      figure.scale.setScalar(fighter.side === 'enemy' ? 1.32 : 1.04);
    }
    const last = battle.last;
    const swing = !!last && last !== previous && motion && ['strike', 'enemy', 'interrupt'].includes(last.action);
    previous = last;
    const attacker = swing && last ? figures.get(last.actor) : undefined;
    if (!attacker) { render(); return; }
    const origin = attacker.position.x;
    const start = performance.now();
    function animate(now: number) {
      if (!attacker || disposed) return;
      const progress = Math.min(1, (now - start) / 340);
      attacker.position.x = origin + (origin < 0 ? 1 : -1) * Math.sin(progress * Math.PI) * .65;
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
    characters.dispose();
    for (const asset of [cube, column, arch, rock, brass, floor]) asset.dispose();
    renderer.dispose();
  } };
}
