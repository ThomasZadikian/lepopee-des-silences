import type { CurrentEventChoiceResultDto, EventOutcomeDto } from '../../events/types/eventTypes';
import type { NarrativeFragmentDto } from '../../runs/types/runTypes';
import type { HallSpatialCell } from './hallSpatialPreviewApi';

export const HALL_TRAY_CHOICES = ['help', 'watch', 'report', 'pass'] as const;
export type HallSpatialTrayChoice = typeof HALL_TRAY_CHOICES[number];
export type HallSpatialTrayOutcome = Pick<EventOutcomeDto, 'description' | 'requiresPlayerChoice' | 'narrativeFragments' | 'choices'>;
export type HallSpatialTrayEffect = Readonly<{ kind: string; amount: number; label: string }>;
export type HallSpatialTrayView = Readonly<{
  siteId: 'plateau-fele';
  approachCell: HallSpatialCell;
  range: number;
  runRevision: number;
  state: 'Available' | 'Busy' | 'Resolved';
  encounter: Readonly<{
    resolutionKind: string;
    title: string;
    description: string;
    requiresPlayerChoice: boolean;
    choices: readonly Readonly<{ choiceId: HallSpatialTrayChoice; label: string; consequencePreview: string }>[];
    narrativeFragments: NarrativeFragmentDto[];
  }>;
  result?: (CurrentEventChoiceResultDto & Readonly<{
    choiceId: HallSpatialTrayChoice;
    accepted: boolean;
    narrativeFragments: NarrativeFragmentDto[];
    appliedEffects: readonly HallSpatialTrayEffect[] | null;
  }>) | null;
}>;

export const isHallSpatialTrayChoice = (id: unknown): id is HallSpatialTrayChoice =>
  typeof id === 'string' && HALL_TRAY_CHOICES.some(candidate => candidate === id);

export function trayOutcome(view: HallSpatialTrayView): HallSpatialTrayOutcome {
  const { description, choices, narrativeFragments } = view.encounter;
  return {
    description, narrativeFragments, requiresPlayerChoice: view.state === 'Available' && view.encounter.requiresPlayerChoice,
    choices: choices.map(choice => ({ id: choice.choiceId, label: choice.label, description: choice.consequencePreview })),
  };
}

/** Only returned effects are shown. Future-combat modifiers stay conditional. */
export function trayReceipts(view?: HallSpatialTrayView): readonly (readonly [string, string])[] {
  return view?.result?.appliedEffects?.flatMap<readonly [string, string]>(effect => {
    switch (effect.kind) {
      case 'palace-shards-deferred': return [['Éclats réservés', effect.label] as const];
      case 'run-damage-percent': return [['Traversée en cours', effect.label] as const];
      case 'servant-positive-memory':
      case 'servant-negative-memory': return [['Mémoire du compte', effect.label] as const];
      case 'next-majordome-damage-reduction-percent':
      case 'next-majordome-escort-skipped-actions': return [['Lors d’un futur combat contre le Majordome', effect.label] as const];
      default: return [];
    }
  }) ?? [];
}
