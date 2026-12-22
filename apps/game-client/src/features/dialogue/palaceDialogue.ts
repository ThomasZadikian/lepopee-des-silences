import { palaceHeroName, withHisore } from '../../shared/config/palaceHeroNames';
import { heroPortrait, heroPortraitForDefinition } from '../side-battle/heroPortraits';
import { enemyPortrait } from '../side-battle/enemyPortraits';
import merchantPortrait from '../../assets/npc-portraits/marchande-du-hall.webp';
import maneAlert from '../../assets/dialogue-portraits/mane-alert.webp';
import maneReassuring from '../../assets/dialogue-portraits/mane-reassuring.webp';
import butlerWelcoming from '../../assets/dialogue-portraits/majordome-welcoming.webp';
import butlerCalling from '../../assets/dialogue-portraits/majordome-calling.webp';
import porteurNeutral from '../../assets/dialogue-portraits/porteur-neutral.webp';
import porteurPensive from '../../assets/dialogue-portraits/porteur-pensive.webp';
import porteurAlert from '../../assets/dialogue-portraits/porteur-alert.webp';
import porteurReassuring from '../../assets/dialogue-portraits/porteur-reassuring.webp';
import minaNeutral from '../../assets/dialogue-portraits/mina-neutral.webp';
import minaPensive from '../../assets/dialogue-portraits/mina-pensive.webp';
import minaAlert from '../../assets/dialogue-portraits/mina-alert.webp';
import minaReassuring from '../../assets/dialogue-portraits/mina-reassuring.webp';
import thomasNeutral from '../../assets/dialogue-portraits/thomas-neutral.webp';
import thomasPensive from '../../assets/dialogue-portraits/thomas-pensive.webp';
import thomasAlert from '../../assets/dialogue-portraits/thomas-alert.webp';
import thomasReassuring from '../../assets/dialogue-portraits/thomas-reassuring.webp';
import maneNeutral from '../../assets/dialogue-portraits/mane-neutral.webp';
import manePensive from '../../assets/dialogue-portraits/mane-pensive.webp';
import eliseNeutral from '../../assets/dialogue-portraits/elise-neutral.webp';
import elisePensive from '../../assets/dialogue-portraits/elise-pensive.webp';
import eliseAlert from '../../assets/dialogue-portraits/elise-alert.webp';
import eliseReassuring from '../../assets/dialogue-portraits/elise-reassuring.webp';
import himlitNeutral from '../../assets/dialogue-portraits/himlit-neutral.webp';
import himlitPensive from '../../assets/dialogue-portraits/himlit-pensive.webp';
import himlitAlert from '../../assets/dialogue-portraits/himlit-alert.webp';
import himlitReassuring from '../../assets/dialogue-portraits/himlit-reassuring.webp';

export type PalaceDialogueLine = Readonly<{
  speakerId: string;
  speakerName?: string;
  text: string;
  expression?: string;
  kind?: 'speech' | 'thought';
}>;

const identities: ReadonlyMap<string, string> = new Map([
  ['player', 'porteur'], ['character.player.self', 'porteur'], ['archetype.porteur', 'porteur'],
  ['character.porteur', 'porteur'],
  ['character.mina', 'mina'], ['character.thomas', 'thomas'], ['character.mane', 'mane-canon'],
  ['mane', 'mane-canon'], ['canon.enemy.majordome', 'majordome'],
  ['canon.enemy.sentinelle-seuil', 'sentinelle-seuil'], ['canon.enemy.porteur-plateau', 'porteur-plateau'],
  ['canon.enemy.veilleur-tapis', 'veilleur-tapis'],
  ['elise', 'elise-canon'], ['npc.elise', 'elise-canon'], ['character.elise', 'elise-canon'],
  ['npc.himlit', 'himlit'], ['canon.enemy.himlit', 'himlit'], ['boss.final.himlit', 'himlit'],
  ['canon.enemy.himlit.weakened', 'himlit'],
]);
const names = new Map([
  ['porteur', 'Le Porteur'], ['mina', palaceHeroName('character.mina', 'Mina')],
  ['thomas', palaceHeroName('character.thomas', 'Thomas')], ['mane-canon', palaceHeroName('character.mane', 'Mané')],
  ['elise-canon', 'Élise'], ['himlit', 'Him’Lit'],
  ['majordome', 'Le Majordome'], ['sentinelle-seuil', 'La Sentinelle du Seuil'],
  ['porteur-plateau', 'Le Porteur de Plateau'], ['veilleur-tapis', 'Le Veilleur'],
]);
const expressions = new Map([
  ['porteur:neutral', porteurNeutral],
  ['porteur:pensive', porteurPensive],
  ['porteur:alert', porteurAlert],
  ['porteur:reassuring', porteurReassuring],
  ['mina:neutral', minaNeutral],
  ['mina:pensive', minaPensive],
  ['mina:alert', minaAlert],
  ['mina:reassuring', minaReassuring],
  ['thomas:neutral', thomasNeutral],
  ['thomas:pensive', thomasPensive],
  ['thomas:alert', thomasAlert],
  ['thomas:reassuring', thomasReassuring],
  ['mane-canon:neutral', maneNeutral],
  ['mane-canon:pensive', manePensive],
  ['elise-canon:neutral', eliseNeutral],
  ['elise-canon:pensive', elisePensive],
  ['elise-canon:alert', eliseAlert],
  ['elise-canon:reassuring', eliseReassuring],
  ['himlit:neutral', himlitNeutral],
  ['himlit:pensive', himlitPensive],
  ['himlit:alert', himlitAlert],
  ['himlit:reassuring', himlitReassuring],
  ['mane-canon:alert', maneAlert], ['mane-canon:reassuring', maneReassuring],
  ['majordome:welcoming', butlerWelcoming], ['majordome:calling', butlerCalling],
]);

const paintedMoods = ['neutral', 'pensive', 'alert', 'reassuring'] as const;

export function palaceExpressionSources(speakerId: string): string[] {
  const identity = resolveIdentity(speakerId);
  return paintedMoods.flatMap(mood => {
    const source = expressions.get(identity + ':' + mood);
    return source ? [source] : [];
  });
}

function resolveIdentity(speakerId: string) {
  const key = speakerId.trim().toLowerCase();
  return identities.get(key) ?? key;
}

export function palaceSpeakerName(line: PalaceDialogueLine, porteurName?: string) {
  const identity = resolveIdentity(line.speakerId);
  const explicit = line.speakerName?.trim();
  if (identity === 'porteur' && porteurName?.trim() && explicit !== 'Toi') return withHisore(porteurName);
  if (identity === 'mina' || identity === 'thomas' || identity === 'mane-canon')
    return names.get(identity)!;
  return explicit || names.get(identity) || 'Une présence';
}

/** The fallback must belong to this exact actor, never the default combat silhouette. */
export function palaceDialoguePortraits(line: PalaceDialogueLine) {
  const identity = resolveIdentity(line.speakerId);
  const neutral = identity === 'marchande-hall' ? merchantPortrait : (heroPortrait(identity) ?? heroPortraitForDefinition(identity) ?? enemyPortrait(identity))?.figure;
  const neutralExpression = expressions.get(identity + ':neutral');
  const variant = line.expression ? expressions.get(identity + ':' + line.expression) : undefined;
  return [...new Set([variant, neutralExpression, neutral].filter((source): source is string => !!source))];
}
