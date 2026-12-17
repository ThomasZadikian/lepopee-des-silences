import { computed, inject, type InjectionKey, type Ref } from 'vue';

export const battleStatusTooltipOwner: InjectionKey<Ref<string | undefined>> = Symbol('battleStatusTooltipOwner');

/** Coordinate status hints across the arena without stealing keyboard focus. */
export function useBattleStatusTooltipOwner(id: string) {
  const owner = inject(battleStatusTooltipOwner, undefined);
  const ownsTooltip = computed(() => !owner || owner.value === id);
  const claimTooltip = () => { if (owner) owner.value = id; };
  return { ownsTooltip, claimTooltip };
}
