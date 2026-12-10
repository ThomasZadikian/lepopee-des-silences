import {
  BoxGeometry, BufferAttribute, BufferGeometry, CylinderGeometry, DoubleSide,
  Group, Mesh, MeshStandardMaterial, SphereGeometry, Vector3,
} from 'three';
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js';
import { applyCelLighting } from '../../shared/graphics/celLighting';

type V = readonly [number, number, number];
type Ring = readonly [number, number, number, number, number];
type Style = keyof typeof colors;
const colors = {
  cloth: '#616747', clothShade: '#393f36', lining: '#a18c61', seam: '#b09760',
  gold: '#c79453', goldLight: '#e4bb75', goldShade: '#7b5737', shadow: '#312824',
  shirt: '#c6a37a', shirtShade: '#967653', scarf: '#555b47',
  leather: '#68503f', leatherLight: '#a07350', sole: '#302a28', pants: '#493d37',
  skin: '#d99f79', skinShade: '#b5755e', hair: '#382923', ink: '#37271f',
  eye: '#eae2ca', brass: '#a67843', flame: '#ffd375', core: '#fff3bb',
} as const;

/** A real 360° rig in stage units. Panels use one set of procedural shapes, no model files. */
export function createPorteurVolume() {
  const sources = new Set<BufferGeometry>();
  const palette = new Map<Style, MeshStandardMaterial>();
  function material(style: Style) {
    if (!palette.has(style)) {
      const emissive = style === 'flame' || style === 'core';
      palette.set(style, new MeshStandardMaterial({
        color: colors[style], roughness: .88, flatShading: false, side: DoubleSide,
        emissive: emissive ? colors[style] : '#000000', emissiveIntensity: emissive ? .76 : 0,
        metalness: style === 'brass' ? .19 : 0,
      }));
    }
    return palette.get(style)!;
  }
  function mesh(parent: Group, geometry: BufferGeometry, style: Style) {
    sources.add(geometry);
    const item = new Mesh(geometry, material(style));
    parent.add(item);
    return item;
  }
  const position = (x: V) => new Vector3(...x);

  // Closed ellipse rings; indexed so the face and the fabric get continuous geometric normals.
  function loft(parent: Group, rings: readonly Ring[], style: Style, sides = 9) {
    const points = rings.flatMap(([x,y,z,rx,rz]) => Array.from({length:sides}, (_, i) => {
      const a = i / sides * 2 * Math.PI;
      return [x + rx * Math.sin(a), y, z + rz * Math.cos(a)];
    }));
    const triangles: number[] = [];
    for (let r = 0; r < rings.length - 1; r++) {
      for (let i = 0; i < sides; i++) {
        const a = r*sides+i, b = r*sides+(i+1)%sides, c = a+sides, d = b+sides;
        triangles.push(a,b,c, c,b,d);
      }
    }
    for (let i = 1; i < sides - 1; i++) {
      const end = (rings.length - 1)*sides;
      triangles.push(0,i+1,i, end,end+i,end+i+1);
    }
    const geo = new BufferGeometry();
    geo.setIndex(triangles);
    geo.setAttribute('position', new BufferAttribute(new Float32Array(points.flat()), 3));
    geo.computeVertexNormals();
    return mesh(parent, geo, style);
  }
  function surface(parent: Group, rows: readonly (readonly V[])[], style: Style, closed = false) {
    const columns = rows[0]!.length;
    const faces: number[] = [];
    for (let j = 0; j < rows.length - 1; j++) for (let i = 0; i < columns - (closed ? 0 : 1); i++) {
      const a = j*columns+i, b = j*columns+(i+1)%columns;
      faces.push(a,b,a+columns, a+columns,b,b+columns);
    }
    const geo = new BufferGeometry();
    geo.setIndex(faces);
    geo.setAttribute('position', new BufferAttribute(new Float32Array(rows.flat(2)), 3));
    geo.computeVertexNormals();
    return mesh(parent, geo, style);
  }
  function ellipsoid(parent: Group, at: V, radii: V, style: Style, sides = 10) {
    const child = mesh(parent, new SphereGeometry(1, sides, 7), style);
    child.position.set(...at);
    child.scale.set(...radii);
    return child;
  }
  function solid(parent: Group, at: V, sizes: V, style: Style) {
    const child = mesh(parent, new BoxGeometry(...sizes), style);
    child.position.set(...at);
    return child;
  }
  function rod(parent: Group, from: V, to: V, base: number, tip: number, style: Style, sides = 7) {
    const start = position(from), end = position(to), direction = end.clone().sub(start);
    const child = mesh(parent, new CylinderGeometry(tip,base,direction.length(),sides), style);
    child.position.copy(start.add(end).multiplyScalar(.5));
    child.quaternion.setFromUnitVectors(new Vector3(0,1,0), direction.normalize());
    return child;
  }
  function line(parent: Group, points: readonly V[], radius: number, style: Style) {
    points.slice(1).forEach((point,i) => rod(parent, points[i]!, point, radius, radius, style, 5));
  }

  const root = new Group();
  root.name = 'Porteur · Ambre sculpté';
  const character = new Group();
  character.rotation.y = .68; // face readable in side battle, almost frontal in the portrait camera
  root.add(character);
  const pivot = (name: string, origin: V, draw: (part: Group) => void) => {
    const joint = new Group(), local = new Group();
    joint.name = 'pose-' + name;
    joint.position.set(...origin);
    local.position.set(-origin[0], -origin[1], -origin[2]);
    draw(local);
    joint.add(local);
    character.add(joint);
  };

  function leg(parent: Group, front: boolean) {
    const x = front ? -.159 : .145, kick = front ? .25 : -.165;
    rod(parent,[x,.97,.006],[x,.60,kick*.32],.103,.083,'pants',8);
    rod(parent,[x,.63,kick*.32],[x,.25,kick],.084,.055,'leather',8);
    loft(parent,[
      [x,.155,kick,.076,.083],[x,.234,kick,.072,.077],
      [x,.375,kick*.8,.081,.084],[x,.419,kick*.7,.091,.092],
    ],'leather',8);
    loft(parent,[[x,.378,kick*.82,.083,.086],[x,.417,kick*.7,.093,.094],[x,.451,kick*.65,.089,.092]],'leatherLight',8);
    loft(parent,[
      [x,.026,kick+.087,.087,.17],[x,.071,kick+.086,.09,.171],
      [x,.119,kick+.078,.087,.155],[x,.175,kick+.025,.072,.107],
    ],'leather',9);
    loft(parent,[[x,.006,kick+.087,.089,.17],[x,.045,kick+.087,.092,.175]],'sole',9);
    const buckle = solid(parent,[x,.324,kick+.073],[.057,.029,.017],'brass');
    buckle.rotation.z = front ? .14 : -.14;
  }
  pivot('rear',[.133,.93,0], p => leg(p,false));
  pivot('front',[-.118,.93,0], p => leg(p,true));

  // Linen tunic, leather harness and layered mantle; the silhouette narrows at the belt.
  loft(character,[
    [0,.62,.033,.272,.167],[.01,.74,.023,.255,.159],[.019,.94,.006,.18,.126],
    [.006,1.08,-.003,.165,.132],[.002,1.33,-.02,.235,.143],
    [0,1.47,-.025,.254,.125],[0,1.58,-.031,.126,.082],
  ],'shirt',12);
  surface(character,[
    [[-.16,1.50,.058],[-.09,1.45,.113],[.02,1.32,.133],[.16,1.41,.091]],
    [[-.15,1.099,.080],[-.044,1.019,.122],[.08,1.028,.121],[.167,1.115,.067]],
    [[-.236,.67,.092],[-.108,.63,.184],[.015,.68,.193],[.23,.682,.107]],
  ],'shirtShade');
  surface(character,[
    [[-.10,1.459,.114],[-.065,1.447,.127]],
    [[.020,1.329,.154],[.057,1.340,.153]],
    [[-.012,1.108,.148],[.019,1.111,.151]],
    [[-.084,.850,.154],[-.060,.84,.157]],
    [[-.142,.660,.166],[-.107,.653,.174]],
  ],'goldLight');
  const coatBelt: readonly Ring[] = [
    [0,.995,-.002,.203,.146],[0,1.081,-.002,.183,.143],
  ];
  loft(character,coatBelt,'leather',12);
  const buckle = solid(character,[.03,1.041,.146],[.105,.065,.028],'brass');
  buckle.rotation.z = -.07;
  solid(character,[.03,1.041,.164],[.068,.034,.012],'shadow');
  solid(character,[.035,1.042,.174],[.062,.009,.009],'goldLight');
  const harness: readonly V[] = [[-.188,1.514,.088],[-.138,1.413,.152],[-.075,1.312,.158],[.01,1.196,.137],[.163,1.016,.107]];
  line(character,harness,.022,'leather');
  line(character,harness.map(([x,y,z]) => [x+.018,y+.004,z+.008]),.005,'seam');
  const pouch = ellipsoid(character,[.242,.922,.057],[.084,.102,.056],'leather');
  pouch.rotation.z = .19;
  ellipsoid(character,[.246,.973,.068],[.078,.038,.061],'leatherLight');

  pivot('cloth',[0,1.49,-.03], parent => {
    const collar: Ring[] = [[0,1.387,-.017,.259,.175],[0,1.5,-.016,.268,.17],[0,1.59,-.017,.132,.102]];
    loft(parent,collar,'scarf',12);
    const r = (y:number, width:number, depth:number, bias:number) =>
      Array.from({length:13},(_,i) => {
        const a = -Math.PI * .1 + i * Math.PI * 1.2 / 12;
        return [width*Math.cos(a)-bias*Math.sin(a),y+Math.sin(i*1.7)*bias*.11,
          -.062 - depth*Math.sin(a)*(1+.13*Math.cos(i*2.7)) - bias*.4] as const;
      });
    const shoulder=r(1.505,.248,.16,0), upper=r(1.285,.304,.265,.022);
    const drape=r(.91,.34,.36,.15), hem=r(.53,.386,.455,.28);
    surface(parent,[shoulder,upper,drape,hem],'cloth');
    surface(parent,[hem,hem.map(([x,y,z]) => [x*.986,y+.035,z*.99])],'seam');
    const strip = (index:number, style:Style) => surface(parent,[upper,drape,hem].map(row => {
      const [x,y,z]=row[index]!;
      const [nx,ny,nz]=row[index+1]!;
      return [[x,y,z-.007],[x+(nx-x)*.39,y+(ny-y)*.39,z+(nz-z)*.39-.007]];
    }),style);
    strip(2,'clothShade'); strip(5,'clothShade'); strip(8,'clothShade');
  });
  const pin = ellipsoid(character,[.168,1.48,.142],[.048,.053,.019],'brass');
  pin.rotation.z = -.24;
  ellipsoid(character,[.168,1.48,.162],[.015,.026,.008],'goldLight');

  rod(character,[.231,1.468,-.025],[.312,1.18,-.034],.091,.066,'scarf');
  rod(character,[.312,1.18,-.034],[.284,1.00,.023],.064,.044,'shirtShade');
  ellipsoid(character,[.286,1.004,.023],[.058,.079,.049],'leather');

  pivot('gesture',[-.195,1.45,-.023], parent => {
    const shoulder: V = [-.220,1.46,-.018], elbow: V = [-.39,1.25,.100], wrist: V = [-.48,1.285,.344];
    rod(parent,shoulder,elbow,.103,.071,'goldShade',9);
    ellipsoid(parent,shoulder,[.110,.095,.095],'gold');
    rod(parent,elbow,wrist,.073,.047,'shirt',8);
    rod(parent,[-.448,1.27,.262],wrist,.062,.060,'leather',8);
    ellipsoid(parent,[-.474,1.266,.385],[.058,.041,.061],'leatherLight');
    for (const x of [-.511,-.489,-.467,-.445]) ellipsoid(parent,[x,1.255,.414],[.011,.020,.025],'skin',6);
    const x=-.471, z=.416, top=1.082, under=.841;
    const points: V[] = [[x-.056,top,z],[x-.075,1.164,z],[x-.04,1.23,z],[x+.035,1.24,z],[x+.065,1.167,z],[x+.05,top,z]];
    line(parent,points,.011,'brass');
    loft(parent,[[x,under-.02,z,.087,.078],[x,under+.005,z,.091,.08],[x,under+.034,z,.075,.069]],'brass',6);
    loft(parent,[[x,under+.034,z,.068,.064],[x,top-.026,z,.065,.062]],'flame',6);
    loft(parent,[[x,top-.034,z,.076,.069],[x,top-.012,z,.091,.078],[x,top+.033,z,.033,.034]],'brass',6);
    for(let i=0;i<6;i++) {
      const a=2*Math.PI*i/6;
      rod(parent,[x+.076*Math.sin(a),under+.018,z+.070*Math.cos(a)],
        [x+.077*Math.sin(a),top-.027,z+.073*Math.cos(a)],.007,.008,'goldShade',5);
    }
    ellipsoid(parent,[x,under+.136,z+.046],[.025,.064,.019],'core',8);
  });

  // More than an extruded outline: the face, snout and hood opening survive a change of viewing angle.
  loft(character,[[0,1.568,.005,.087,.075],[0,1.739,.025,.089,.080]],'skinShade',10);
  loft(character,[
    [0,1.666,.072,.045,.086],[0,1.706,.084,.085,.104],
    [0,1.771,.090,.112,.129],[0,1.843,.073,.128,.145],
    [0,1.930,.055,.132,.148],[0,1.999,.031,.102,.124],[0,2.035,.001,.052,.082],
  ],'skin',14);
  surface(character,[
    [[-.034,1.878,.209],[0,1.888,.217],[.035,1.874,.211]],
    [[-.029,1.806,.211],[0,1.813,.269],[.030,1.806,.211]],
    [[-.031,1.787,.216],[0,1.786,.242],[.028,1.788,.216]],
  ],'skin');
  for(const sign of [-1,1]) {
    const x = sign*.065;
    ellipsoid(character,[x,1.870,.199],[.040,.025,.014],'skinShade');
    const eye = ellipsoid(character,[x,1.863,.211],[.027,.011,.014],'eye',8);
    eye.rotation.z = sign*.07;
    ellipsoid(character,[x+.003,1.863,.223],[.010,.011,.008],'ink',8);
    ellipsoid(character,[x+.005,1.866,.229],[.003,.003,.003],'core',6);
    line(character,[[x-.029,1.888,.201],[x,1.896,.213],[x+.026,1.89,.199]],.006,'hair');
  }
  line(character,[[-.033,1.750,.200],[-.008,1.753,.220],[.016,1.753,.221],[.037,1.750,.199]],.0048,'ink');
  ellipsoid(character,[.002,1.740,.209],[.025,.007,.008],'skinShade');

  // Open hood: each ring has a real front/back coordinate, leaving the face exposed.
  const opening: readonly V[] = [
    [0,2.076,.234],[.069,2.047,.236],[.117,2.011,.219],[.155,1.938,.182],
    [.148,1.849,.169],[.134,1.752,.187],[.093,1.658,.184],[0,1.627,.155],
    [-.092,1.665,.186],[-.145,1.749,.197],[-.155,1.846,.176],[-.153,1.944,.191],
    [-.115,2.014,.226],[-.069,2.052,.239],
  ];
  const rim: V[] = opening.map(([x,y,z],i) =>
    [x*1.39, y+(y-1.855)*.44 + (i===0 ? .032 : 0), z+.014] as const);
  const shoulderHood: V[] = rim.map(([x,y,z]) => [x*1.03,y*.985+.008,z-.176]);
  const hoodBack: V[] = shoulderHood.map(([x,y,z]) => [x*.60,(y-1.86)*.81+1.86,z-.15]);
  const hoodTail: V[] = hoodBack.map(([x,y,z]) => [x*.12,(y-1.86)*.2+1.86,z-.042]);
  surface(character,[opening,rim,shoulderHood,hoodBack,hoodTail],'gold',true);
  surface(character,[opening,opening.map(([x,y,z]) => [x*1.09,(y-1.855)*1.12+1.855,z+.007])],'goldLight',true);
  surface(character,[opening,opening.map(([x,y,z]) => [x*.915,(y-1.855)*.94+1.855,z-.041])],'shadow',true);
  surface(character,[
    [[-.144,1.939,.220],[-.098,2.017,.234],[-.063,2.005,.247],[-.014,2.036,.227],[.034,2.049,.212],[.106,2.005,.225]],
    [[-.133,1.892,.203],[-.094,1.939,.235],[-.045,1.923,.240],[-.016,1.978,.245],[.034,1.981,.236],[.101,1.964,.212]],
  ],'hair');

  // Batch by paint inside each independent pivot; nothing is merged across animated joints.
  const groups: Group[] = [];
  root.traverse(node => { if (node instanceof Group) groups.push(node); });
  for (const group of groups) {
    const batches = new Map<MeshStandardMaterial, Mesh[]>();
    for (const child of group.children) {
      if (!(child instanceof Mesh) || !(child.material instanceof MeshStandardMaterial)) continue;
      const batch = batches.get(child.material) ?? [];
      batch.push(child);
      batches.set(child.material, batch);
    }
    for (const [paint, batch] of batches) {
      if (batch.length < 2) continue;
      const packed = batch.map(child => {
        child.updateMatrix();
        const copy = child.geometry.index ? child.geometry.toNonIndexed() : child.geometry.clone();
        copy.deleteAttribute('uv');
        copy.applyMatrix4(child.matrix);
        return copy;
      });
      const merged = mergeGeometries(packed);
      packed.forEach(geo => geo.dispose());
      if (!merged) continue;
      sources.add(merged);
      for (const child of batch) {
        sources.delete(child.geometry);
        child.geometry.dispose();
      }
      group.remove(...batch);
      group.add(new Mesh(merged, paint));
    }
  }

  applyCelLighting(root);
  return { root, dispose() {
    for(const geometry of sources) geometry.dispose();
    for(const paint of palette.values()) paint.dispose();
  }};
}
