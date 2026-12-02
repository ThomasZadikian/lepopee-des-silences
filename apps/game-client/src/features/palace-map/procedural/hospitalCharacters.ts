import {
  BoxGeometry,
  CylinderGeometry,
  Group,
  Mesh,
  MeshStandardMaterial,
  SphereGeometry,
  TorusGeometry,
  type BufferGeometry,
} from 'three';

export const HOSPITAL_FIGURE_IDS = [
  'porteur', 'elise', 'thomas', 'mane', 'mina', 'john',
  'infirmiere-deni', 'souvenir-alite', 'regisseur-blanc', 'veilleur-tapis',
] as const;

export type HospitalFigureId = typeof HOSPITAL_FIGURE_IDS[number];
const knownFigures = new Set<string>(HOSPITAL_FIGURE_IDS);

export function isHospitalFigureId(value: string): value is HospitalFigureId {
  return knownFigures.has(value);
}

type Vec3 = readonly [number, number, number];
type Form = 'box' | 'oval' | 'drape' | 'round' | 'ring';

interface CharacterKit {
  build(figureId: string, variant?: number): Group | null;
  dispose(): void;
}

/**
 * Untextured, low-poly figures for the fixed isometric sprite camera.
 * Y is up, +Z is the face, and the sole/wheels touch Y=0.
 * A kit owns the primitives/materials; each returned Group owns only its transforms.
 */
export function makeHospitalCharacters(): CharacterKit {
  const forms: Record<Form, BufferGeometry> = {
    box: new BoxGeometry(1, 1, 1),
    oval: new SphereGeometry(0.5, 9, 7),
    drape: new CylinderGeometry(0.34, 0.5, 1, 8),
    round: new CylinderGeometry(0.5, 0.5, 1, 12),
    ring: new TorusGeometry(0.37, 0.085, 5, 12),
  };
  const materials = new Map<string, MeshStandardMaterial>();
  let disposed = false;

  function material(color: string, emit = 0): MeshStandardMaterial {
    const key = `${color}:${emit}`;
    const existing = materials.get(key);
    if (existing) return existing;
    const value = new MeshStandardMaterial({
      color, roughness: 0.92, metalness: 0,
      emissive: emit ? color : 0x000000, emissiveIntensity: emit,
    });
    materials.set(key, value);
    return value;
  }

  function build(figureId: string, variant = 0): Group | null {
    if (disposed || !isHospitalFigureId(figureId)) return null;
    const figure = new Group();
    figure.name = figureId;
    // The existing artist-side variant is a bounded pose variation, not a random palette.
    const pose = Number.isFinite(variant) ? Math.abs(Math.trunc(variant)) % 3 : 0;
    const sway = Number.isFinite(variant) ? (pose - 1) * 0.11 : 0;
    const step = pose === 1 ? .13 : pose === 2 ? -.13 : 0;

    function part(
      name: string, form: Form, color: string, at: Vec3, size: Vec3,
      rotation: Vec3 = [0, 0, 0], emit = 0,
    ) {
      const mesh = new Mesh(forms[form], material(color, emit));
      mesh.name = name;
      mesh.position.set(...at);
      mesh.scale.set(...size);
      mesh.rotation.set(...rotation);
      mesh.castShadow = true;
      mesh.receiveShadow = true;
      figure.add(mesh);
      return mesh;
    }

    function boots(stance: number, color: string, stride = 0, scale = 1) {
      for (const side of [-1, 1]) {
        const lift = Math.max(0, side * step) * .27;
        part('boot', 'box', color, [side * stance, 0.10 * scale + lift, 0.05 + side * (step || stride)],
          [.20 * scale, .20 * scale, .34 * scale]);
      }
    }

    function face(x: number, y: number, z: number, scale: number, skin: string, hair: string, turn = 0) {
      part('hair', 'oval', hair, [x, y + .02, z - .04], [.40 * scale, .44 * scale, .34 * scale]);
      part('face', 'oval', skin, [x + turn, y - .028, z + .08], [.26 * scale, .33 * scale, .21 * scale]);
    }

    const soot = '#272123';
    const brass = '#9b7651';
    const white = '#d1d1cb';
    const ivory = '#e4dfd1';

    switch (figureId) {
      case 'porteur': {
        boots(.16, '#302320', .044);
        part('walking-coat', 'drape', '#605042', [0, .88, 0], [.65, 1.24, .38], [0, 0, -.07]);
        part('mantle', 'oval', '#776358', [-.025, 1.32, -.035], [.71, .31, .49]);
        part('hood', 'oval', '#514740', [-.03, 1.62, -.01], [.48, .47, .45]);
        part('hood-shadow', 'oval', '#242128', [-.03, 1.59, .15], [.32, .31, .12]);
        part('face', 'oval', '#ab8068', [-.02, 1.56, .215], [.20, .22, .09]);
        part('cross-body-strap', 'box', '#ac8668', [-.025, 1.07, .225], [.064, .72, .035], [.03, 0, -.58]);
        part('sleeve', 'drape', '#4b3b33', [.34, 1.05, .025], [.18, .56, .22], [step * 1.8, 0, .30]);
        part('sleeve', 'drape', '#4b3b33', [-.33, 1.02, .08], [.18, .53, .22], [-step * 1.8, 0, -.24]);
        part('besace', 'oval', '#5a3d2c', [-.33, .77, .24], [.39, .34, .27]);
        part('besace-flap', 'oval', '#967450', [-.33, .84, .34], [.32, .12, .12]);
        part('lantern-cage', 'box', '#3a3028', [.42, .75, .21], [.19, .23, .18]);
        part('lantern-light', 'oval', '#eab664', [.42, .76, .27], [.15, .16, .15], [0, 0, 0], .72);
        part('lantern-loop', 'ring', brass, [.42, .91, .21], [.16, .16, .11]);
        break;
      }
      case 'elise': {
        boots(.09, '#403b4f', 0, .8);
        part('straight-robe', 'drape', '#625a71', [0, .67, 0], [.49, 1.34, .29]);
        part('robe-overlay', 'round', '#726b82', [0, .73, .01], [.35, 1.15, .32]);
        part('long-veil', 'oval', '#504757', [0, 1.31, -.12], [.41, .94, .33]);
        for (const side of [-1, 1]) {
          part('hanging-sleeve', 'round', '#514c64', [side * .19, 1.04, .025], [.11, .59, .15]);
        }
        face(-.02, 1.57, 0, .93, '#c1a8a2', '#4a404c', -.035);
        part('closed-mouth', 'box', '#825d65', [-.055, 1.49, .172], [.061, .016, .014]);
        part('plain-collar', 'drape', '#b0a5b1', [-.015, 1.35, .005], [.21, .075, .19]);
        break;
      }
      case 'thomas': {
        boots(.28, '#433c32', .015);
        for (const side of [-1, 1]) {
          part('stone-leg', 'box', '#7b6e59', [side * .235, .40, 0], [.25, .66, .32]);
          part('square-shoulder', 'box', '#ad9873', [side * .37, 1.35, .01], [.29, .30, .40], [0, 0, side * .06]);
          part('marked-arm', 'box', '#8f7955', [side * .41, 1.04, .05], [.18, .48, .25]);
          part('architect-line', 'box', '#c4aa7a', [side * .41, .99, .183], [.026, .28, .018], [0, 0, side * .18]);
        }
        part('stone-tunic', 'box', '#918067', [0, .985, 0], [.57, .81, .39]);
        part('stone-lapel', 'box', '#b2a183', [0, 1.18, .209], [.34, .44, .044]);
        face(0, 1.61, .005, 1, '#baa28b', '#574b3e');
        part('logbook', 'box', '#513d34', [-.21, 1.01, .275], [.23, .28, .09], [0, 0, -.19]);
        part('book-pages', 'box', '#c5b49b', [-.176, 1.01, .319], [.15, .233, .022], [0, 0, -.19]);
        break;
      }
      case 'mane': {
        boots(.15, '#47252a', .08);
        part('forward-leg', 'drape', '#703c3d', [.16, .51, .12], [.21, .73, .22], [.26, 0, .12]);
        part('back-leg', 'drape', '#653238', [-.15, .49, -.09], [.19, .69, .21], [-.24, 0, -.10]);
        part('rose-jacket', 'drape', '#974c4f', [.045, .99, .057], [.49, .70, .31], [.12, 0, -.18]);
        part('rose-lapel', 'box', '#c77570', [.13, 1.15, .221], [.12, .34, .039], [.14, 0, -.52]);
        part('trailing-scarf', 'box', '#ab535a', [-.23, 1.23, -.13], [.49, .15, .075], [-.34, -.42, -.39 + sway]);
        part('trailing-hair', 'oval', '#5b3033', [-.09, 1.47, -.11], [.49, .27, .29], [0, 0, -.29]);
        face(.12, 1.53, .055, .92, '#c1967c', '#512d30');
        for (const side of [-1, 1]) {
          part('jacket-sleeve', 'drape', '#904847', [side * .28 + .04, 1.08, .11], [.15, .45, .16], [.3, 0, side * .58]);
          part('open-palm', 'oval', '#c89479', [side * .40 + .04, .89, .21], [.105, .13, .087], [0, 0, side * .47]);
        }
        break;
      }
      case 'mina': {
        boots(.094, '#5e4d59', 0, .68);
        part('washed-out-dress', 'drape', '#c7b9cc', [0, .43, .03], [.56, .74, .36]);
        part('pale-collar', 'oval', '#dfcdbe', [0, .68, .082], [.28, .16, .24]);
        face(.018, .89, .04, 1.04, '#d4ae94', '#776455', .04);
        part('hair-ribbon', 'oval', '#bfa5ac', [-.14, 1.004, .013], [.17, .106, .14]);
        part('plush', 'oval', '#b58e66', [.30, .25, .14], [.20, .27, .14], [0, 0, .40]);
        part('plush-head', 'oval', '#bd986f', [.34, .402, .17], [.185, .155, .14]);
        part('plush-ear', 'oval', '#977252', [.286, .473, .188], [.06, .08, .05]);
        part('plush-ear', 'oval', '#977252', [.394, .46, .187], [.06, .08, .05]);
        part('holding-arm', 'drape', '#d2c5d3', [.203, .538, .09], [.114, .40, .12], [0, 0, .39]);
        break;
      }
      case 'john': {
        boots(.17, soot, .14);
        part('low-step', 'drape', '#443d42', [.17, .43, .127], [.20, .59, .21], [.32, 0, .21]);
        part('bent-leg', 'drape', '#3f3539', [-.15, .44, -.10], [.20, .62, .21], [-.32, 0, -.17]);
        part('leather-doublet', 'drape', '#5c4b43', [.017, .92, .112], [.52, .66, .40], [.36, -.27, -.12]);
        part('worn-cape', 'oval', '#3f3a47', [-.075, .97, -.025], [.53, .59, .18], [.18, -.4, .17 + sway]);
        face(.13, 1.34, .170, .88, '#ae846d', '#332b2b', .05);
        part('banded-arm', 'drape', '#655548', [.24, .91, .256], [.16, .38, .18], [.6, 0, -.35]);
        part('ruin-relic', 'ring', '#a88f65', [.14, .87, .33], [.213, .213, .22], [0, .19, -.19]);
        part('ruin-relic-core', 'oval', '#98a69d', [.14, .87, .34], [.092, .103, .066]);
        break;
      }
      case 'veilleur-tapis': {
        const wool = '#292330', lining = '#14121b', edge = '#69303d', carpet = '#772c36';
        part('sewn-carpet', 'box', carpet, [0, .016, .01], [.79, .032, 1.0], [0, sway * .18, 0]);
        for (const x of [-.365, .365]) part('selvedge', 'box', '#a16b4d', [x, .039, .01], [.032, .017, .95]);
        for (const side of [-1, 1]) {
          const x = side * .175;
          part('shoes-stitched-to-carpet', 'box', lining, [x, .106, -.31], [.18, .148, .27]);
          part('trousers', 'drape', lining, [x, .405, -.30 + step * side], [.167, .65, .18]);
          part('coat-tail', 'box', edge, [x + .026, .46, -.422], [.157, .51, .082], [-.13, 0, side * .12]);
          part('bent-sleeve', 'drape', wool, [x * 1.4, .434, .335], [.145, .61, .15], [-.21, 0, side * .19]);
          part('white-glove', 'oval', ivory, [x * 1.66, .138, .436 + side * step], [.153, .103, .202]);
        }
        part('horizontal-livery', 'oval', wool, [0, .755, -.01], [.61, .36, .86], [.045, sway * .4, 0]);
        part('folded-waistcoat', 'box', '#3b3544', [0, .718, -.26], [.48, .17, .24]);
        for (const z of [-.223, -.08, .069, .209]) {
          part('brass-coat-button', 'round', brass, [.025, .932, z], [.053, .023, .054]);
        }
        part('stiff-collar', 'box', ivory, [.007, .673, .347], [.29, .080, .115], [-.29, 0, 0]);
        part('faceless-head', 'oval', lining, [0, .551, .478], [.282, .29, .245], [.23, 0, 0]);
        break;
      }
      case 'infirmiere-deni': {
        boots(.11, '#53505a', 0, .78);
        part('starched-uniform', 'drape', white, [-.14, .80, -.13], [.42, 1.32, .37]);
        part('face', 'oval', '#a69591', [-.14, 1.48, -.028], [.255, .33, .23]);
        part('eyeless-cap', 'oval', '#ebe8de', [-.14, 1.618, -.06], [.455, .305, .39]);
        part('low-visor', 'box', '#dfdcd7', [-.14, 1.55, .058], [.33, .085, .127]);
        part('sleeve', 'drape', '#c3c0bd', [.055, 1.087, .055], [.14, .43, .16], [.57, 0, .32]);
        part('trolley', 'box', '#8b9094', [.23, .46, .34], [.54, .08, .47]);
        part('trolley-tray', 'box', '#b4b8b6', [.23, .66, .34], [.54, .066, .47]);
        for (const x of [.03, .44]) {
          part('trolley-strut', 'round', '#858b90', [x, .37, .49], [.038, .56, .038]);
          part('trolley-wheel', 'round', '#4e4b54', [x, .103, .49], [.206, .071, .206], [0, 0, Math.PI / 2]);
        }
        for (let i = 0; i < 3; i++) {
          part('labelled-vial', 'round', i % 2 ? '#829d8b' : '#a9a77d', [.10 + i * .12, .765, .34], [.07, .14, .07]);
          part('vial-label', 'box', ivory, [.10 + i * .12, .746, .374], [.063, .040, .012]);
        }
        break;
      }
      case 'souvenir-alite': {
        for (const x of [-.30, .30]) {
          for (const z of [-.51, .54]) {
            part('bed-wheel', 'round', '#484853', [x, .11, z], [.22, .07, .22], [0, 0, Math.PI / 2]);
            part('bed-leg', 'round', '#8c8f92', [x, .28, z], [.05, .32, .05]);
          }
        }
        part('hospital-bed', 'box', '#a3a8a6', [0, .42, 0], [.69, .13, 1.27]);
        part('mattress', 'box', '#aaa4a1', [0, .53, 0], [.64, .13, 1.20]);
        part('headboard', 'box', '#798687', [0, .63, -.57], [.67, .39, .075]);
        part('pillow', 'oval', '#deddd5', [0, .64, -.40], [.48, .14, .35]);
        part('empty-shroud', 'oval', '#d1cfc7', [0, .64, .06], [.59, .31, 1.02]);
        part('sheet-ridge', 'oval', '#e4e0d5', [0, .702, -.13], [.30, .22, .45]);
        part('sheet-fall', 'box', '#b1aaa5', [.305, .55, .12], [.05, .23, .78]);
        part('flower-vase', 'drape', '#656f61', [-.19, .685, .43], [.087, .18, .087]);
        part('faded-flowers', 'oval', '#889277', [-.19, .802, .43], [.166, .093, .10]);
        break;
      }
      case 'regisseur-blanc': {
        boots(.103, '#50505a', .02, .90);
        part('long-white-coat', 'drape', white, [0, .86, 0], [.56, 1.48, .36]);
        part('coat-lapel', 'box', ivory, [.025, 1.20, .19], [.115, .65, .041], [0, 0, .10]);
        for (const side of [-1, 1]) {
          part('long-sleeve', 'drape', '#b8bbb9', [side * .26, 1.05, .04], [.133, .78, .14], [0, 0, side * .10]);
        }
        part('face', 'oval', '#958c8b', [0, 1.731, .045], [.27, .355, .25]);
        part('collar', 'round', ivory, [0, 1.57, .011], [.28, .11, .26]);
        part('cap', 'drape', '#bfc3bb', [0, 1.922, .041], [.36, .116, .33]);
        part('long-keyring', 'ring', brass, [.35, .63, .18], [.29, .29, .18]);
        for (let i = 0; i < 3; i++) {
          part('long-key', 'box', i % 2 ? '#b5a28a' : '#92774c', [.29 + .065 * i, .355 + .026 * i, .18], [.040, .43, .050], [0, 0, (i - 1) * .17]);
          part('key-bit', 'box', '#af9669', [.323 + .065 * i, .196 + .026 * i, .18], [.091, .037, .058]);
        }
        break;
      }
    }

    return figure;
  }

  return {
    build,
    dispose() {
      if (disposed) return;
      disposed = true;
      Object.values(forms).forEach((geometry) => geometry.dispose());
      materials.forEach((value) => value.dispose());
      materials.clear();
    },
  };
}
