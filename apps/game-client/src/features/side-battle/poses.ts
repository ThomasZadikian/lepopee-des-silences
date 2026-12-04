import type { BattleAction } from './battle';

export const actionDuration = 480;
export const idleFrameInterval = 1000 / 24;
export type Joint = 'cloth' | 'gesture' | 'front' | 'rear';
export const joints: Joint[] = ['cloth', 'gesture', 'front', 'rear'];

export const reliefRig: Record<string, Partial<Record<Joint, { pivot: [number, number]; parts: string[] }>>> = {
  porteur: {
    cloth: { pivot: [-.12, 1.56], parts: ['manteau au vent', 'pli du manteau', 'écharpe au vent'] },
    gesture: { pivot: [.16, 1.4], parts: ['bras vers la lanterne', 'main sur la poignée', 'poignée de lanterne',
      'montants de la lanterne', 'flamme de la lanterne', 'croisillons de la lanterne'] },
    front: { pivot: [.14, .67], parts: ['pied avant'] },
    rear: { pivot: [-.19, .69], parts: ['pied arrière'] },
  },
  'veilleur-tapis': {
    cloth: { pivot: [.86, 1.83], parts: ['ourlet de traîne', 'pli carmin de la traîne'] },
    gesture: { pivot: [-.49, 1.6], parts: ['bras avant articulé'] },
  },
  wayfinder: {
    cloth: { pivot: [-.13, 1.91], parts: ['pan vert de l’Arpenteuse'] },
    gesture: { pivot: [.19, 1.78], parts: ['main de l’Arpenteuse', 'instrument de l’Arpenteuse', 'compas lumineux de l’Arpenteuse'] },
    front: { pivot: [.15, .89], parts: ['botte avant de l’Arpenteuse'] },
    rear: { pivot: [-.21, .89], parts: ['botte arrière de l’Arpenteuse'] },
  },
  clay: {
    cloth: { pivot: [.27, 1.20], parts: ['crête d’argile'] },
    gesture: { pivot: [-.49, .85], parts: ['mâchoire d’argile', 'œil d’argile'] },
    front: { pivot: [-.64, .62], parts: ['patte avant d’argile'] },
    rear: { pivot: [.5, .76], parts: ['patte arrière d’argile'] },
  },
  mask: {
    cloth: { pivot: [.04, 1.29], parts: ['ruban du Masque', 'traînée du Masque'] },
    gesture: { pivot: [-.13, 1.7], parts: ['coque du Masque', 'visage du Masque', 'ouverture du Masque', 'iris du Masque'] },
  },
};

type Key = readonly [at: number, value: number];
function sample(keys: readonly Key[], t: number) {
  let left = keys[0]!;
  for (const right of keys.slice(1)) {
    if (t <= right[0]) {
      const rate = Math.max(0, (t - left[0]) / (right[0] - left[0]));
      return left[1] + (right[1] - left[1]) * rate * rate * (3 - 2 * rate);
    }
    left = right;
  }
  return left[1];
}

const step: Key[] = [[0, 0], [.18, -.12], [.50, 1], [.62, .92], [.88, .11], [1, 0]];
const gesture: Key[] = [[0, 0], [.20, -.48], [.49, 1], [.59, .87], [.88, .06], [1, 0]];
const contact: Key[] = [[0, 0], [.46, 0], [.62, 1], [.82, .18], [1, 0]];
const sway: Record<string, [seconds: number, lead: number, cloth: number]> = {
  pilgrim: [2.4, .115, .085],
  guardian: [3.15, .12, .047],
  scribe: [2.85, .15, .065],
  watcher: [3.7, .043, .048],
  wayfinder: [2.7, .08, .11],
  clay: [2.2, .085, .06],
  mask: [3.4, .11, .13],
};

export function idlePose(id: string, seconds: number) {
  const [period, arm, cloth] = sway[id] ?? sway.pilgrim!;
  const phase = seconds * Math.PI * 2 / period;
  return { lean: Math.sin(phase + .3) * .018, cloth: Math.sin(phase - .68) * cloth,
    gesture: Math.sin(phase + .46) * arm };
}

export function actionPose(kind: BattleAction, progress: number) {
  const hits = kind === 'strike' || kind === 'enemy';
  const usesGesture = hits || kind === 'cover' || kind === 'interrupt';
  const drive = hits ? sample(step, progress) : 0;
  const swing = usesGesture ? sample(gesture, progress) : 0;
  return { drive, swing, contact: hits ? sample(contact, progress) : 0,
    front: hits ? sample([[0, 0], [.26, -.21], [.49, -.10], [.66, .10], [.83, .20], [1, 0]], progress) : 0,
    rear: hits ? sample([[0, 0], [.21, .075], [.51, .21], [.72, -.14], [1, 0]], progress) : 0 };
}
