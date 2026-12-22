export type CampQuestPhase = 'explore' | 'hizumi' | 'siblings' | 'report' | 'ruins';
type CampQuestEvent = 'basile-finished' | 'hizumi-finished' | 'recruitment-complete';

export const campObjective: Record<CampQuestPhase,string> = {
  explore: 'Découvrez la zone',
  hizumi: 'Recrutez Hizumi',
  siblings: 'Recrutez Satyr et Mina',
  report: 'Retournez voir le Maître d’œuvre Basile',
  ruins: 'Rejoignez les ruines',
};

export function campQuestStep(phase: CampQuestPhase, event: CampQuestEvent): CampQuestPhase {
  if (event === 'basile-finished') {
    if (phase === 'explore') return 'hizumi';
    if (phase === 'report') return 'ruins';
  }
  if (phase === 'hizumi' && event === 'hizumi-finished') return 'siblings';
  if (phase === 'siblings' && event === 'recruitment-complete') return 'report';
  return phase;
}

export function basileBriefing(player: string) {
  return `${player.trim() || 'Porteur'}, je suis content que tu participes à cette expédition. Je t’ai préparé une équipe tout à fait particulière, tu les trouveras dans le camp. Je compte sur toi pour expliquer un peu mieux le contexte de notre découverte et les accueillir convenablement. Revenez me voir ensuite, nous verrons ensemble de quelle manière il est mieux de débuter l’incursion dans ce temple.`;
}

export const southAdvice = [
  'Tu n’as pas regardé tes notes ? C’est toi-même qui note la prochaine étape !',
  'Oh, au fait, la dernière fois j’ai regardé d’un peu plus près au sol et j’ai trouvé des babioles, en tant qu’archéologue, tu devrais être plus attentif.',
] as const;
export const cameraReminder = 'Appuyez sur « V » pour changer de point de vue';
