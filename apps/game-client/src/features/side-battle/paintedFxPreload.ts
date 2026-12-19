import type { TacticalCombatEventDto } from '../combat/types/combatContracts';
import type { Fighter } from './battle';
import { animationKey } from './combatAnimationKey';
import { basicSignature } from './nativeStrikeArt';
import { sentinelFloorPhase } from './paintedGroundFx';
import { paintedLayers, paintedPreloadLayers } from './paintedFxCatalog';
import { isReadingTechnique } from './thomasReading';
import { impactTalentEffects } from './talentStageEffects';
import { paintedHeroEventVariant } from './paintedHeroFx';
import { spellCastFootprint } from './spellFootprint';

const signatureParts: Readonly<Record<string, readonly string[]>> = {
  mina: ['echo.webp', 'star.webp', 'pink'],
  thomas: ['grimoire.webp', 'dial.webp', 'prism.webp', 'bluehit'],
};
const specialty = (key: string) => [
  ...(isReadingTechnique(key) ? ['letters', 'book'] : []),
  ...(key === 'skill.mina.the-world' ? ['clock.webp'] : []),
  ...(sentinelFloorPhase(key) ? ['gate.webp'] : []),
];
const unique = (ids: Iterable<string>) => [...new Set(ids)];
const rewriteKey = 'skill.hall.himlit.rewrite';

export function paintedRosterAssets(fighters: readonly Fighter[]) {
  const sources = fighters.filter(fighter => fighter.hp > 0);
  if (!sources.length) return [];
  return unique([
    'crit', 'catch', 'dodge', 'cancel', 'fade', 'hit',
    ...sources.flatMap(fighter => [
      ...(fighter.side === 'ally' ? signatureParts[fighter.figure] ?? [] : []),
      ...(fighter.figure === 'sentinelle-seuil' ? ['gate.webp'] : []),
      ...(fighter.figure === 'himlit' ? paintedPreloadLayers(rewriteKey) : []),
      ...Object.keys(fighter.spellRegisters ?? {}).flatMap(raw => {
        const key = animationKey(raw);
        // Weapon variants are selected when the event arrives; not every fighter uses every weapon.
        return key === 'action.basic.attack' ? [] : [...paintedPreloadLayers(key), ...specialty(key)];
      }),
    ]),
  ]).sort((left, right) => left.localeCompare(right));
}

export function paintedEventAssets(event: TacticalCombatEventDto, actor?: Pick<Fighter,'side'|'figure'>) {
  const key = animationKey(event.skillKey ?? '');
  const hero = actor && basicSignature({...event, skillKey:key}, actor);
  const knownWeapons = ['fist','claw','sword','staff','sceptre','book','magic','bow','crossbow','leap'];
  const weapon = event.visual === 'grimoire' ? 'book' : event.visual ?? '';
  const programmed = key === 'action.basic.attack'
    ? hero ? signatureParts[hero] : paintedLayers(key, knownWeapons.includes(weapon) ? weapon : 'generic')
    : paintedPreloadLayers(key);
  const contextual = impactTalentEffects({...event, skillKey:key}).flatMap(cue => {
    if (!('variant' in cue) || typeof cue.variant !== 'string') return [];
    const recipe = paintedHeroEventVariant({ kind:cue.kind, variant:cue.variant, phase:'phase' in cue ? cue.phase : undefined });
    return recipe ? paintedLayers(recipe.actionId, recipe.variant) : [];
  });
  const tone = programmed.length ? spellCastFootprint({...event, skillKey:key}) : undefined;
  const footprint = tone === 'mend' ? 'bloom' : tone === 'lantern' ? 'scan' : tone;
  return unique([
    ...programmed, ...specialty(key), ...contextual, ...paintedLayers(99, footprint),
    ...(event.kind.startsWith('HimlitRewrite') ? paintedPreloadLayers(rewriteKey) : []),
    ...(event.kind === 'Move' ? ['slide'] : []),
    ...(event.watcherPullSourceId ? ['pull'] : []),
    ...(event.spawnedId ? ['portal'] : []),
    ...(event.minaDetonations?.length ? ['small','medium','big'] : []),
    ...(event.allyRedirects?.length ? ['jump','shield','catch','cancel'] : []),
    ...event.impacts.flatMap(hit => [
      ...(hit.critical ? ['crit'] : []),
      ...(hit.dodged ? ['dodge'] : []),
      ...(hit.defeated ? ['fade'] : []),
      ...(hit.effectiveness === 'Immune' ? paintedLayers(96, 'immune') : []),
      ...((hit.guardAbsorbed ?? 0) > 0 ? ['catch'] : []),
      ...(event.kind === 'Tick' ? paintedLayers(93, hit.periodicEffect?.effectKey ?? undefined) : []),
      ...(hit.periodicEffect?.effectKey === 'canon.skill.sursaut-memoriel:DamageOverTime' ? ['inktick'] : []),
      ...(hit.periodicEffect?.effectKey?.startsWith('item.hall.butler-tea') ? ['teatick'] : []),
    ]),
  ]);
}
