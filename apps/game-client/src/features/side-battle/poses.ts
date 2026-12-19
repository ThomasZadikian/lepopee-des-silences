import type { BattleAction, BattlePose, CombatMotion, MotionTiming } from './battle';

export const defeatDuration = 340;
export const actionDuration = 640;
const leapDuration = 1440;
const normalContact = .54;
export const spellAnimationMs = (milliseconds: number) => Math.round(milliseconds * 1.5);
export const sentinelFractureMs = spellAnimationMs(620);

export function motionDuration(motion?: CombatMotion) {
  return motion === 'butler-bow' ? 820 : motion === 'butler-tea' ? 740 : motion === 'leap' ? leapDuration : motion === 'spin' ? 1050
    : motion === 'quake' ? 920 : motion === 'back-jump' ? 820
    : motion === 'flurry' ? 350 : motion === 'spin-hit' || motion === 'spin-last' ? 420 : actionDuration;
}
export function motionTiming(motion?: CombatMotion, spell = false, animateBasic = false): MotionTiming {
  const base = motionDuration(motion);
  const durationMs = spell ? spellAnimationMs(base) : animateBasic ? Math.round(base * 1.15) : base;
  return { durationMs, contactMs: Math.round(durationMs * normalContact) };
}
export function motionContactMs(motion?: CombatMotion) {
  return motionTiming(motion).contactMs;
}
export const castLeadMs = motionContactMs();

export const motionCueDuration = (cue?: BattlePose | null) => cue?.timing?.durationMs ?? motionDuration(cue?.motion);
/** Dedicated effects can contact at a different phase than the rig's authored .54 point. */
export function motionCueProgress(cue: BattlePose | null | undefined, elapsedMs: number) {
  const { durationMs, contactMs } = cue?.timing ?? motionTiming(cue?.motion);
  const time = Math.max(0, Math.min(durationMs, elapsedMs));
  return time <= contactMs ? normalContact * time / contactMs
    : normalContact + (1 - normalContact) * (time - contactMs) / (durationMs - contactMs);
}
export const keepsMotionPose = (cue?: BattlePose | null) => cue?.riposteChain === 'opening'
  || cue?.flurryChain === 'opening' || cue?.flurryChain === 'middle';

const interposeApproach = Math.round(actionDuration * .385);
const interposeReturn = Math.round(actionDuration * .375);

export function foregroundFighterIds(cue?: BattlePose | null, displacedId?: string): string[] {
  const ids = new Set<string>();
  if (cue && cue.action !== 'pass') {
    ids.add(cue.target);
    if (!cue.standProud) ids.add(cue.actor);
  }
  if (displacedId) ids.add(displacedId);
  return [...ids];
}
export const idleFrameInterval = 1000 / 24;
const entranceTravel = 880;
const entranceStagger = 75;
export const entranceDuration = entranceTravel + 3 * entranceStagger;
export const entranceDelay = (slot: number) => Math.min(3, Math.max(0, slot)) * entranceStagger;
export const entranceTravelDuration = entranceTravel;

export function entrancePose(side: 'ally' | 'enemy', slot: number, elapsed: number, figure?: string) {
  const phase = Math.max(0, Math.min(1, (elapsed - entranceDelay(slot)) / entranceTravel));
  const moving = Math.sin(Math.PI * phase);
  const stride = Math.sin(4 * Math.PI * phase) * moving;
  const direction = side === 'ally' ? 1 : -1;
  const travelled = phase * phase * (3 - 2 * phase);
  return {
    x: direction * -2.65 * (1 - travelled),
    z: figure === 'majordome' ? Math.sin(2 * Math.PI * phase) * moving * .85 : 0,
    lift: Math.abs(stride) * .10,
    lean: direction * -.09 * moving + (figure === 'majordome' ? direction * .30 * Math.sin(Math.PI * phase) ** 4 : 0),
    front: direction * stride * .24,
    rear: -direction * stride * .24,
  };
}

export type Joint = 'cloth' | 'gesture' | 'front' | 'rear';
export const joints: Joint[] = ['cloth', 'gesture', 'front', 'rear'];

export const reliefRig: Record<string, Partial<Record<Joint, { pivot: [number, number]; parts: string[] }>>> = {
  porteur: {
    cloth: { pivot: [-.12, 1.56], parts: ['manteau au vent', 'pli du manteau', 'pli intérieur du manteau', 'écharpe au vent'] },
    gesture: { pivot: [.16, 1.4], parts: ['bras vers la lanterne', 'manchette du Porteur', 'main sur la poignée', 'poignée de lanterne',
      'montants de la lanterne', 'flamme de la lanterne', 'laiton de la lanterne', 'socle de la lanterne', 'croisillons de la lanterne'] },
    front: { pivot: [.14, .67], parts: ['pied avant', 'chevron de la botte avant'] },
    rear: { pivot: [-.19, .69], parts: ['pied arrière', 'chevron de la botte arrière'] },
  },
  himlit: {
    cloth: { pivot: [.25, 1.37], parts: ['pan libre de Him’Lit', 'facette du pan de Him’Lit'] },
    gesture: { pivot: [-.39, 1.89], parts: ['bras articulé de Him’Lit', 'manchette de Him’Lit', 'gant ouvert de Him’Lit'] },
    front: { pivot: [-.18, 1.20], parts: ['appui avant de Him’Lit'] },
    rear: { pivot: [.24, 1.20], parts: ['appui arrière de Him’Lit'] },
  },
  'veilleur-tapis': {
    cloth: { pivot: [.86, 1.83], parts: ['ourlet de traîne', 'pli carmin de la traîne'] },
    gesture: { pivot: [-.49, 1.6], parts: ['bras avant articulé'] },
  },
  majordome: {
    front: { pivot: [-.2, 1], parts: ['jambe avant'] },
    rear: { pivot: [.25, 1], parts: ['jambe arrière'] },
    gesture: { pivot: [-.44, 1.84], parts: ['bras de service', 'gant ivoire', 'bâton de service', 'pommeau laiton'] },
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
    front: { pivot: [.13, 1.0], parts: ['botte avant de Thomas', 'reflet de botte avant'] },
    rear: { pivot: [-.22, .98], parts: ['botte arrière de Thomas', 'reflet de botte arrière'] },
    cloth: { pivot: [-.26, 1.29], parts: ['pan sombre du manteau', 'pan pétrole fendu', 'ourlet de laiton'] },
    gesture: { pivot: [.33, 1.65], parts: ['manche de l’Architecte', 'manchette claire', 'brassard bleu nuit', 'marque d’architecte',
      'main sur le folio', 'folio carré de Thomas', 'tranche ivoire du folio', 'diagonale de laiton du folio', 'coins laiton du folio', 'fermoir du folio'] },
  },
  'mane-canon': {
    front: { pivot: [.22, .76], parts: ['jambe avant de Mané', 'botte avant de Mané', 'cuir des bottes de Mané'] },
    rear: { pivot: [-.13, .72], parts: ['jambe arrière de Mané', 'botte arrière de Mané'] },
    cloth: { pivot: [-.19, 1.13], parts: ['pan grenat de la Garde du lien', 'pli grenat de Mané', 'pan ivoire de Mané'] },
    gesture: { pivot: [-.085, 1.47], parts: ['manche ivoire de la Garde du lien', 'roulé de manche de Mané', 'avant-bras de Mané',
      'hampe courte du sceptre de Mané', 'virole du sceptre de Mané', 'main sur le sceptre de Mané',
      'jonction de laiton du sceptre de Mané', 'anneau ovale du sceptre de Mané', 'suspente du jade de Mané',
      'jade du sceptre de Mané', 'facette claire du jade de Mané', 'pointe laiton du sceptre de Mané'] },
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
  const phase = seconds * Math.PI * 2 / (period * 1.15);
  return { lean: Math.sin(phase + .3) * .018, cloth: Math.sin(phase - .68) * cloth,
    gesture: Math.sin(phase + .46) * arm };
}

// Pose profiles describe silhouette motion, not reach, timing or damage rules.
export const combatMotionKinds = ['fist', 'claw', 'sword', 'dagger', 'spear', 'greatsword', 'bow',
  'crossbow', 'staff', 'hammer', 'grimoire', 'guard', 'riposte', 'leap', 'magic', 'generic'] as const satisfies readonly CombatMotion[];
type Profile = {
  thrust: number; sweep: number; hand: number; lift: number; tilt: number;
  contact: number; timing?: readonly Key[];
};
const snap = [[0, 0], [.28, -.54], [.48, 1], [.59, .46], [.82, .04], [1, 0]] as const;
const heavy = [[0, 0], [.16, -.26], [.34, -.85], [.54, 1], [.67, .92], [.88, .22], [1, 0]] as const;
const clawSweep = [[0, 0], [.13, -.33], [.45, .90], [.56, -.41], [.73, .78], [.88, .12], [1, 0]] as const;
const flick = [[0, 0], [.18, -.35], [.37, .82], [.46, -.2], [.58, .97], [.72, .19], [1, 0]] as const;
const draw = [[0, 0], [.13, -.21], [.41, -.92], [.51, .79], [.61, .22], [.94, .04], [1, 0]] as const;
const leapStep = [[0, 0], [.10, -.024], [.20, .06], [.31, .31], [.42, .65], [.54, 1], [.65, 1], [.76, .77], [.89, .28], [1, 0]] as const;
const leapLift = [[0, 0], [.11, 0], [.22, .82], [.35, 1.6], [.47, .77], [.54, .12], [.65, .04], [.81, .97], [1, 0]] as const;
const leapSwing = [[0, 0], [.28, -.16], [.44, -.62], [.54, 1], [.63, .46], [.79, .04], [1, 0]] as const;
// Identical boundary samples carry the forward weight and blade into the second swing.
const riposteOpenStep = [[0, 0], [.18, -.12], [.50, 1], [.64, .93], [.87, .57], [1, .53]] as const;
const riposteCloseStep = [[0, .53], [.22, .47], [.50, .98], [.66, .84], [.82, .33], [1, 0]] as const;
const riposteOpenSwing = [[0, 0], [.28, -.54], [.48, 1], [.59, .54], [.89, -.34], [1, -.46]] as const;
const riposteCloseSwing = [[0, -.46], [.29, -.69], [.51, 1.1], [.63, .48], [.84, .04], [1, 0]] as const;
// Rafale keeps the same weight over the forward foot between its three hits.
const flurryOpenStep = [[0, 0], [.18, -.10], [.50, 1], [.70, .83], [1, .54]] as const;
const flurryMidStep = [[0, .54], [.22, .45], [.50, .98], [.70, .83], [1, .54]] as const;
const flurryCloseStep = [[0, .54], [.22, .45], [.50, .98], [.70, .83], [1, 0]] as const;
const flurryOpenSwing = [[0, 0], [.22, -.45], [.50, 1], [.65, .56], [1, -.36]] as const;
const flurryMidSwing = [[0, -.36], [.22, -.61], [.50, 1], [.65, .56], [1, -.36]] as const;
const flurryCloseSwing = [[0, -.36], [.22, -.61], [.50, 1], [.65, .56], [1, 0]] as const;
const flurryPhases = {
  opening: { step: flurryOpenStep, swing: flurryOpenSwing },
  middle: { step: flurryMidStep, swing: flurryMidSwing },
  closing: { step: flurryCloseStep, swing: flurryCloseSwing },
};
const brace = [[0, 0], [.17, .18], [.38, .92], [.68, 1], [.87, .36], [1, 0]] as const;
const staffPose: Profile = { thrust: .23, sweep: .98, hand: .04, lift: .18, tilt: .12, contact: .47, timing: draw };
const profiles: Record<CombatMotion, Profile> = {
  fist:       { thrust: .72, sweep: .35, hand: .46, lift: .07, tilt: .13, contact: .96, timing: snap },
  claw:       { thrust: .81, sweep: 1.07, hand: .22, lift: .23, tilt: .18, contact: .79, timing: clawSweep },
  sword:      { thrust: .81, sweep: 1.28, hand: .15, lift: .11, tilt: .17, contact: 1 },
  flurry:     { thrust: .66, sweep: 1.38, hand: .18, lift: .10, tilt: .15, contact: .96, timing: snap },
  dagger:     { thrust: .52, sweep: .57, hand: .39, lift: .06, tilt: .22, contact: .68, timing: flick },
  spear:      { thrust: 1.14, sweep: .23, hand: .52, lift: .05, tilt: .14, contact: 1.06, timing: snap },
  greatsword: { thrust: .64, sweep: 1.58, hand: .07, lift: .28, tilt: .26, contact: 1.20, timing: heavy },
  bow:        { thrust: 0, sweep: .52, hand: .25, lift: .018, tilt: .08, contact: .53, timing: draw },
  crossbow:   { thrust: 0, sweep: .20, hand: .20, lift: .03, tilt: .16, contact: .88, timing: snap },
  staff:      staffPose,
  sceptre:    staffPose,
  hammer:     { thrust: .46, sweep: 1.64, hand: .02, lift: .39, tilt: .31, contact: 1.34, timing: heavy },
  grimoire:   { thrust: 0, sweep: .77, hand: .09, lift: .16, tilt: .04, contact: .33, timing: brace },
  guard:      { thrust: 0, sweep: -.68, hand: -.09, lift: .035, tilt: -.18, contact: 0, timing: brace },
  riposte:    { thrust: 1.19, sweep: .78, hand: .28, lift: .19, tilt: .26, contact: 1.06, timing: snap },
  leap:       { thrust: 1, sweep: 1.12, hand: .23, lift: 0, tilt: .21, contact: 1.12, timing: leapSwing },
  magic:      { thrust: .04, sweep: .88, hand: .17, lift: .12, tilt: .06, contact: .54, timing: draw },
  spin:       { thrust: 1, sweep: 1.08, hand: .23, lift: .17, tilt: .21, contact: 1, timing: leapSwing },
  'spin-hit': { thrust: 1, sweep: 1.21, hand: .20, lift: .08, tilt: .19, contact: .96, timing: snap },
  'spin-last':{ thrust: 1, sweep: 1.38, hand: .20, lift: .13, tilt: .21, contact: 1.14, timing: heavy },
  quake:      { thrust: 0, sweep: .88, hand: 0, lift: .5, tilt: .18, contact: 0, timing: heavy },
  'back-jump':{ thrust: 0, sweep: 0, hand: 0, lift: 0, tilt: 0, contact: 0 },
  'butler-bow': { thrust: 0, sweep: .9, hand: 0, lift: -.07, tilt: .48, contact: 0, timing: brace },
  'butler-tea': { thrust: 0, sweep: .56, hand: .23, lift: 0, tilt: .14, contact: 0, timing: brace },
  summon:     { thrust: 0, sweep: .74, hand: .15, lift: .10, tilt: .09, contact: 0, timing: draw },
  generic:    { thrust: 1, sweep: 1, hand: .08, lift: .06, tilt: .16, contact: 1 },
};

export function motionForCue(cue: BattlePose | null | undefined): CombatMotion | undefined {
  if (!cue || cue.action === 'pass' || (cue.action === 'move' && cue.motion !== 'back-jump')) return undefined;
  if (cue.motion && Object.hasOwn(profiles, cue.motion)) return cue.motion;
  return cue.action === 'cover' && cue.actor === cue.target ? 'guard'
    : cue.action === 'interrupt' ? 'magic' : 'generic';
}

export function actionPose(kind: BattleAction, progress: number, motion?: CombatMotion, chain?: BattlePose['flurryChain']) {
  const hits = kind === 'strike' || kind === 'enemy';
  const usesGesture = hits || kind === 'cover' || kind === 'interrupt';
  const profile = motion && Object.hasOwn(profiles, motion) ? profiles[motion] : profiles.generic;
  const flurry = motion === 'flurry' && chain ? flurryPhases[chain] : undefined;
  const travel = flurry ? flurry.step : motion === 'leap' ? leapStep
    : motion === 'spin' ? [[0, 0], [.2, .07], [.52, 1], [1, 1]] as const
    : motion === 'spin-hit' ? [[0, 1], [1, 1]] as const
    : motion === 'spin-last' ? [[0, 1], [.64, 1], [1, 0]] as const
    : chain === 'opening' ? riposteOpenStep
    : chain === 'closing' ? riposteCloseStep : step;
  const timing = flurry ? flurry.swing : chain === 'opening' ? riposteOpenSwing : chain === 'closing' ? riposteCloseSwing : profile.timing ?? gesture;
  const drive = hits ? sample(travel, progress) * profile.thrust : 0;
  const swing = usesGesture ? sample(timing, progress) * profile.sweep : 0;
  const weight = Math.abs(swing);
  return { drive, swing, contact: hits ? sample(contact, progress) * profile.contact : 0,
    hand: usesGesture ? Math.max(0, sample(timing, progress)) * profile.hand : 0,
    lift: motion === 'back-jump' ? .9 * Math.sin(Math.PI * progress)
      : (motion === 'leap' || motion === 'spin') && hits ? sample(leapLift, progress)
      : usesGesture ? weight * profile.lift : 0,
    rotation: motion?.startsWith('spin') ? progress * Math.PI * 2 : 0,
    lean: usesGesture ? swing * profile.tilt * (motion === 'butler-bow' ? -1 : 1) : 0,
    front: hits ? profile.thrust * sample([[0, 0], [.26, -.21], [.49, -.10], [.66, .10], [.83, .20], [1, 0]], progress) : 0,
    rear: hits ? profile.thrust * sample([[0, 0], [.21, .075], [.51, .21], [.72, -.14], [1, 0]], progress) : 0 };
}

type InterposePlacement = NonNullable<BattlePose['interpose']> & { factor: number };
const smooth = (value: number) => {
  const t = Math.max(0, Math.min(1, value));
  return t * t * (3 - 2 * t);
};

/** Renderer-local offsets. They never alter combatants' slots or change authored ranks. */
export function createInterposeTracker() {
  let cue: BattlePose | null | undefined;
  let startAt = 0;
  let leaving: { position: InterposePlacement; startAt: number } | undefined;

  function sampleAt(now: number): InterposePlacement | undefined {
    if (cue?.interpose) {
      const duration = motionCueDuration(cue);
      const riposteHold = Math.round(duration * .59);
      return { ...cue.interpose, factor: cue.motion === 'riposte'
        ? cue.riposteChain === 'opening' ? 1
          : 1 - smooth((now - startAt - riposteHold) / (duration - riposteHold))
        : smooth((now - startAt) / interposeApproach) };
    }
    if (!leaving) return;
    if (now - leaving.startAt >= interposeReturn) {
      leaving = undefined;
      return;
    }
    return { ...leaving.position, factor: leaving.position.factor * (1 - smooth((now - leaving.startAt) / interposeReturn)) };
  }

  return {
    update(next: BattlePose | null, now: number, enabled: boolean) {
      if (!enabled) {
        cue = null;
        leaving = undefined;
        return;
      }
      if (next === cue) return;
      const previous = sampleAt(now);
      if (next?.interpose) leaving = undefined;
      else if (cue?.interpose && previous && previous.factor > 0) leaving = { position: previous, startAt: now };
      cue = next;
      startAt = now;
    },
    sample: sampleAt,
    moving(now: number) {
      if (leaving) return true;
      if (!cue?.interpose || cue.riposteChain === 'opening') return false;
      const duration = cue.motion === 'riposte' ? motionCueDuration(cue) : interposeApproach;
      return now - startAt < duration;
    },
  };
}

export type { InterposePlacement };
