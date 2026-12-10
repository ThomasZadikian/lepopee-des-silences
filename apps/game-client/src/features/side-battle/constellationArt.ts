import {
  BoxGeometry, BufferAttribute, BufferGeometry, CylinderGeometry, Group, IcosahedronGeometry,
  DoubleSide, ExtrudeGeometry, InstancedMesh, Matrix4, Mesh, MeshStandardMaterial, PointLight, Shape, TorusGeometry, type Material, type Object3D,
} from 'three';
import { reliefRig, type Joint } from './poses';
import { profileDesigns } from './figureProfiles';
import { amberPorteurReferenceEnabled, amberPorteurVolumeEnabled } from './porteurStudy';
import { createPorteurVolume } from './porteurVolume';
import { applyCelLighting } from '../../shared/graphics/celLighting';

type Vec = [number, number, number];
type Form = 'box' | 'stone' | 'column' | 'cone' | 'rod' | 'arch' | 'ring';

export function makeConstellationArt() {
  const geo: Record<Form, BufferGeometry> = {
    box: new BoxGeometry(), stone: new IcosahedronGeometry(.63, 0),
    column: new CylinderGeometry(.47, .55, 1, 8),
    cone: new CylinderGeometry(.13, .52, 1, 6),
    rod: new CylinderGeometry(.5, .5, 1, 6),
    arch: new TorusGeometry(1, .14, 5, 18, Math.PI),
    ring: new TorusGeometry(1, .024, 5, 36),
  };
  const shapes: BufferGeometry[] = [];
  const instances: InstancedMesh[] = [];
  const palette = new Map<string, Material>();
  function paint(color: string, glow = false) {
    const key = color + (glow ? '*' : '');
    if (!palette.has(key)) palette.set(key, new MeshStandardMaterial({
      color, side: DoubleSide, roughness: .84, flatShading: true,
      emissive: glow ? color : '#000000', emissiveIntensity: glow ? .45 : 0,
    }));
    return palette.get(key)!;
  }
  function part(group: Group, form: Form, color: string, pos: Vec, scale: Vec, zAngle = 0, glow = false) {
    const mesh = new Mesh(geo[form], paint(color, glow));
    mesh.position.set(...pos); mesh.scale.set(...scale); mesh.rotation.z = zAngle;
    group.add(mesh);
    return mesh;
  }
  function facets(group: Group, vertices: number[], color: string, glow = false) {
    const shape = new BufferGeometry();
    shape.setAttribute('position', new BufferAttribute(new Float32Array(vertices), 3));
    shape.computeVertexNormals();
    shapes.push(shape);
    group.add(new Mesh(shape, paint(color, glow)));
  }
  function joint(g: Group, name: Joint, x: number, y: number, parts: readonly Object3D[]) {
    const pivot = new Group();
    pivot.name = 'pose-' + name;
    pivot.position.set(x, y, 0);
    g.add(pivot);
    for (const mesh of parts) {
      mesh.position.sub(pivot.position);
      pivot.add(mesh);
    }
  }
  const prototypes: Array<ReturnType<typeof createPorteurVolume>> = [];
  function figure(id: string) {
    if (import.meta.env.DEV && amberPorteurVolumeEnabled && id === 'porteur') {
      const trial = createPorteurVolume(amberPorteurReferenceEnabled);
      prototypes.push(trial);
      return trial.root;
    }
    const g = new Group();
    const relief = profileDesigns[id]?.layers;
    if (relief) {
      for (const layer of relief) {
        const profile = new Shape();
        layer.outline.forEach(([x, y], i) => i ? profile.lineTo(x, y) : profile.moveTo(x, y));
        profile.closePath();
        const bevel = Math.min(layer.depth * .19, .051);
        const geometry = new ExtrudeGeometry(profile, {
          depth: layer.depth, bevelEnabled: true, bevelSize: bevel, bevelThickness: bevel, bevelSegments: 1,
        });
        shapes.push(geometry);
        const mesh = new Mesh(geometry, paint(layer.color, layer.glow));
        mesh.name = layer.name;
        mesh.position.z = layer.z;
        g.add(mesh);
      }
      for (const [name, { pivot: [x, y], parts }] of Object.entries(reliefRig[id] ?? {})) {
        joint(g, name as Joint, x, y, g.children.filter(mesh => parts.includes(mesh.name)));
      }
      applyCelLighting(g);
      if (id === 'veilleur-lanterne') {
        const blue = new PointLight('#55bfff', 3.4, 2.4, 2);
        blue.position.set(-1.48, .16, 1.03);
        blue.name = 'lueur locale de la lanterne';
        g.add(blue);
      }
      return g;
    }
    {
      const sentinel = id === 'mane';
      const main = sentinel ? '#d95b48' : '#a66de1';
      const light = sentinel ? '#e78155' : '#d9acf4';
      const shade = sentinel ? '#813730' : '#563680';
      for (const side of [-1, 1]) {
        const x = side * .14;
        const first = g.children.length;
        part(g, 'rod', '#34283e', [x, .34, side * .13], [.19, .65, .21], -side * .14);
        part(g, 'box', '#241e2a', [x + .09, .09, side * .13], [.35, .15, .23]);
        joint(g, side > 0 ? 'front' : 'rear', x, .63, g.children.slice(first));
      }
      part(g, 'column', shade, [-.04, .91, 0], [.65, .88, .52], -.13);
      part(g, 'box', main, [0, 1.15, 0], [.52, .68, .47], -.11);
      part(g, 'cone', main, [-.07, .81, .02], [.65, .87, .58], -.11);
      part(g, 'box', shade, [-.005, .87, .01], [.63, .087, .53], -.16);
      part(g, 'stone', shade, [.04, 1.69, -.02], [.54, .52, .51]);
      part(g, 'stone', '#f0af82', [.19, 1.64, .05], [.33, .38, .38]);
      part(g, 'box', '#331e28', [.265, 1.72, .215], [.076, .028, .013]);
      const cloth = g.children.length;
      facets(g, [-.15, 1.43, .22, -.53, .57, .32, -.74, .62, -.20, -.15, 1.43, .22, -.74, .62, -.20, -.18, 1.46, -.24], main);
      joint(g, 'cloth', -.15, 1.43, g.children.slice(cloth));
      let accessory: number;
      if (sentinel) {
        part(g, 'stone', shade, [-.12, 1.79, 0], [.47, .31, .48], -.21);
        part(g, 'stone', light, [-.06, 1.38, .21], [.57, .27, .33]);
        accessory = g.children.length;
        const shield: number[] = [.37,1.33,.36, .86,1.20,.36, .78,.65,.36, .37,.25,.36,
          -.01,.65,.36, -.10,1.20,.36];
        for (let i = 0; i < 6; i++) facets(g, [.37,.83,.50,
          ...shield.slice(i*3,i*3+3), ...shield.slice((i+1)%6*3,(i+1)%6*3+3)], i % 2 ? '#e29a50' : '#af4735');
        part(g, 'box', '#ffe389', [.37,.86,.51], [.05,.46,.014], -.19);
      } else {
        part(g, 'stone', '#f0d7f0', [0, 1.80, 0], [.58, .34, .55]);
        part(g, 'cone', '#e3bff0', [-.26, 1.57, -.11], [.36, .62, .34], -.73);
        accessory = g.children.length;
        part(g, 'box', '#542a83', [.49, 1.12, .22], [.47, .38, .098], .48);
        part(g, 'box', '#fff0d6', [.50, 1.16, .271], [.38, .27, .025], .48);
        part(g, 'box', '#ca81e4', [.50, 1.16, .289], [.027, .27, .013], .48);
      }
      joint(g, 'gesture', .18, 1.25, g.children.slice(accessory));
    }
    applyCelLighting(g);
    return g;
  }
  function hall() {
    const g = new Group();
    part(g, 'box', '#22868c', [0, -.19, 3.45], [45, .33, 29]);
    const floorColors = ['#297f91', '#348c9a', '#4d9ba4', '#61a5a9'];
    const tiles = floorColors.map((): Matrix4[] => []);
    for (let x = -15; x <= 15; x++) for (let z = -8; z <= 14; z++) {
      tiles[(x + z + 36) % 4]!.push(new Matrix4().makeScale(1.414, .032, 1.124).setPosition(x * 1.43, -.017, z * 1.14));
    }
    for (const [i, batch] of tiles.entries()) {
      const floor = new InstancedMesh(geo.box, paint(floorColors[i]!), batch.length);
      floor.name = 'dalles du Hall';
      batch.forEach((transform, index) => floor.setMatrixAt(index, transform));
      g.add(floor);
      instances.push(floor);
    }
    for (const [z, y, interval, ivory] of [[-8.8, 0, 2.25, '#9ccdc4'], [-5.9, 0, 2.82, '#f2ddb2']] as const) {
      for (let index = -8; index <= 8; index++) {
        const x = (index + (z < -7 ? .42 : 0)) * interval;
        part(g, 'column', ivory, [x, 2.32+y, z], [.43, 4.65,.43]);
        part(g, 'box', '#e5be84', [x,.16,z], [.64,.32,.63]);
        part(g, 'box', ivory, [x,4.40+y,z], [.64,.26,.54]);
        if (index < 8) part(g, 'arch', ivory, [x+interval/2,4.35+y,z], [interval/2,1.18,.86]);
        if (z > -7 && index % 3 === 1) {
          part(g, 'box', '#e9625e', [x+.42,3.54,z+.27], [.34,1.42,.022]);
          part(g, 'ring', '#ffcf79', [x+.42,3.65,z+.29], [.115,.115,.115], 0, true);
        }
      }
    }
    const cx = 2.5, cy = 4.02, cz = -5.3;
    const rose = ['#ffd071','#f69078','#69d9d3','#bc9ee2','#e66676','#ffe7a0'];
    for (let i = 0; i < 18; i++) {
      const a = i * Math.PI / 9, b = a + Math.PI / 9;
      facets(g, [cx,cy,cz, cx+Math.cos(a)*1.13,cy+Math.sin(a)*1.13,cz,
        cx+Math.cos(b)*1.13,cy+Math.sin(b)*1.13,cz], rose[i%rose.length]!, true);
      const mid = (a+b)/2;
      const at = (angle: number, radius: number) => [cx+Math.cos(angle)*radius,cy+Math.sin(angle)*radius,cz+.014];
      facets(g, [...at(a+.026,.96), ...at(b-.026,.96), ...at(mid,.47)], rose[(i+2)%rose.length]!, true);
      facets(g, [cx,cy,cz+.016, ...at(a+.025,.41), ...at(b-.025,.41)], rose[(i+4)%rose.length]!, true);
      part(g, 'box', '#ffe3aa', [cx+.63*Math.cos(mid),cy+.63*Math.sin(mid),cz+.024], [1.01,.026,.026], mid);
    }
    part(g, 'ring', '#ffdd91', [cx,cy,cz+.03], [1.14,1.14,1.14], 0, true);
    part(g, 'ring', '#ffeec5', [cx,cy,cz+.03], [.45,.45,.45], 0, true);
    part(g, 'ring', '#ffedca', [cx,cy,cz+.03], [1.30,1.30,1.30]);
    applyCelLighting(g);
    return g;
  }
  return { figure, hall, dispose() {
    for (const trial of prototypes) trial.dispose();
    for (const mesh of instances) mesh.dispose();
    for (const geometry of [...Object.values(geo), ...shapes]) geometry.dispose();
    for (const material of palette.values()) material.dispose();
  } };
}
