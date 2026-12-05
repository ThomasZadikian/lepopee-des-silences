import type { BattleAction } from './battle';

export const actionDuration = 480;
export const idleFrameInterval = 1000 / 24;
const entranceTravel = 730;
const entranceStagger = 65;
export const entranceDuration = entranceTravel + 3 * entranceStagger;
export const entranceDelay = (slot: number) => Math.min(3, Math.max(0, slot)) * entranceStagger;
export const entranceTravelDuration = entranceTravel;

export function entrancePose(side: 'ally' | 'enemy', slot: number, elapsed: number) {
  const phase = Math.max(0, Math.min(1, (elapsed - entranceDelay(slot)) / entranceTravel));
  const moving = Math.sin(Math.PI * phase);
  const stride = Math.sin(4 * Math.PI * phase) * moving;
  const direction = side === 'ally' ? 1 : -1;
  const travelled = phase * phase * (3 - 2 * phase);
  return {
    x: direction * -2.65 * (1 - travelled),
    lift: Math.abs(stride) * .10,
    lean: direction * -.09 * moving,
    front: direction * stride * .24,
    rear: -direction * stride * .24,
  };
}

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
  'porteur-plateau': {
    gesture: { pivot: [-.13, 1.59], parts: ['main de service', 'plateau d’argent', 'tasse 1', 'tasse 2', 'tasse retournée', 'vapeur en lacet'] },
  },
  'sentinelle-seuil': {
    front: { pivot: [-.26, .85], parts: ['pied avant de marbre'] },
    rear: { pivot: [.42, .94], parts: ['pied arrière de marbre'] },
    gesture: { pivot: [-.54, 1.77], parts: ['poing monumental'] },
  },
  'oeil-du-visionnaire': {
    cloth: { pivot: [.17, .81], parts: ['fil sous la cornée'] },
    gesture: { pivot: [.23, 1.27], parts: ['iris violet', 'pupille fendue', 'reflet jaune'] },
  },
  homoncule: {
    front: { pivot: [-.23, .79], parts: ['appui avant nacré'] },
    rear: { pivot: [.37, .82], parts: ['appui arrière nacré'] },
    cloth: { pivot: [.02, 1.74], parts: ['flamme froide'] },
    gesture: { pivot: [-.40, 1.38], parts: ['main tendue'] },
  },
  'enfant-argile': {
    front: { pivot: [-.29, .57], parts: ['pied d’argile avant'] },
    rear: { pivot: [.24, .60], parts: ['pied d’argile arrière'] },
    gesture: { pivot: [-.33, 1.00], parts: ['bras rapiécé', 'étincelle réparatrice'] },
  },
  'echo-colere': {
    cloth: { pivot: [.48, 1.72], parts: ['déchirure incandescente', 'goutte de colère'] },
    gesture: { pivot: [-.13, 1.33], parts: ['geste suspendu', 'arêtes du poing'] },
  },
  'training-warden': {
    cloth: { pivot: [.24, 1.41], parts: ['pan du gardien'] },
    gesture: { pivot: [-.30, 1.33], parts: ['parade du gardien', 'bord de la parade', 'émail de la parade', 'marque du belvédère'] },
  },
  'imperatrice-vipere': {
    cloth: { pivot: [.14, 1.33], parts: ['traîne de vipère', 'écaille de traîne'] },
    gesture: { pivot: [-.37, 1.61], parts: ['main semblable à une griffe'] },
  },
  'echo-politesse': {
    cloth: { pivot: [.28, 1.56], parts: ['tourbillon de révérence'] },
    gesture: { pivot: [-.34, 1.90], parts: ['mouchoir de brume'] },
  },
  thomas: {
    front: { pivot: [.20, .84], parts: ['botte avant de Thomas'] },
    rear: { pivot: [-.25, .85], parts: ['botte arrière de Thomas'] },
    gesture: { pivot: [.34, 1.55], parts: ['bras marqué', 'marque d’architecte'] },
  },
  'mane-canon': {
    front: { pivot: [.22, .76], parts: ['botte avant de Mané'] },
    rear: { pivot: [-.13, .72], parts: ['botte arrière de Mané'] },
    cloth: { pivot: [.11, 1.57], parts: ['écharpe de Mané'] },
    gesture: { pivot: [.28, 1.47], parts: ['manche tendue', 'paume ouverte'] },
  },
  mina: {
    gesture: { pivot: [.24, .81], parts: ['petit bras', 'peluche serrée', 'tête de la peluche', 'oreille de peluche'] },
  },
  'elise-canon': {
    cloth: { pivot: [-.16, 1.87], parts: ['long voile d’Élise'] },
    gesture: { pivot: [.20, 1.49], parts: ['manche longue', 'main calme'] },
  },
  john: {
    front: { pivot: [.22, .73], parts: ['botte avant de John'] },
    rear: { pivot: [-.12, .74], parts: ['botte arrière de John'] },
    cloth: { pivot: [-.44, 1.39], parts: ['pan de manteau de John'] },
    gesture: { pivot: [.28, 1.36], parts: ['bras bandé de John', 'relique des ruines', 'cœur de relique'] },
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
