<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref } from 'vue';
import {
  AdditiveBlending, AmbientLight, BoxGeometry, BufferGeometry, Color, DataTexture, DirectionalLight, DoubleSide,
  EdgesGeometry, Float32BufferAttribute, FogExp2, Group, LineBasicMaterial, LineSegments,
  Mesh, MeshBasicMaterial, MeshStandardMaterial, PerspectiveCamera, Points, PointsMaterial,
  Scene, Shape, ShapeGeometry, Sprite, SpriteMaterial, Vector3, WebGLRenderer,
} from 'three';

const host = ref<HTMLDivElement>();
const status = ref<'fallback' | 'webgl'>('fallback');
let dispose = () => {};

function archPath(radius: number, height: number) {
  const shape = new Shape();
  shape.moveTo(-radius, 0);
  shape.lineTo(-radius, height);
  shape.absarc(0, height, radius, Math.PI, 0, true);
  shape.lineTo(radius, 0);
  shape.closePath();
  return shape;
}

function palace(scene: Scene) {
  const group = new Group();
  scene.add(group);

  const edgeMaterial = new LineBasicMaterial({ color: '#b88cd9', transparent: true, opacity: 0.3 });
  const basalt = new MeshStandardMaterial({ color: '#514565', roughness: 0.88, metalness: 0.15 });
  const floor = new MeshStandardMaterial({ color: '#636284', roughness: 0.95 });
  const metal = new MeshStandardMaterial({
    color: '#cfb0a7', emissive: '#6f4a8f', emissiveIntensity: 0.65, roughness: 0.45, metalness: 0.24,
  });
  const voidMaterial = new MeshBasicMaterial({ color: '#6248a9', transparent: true, opacity: 0.49, side: DoubleSide, depthWrite: false });
  const gateGlow = new MeshBasicMaterial({
    color: '#d3b8ff', blending: AdditiveBlending, transparent: true, opacity: 0.45, side: DoubleSide, depthWrite: false,
  });
  const haloSize = 32;
  const haloPixels = new Uint8Array(haloSize * haloSize * 4);
  for (let y = 0; y < haloSize; y++) {
    for (let x = 0; x < haloSize; x++) {
      const index = (y * haloSize + x) * 4;
      const radius = Math.hypot((x + 0.5) / haloSize - 0.5, (y + 0.5) / haloSize - 0.5) * 2;
      haloPixels.set([255, 255, 255, Math.round(Math.max(0, 1 - radius) ** 2 * 255)], index);
    }
  }
  const halo = new DataTexture(haloPixels, haloSize, haloSize);
  halo.needsUpdate = true;
  const auraMaterial = new SpriteMaterial({
    color: '#be91ef', map: halo, blending: AdditiveBlending, transparent: true, opacity: 0.6, depthWrite: false,
  });
  const lightMaterial = new MeshBasicMaterial({ color: '#ffd9a1' });
  const step = new BoxGeometry(1, 1, 1);
  const stepEdges = new EdgesGeometry(step);
  const doorOutside = archPath(0.84, 1.65);
  doorOutside.holes.push(archPath(0.65, 1.54));
  const rim = new ShapeGeometry(doorOutside, 20);
  const glass = new ShapeGeometry(archPath(0.65, 1.54), 20);
  const trims = new EdgesGeometry(rim);

  function slab(parent: Group, material: MeshStandardMaterial, w: number, h: number, d: number,
    x: number, y: number, z: number) {
    const mesh = new Mesh(step, material);
    mesh.scale.set(w, h, d);
    mesh.position.set(x, y, z);
    mesh.add(new LineSegments(stepEdges, edgeMaterial));
    parent.add(mesh);
  }

  function gate(parent: Group, x: number, y: number, z: number, rotation: number, luminous = false) {
    const door = new Group();
    door.position.set(x, y, z);
    door.rotation.y = rotation;
    const frame = new Mesh(rim, metal);
    frame.material.side = DoubleSide;
    frame.add(new LineSegments(trims, edgeMaterial));
    const curtain = new Mesh(glass, luminous ? gateGlow : voidMaterial);
    curtain.position.z = -0.035;
    door.add(frame, curtain);
    if (luminous || x === 0) {
      const aura = new Sprite(auraMaterial);
      aura.position.set(0, 1.24, 0.14);
      aura.scale.setScalar(luminous ? 4.1 : 2.65);
      door.add(aura);
    }
    for (const sign of [-1, 1]) {
      slab(door, basalt, 0.18, 1.76, 0.28, sign * 0.76, 0.88, -0.06);
      const lantern = new Mesh(step, lightMaterial);
      lantern.scale.set(0.10, 0.17, 0.11);
      lantern.position.set(sign * 0.87, 1.4, 0.29);
      door.add(lantern);
    }
    parent.add(door);
  }

  function island(x: number, y: number, z: number, width: number, scale: number, yaw: number, isMain = false) {
    const terrace = new Group();
    terrace.position.set(x, y, z);
    terrace.rotation.y = yaw;
    terrace.scale.setScalar(scale);
    group.add(terrace);
    slab(terrace, basalt, width, 0.43, 3.25, 0, -0.22, 0);
    slab(terrace, floor, width * 0.97, 0.10, 3.12, 0, 0.02, 0);
    slab(terrace, basalt, width * 0.79, 0.58, 2.45, 0, -0.68, 0);
    slab(terrace, basalt, width * 0.48, 0.49, 1.55, 0, -1.11, 0);
    gate(terrace, 0, 0.06, -0.58, 0, isMain);
    if (isMain) {
      gate(terrace, -2.04, 0.06, -0.76, 0.21);
      gate(terrace, 2.04, 0.06, -0.76, -0.21);
    }
    for (let n = 0; n < 7; n++) {
      slab(terrace, floor, 1.42 - n * 0.055, 0.13, 0.30,
        (n % 2 ? 1 : -1) * 0.022, -n * 0.16, 1.69 + n * 0.32);
    }
  }

  island(0, 0.10, -1, 6.42, 1.04, -0.12, true);
  island(-5.0, 1.3, -4.7, 3.55, 0.77, 0.24);
  island(4.6, 1.25, -4.0, 3.45, 0.82, -0.29);
  island(-2.7, 2.8, -8.0, 3.70, 0.81, -0.10);
  island(2.8, 3.05, -9.1, 3.35, 0.75, 0.16);
  island(0.2, 4.65, -12.0, 3.43, 0.83, 0.04);
  island(6.7, 3.25, -11.2, 3.3, 0.66, -0.3);
  island(-7.3, 2.35, -11.2, 3.4, 0.64, 0.3);

  const motes = new BufferGeometry();
  const positions: number[] = [];
  for (let i = 0; i < 145; i++) {
    positions.push(Math.sin(i * 35.17) * 14, Math.sin(i * 18.37) * 6 + 2.2, Math.cos(i * 66.87) * 13 - 6);
  }
  motes.setAttribute('position', new Float32BufferAttribute(positions, 3));
  scene.add(new Points(motes, new PointsMaterial({ color: '#e8c1f4', size: 0.043, transparent: true, opacity: 0.59 })));
}

function start(container: HTMLDivElement) {
  const renderer = new WebGLRenderer({ alpha: true, antialias: true, powerPreference: 'low-power' });
  renderer.setClearColor(0, 0);
  renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 1.45));
  renderer.domElement.className = 'way-palace-canvas';
  container.append(renderer.domElement);
  status.value = 'webgl';

  const scene = new Scene();
  scene.fog = new FogExp2(new Color('#18142b'), 0.038);
  const camera = new PerspectiveCamera(35, 1, 0.1, 100);
  const target = new Vector3(0, 1.7, -4.4);
  scene.add(new AmbientLight('#b7a3d8', 2.0));
  const key = new DirectionalLight('#e5bfa6', 2.8);
  key.position.set(-5, 9, 8);
  scene.add(key);
  const rim = new DirectionalLight('#9580fb', 3.1);
  rim.position.set(6, 3, -8);
  scene.add(rim);
  palace(scene);
  let frame = 0;
  let previous = -100;
  let lost = false;
  const motion = window.matchMedia('(prefers-reduced-motion: reduce)');

  function draw(time: number) {
    const drift = motion.matches ? 0 : Math.sin(time / 6500) * 0.54;
    camera.position.set(6.1 + drift, 5.3, 13.2);
    camera.lookAt(target);
    renderer.render(scene, camera);
  }

  function tick(time: number) {
    if (lost || document.hidden || motion.matches) return;
    if (time - previous >= 32) {
      draw(time);
      previous = time;
    }
    frame = requestAnimationFrame(tick);
  }

  function updateMotion() {
    cancelAnimationFrame(frame);
    if (lost || document.hidden) return;
    draw(0);
    if (!motion.matches) frame = requestAnimationFrame(tick);
  }

  function resize() {
    const { clientWidth: width, clientHeight: height } = container;
    if (lost || !width || !height) return;
    camera.aspect = width / height;
    camera.fov = width / height < 1.6 ? 48 : 35;
    camera.updateProjectionMatrix();
    renderer.setSize(width, height, false);
    draw(0);
  }

  function contextLost() {
    lost = true;
    status.value = 'fallback';
    cancelAnimationFrame(frame);
  }

  // Register cleanup before drawing, so a failed texture/renderer operation still releases the context.
  let observer: ResizeObserver | undefined;
  dispose = () => {
    cancelAnimationFrame(frame);
    observer?.disconnect();
    motion.removeEventListener('change', updateMotion);
    document.removeEventListener('visibilitychange', updateMotion);
    renderer.domElement.removeEventListener('webglcontextlost', contextLost);
    const objects = new Set<{ dispose(): void }>();
    scene.traverse((child) => {
      if (child instanceof Sprite) {
        objects.add(child.material);
        if (child.material.map) objects.add(child.material.map);
        return;
      }
      if (!(child instanceof Mesh || child instanceof Points || child instanceof LineSegments)) return;
      objects.add(child.geometry as BufferGeometry);
      for (const material of Array.isArray(child.material) ? child.material : [child.material]) objects.add(material);
    });
    objects.forEach(object => object.dispose());
    renderer.dispose();
    renderer.forceContextLoss();
    renderer.domElement.remove();
  };
  observer = new ResizeObserver(resize);
  observer.observe(container);
  motion.addEventListener('change', updateMotion);
  document.addEventListener('visibilitychange', updateMotion);
  renderer.domElement.addEventListener('webglcontextlost', contextLost);
  resize();
  updateMotion();
}

onMounted(() => {
  if (!host.value) return;
  try {
    start(host.value);
  } catch {
    dispose();
    dispose = () => {};
    status.value = 'fallback';
  }
});
onBeforeUnmount(() => dispose());
</script>

<template>
  <div ref="host" class="projection" :data-renderer="status" aria-hidden="true">
    <div class="fallback-arches"><i v-for="i in 5" :key="i" :style="{ '--i': i }"></i></div>
  </div>
</template>

<style scoped>
.projection { position:absolute; inset:0; overflow:hidden; pointer-events:none; }
.projection :deep(canvas) { width:100%; height:100%; display:block; position:absolute; inset:0; }
.projection[data-renderer="fallback"] :deep(canvas),.projection[data-renderer="webgl"] .fallback-arches { display:none; }
.fallback-arches { position:absolute; inset:0; filter:drop-shadow(0 0 11px #8f68c975); }
.fallback-arches i { position:absolute; left:calc(12% + var(--i) * 13%); top:calc(25% + mod(var(--i), 2) * 13%); width:13%; height:48%; border:3px double #bda2e474; background:linear-gradient(180deg,#7d58bc31,transparent); border-radius:55% 55% 0 0; transform:skewY(-7deg); }
</style>
