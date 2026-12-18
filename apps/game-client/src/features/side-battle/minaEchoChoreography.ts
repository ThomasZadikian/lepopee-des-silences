import type { BattleAnchors } from './formation';

/** Only the painted echo moves. No phase here changes a fighter or causes an impact. */
export type MinaEchoChoreography = {
  variant: 'strike' | 'heal';
  expectedContact: number;
  /** Time relative to the pose start, from the actual ordered target reveal. */
  actualContact?: number;
  outcome: 'contact' | 'avoid' | 'none';
  trail?: boolean;
};

type EchoSample = {
  frame: number;
  amount: number;
  windup: number;
  recoil: number;
  scale: number;
  cant: number;
  opacity: number;
  contact: boolean;
  visual: MinaEchoChoreography['variant'];
  standoff: boolean;
  still?: boolean;
};

const clamp = (n: number) => Math.min(1, Math.max(0, n));
const smooth = (n: number) => clamp(n) ** 2 * (3 - 2 * clamp(n));

/** Indices refer to the unchanged ASTRA painted atlas: curl 1–11, punch 12–22. */
export function minaEchoSample(timing: MinaEchoChoreography, elapsed: number, duration: number, reduced: boolean): EchoSample {
  const { variant: visual, outcome, actualContact, expectedContact, trail } = timing;
  const standoff = outcome !== 'contact';
  const after = actualContact == null ? -1 : elapsed - actualContact;
  const contact = !trail && !standoff && after >= 0;
  if (reduced) return {
    frame: visual === 'strike' && contact ? 12 : 8,
    amount: 1, windup: 0, recoil: 0, scale: 1, cant: 0, contact, opacity: trail ? 0 : .92,
    visual, standoff, still: true,
  };
  const expected = Math.max(1, expectedContact);
  const approach = clamp((elapsed - (trail ? 62 : 0)) / expected);
  if (!trail && after >= 0) {
    const fall = clamp(after / Math.max(1, duration - (actualContact ?? expected)));
    const recoil = Math.sin(Math.PI * .5 * clamp(fall / .72));
    return {
      // Snap the painted paw back into the curled silhouette before fading
      // out. The original atlas stays extended throughout its built-in fade.
      frame: contact && visual === 'strike' && fall < .27
        ? 12 + Math.floor(fall * 8) : 11 - Math.floor(fall * 4),
      amount: 1, windup: 0, recoil, scale: 1 + .07 * (1 - smooth(fall * 5)) - .16 * smooth(fall),
      cant: -.19 * recoil, opacity: 1 - smooth((fall - .10) / .90), contact, visual, standoff,
    };
  }
  const prep = .32;
  const windup = smooth(approach / prep) * (1 - smooth((approach - prep) * 4));
  const launch = clamp((approach - prep) / (1 - prep));
  // His silhouette remains curled until the hit actually appears, including
  // a delayed server/reader tick. The punch is not anticipated by the artwork.
  const amount = Math.min(.985, launch ** (visual === 'strike' ? 2.16 : 1.65));
  const fadeIn = smooth(approach / .38);
  const trailOpacity = .19 * smooth((approach - .48) / .18) * (1 - smooth((approach - .79) / .15));
  return {
    frame: Math.max(1, Math.min(11, Math.floor(approach * 12))),
    amount, windup, recoil: 0, scale: .52 + .52 * fadeIn - .10 * windup + .04 * launch ** 3,
    cant: -.20 * windup + .14 * launch, opacity: trail ? (after >= 0 ? 0 : trailOpacity) : fadeIn,
    contact: false, visual, standoff,
  };
}

/** Return viewport coordinates in the same projected actor space as the HUD. */
export function minaEchoPlacement(sample: EchoSample, source: BattleAnchors[string], target: BattleAnchors[string],
  width: number, height: number, widthInHeights: number) {
  const figure = Math.max(24, (target.feet - target.y) * height / 100);
  const to = width * target.x / 100;
  const dx = (target.x - source.x) * width / 100;
  // Materialise on the open side of a nearby ally, never on top of Mina.
  const self = Math.abs(dx) < figure * .42;
  const direction = self ? (target.x < 54 ? -1 : 1) : Math.sign(dx);
  const near = sample.visual === 'heal' ? .61 : .55;
  const gap = near + (sample.standoff ? .26 : 0);
  const x = to - direction * figure * (gap + .12 * (1 - sample.amount)
    + .10 * sample.windup + .16 * sample.recoil);
  const rise = .15 * (1 - sample.opacity) + .11 * sample.recoil;
  const y = target.feet * height / 100 - figure * (.50 + rise + .07 * sample.amount - .06 * sample.windup);
  const w = figure * widthInHeights * sample.scale;
  return { x, y, w, h: w, rotation: sample.cant * direction, flip: direction < 0, opacity: sample.opacity };
}
