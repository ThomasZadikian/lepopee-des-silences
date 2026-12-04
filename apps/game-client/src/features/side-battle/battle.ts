import { asCombatRank, closerRank, inPhysicalReach, rankLabels, type CombatRank } from './ranks';

export type BattleAction = 'strike' | 'cover' | 'interrupt' | 'pass' | 'move' | 'enemy';
type Side = 'ally' | 'enemy';
export type Fighter = {
  id: string; name: string; side: Side; figure: string;
  hp: number; maxHp: number; power: number; initiative: number;
  rank: CombatRank;
  magical?: boolean;
  talent?: 'cover' | 'interrupt';
  targetPolicy?: 'toughest' | 'strongest';
};
export type Battle = {
  fighters: Fighter[];
  cursor: number;
  round: number;
  outcome: 'active' | 'victory' | 'defeat';
  covered: string | null;
  weakened: string[];
  last: { actor: string; target: string; action: BattleAction; message: string } | null;
};

export const maxHallEnemies = 3;

const heroes: Omit<Fighter, 'hp'>[] = [
  { id: 'pilgrim', name: 'Le Pèlerin', side: 'ally', figure: 'porteur', rank: 'front', maxHp: 34, power: 12, initiative: 30 },
  { id: 'guardian', name: 'La Sentinelle', side: 'ally', figure: 'mane', rank: 'middle', maxHp: 30, power: 7, initiative: 20, talent: 'cover' },
  { id: 'scribe', name: 'La Scribe', side: 'ally', figure: 'elise', rank: 'back', maxHp: 22, power: 8, initiative: 10, talent: 'interrupt' },
  { id: 'wayfinder', name: 'L’Arpenteuse', side: 'ally', figure: 'wayfinder', rank: 'middle', maxHp: 28, power: 9, initiative: 8 },
];
const hallEnemies: Omit<Fighter, 'hp'>[] = [
  { id: 'watcher', name: 'Le Veilleur', side: 'enemy', figure: 'veilleur-tapis', rank: 'back', maxHp: 48, power: 20, initiative: 5 },
  { id: 'clay', name: 'L’Éclat d’argile', side: 'enemy', figure: 'clay', rank: 'front', maxHp: 14, power: 7, initiative: 4, targetPolicy: 'toughest' },
  { id: 'mask', name: 'Le Masque creux', side: 'enemy', figure: 'mask', rank: 'middle', magical: true, maxHp: 17, power: 9, initiative: 3, targetPolicy: 'strongest' },
];

export function createHallBattle(enemyCount = maxHallEnemies): Battle {
  const count = Number.isFinite(enemyCount) ? Math.min(maxHallEnemies, Math.max(1, Math.floor(enemyCount))) : maxHallEnemies;
  const lineup = [...heroes, ...hallEnemies.slice(0, count)];
  return {
    fighters: lineup.sort((a, b) => b.initiative - a.initiative).map(f => ({ ...f, hp: f.maxHp })),
    cursor: 0, round: 1, outcome: 'active', covered: null, weakened: [], last: null,
  };
}

export function currentActor(b: Battle): Fighter | null {
  return b.outcome === 'active' ? b.fighters[b.cursor] ?? null : null;
}

export function nextEnemy(b: Battle): Fighter | undefined {
  const next = [...b.fighters.slice(b.cursor), ...b.fighters.slice(0, b.cursor)];
  return next.find(f => f.side === 'enemy' && f.hp > 0);
}

export function intentFor(b: Battle, enemy = nextEnemy(b)) {
  const allies = b.fighters.filter(f => f.side === 'ally' && f.hp > 0 &&
    (enemy?.magical || (enemy && inPhysicalReach(enemy.rank, f.rank))));
  if (!enemy?.hp || enemy.side !== 'enemy' || !allies.length || b.outcome !== 'active') return null;
  const target = allies.reduce((best, fighter) => {
    const policy = enemy.targetPolicy;
    if (policy === 'toughest') return fighter.hp > best.hp ? fighter : best;
    if (policy === 'strongest') return fighter.power > best.power ? fighter : best;
    return fighter.hp < best.hp ? fighter : best;
  });
  const weakened = b.weakened.includes(enemy.id);
  return { target: target.id, damage: weakened ? Math.ceil(enemy.power / 3) : enemy.power, weakened };
}

export function enemyAdvanceRank(b: Battle, enemy = nextEnemy(b)) {
  return enemy?.side === 'enemy' && enemy.hp > 0 && !enemy.magical && b.outcome === 'active' &&
    !intentFor(b, enemy) ? closerRank(enemy.rank) : undefined;
}

export function legalTargets(b: Battle, action: BattleAction): Fighter[] {
  const actor = currentActor(b);
  if (!actor || actor.side !== 'ally') return [];
  if (action === 'strike')
    return b.fighters.filter(f => f.side === 'enemy' && f.hp > 0 && inPhysicalReach(actor.rank, f.rank));
  if (action === 'interrupt' && actor.talent === 'interrupt')
    return b.fighters.filter(f => f.side === 'enemy' && f.hp > 0);
  if (action === 'cover' && actor.talent === 'cover')
    return b.fighters.filter(f => f.side === 'ally' && f.hp > 0);
  return [];
}

function impact(power: number, weakened: boolean, protectedTarget: boolean): number {
  const damage = weakened ? Math.ceil(power / 3) : power;
  return protectedTarget ? Math.ceil(damage * .3) : damage;
}

export function previewThreat(b: Battle, action?: BattleAction | null, target?: string | null, source?: Fighter) {
  const enemy = source ?? (action === 'strike' || action === 'interrupt'
    ? b.fighters.find(f => f.id === target && f.side === 'enemy' && f.hp > 0) : undefined) ?? nextEnemy(b);
  const intent = intentFor(b, enemy);
  if (!enemy || !intent) return null;
  const valid = action != null && target != null && legalTargets(b, action).some(f => f.id === target);
  const protectedTarget = (valid && action === 'cover' ? target : b.covered) === intent.target;
  const weakened = intent.weakened || (valid && action === 'interrupt' && target === enemy.id);
  return { target: intent.target, raw: enemy.power, protected: protectedTarget, weakened,
    damage: impact(enemy.power, weakened, protectedTarget) };
}

export function playAction(b: Battle, action: BattleAction, targetId?: string): Battle {
  const actor = currentActor(b);
  if (!actor) return b;
  let target = actor;
  let covered = b.covered;
  let weakened = b.weakened;
  let fighters = b.fighters;
  const wound = (id: string, damage: number) => b.fighters.map(f =>
    f.id === id ? { ...f, hp: Math.max(0, f.hp - damage) } : f);
  let message: string;
  let resolved = action;
  const relocate = (rank: CombatRank) => b.fighters.map(f => f.id === actor.id ? { ...f, rank } : f);
  if (actor.side === 'enemy') {
    if (action !== 'enemy') return b;
    const intent = intentFor(b, actor);
    if (!intent) {
      const rank = enemyAdvanceRank(b, actor);
      if (!rank) return b;
      resolved = 'move';
      fighters = relocate(rank);
      message = `${actor.name} avance au rang « ${rankLabels[rank]} ».`;
    } else {
      target = b.fighters.find(f => f.id === intent.target)!;
      const blocks = covered === target.id;
      const damage = impact(actor.power, intent.weakened, blocks);
      fighters = wound(target.id, damage);
      if (blocks) covered = null;
      weakened = weakened.filter(id => id !== actor.id);
      message = `${actor.name} frappe ${target.name} : −${damage} PV${blocks ? ' (couvert)' : ''}.`;
    }
  } else if (action === 'move') {
    const rank = asCombatRank(targetId);
    if (!rank || rank === actor.rank) return b;
    fighters = relocate(rank);
    message = `${actor.name} se place au rang « ${rankLabels[rank]} ».`;
  } else if (action === 'pass') {
    message = `${actor.name} attend.`;
  } else {
    const chosen = legalTargets(b, action).find(f => f.id === targetId);
    if (!chosen) return b;
    target = chosen;
    if (action === 'strike') {
      fighters = wound(target.id, actor.power);
      message = `${actor.name} frappe ${target.name} : −${actor.power} PV.`;
    } else if (action === 'cover') {
      covered = target.id;
      message = `${actor.name} couvre ${target.name} jusqu’à la fin du round.`;
    } else {
      weakened = [...new Set([...weakened, target.id])];
      message = `${actor.name} brise l’élan de ${target.name}.`;
    }
  }

  const outcome = !fighters.some(f => f.side === 'enemy' && f.hp > 0) ? 'victory'
    : !fighters.some(f => f.side === 'ally' && f.hp > 0) ? 'defeat' : 'active';
  const last = { actor: actor.id, target: target.id, action: resolved, message };
  if (outcome !== 'active') return { ...b, fighters, outcome, last, covered, weakened };
  let cursor = b.cursor;
  let round = b.round;
  do {
    cursor = (cursor + 1) % fighters.length;
    if (cursor === 0) {
      round++;
      covered = null;
      weakened = [];
    }
  } while (fighters[cursor]!.hp === 0);
  return { ...b, fighters, cursor, round, last, covered, weakened };
}

const initialRanks = new Map([...heroes, ...hallEnemies].map(f => [f.id, f.rank]));
export function initialRankOf(fighter: Fighter) {
  return initialRanks.get(fighter.id) ?? fighter.rank;
}
