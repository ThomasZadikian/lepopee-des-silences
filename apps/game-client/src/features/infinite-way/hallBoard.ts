import {
  AmbientLight, BoxGeometry, BufferGeometry, Color, ConeGeometry, CylinderGeometry, DirectionalLight,
  Float32BufferAttribute, FogExp2, Group, InstancedMesh, Material, Matrix4, Mesh, MeshStandardMaterial, OrthographicCamera,
  Points, PointsMaterial, Scene, ShaderMaterial, Shape, ShapeGeometry, TorusGeometry, WebGLRenderer,
} from 'three';
import { applyCelLighting } from '../../shared/graphics/celLighting';
import type { HallDoorAnchor } from './hallDecor';
import { createHallProjectionArt } from './hallProjectionArt';
import type { HallFloorPoint } from './hallFloorLayout';
import type { HallTreasurePlacement } from './hallTreasures';
import type { HallMedallion } from './hallFloorMedallions';
import { createIslandProjectionArt } from './islandProjectionArt';
import { hallMoteSeeds } from './hallMotes';

export type HallPosition = { id: string; x: number; y: number; asset?: string; miniatureScale?: number; door?: boolean };

export function createHallBoard(host: HTMLElement, positions: HallPosition[], onContextLoss: () => void, theme?: string, options?: { hall?: boolean; island?: boolean; doors?: HallDoorAnchor[]; floor?: readonly HallFloorPoint[] }) {
  const renderer = new WebGLRenderer({ alpha: false, antialias: true, powerPreference: 'low-power' });
  const doors = options?.doors ?? positions.filter(pos => pos.door);
  const backdrop = options?.island ? createIslandProjectionArt(doors)
    : options?.hall ? createHallProjectionArt(doors, options.floor, refresh) : undefined;
  const depth = !!backdrop;
  const fineHall = !!options?.hall && !options?.island;
  if (depth) renderer.autoClear = false;
  renderer.setClearColor(depth ? '#122a41' : '#100f1a');
  renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 1.5));
  host.append(renderer.domElement);
  const scene = new Scene();
  const camera = new OrthographicCamera(-8, 8, 5, -5, 0.1, 60);
  camera.position.z = 16;
  if (!depth) scene.fog = new FogExp2(new Color('#141020'), 0.027);
  scene.add(new AmbientLight(depth ? '#bdebf4' : '#b8a4ff', depth ? 1.42 : 2.4));
  const light = new DirectionalLight('#ffe3b5', depth ? 2.18 : 2.6);
  light.position.set(-6, 8, 10);
  scene.add(light);

  const geometry = new Set<BufferGeometry>();
  const materials = new Set<Material>();
  function track<T extends BufferGeometry>(shape: T): T { geometry.add(shape); return shape; }
  function paint(color: string, metalness = 0.08): MeshStandardMaterial {
    const m = new MeshStandardMaterial({ color, roughness: 0.57, metalness });
    materials.add(m);
    return m;
  }
  const themeKey = theme?.toLowerCase() ?? '';
  const themeTint = themeKey.includes('forest') || themeKey.includes('jardin') ? '#4e7169'
    : themeKey.includes('rupture') ? '#79546d' : '#7a6e94';
  const marble = paint(themeTint), grout = paint('#30283e'), slate = paint('#44384f');
  const carpet = paint('#73374d'), brass = paint('#dfb56c', 0.34), ivory = paint('#ded0b8');
  const wood = paint('#623a40'), velvet = paint('#43387a'), purple = paint('#a684d4');
  const base = paint('#302746'), lit = paint('#e0b778');
  const medallion = depth ? paint('#173446', .35) : null;
  const ghost = depth ? paint('#8ddad0', .24) : null;
  ghost?.emissive.set('#1a797a');
  lit.emissive.set('#6c4420');
  const box = track(new BoxGeometry(1, 1, 1));
  const cylinder = track(new CylinderGeometry(0.5, 0.5, 1, 16));
  const cup = track(new CylinderGeometry(0.57, 0.40, 1, 16));
  const ring = track(new TorusGeometry(0.36, 0.085, 8, 20));
  const crystal = track(new ConeGeometry(0.36, 0.83, 4));
  const engraving = depth ? track(new TorusGeometry(.47, .015, 6, 32)) : null;
  function put(g: Group, shape: BufferGeometry, material: Material,
    x: number, y: number, z: number, w = 1, h = 1, d = 1): Mesh {
    const mesh = new Mesh(shape, material);
    mesh.position.set(x, y, z); mesh.scale.set(w, h, d);
    g.add(mesh);
    return mesh;
  }
  const room = new Group();
  const tileMeshes: InstancedMesh[] = [];
  if (!depth) {
    scene.add(room);
    put(room, box, grout, 0, 0, -2.05, 14.8, 8.45, 0.30);
    const tilePositions = new Map([
      [carpet, [] as [number, number][]], [marble, [] as [number, number][]], [slate, [] as [number, number][]],
    ]);
    for (let i = 0; i < 14; i++) {
      for (let j = 0; j < 8; j++) {
        const strip = i >= 5 && i <= 8;
        tilePositions.get(strip ? carpet : i % 2 === j % 2 ? marble : slate)?.push([i - 6.5, j - 3.5]);
      }
    }
    const matrix = new Matrix4();
    for (const [material, tiles] of tilePositions) {
      const mesh = new InstancedMesh(box, material, tiles.length);
      tiles.forEach(([x, y], i) => mesh.setMatrixAt(i, matrix.makeScale(0.97, 0.97, 0.08).setPosition(x, y, -1.86)));
      mesh.instanceMatrix.needsUpdate = true;
      room.add(mesh);
      tileMeshes.push(mesh);
    }
    // The straight burgundy carpet and the four marble pillars are the Hall's authored landmarks.
    for (const x of [-2.15, 2.15]) {
      put(room, box, brass, x, 0, -1.79, 0.04, 8.1, 0.05);
      for (const y of [-1.6, 1.55]) {
        put(room, box, grout, x * 1.60, y - 0.08, -1.57, 0.65, 0.60, 0.27);
        const column = put(room, cylinder, ivory, x * 1.60, y + 0.01, -1.24, 0.42, 0.85, 0.42);
        column.rotation.x = Math.PI / 2.95;
        put(room, box, marble, x * 1.60, y + 0.31, -1.02, 0.53, 0.31, 0.39);
      }
    }
    put(room, box, slate, -7.16, 0, -1.56, 0.48, 8.25, 0.65);
    put(room, box, slate, 7.16, 0, -1.56, 0.48, 8.25, 0.65);
    put(room, box, slate, 0, 4.12, -1.56, 14.55, 0.32, 0.65);
  }

  const arch = new Shape();
  arch.moveTo(-0.88, 0); arch.lineTo(-0.88, 0.78);
  arch.absarc(0, 0.78, 0.88, Math.PI, 0, true); arch.lineTo(0.88, 0); arch.closePath();
  const archMesh = track(new ShapeGeometry(arch, 20));
  const figures = new Set(['majordome', 'marchand', 'veilleur', 'sentinelle', 'viper', 'training-dummy', 'training-warden', 'island-keeper']);
  const props = new Map<string, { anchor: Group; sculpture: Group; disk: Mesh; halo?: Mesh;
    phase: number; isFigure: boolean; detail?: (sway: number, motion: boolean) => void }>();
  const steamPaint = depth ? new MeshStandardMaterial({
    color: '#f5ead0', emissive: '#e5c4a4', emissiveIntensity: .35, transparent: true, opacity: .43, depthWrite: false,
  }) : undefined;
  if (steamPaint) materials.add(steamPaint);
  for (const pos of options?.hall ? [] : positions) {
    if (depth && pos.door) continue;
    const anchor = new Group();
    anchor.name = pos.id;
    const sculpture = new Group();
    sculpture.rotation.x = depth ? 0.13 : 0.48;
    sculpture.rotation.y = depth ? .12 : -0.29;
    sculpture.position.y = 0.12;
    if (depth) anchor.scale.setScalar(pos.miniatureScale ?? 1);
    anchor.add(sculpture);
    scene.add(anchor);
    const disk = put(anchor, cylinder, base, 0, -0.04, 0, 1.1, 0.16, 1.02);
    disk.rotation.x = 1.16;
    let halo: Mesh | undefined;
    if (depth && engraving) {
      disk.scale.multiplyScalar(.84);
      disk.rotation.x = .55;
      if (medallion) disk.material = medallion;
      halo = put(anchor, engraving, brass, 0, -.024, .20, 1, .49, 1);
    }
    const piece = (shape: BufferGeometry, material: Material,
      x: number, y: number, z: number, w = 1, h = 1, d = 1) =>
      put(sculpture, shape, material, x, y, z, w, h, d);

    const asset = pos.asset ?? pos.id;
    let detail: ((sway: number, motion: boolean) => void) | undefined;
    const figure = backdrop?.figure(asset);
    if (figure) {
      sculpture.add(figure);
    } else if (asset === 'combat-marker') {
      piece(ring, brass, 0, .35, 0, .60, .60, .42);
      piece(crystal, medallion ?? purple, 0, .35, 0, .38, .36, .34);
    } else if (asset === 'the') {
      piece(cylinder, brass, 0, 0.10, 0, 0.77, 0.10, 0.68);
      piece(cup, ivory, 0, 0.31, 0, 0.52, 0.37, 0.52);
      piece(cylinder, wood, 0, 0.50, 0, 0.46, 0.018, 0.46);
      piece(ring, brass, 0.28, 0.33, 0, 0.47, 0.56, 0.56);
      if (steamPaint) {
        const steam = [-.10, .05].map((x, i) => {
          const vapor = piece(cylinder, steamPaint, x, .61 + i * .12, 0, .037, .12, .031);
          vapor.name = `vapeur-${i}`;
          return vapor;
        });
        detail = (sway, motion) => steam.forEach((vapor, i) => {
          vapor.visible = motion;
          vapor.position.y = .63 + i * .12 + .06 * sway;
          vapor.rotation.z = .1 + (i ? .32 : -.32) * sway;
        });
      }
    } else if (asset === 'registre') {
      const left = piece(box, ivory, -0.22, 0.23, 0, 0.47, 0.19, 0.65);
      const right = piece(box, ivory, 0.22, 0.23, 0, 0.47, 0.19, 0.65);
      left.rotation.z = -0.20; right.rotation.z = 0.20;
      piece(box, velvet, 0, 0.09, 0, 1.00, 0.13, 0.69);
      piece(box, brass, 0.08, 0.30, 0.05, 0.07, 0.04, 0.54);
      if (depth) {
        const binding = new Group();
        binding.name = 'page';
        binding.position.set(0, .35, 0);
        sculpture.add(binding);
        put(binding, box, ivory, .16, 0, -.01, .31, .018, .49);
        detail = (sway, motion) => { binding.rotation.z = motion ? .21 + (sway + 1) * .28 : .21; };
      }
    } else if (asset === 'island-stall') {
      piece(box, wood, 0, .28, 0, .78, .35, .50);
      piece(box, brass, 0, .49, 0, .88, .10, .56);
      for (const x of [-.35, .35]) piece(box, ivory, x, .67, -.15, .043, .54, .045);
      piece(box, medallion ?? velvet, 0, .90, .016, .96, .08, .68).rotation.x = .18;
      for (const x of [-.32, 0, .32]) piece(box, ghost ?? purple, x, .836, .34, .15, .15, .045);
    } else if (asset === 'salon') {
      piece(box, wood, 0, 0.27, 0, 0.86, 0.40, 0.49);
      if (depth) {
        const hinge = new Group();
        hinge.name = 'couvercle';
        hinge.position.set(0, .44, -.25);
        sculpture.add(hinge);
        put(hinge, box, brass, 0, .06, .25, .93, .12, .55);
        put(hinge, box, lit, 0, .13, .25, .78, .025, .48);
        detail = (sway, motion) => { hinge.rotation.x = motion ? -.09 - (1 + sway) * .08 : -.09; };
      } else {
        piece(box, brass, 0, 0.51, 0, 0.93, 0.16, 0.55);
      }
      piece(box, ivory, 0, 0.34, 0.27, 0.17, 0.20, 0.06);
    } else if (asset === 'tapis') {
      const rug = piece(box, carpet, 0, 0.17, 0, 0.88, 0.13, 0.70);
      rug.rotation.z = 0.11;
      piece(cylinder, brass, -0.31, 0.28, 0, 0.19, 0.60, 0.19).rotation.x = Math.PI / 2;
      piece(box, ivory, 0.19, 0.25, 0, 0.052, 0.04, 0.58);
    } else if (asset === 'majordome' || asset === 'veilleur') {
      const guard = asset === 'veilleur';
      piece(crystal, guard ? purple : velvet, 0, 0.34, 0, 0.87, 0.82, 0.69);
      piece(cylinder, ivory, 0, 0.76, 0, 0.43, 0.34, 0.43);
      piece(box, guard ? lit : brass, 0.14, 0.51, 0.21, 0.11, 0.12, 0.12);
      if (guard) piece(crystal, brass, -0.36, 0.65, 0.15, 0.6, 0.66, 0.6);
    } else {
      piece(archMesh, brass, 0, 0.08, 0, 0.60, 0.51, 1);
      piece(archMesh, velvet, 0, 0.11, 0.025, 0.44, 0.42, 1);
      piece(box, ivory, 0, 0.07, 0.07, 0.93, 0.15, 0.19);
    }
    if (depth) applyCelLighting(anchor);
    const phase = [...pos.id].reduce((hash, char) => (Math.imul(31, hash) + char.charCodeAt(0)) | 0, 0);
    props.set(pos.id, { anchor, sculpture, disk, halo, detail, isFigure: Boolean(figure) || figures.has(asset), phase: (phase >>> 0) % 628 / 100 });
  }


  const dust = track(new BufferGeometry());
  const cloud: number[] = [];
  let moteMaterial: ShaderMaterial | undefined;
  if (depth) {
    // A single points draw; the GPU supplies soft edges, independent slow
    // phases and drift without changing or reallocating geometry each frame.
    const appearance: number[] = [], colors: number[] = [];
    for (const mote of hallMoteSeeds(42)) {
      cloud.push(mote.x / 50 - 1, (1 - mote.y / 50) * 5, -.60);
      appearance.push(mote.delay, mote.period, mote.radius);
      colors.push(...new Color(mote.color).toArray());
    }
    dust.setAttribute('appearance', new Float32BufferAttribute(appearance, 3));
    dust.setAttribute('moteColor', new Float32BufferAttribute(colors, 3));
    moteMaterial = new ShaderMaterial({
      transparent: true, depthWrite: false,
      uniforms: { seconds: { value: 0 }, pixelRatio: { value: Math.min(window.devicePixelRatio || 1, 1.5) } },
      vertexShader: `
        uniform float seconds;
        uniform float pixelRatio;
        attribute vec3 appearance;
        attribute vec3 moteColor;
        varying vec3 tint;
        varying float breathe;
        void main() {
          float phase = (seconds + appearance.x) * (6.283185 / appearance.y);
          vec3 pos = position + vec3(.024 * cos(phase), .14 * sin(phase), 0.);
          breathe = .27 + .34 * (.5 + .5 * sin(phase + 2.));
          tint = moteColor;
          gl_Position = projectionMatrix * modelViewMatrix * vec4(pos, 1.);
          gl_PointSize = (4. + 2.0 * appearance.z) * pixelRatio;
        }`,
      fragmentShader: `
        varying vec3 tint;
        varying float breathe;
        void main() {
          vec2 offset = gl_PointCoord - .5;
          float d = dot(offset, offset);
          float haze = exp(-24. * d) * (1. - smoothstep(.16, .25, d));
          gl_FragColor = vec4(tint, haze * breathe);
          #include <colorspace_fragment>
        }`,
    });
  } else {
    for (let i = 0; i < 80; i++) {
      cloud.push(Math.sin(i * 35.6), Math.sin(i * 24.7) * 4.65, -0.6 + Math.cos(i * 32.2) * 0.55);
    }
  }
  dust.setAttribute('position', new Float32BufferAttribute(cloud, 3));
  const dustMat = moteMaterial ?? new PointsMaterial({ color: '#f5cb92', size: 0.034, transparent: true, opacity: 0.5 });
  materials.add(dustMat);
  const dustPoints = new Points(dust, dustMat);
  scene.add(dustPoints);

  let width = 8; let lost = false; let active = true; let frame = 0; let reduced = false; let last = -100;
  // The camera is a scene-wide compositor transform. Keep the existing frame
  // during travel, rather than asking WebGL to repaint behind every CSS frame.
  let suspended = false;
  let zoom = 1;
  let surfaceWidth = 0, surfaceHeight = 0, surfaceRatio = 0;
  let focus: string | null = null;
  let available = new Set<string>();
  let future = new Set<string>();
  let candidate: string | null = null;
  let candlesLit = true;

  function draw(time: number) {
    if (lost || !active || suspended) return;
    dustPoints.visible = !reduced;
    if (moteMaterial) moteMaterial.uniforms.seconds!.value = time / 1000;
    else dustPoints.position.y = reduced ? 0 : Math.sin(time / 3300) * .12;
    for (const [id, prop] of props) {
      const previewed = Boolean(depth && future.has(id));
      const accented = id === focus || id === candidate;
      const visible = id === focus || available.has(id) || previewed;
      prop.sculpture.visible = visible;
      const accent = accented ? lit : previewed && ghost ? ghost : visible ? brass : base;
      if (prop.halo) {
        prop.halo.material = accent;
        prop.halo.visible = visible;
      } else {
        prop.disk.material = accent;
      }
      prop.disk.visible = visible;
      if (depth) {
        const animating = visible && !reduced;
        const sway = animating ? Math.sin(time / 1480 + prop.phase) : 0;
        const { isFigure } = prop;
        const turn = isFigure ? .14 : .035;
        prop.sculpture.rotation.set(.13 + (isFigure ? sway * .026 : 0),
          .12 + sway * turn * (accented ? 1 : .58), sway * (isFigure ? .014 : .020));
        prop.sculpture.position.y = .12 + (accented ? .043 : .023) * sway;
        prop.detail?.(sway, animating);
      } else {
        const sway = !reduced && accented ? Math.sin(time / 1450) : 0;
        prop.sculpture.rotation.y = -.29 + sway * .13;
      }
    }
    backdrop?.render(renderer, time, !reduced, candlesLit);
    renderer.render(scene, camera);
  }

  function tick(time: number) {
    if (lost || !active || suspended || reduced || document.hidden) return;
    if (time - last >= 32) { last = time; draw(time); }
    frame = requestAnimationFrame(tick);
  }

  function refresh() {
    cancelAnimationFrame(frame);
    if (suspended) return;
    draw(reduced ? 0 : performance.now());
    if (!reduced && !lost && active && !document.hidden) frame = requestAnimationFrame(tick);
  }

  function resizeHallSurface(w: number, h: number) {
    if (!fineHall || !backdrop || !w || !h || lost) return;
    const dpr = Math.min(window.devicePixelRatio || 1, 1.5);
    // The CSS perspective magnifies the whole canvas. Match only committed
    // zooms, bounded to 3.2 MP of extra-detail budget (native CSS at larger sizes).
    const pixelBudget = Math.max(3_200_000, w * h);
    const ratio = Math.min(dpr * zoom, Math.sqrt(pixelBudget / (w * h)), 4096 / Math.max(w, h));
    if (w === surfaceWidth && h === surfaceHeight && ratio === surfaceRatio) return;
    surfaceWidth = w; surfaceHeight = h; surfaceRatio = ratio;
    renderer.setDrawingBufferSize(w, h, ratio);
    if (moteMaterial) moteMaterial.uniforms.pixelRatio!.value = ratio;
    backdrop.resize(renderer, w, h, ratio);
  }

  function resize() {
    const w = host.clientWidth, h = host.clientHeight;
    if (!w || !h || lost) return;
    width = 5 * w / h;
    camera.left = -width; camera.right = width;
    camera.updateProjectionMatrix();
    room.scale.x = width / 8;
    dustPoints.scale.x = width * 0.9;
    for (const pos of positions) {
      const p = props.get(pos.id);
      if (p) {
        const baseLift = depth ? .24 * (pos.miniatureScale ?? 1) : .28;
        p.anchor.position.set((pos.x / 50 - 1) * width, (1 - pos.y / 50) * 5 + baseLift, 0);
      }
    }
    if (fineHall) resizeHallSurface(w, h);
    else {
      renderer.setSize(w, h, false);
      backdrop?.resize(renderer, w, h);
    }
    draw(reduced ? 0 : performance.now());
  }

  function contextLoss() {
    lost = true;
    cancelAnimationFrame(frame);
    onContextLoss();
  }

  const observer = new ResizeObserver(resize);
  observer.observe(host);
  renderer.domElement.addEventListener('webglcontextlost', contextLoss);
  document.addEventListener('visibilitychange', refresh);
  resize();
  return {
    update({ current, reachable, motion, preview, hovered, suspend, sconcesExtinguished, visited, encounters, treasures, zoom: requestedZoom = 1 }: {
      current: string; reachable: string[]; motion: boolean; preview?: string[]; hovered?: string | null; suspend?: boolean; sconcesExtinguished?: boolean; visited?: readonly string[]; encounters?: readonly HallMedallion[]; treasures?: readonly HallTreasurePlacement[]; zoom?: number;
    }) {
      if (backdrop && 'setTrail' in backdrop) {
        backdrop.setTrail({ current, reachable, visited, hovered, preview, encounters });
        backdrop.setTreasures(treasures ?? []);
      }
      candlesLit = !sconcesExtinguished;
      focus = current;
      available = new Set(reachable);
      future = new Set(preview);
      candidate = depth ? hovered ?? null : null;
      reduced = !motion;
      suspended = !!depth && !!suspend;
      zoom = Math.max(1, requestedZoom);
      if (!suspended) resizeHallSurface(host.clientWidth, host.clientHeight);
      refresh();
    },
    dispose() {
      active = false;
      cancelAnimationFrame(frame);
      observer.disconnect();
      document.removeEventListener('visibilitychange', refresh);
      renderer.domElement.removeEventListener('webglcontextlost', contextLoss);
      backdrop?.dispose();
      tileMeshes.forEach(mesh => mesh.dispose());
      geometry.forEach(g => g.dispose());
      materials.forEach(m => m.dispose());
      renderer.dispose();
      renderer.forceContextLoss();
      renderer.domElement.remove();
    },
  };
}
