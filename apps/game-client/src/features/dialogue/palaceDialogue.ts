import { heroPortrait, heroPortraitForDefinition } from '../side-battle/heroPortraits';
import { enemyPortrait } from '../side-battle/enemyPortraits';
import merchantPortrait from '../../assets/npc-portraits/marchande-du-hall.webp';
import maneAlert from '../../assets/dialogue-portraits/mane-alert.webp';
import maneReassuring from '../../assets/dialogue-portraits/mane-reassuring.webp';
import butlerWelcoming from '../../assets/dialogue-portraits/majordome-welcoming.webp';
import butlerCalling from '../../assets/dialogue-portraits/majordome-calling.webp';

export type PalaceDialogueLine = Readonly<{
  speakerId: string;
  speakerName?: string;
  text: string;
  expression?: string;
  kind?: 'speech' | 'thought';
}>;

const identities: ReadonlyMap<string, string> = new Map([
  ['player', 'porteur'], ['character.player.self', 'porteur'], ['archetype.porteur', 'porteur'],
  ['character.mina', 'mina'], ['character.thomas', 'thomas'], ['character.mane', 'mane-canon'],
  ['mane', 'mane-canon'], ['canon.enemy.majordome', 'majordome'], ['npc.majordome', 'majordome'],
  ['canon.enemy.sentinelle-seuil', 'sentinelle-seuil'], ['canon.enemy.porteur-plateau', 'porteur-plateau'],
  ['canon.enemy.veilleur-tapis', 'veilleur-tapis'],
  ['elise', 'elise-canon'], ['npc.elise', 'elise-canon'], ['character.elise', 'elise-canon'],
  ['npc.himlit', 'himlit'], ['canon.enemy.himlit', 'himlit'], ['boss.final.himlit', 'himlit'],
  ['canon.enemy.himlit.weakened', 'himlit'],
]);
const names = new Map([
  ['porteur', 'Le Porteur'], ['mina', 'Mina'], ['thomas', 'Thomas'], ['mane-canon', 'Mané'],
  ['elise-canon', 'Élise'], ['himlit', 'Him’Lit'],
  ['majordome', 'Le Majordome'], ['sentinelle-seuil', 'La Sentinelle du Seuil'],
  ['porteur-plateau', 'Le Porteur de Plateau'], ['veilleur-tapis', 'Le Veilleur'],
]);
const expressions = new Map([
  ['mane-canon:alert', maneAlert], ['mane-canon:reassuring', maneReassuring],
  ['majordome:welcoming', butlerWelcoming], ['majordome:calling', butlerCalling],
]);

function resolveIdentity(speakerId: string) {
  const key = speakerId.trim().toLowerCase();
  return identities.get(key) ?? key;
}

export function palaceSpeakerName(line: PalaceDialogueLine) {
  return line.speakerName?.trim() || names.get(resolveIdentity(line.speakerId)) || 'Une présence';
}

/** The fallback must belong to this exact actor, never the default combat silhouette. */
export function palaceDialoguePortraits(line: PalaceDialogueLine) {
  const identity = resolveIdentity(line.speakerId);
  const neutral = identity === 'marchande-hall' ? merchantPortrait : (heroPortrait(identity) ?? heroPortraitForDefinition(identity) ?? enemyPortrait(identity))?.figure;
  const variant = line.expression ? expressions.get(`${identity}:${line.expression}`) : undefined;
  return [...new Set([variant, neutral].filter((source): source is string => !!source))];
}
