import type { PalaceRelationshipFact } from '../../party/types/playerTypes';

export type PalaceRelationshipPerson = 'servant' | 'butler';
export function servantRelationship(facts: readonly PalaceRelationshipFact[], person: PalaceRelationshipPerson = 'servant') {
  const relevant = facts.filter(f => f.npcKey === 'servant' &&
    (f.choice === 'report' || (f.choice === 'help' && person === 'servant')));
  const orderDate = (fact: PalaceRelationshipFact) => fact.occurredAtUtc ?? fact.sourceRunStartedAtUtc ?? '';
  const history = [...new Map(relevant.map(f => [`${f.runId}:${f.choice}`, f])).values()]
    .sort((a, b) => orderDate(b).localeCompare(orderDate(a)) || b.runId.localeCompare(a.runId));
  const latest = history[0]?.choice;
  const hasReport = facts.some(f => f.npcKey === 'servant' && f.choice === 'report');
  const attitude = latest === 'help' ? hasReport ? 'Reconnaissante, mais prudente' : 'Reconnaissante'
    : latest === 'report' ? person === 'servant' ? 'Sur ses gardes' : 'A retenu ton signalement'
    : 'Pas de souvenir commun';
  return { attitude, history, hasReport };
}
