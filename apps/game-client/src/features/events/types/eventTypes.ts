import type { NarrativeFragmentDto, ResolveCurrentEventResponse } from '../../runs/types/runTypes';

export type EventOutcomeDto = ResolveCurrentEventResponse['outcome'];

export type EventChoiceDto = {
  id?: string;
  choiceId?: string;
  key?: string;
  label?: string;
  title?: string;
  description?: string;
  isEnabled?: boolean;
};

export type NormalizedEventChoice = {
  id: string;
  label: string;
  description: string;
  isEnabled: boolean;
};

export type CurrentEventChoiceResultDto = {
  choiceId?: string;
  selectedChoiceId?: string;
  title?: string;
  description?: string;
  outcomeKind?: string;
  state?: string;
  message?: string;
  narrativeFragments?: NarrativeFragmentDto[];
};

export function getOutcomeChoices(outcome: Pick<EventOutcomeDto, 'choices'>): NormalizedEventChoice[] {
  const rawChoices = Array.isArray(outcome.choices)
    ? outcome.choices
    : [];

  return rawChoices
    .map((choice): NormalizedEventChoice | null => {
      if (
        typeof choice !== 'object' ||
        choice === null
      ) {
        return null;
      }

      const candidate = choice as EventChoiceDto;

      const id = candidate.id
        ?? candidate.choiceId
        ?? candidate.key
        ?? '';

      if (!id) {
        return null;
      }

      return {
        id,
        label:
          candidate.label
          ?? candidate.title
          ?? candidate.key
          ?? 'Choix sans nom',
        description:
          candidate.description
          ?? 'Aucune description disponible pour ce choix.',
        isEnabled: candidate.isEnabled ?? true,
      };
    })
    .filter((choice): choice is NormalizedEventChoice => choice !== null);
}
