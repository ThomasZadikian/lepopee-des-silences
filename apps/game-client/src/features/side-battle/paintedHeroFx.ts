/**
 * Maps existing presentation signals to exact variant IDs in the ASTRA catalog.
 * This module cannot assert game outcomes: callers pass the event/cue for ONE
 * confirmed recipient (or a real preparation/placement), never a HUD preview.
 */
export type PaintedHeroSignal = {
  kind: 'cast' | 'impact' | 'status' | 'spawn' | 'ground' | 'release';
  /** Newly applied/strengthened effects, not all currently visible status badges. */
  effectKeys?: readonly string[];
  /** A resolved presentation cue, not a localised skill name. */
  cue?: string;
  targetIndex?: number;
  targetCount?: number;
  /** True also on dodge/immunity: allow wind-ups, but not a successful contact. */
  missed?: boolean;
  absorbed?: number;
  /** Pitié: damage event already confirmed at least one K.-O. */
  lethal?: boolean;
  visual?: string;
};

const nativeWeapons: ReadonlyMap<string, string> = new Map([
  ['fist', 'fist'], ['claw', 'claw'], ['sword', 'sword'], ['staff', 'staff'],
  ['sceptre', 'sceptre'], ['grimoire', 'book'], ['book', 'book'], ['magic', 'magic'],
  ['bow', 'bow'], ['crossbow', 'crossbow'], ['leap', 'leap'],
]);
const flurryBeats: ReadonlySet<string> = new Set(['first', 'middle', 'end']);
const goldVariants: ReadonlySet<string> = new Set(['gold-heal', 'gold-damage', 'gold-guard']);

/**
 * Runtime hooks:
 * - Cast comes from the actual pose begin; split selected variant's cast/travel/
 *   impact/ground/hold layers rather than playing every layer at once.
 * - Impact comes from the sequential recipient reveal using the raw DTO and
 *   confirmed outcome, not threatened targets. Cast may still be shown on a miss.
 * - Special conditions use existing guard, Mina, reading, and action chain
 *   cues. Removed/looped effects must follow the actual status lifecycle.
 * - undefined leaves the existing WebGL/SVG presentation untouched.
 */
export function paintedHeroVariant(skillKey: string, signal: PaintedHeroSignal): string | undefined {
  const { kind, cue, visual, missed, lethal } = signal;
  const effect = (key: string) => signal.effectKeys?.includes(key) === true;
  const absorbed = (signal.absorbed ?? 0) > 0;
  if (missed && kind !== 'cast') return undefined;
  const cast = kind === 'cast';
  const impact = kind === 'impact';
  const status = kind === 'status';
  const ground = kind === 'ground';
  // A guard-only result has its own marked contact, not a damaging glyph.
  const strike = impact && cue !== 'heal' && cue !== 'guard' && (!absorbed || cue === 'damage');
  const healing = cue === 'heal' || cue === 'compassion-heal';
  const damaging = cue === 'damage' || cue === 'compassion-damage';

  switch (skillKey) {
    case 'action.basic.attack':
    case 'skill.basic.strike': {
      const weapon = nativeWeapons.get(visual ?? '') ?? 'generic';
      const hasTravel = weapon === 'bow' || weapon === 'crossbow' || weapon === 'leap';
      if (strike || (cast && hasTravel) || (ground && weapon === 'leap')) return weapon;
      return undefined;
    }
    case 'action.basic.guard':
    case 'skill.basic.guard':
      if (!impact && !status) return undefined;
      return absorbed ? 'catch' : cue === 'raise' || cue === 'guard' ? 'raise' : undefined;
    case 'skill.porteur.counter-guard':
      if (cast) return 'brace';
      if (!impact && kind !== 'release') return undefined;
      if (cue === 'cancel') return 'cancel';
      if (cue === 'interpose') return 'interpose';
      return absorbed ? 'absorb' : undefined;
    case 'skill.porteur.counter-guard.riposte':
      return strike ? 'return' : undefined;
    case 'skill.porteur.counter-guard.second-riposte':
      return strike ? 'second' : undefined;
    case 'skill.porteur.counter-guard.delayed-riposte':
      return strike ? 'delayed' : undefined;
    case 'skill.porteur.bond':
      return cast || ground ? 'leap' : strike ? 'contact' : undefined;
    case 'skill.porteur.rafale':
      // Read the existing PorteurMotionArt.beat from the actual chain. Target
      // index/count describe area contacts and cannot prove a Flurry beat.
      return strike && cue && flurryBeats.has(cue) ? cue : undefined;
    case 'skill.porteur.dernier-rempart':
      return cast || ground || ((impact || status) && effect('talent.porteur.dernier-rempart')) ? 'wall' : undefined;
    case 'skill.porteur.frenesie':
      return cast || (impact && effect('talent.porteur.frenesie')) ? 'rage'
        : status && effect('talent.porteur.frenesie') ? 'idle' : undefined;
    case 'skill.porteur.last-oath':
      if ((impact || kind === 'release') && (cue === 'cancel' || cue === 'oath-cancel')) return 'cancel';
      return cast || ground || ((impact || status) && effect('porteur.last-oath.armed')) ? 'oath' : undefined;
    case 'skill.porteur.last-oath.riposte':
      return cast || ground ? 'sweep' : strike ? 'contact' : undefined;

    case 'skill.mina.stand-proud':
      // Shared 'call' layer can prep safely without deciding whether it heals.
      if (cast && (cue === 'echo-prepare' || cue === 'strike')) return 'strike';
      return (impact || cast) && healing ? 'heal' : (cast || strike) && damaging ? 'strike' : undefined;
    case 'skill.mina.miniature':
      if (cast || (status && (cue === 'echo-armed' || effect('mina.miniature')))) return 'arm';
      return impact && cue === 'miniature-detonation' ? 'detonate' : undefined;
    case 'skill.mina.the-world':
      if (cast) return 'stop';
      if ((impact || status) && (effect('mina.world.stop') || cue === 'frozen')) return 'frozen';
      return kind === 'release' && cue === 'resume' ? 'release' : undefined;
    case 'skill.mina.restoration':
      if (cast) return 'strike'; // apparition only; its contact still needs proof
      if ((impact || status || ground) && (cue === 'restoration' || effect('mina.diamond.immobile'))) return 'immobilized';
      return strike ? 'strike' : undefined;
    case 'skill.mina.gold-experience':
      if (impact && cue === 'mina-return') return 'reflect';
      if (!impact && !status && !cast) return undefined;
      // Use minaSignatureImpact (including periodic before/after strengthening);
      // do not infer Sillage on the chosen target from ally/enemy side or HP.
      if (cue && goldVariants.has(cue)) return cue;
      if (effect('mina.gold.guard')) return 'gold-guard';
      if (effect('mina.gold.heal')) return 'gold-heal';
      return effect('mina.gold.damage') ? 'gold-damage' : undefined;

    case 'skill.mane.compassion':
      // 'bud' is common preparation. Vitrail is an explicit art choice, not
      // proof that damage or healing was recorded on a recipient.
      if (cast && cue === 'compassion-prepare') return 'heal';
      if (!cast && !impact && !ground && !status) return undefined;
      if (cue === 'vitrail-heal') return cue;
      if (cue === 'vitrail-damage') return ground || (!cast && absorbed) ? undefined : cue;
      if (healing || effect('mane.compassion.regeneration') || effect('mane.compassion.guard')) return 'heal';
      return (cast || strike) && damaging ? 'damage' : undefined;
    case 'skill.mane.vengeance':
      if (cast) return 'watch';
      return strike && (cue === 'vengeance-retaliation' || cue === 'reaction') ? 'reaction' : undefined;
    case 'skill.mane.pity':
      // Request recovery on each actual healed ally (or after actual mana
      // recovery), not on the target of the killing impact itself.
      if (impact && (healing || cue === 'recovery')) return lethal ? 'recovery' : undefined;
      return strike ? 'strike' : undefined;
    case 'skill.mane.brotherly-love':
      if (impact && healing) return 'cover';
      return (impact || status) && (cue === 'support' || effect('mane.brotherly-love.guard')) ? 'support' : undefined;
    case 'skill.mane.judgement':
      if (cast) return 'wave';
      return impact && healing ? 'heal' : strike && damaging ? 'damage' : undefined;

    case 'skill.thomas.analyst':
      if (cast) return 'read';
      if (!impact && !status) return undefined;
      if (effect('thomas.ally-protection') || cue === 'protect') return 'protect';
      if (strike && cue === 'repeat') return 'repeat';
      return effect('thomas.analyzed') || cue === 'read' ? 'read' : undefined;
    case 'skill.thomas.erudition':
      return cast || ((impact || status) && (effect('thomas.analyzed') || cue === 'read')) ? 'read' : undefined;
    case 'skill.thomas.mutual-link':
      return (cast || impact || status) && (effect('thomas.link') || cue === 'link') ? 'link' : undefined;
    case 'skill.thomas.alteration':
      return (cast || impact || status) && (effect('thomas.altered') || effect('thomas.altered-neutral')
        || cue === 'alteration') ? 'alter' : undefined;
    case 'skill.thomas.tactical-alert':
      if (!impact && !status) return undefined;
      if (cue === 'alert-guard' || cue === 'guard' || cue === 'ally') return 'ally';
      return cue === 'alert-weakened' || effect('thomas.alert.weakened') ? 'enemy' : undefined;
    case 'skill.thomas.synthesis':
      if (cast) return 'read';
      if (strike && damaging) return 'damage';
      return (impact || status) && (effect('thomas.analyzed') || cue === 'read') ? 'read' : undefined;
    case 'skill.thomas.mutual-strike':
      return strike ? 'relay' : undefined;
    case 'item.hall.butler-tea':
      if (cast) return 'cast';
      if (impact && healing) return 'heal';
      return kind === 'status' && cue === 'tea-tick' ? 'tick' : undefined;
    default:
      return undefined;
  }
}

export type PaintedHeroEventSignal = {
  kind: string;
  variant: string;
  phase?: string;
};
type PaintedHeroEventVariant = { actionId: number; variant: string };

const eventFamilies: readonly (readonly [string, number, readonly string[]])[] = [
    ['bomb', 89, ['primary', 'spread', 'miniature']],
    ['heroic-accent', 90, [
      'HeroicMobile', 'HeroicLastBreath', 'HeroicReprise', 'HeroicLanding', 'HeroicFlurry',
      'HeroicAnchor', 'HeroicSecondWind', 'HeroicWave', 'HeroicKeptOath', 'HeroicUnyielding',
    ]],
    ['move-accent', 95, ['start', 'landing', 'interpose', 'forced']],
    ['guard-signature', 96, ['raise', 'brace', 'catch', 'interpose', 'cancel', 'oath-cancel', 'oath-raise']],
    ['impact-resolution', 96, ['dodge', 'immune', 'critical']],
    ['resource-accent', 98, ['mana', 'poison', 'heal', 'damage']],
    ['spell-footprint', 99, ['ward', 'scan', 'ember', 'binding', 'bloom', 'sweep', 'flare', 'mend', 'buff', 'debuff']],
    ['transition', 100, ['enter', 'reinforce', 'ko', 'flee']],
  ];
const eventVariants = new Map(eventFamilies.map(([kind, actionId, variants]) => [kind, { actionId, variants: new Set(variants) }]));
const periodics: ReadonlyMap<string, string> = new Map([
  ['blue-fire', 'hall.watcher.blue-fire'],
  ['compassion-heal', 'mane.compassion.regeneration'],
  ['compassion-burn', 'mane.compassion.burn'],
  ['gold-heal', 'mina.gold.heal'],
  ['gold-burn', 'mina.gold.damage'],
]);
const exactPeriodics = new Set([...periodics.values(), 'mane.compassion.regeneration.remainder']);

/**
 * Adapter for confirmed event-only cues that do not identify their own skill.
 * Keep the original anchor/serial and order, and avoid drawing the same guard
 * contact twice if a skill-specific variant has already supplied that layer.
 * No general accessory effects or wait animations are activated here.
 */
export function paintedHeroEventVariant(signal: PaintedHeroEventSignal): PaintedHeroEventVariant | undefined {
  const { kind, variant, phase } = signal;
  if (kind === 'periodic-signature') {
    const key = periodics.get(variant) ?? variant;
    return exactPeriodics.has(key) ? { actionId: 93, variant: key } : undefined;
  }
  if (kind === 'reflection-signature' && (phase === 'shield' || phase === 'return')) {
    if (variant === 'gold') return { actionId: 94, variant: 'mina-' + phase };
    if (variant === 'watcher') return { actionId: 94, variant: 'watcher-' + phase };
  }
  if (kind === 'mane-signature' && variant === 'vengeance-retaliation') return { actionId: 21, variant: 'reaction' };
  const entry = eventVariants.get(kind);
  return entry?.variants.has(variant) ? { actionId: entry.actionId, variant } : undefined;
}
