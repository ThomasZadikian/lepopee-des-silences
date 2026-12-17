import type { Battle, Fighter } from './battle';

// Visual fixture only. All live combat state and rules come from the server.
const heroes: Omit<Fighter, 'hp'>[] = [
  { id: 'pilgrim', name: 'Le Pèlerin', side: 'ally', figure: 'porteur', sourceKey: 'character.player.self', rank: 'front', maxHp: 34 },
  { id: 'guardian', name: 'La Sentinelle', side: 'ally', figure: 'mane', rank: 'middle', maxHp: 30 },
  { id: 'scribe', name: 'La Scribe', side: 'ally', figure: 'elise', rank: 'back', maxHp: 22 },
  { id: 'wayfinder', name: 'L’Arpenteuse', side: 'ally', figure: 'wayfinder', rank: 'middle', maxHp: 28 },
];
const hallEnemies: Omit<Fighter, 'hp'>[] = [
  { id: 'watcher', name: 'Le Veilleur', side: 'enemy', figure: 'veilleur-tapis', rank: 'back', maxHp: 48 },
  { id: 'clay', name: 'L’Éclat d’argile', side: 'enemy', figure: 'clay', rank: 'front', maxHp: 14 },
  { id: 'mask', name: 'Le Masque creux', side: 'enemy', figure: 'mask', rank: 'middle', maxHp: 17 },
];

export function makeBattleFixture(): Battle {
  return {
    fighters: [...heroes, ...hallEnemies].map(f => ({ ...f, hp: f.maxHp })),
    cursor: 0, round: 1, outcome: 'active', last: null,
  };
}
