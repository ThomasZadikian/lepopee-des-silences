import {
  BoxGeometry, BufferAttribute, BufferGeometry, CylinderGeometry, Group, IcosahedronGeometry,
  DoubleSide, Mesh, MeshStandardMaterial, TorusGeometry, type Material,
} from 'three';
import { applyCelLighting } from '../palace-map/procedural/celLighting';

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
  function figure(id: string) {
    const g = new Group();
    // Allies are deliberately authored in profile, facing +X.
    if (id === 'veilleur-tapis') {
      part(g, 'stone', '#251439', [.22, 1.48, -.04], [1.46, 1.45, .96], -.37);
      part(g, 'stone', '#4e2275', [.76, 1.12, -.18], [1.08, 1.12, .95], -.36);
      part(g, 'stone', '#27152d', [-.47, 1.42, .07], [.84, .93, .73], .24);
      part(g, 'stone', '#fc4658', [-.65, 1.56, .46], [.14, .23, .046], 0, true);
      part(g, 'ring', '#ef5064', [-.47, 1.55, .46], [.25, .25, .25], 0, true);
      for (const [x, z] of [[-.62, .4], [.98, -.28]] as const) {
        part(g, 'rod', '#301744', [x, .62, z], [.28, 1.29, .3], x < 0 ? -.38 : .34);
        part(g, 'stone', '#211833', [x - .19, .13, z], [.64, .25, .43]);
        part(g, 'cone', '#fd6654', [x - .61, .10, z + .08], [.15, .31, .12], -1.11);
      }
      for (let i = 0; i < 4; i++) {
        const x = .02 + i * .29;
        part(g, 'cone', i % 2 ? '#f74960' : '#aa5df2', [x, 2.26 - i * .1, -.02],
          [.38, .77, .31], -.69 + i * .08);
        facets(g, [x, 1.84, .36, x + .24, 1.95, .53, x + .08, .74 + i * .14, .60],
          i % 2 ? '#df3563' : '#7b47c0');
      }
      part(g, 'cone', '#45215b', [-.94, 1.86, .02], [.22, .82, .25], .51);
    } else {
      const pilgrim = id === 'porteur';
      const sentinel = id === 'mane';
      const main = pilgrim ? '#f6ab30' : sentinel ? '#d95b48' : '#a66de1';
      const light = pilgrim ? '#ffd16a' : sentinel ? '#e78155' : '#d9acf4';
      const shade = pilgrim ? '#84522c' : sentinel ? '#813730' : '#563680';
      for (const side of [-1, 1]) {
        const x = side * .14;
        part(g, 'rod', '#34283e', [x, .34, side * .13], [.19, .65, .21], -side * .14);
        part(g, 'box', '#241e2a', [x + .09, .09, side * .13], [.35, .15, .23]);
      }
      part(g, 'column', shade, [-.04, .91, 0], [.65, .88, .52], -.13);
      part(g, 'box', main, [0, 1.15, 0], [.52, .68, .47], -.11);
      part(g, 'cone', main, [-.07, .81, .02], [.65, .87, .58], -.11);
      part(g, 'box', shade, [-.005, .87, .01], [.63, .087, .53], -.16);
      part(g, 'stone', shade, [.04, 1.69, -.02], [.54, .52, .51]);
      part(g, 'stone', '#f0af82', [.19, 1.64, .05], [.33, .38, .38]);
      part(g, 'box', '#331e28', [.265, 1.72, .215], [.076, .028, .013]);
      facets(g, [-.15, 1.43, .22, -.53, .57, .32, -.74, .62, -.20, -.15, 1.43, .22, -.74, .62, -.20, -.18, 1.46, -.24], main);
      if (pilgrim) {
        part(g, 'stone', main, [0, 1.76, 0], [.70, .56, .58], -.26);
        part(g, 'stone', '#342031', [.21, 1.64, .10], [.41, .32, .35]);
        part(g, 'cone', light, [-.30, 1.39, .03], [.83, .25, .58], -.87);
        part(g, 'rod', '#412d33', [.47, .80, .24], [.065, .74, .067], -.27);
        part(g, 'box', '#4d3025', [.59, .54, .26], [.29, .43, .28]);
        part(g, 'box', '#ffdf71', [.59, .55, .408], [.19, .29, .025], 0, true);
        part(g, 'box', '#b27230', [.59, .60, .426], [.21, .044, .014], -.75);
      } else if (sentinel) {
        part(g, 'stone', shade, [-.12, 1.79, 0], [.47, .31, .48], -.21);
        part(g, 'stone', light, [-.06, 1.38, .21], [.57, .27, .33]);
        const shield: number[] = [.37,1.33,.36, .86,1.20,.36, .78,.65,.36, .37,.25,.36,
          -.01,.65,.36, -.10,1.20,.36];
        for (let i = 0; i < 6; i++) facets(g, [.37,.83,.50,
          ...shield.slice(i*3,i*3+3), ...shield.slice((i+1)%6*3,(i+1)%6*3+3)], i % 2 ? '#e29a50' : '#af4735');
        part(g, 'box', '#ffe389', [.37,.86,.51], [.05,.46,.014], -.19);
      } else {
        part(g, 'stone', '#f0d7f0', [0, 1.80, 0], [.58, .34, .55]);
        part(g, 'cone', '#e3bff0', [-.26, 1.57, -.11], [.36, .62, .34], -.73);
        part(g, 'box', '#542a83', [.49, 1.12, .22], [.47, .38, .098], .48);
        part(g, 'box', '#fff0d6', [.50, 1.16, .271], [.38, .27, .025], .48);
        part(g, 'box', '#ca81e4', [.50, 1.16, .289], [.027, .27, .013], .48);
      }
    }
    applyCelLighting(g);
    return g;
  }
  function hall() {
    const g = new Group();
    part(g, 'box', '#22868c', [0, -.19, -2.35], [26, .33, 13]);
    for (let x = -11; x <= 11; x++) for (let z = -5; z <= 3; z++) {
      const c = ['#297f91', '#348c9a', '#4d9ba4', '#61a5a9'][(x + z + 36) % 4]!;
      part(g, 'box', c, [x * 1.07, -.017, z * .86], [1.054, .032, .844]);
    }
    for (let i = 0; i < 12; i++) {
      const colors = ['#f69d7f', '#f7d38a', '#70d4bf', '#c4a4dc'];
      part(g, 'box', colors[i % 4]!, [3.8 - i * .59, .005, 1.4 - i * .34], [.91, .008, .29], 0, true)
        .rotation.y = .29;
    }
    for (const [z, y, interval, ivory] of [[-8.8, 0, 2.25, '#9ccdc4'], [-5.9, 0, 2.82, '#f2ddb2']] as const) {
      for (let index = -4; index <= 4; index++) {
        const x = (index + (z < -7 ? .42 : 0)) * interval;
        part(g, 'column', ivory, [x, 2.32+y, z], [.43, 4.65,.43]);
        part(g, 'box', '#e5be84', [x,.16,z], [.64,.32,.63]);
        part(g, 'box', ivory, [x,4.40+y,z], [.64,.26,.54]);
        if (index < 4) part(g, 'arch', ivory, [x+interval/2,4.35+y,z], [interval/2,1.18,.86]);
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
    for (const geometry of [...Object.values(geo), ...shapes]) geometry.dispose();
    for (const material of palette.values()) material.dispose();
  } };
}
