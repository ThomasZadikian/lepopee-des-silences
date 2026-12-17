import type { TacticalCombatEventDto } from '../combat/types/combatContracts';
import { criticalHitLabel, hitQuality, impactAffinityLabels, sentinelPendingEffectKey } from './battleImpactPresentation';
import { heroicGlyphs } from './talentStageEffects';
import { orderedReflectionImpacts, reflectionLabel } from './reflectionEffects';
import type { Fighter } from './battle';

export type JournalEffect = {
  text: string;
  tone: 'damage' | 'heal' | 'guard' | 'note';
};
export type JournalEntry = {
  id: number;
  actor: string;
  side: Fighter['side'] | 'neutral';
  action: string;
  description?: string;
  target?: string;
  results: { target: string; cause?: string; effects: JournalEffect[] }[];
};

export function journalFighterName(fighters: Fighter[], id: string) {
  const fighter = fighters.find(unit => unit.id === id);
  if (!fighter) return undefined;
  const copies = fighters.filter(unit => unit.name === fighter.name && unit.side === fighter.side)
    .sort((a, b) => a.id.localeCompare(b.id));
  return copies.length > 1 ? `${fighter.name} ${copies.indexOf(fighter) + 1}` : fighter.name;
}

export function journalEvent(event: TacticalCombatEventDto, fighters: Fighter[], label: string,
  targetId?: string, description?: string): Omit<JournalEntry, 'id'> {
  const periodic = event.kind === 'Tick';
  const name = (id: string) => journalFighterName(fighters, id);
  const target = targetId ? name(targetId) : undefined;
  const actor = name(event.actorId) ?? event.actorName;
  if (event.counterGuardExpired && !event.impacts.length)
    return { actor, side: 'ally', action: 'Contre-garde expire sans intercepter', results: [] };

  const redirectText = (redirect: NonNullable<TacticalCombatEventDto['allyRedirects']>[number]) => {
    const protectedName = name(redirect.protectedId) ?? 'l’allié';
    if (redirect.isDamageCancelled) return `${redirect.isHeroicCounterGuard ? 'Dernier serment' : 'Frénésie'} : le coup destiné à ${protectedName} est annulé`;
    if (redirect.kind === 'CounterGuard')
      return `${name(redirect.protectorId) ?? 'Le Porteur'} intercepte le coup destiné à ${protectedName}`;
    if (redirect.kind === 'BossShield') return `Bouclier forcé : encaisse le coup à la place de ${protectedName}`;
    return `La Gardienne détourne le coup initialement destiné à ${protectedName}`;
  };
  return {
    actor: periodic ? 'Effet périodique' : actor,
    side: periodic ? 'neutral' : fighters.find(unit => unit.id === event.actorId)?.side ?? 'neutral',
    action: periodic ? '' : label,
    ...(event.kind === 'Skill' && description && { description }),
    target: !periodic && targetId !== event.actorId ? target : undefined,
    results: event.skillKey === 'skill.porteur.counter-guard' && event.impacts.length === 0
      ? [{ target: target && target !== actor ? target : actor,
          effects: [{ text: 'Contre-garde préparée jusqu’au prochain tour du Porteur', tone: 'note' }] }]
      : event.kind === 'Ally' && event.allyProtectorId
      ? [{ target: name(event.allyProtectorId) ?? 'Allié', effects: [{ text: 'Couvre la cible jusqu’à son prochain tour', tone: 'note' }] }]
      : [...orderedReflectionImpacts(event.impacts).map(impact => {
      const effects: JournalEffect[] = [];
      const add = (text: string, tone: JournalEffect['tone'] = 'note') => effects.push({ text, tone });
      for (const cue of impact.reflectionCues ?? []) add(reflectionLabel(cue));
      for (const redirect of event.allyRedirects ?? [])
        if (redirect.protectorId === impact.combatantId)
          add(redirectText(redirect));
      for (const protectedId of impact.sharedProtectionFor ?? [])
        add(`Partage des dégâts : encaisse une part du coup destiné à ${name(protectedId) ?? 'l’allié'}`);
      if (!impact.vitalityCapacityOnly && impact.vitalityDelta > 0) add(`−${impact.vitalityDelta} PV`, 'damage');
      if (!impact.vitalityCapacityOnly && impact.vitalityDelta < 0) add(`+${-impact.vitalityDelta} PV`, 'heal');
      if (impact.guardAbsorbed) add(`${impact.guardAbsorbed} absorbés par la garde`, 'guard');
      if (impact.guardGranted) add(`+${impact.guardGranted} garde`, 'guard');
      if (impact.dodged) add('Esquivé');
      else if (impact.missed) add('Raté');
      if (impact.effectiveness === 'Immune') add('Immunisé');
      const quality = hitQuality(impact);
      if (quality?.affinity) add(impactAffinityLabels[quality.affinity]);
      if (quality?.critical) add(criticalHitLabel);
      for (const effect of impact.appliedEffects ?? [])
        if (effect.key !== sentinelPendingEffectKey) add(`Effet : ${effect.name}`);
      for (const cue of event.heroicCues ?? []) {
        const glyph = Object.hasOwn(heroicGlyphs, cue.key) ? heroicGlyphs[cue.key as keyof typeof heroicGlyphs] : undefined;
        if (glyph && cue.targetId === impact.combatantId) add(glyph.label);
      }
      if (impact.defeated) add('K.-O.', 'damage');
      const status = impact.periodicEffect;
      const sources = [...new Set(status?.sourceIds.map(name).filter(Boolean))].join(', ');
      return { target: name(impact.combatantId) ?? 'Combattant', effects,
        ...(status && { cause: sources ? `${status.name} · source : ${sources}` : status.name }) };
    }), ...(event.heroicCues ?? [])
      .filter(cue => Object.hasOwn(heroicGlyphs, cue.key) && !event.impacts.some(impact => impact.combatantId === cue.targetId))
      .map(cue => ({ target: name(cue.targetId) ?? 'Combattant',
        effects: [{ text: heroicGlyphs[cue.key as keyof typeof heroicGlyphs].label, tone: 'note' as const }] })),
    ...(event.allyRedirects ?? [])
      .filter(redirect => !event.impacts.some(impact => impact.combatantId === redirect.protectorId))
      .map(redirect => ({ target: name(redirect.protectorId) ?? 'Combattant',
        effects: [{ text: redirectText(redirect), tone: 'note' as const }] }))],
  };
}
