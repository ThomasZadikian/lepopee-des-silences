import type { RunPartyMemberDto } from '../types/runTypes';

export const hallTreasureScenes = {
  porteur: 'hall-treasure-pickup.mp4',
  mina: 'hall-treasure-pickup-mina.mp4',
  thomas: 'hall-treasure-pickup-thomas.mp4',
  mane: 'hall-treasure-pickup-mane.mp4',
} as const;

export type HallTreasureHero = keyof typeof hallTreasureScenes;

const heroDefinitions: Readonly<Record<HallTreasureHero, string>> = {
  porteur: 'character.player.self',
  mina: 'character.mina',
  thomas: 'character.thomas',
  mane: 'character.mane',
};

export function chooseHallTreasureHero(party: readonly RunPartyMemberDto[]): HallTreasureHero | undefined {
  const eligible = (Object.keys(heroDefinitions) as HallTreasureHero[]).filter(hero =>
    party.some(member => !member.isDefeated && member.definitionKey === heroDefinitions[hero]),
  );
  return eligible.length ? eligible[Math.floor(Math.random() * eligible.length)] : undefined;
}
