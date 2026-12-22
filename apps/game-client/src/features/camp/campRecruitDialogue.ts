type CampSpeaker = 'porteur' | 'mane' | 'mina' | 'thomas';
type CampLine = {speaker: CampSpeaker; text: string};

export const campSpeakerNames: Record<CampSpeaker,string> = {
  porteur: 'Porteur',
  mane: 'Hizumi Mastore',
  mina: 'Mina Rastre',
  thomas: 'Satyr Rastre',
};

export function hizumiRecruitDialogue(playerName: string): readonly CampLine[] {
  const name = playerName.trim() || 'Porteur';
  return [
    {speaker:'porteur', text:'Bonjour… Hizumi, c’est ça ?'},
    {speaker:'mane', text:'Exactement. Et qui la demande ?'},
    {speaker:'porteur', text:`Je m’appelle ${name}. Basile vous a recrutée pour l’expédition. Est-ce que vous savez un peu où nous sommes et pour quelles raisons ?`},
    {speaker:'mane', text:'Aucune idée. Ce sera vous le chef ?'},
    {speaker:'porteur', text:'Le meneur plutôt, mais en effet je commanderai les opérations dans le temple.'},
    {speaker:'mane', text:'Oui, le chef. Pourquoi mettre autant de moyens pour de simples ruines ? Je suis satisfaite de ma paie, mais cela me semble exubérant au vu des ruines que j’ai face à moi.'},
    {speaker:'porteur', text:'Je comprends. Le commanditaire de toute cette expédition est une sorte de mécène, donc il n’hésite pas à dépenser pour recruter les meilleurs, de ce qu’il m’a dit.'},
    {speaker:'mane', text:`Sûrement. Mais que sont ces ruines, pour dépenser autant ? Vous n’avez pas répondu à ma question, ${name}.`},
    {speaker:'porteur', text:'Je prendrai le temps de tout vous expliquer lorsque l’on aura récupéré la deuxième partie de notre groupe d’expédition. Je n’ai pas envie de devoir me répéter, désolé.'},
    {speaker:'mane', text:'Soit. Alors hâtons-nous d’aller les chercher.'},
  ];
}

export const earlyRastreDialogue: readonly CampLine[] = [
  {speaker:'mina', text:'Je ne comprends pas pourquoi une telle expédition.'},
  {speaker:'thomas', text:'Un membre du Conseil ne devrait normalement pas se trouver dans une expédition aussi basique.'},
];
