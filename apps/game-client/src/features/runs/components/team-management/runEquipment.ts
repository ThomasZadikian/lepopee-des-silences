import { ref } from 'vue';
import { inventoryApi } from '../../../inventory/api/inventoryApi';
import { useRunStore } from '../../stores/runStore';

export const equipmentPositions = {
  MainWeapon: 'Arme principale',
  OffWeapon: 'Seconde main',
  Head: 'Tête',
  Neck: 'Cou',
  Shoulders: 'Épaules',
  Cape: 'Cape',
  Chest: 'Torse',
  Wrist: 'Poignets',
  Hand: 'Mains',
  Waist: 'Ceinture',
  Legs: 'Jambes',
  Feet: 'Pieds',
  Ring1: 'Anneau I',
  Ring2: 'Anneau II',
  Relic: 'Bijou / relique',
} as const;

export type EquipmentPosition = keyof typeof equipmentPositions;

export function allowedEquipmentPositions(slots: readonly string[] | undefined): EquipmentPosition[] {
  const allowed = new Set((slots ?? []).map((slot) => slot.toLowerCase()));
  return (Object.keys(equipmentPositions) as EquipmentPosition[]).filter((position) => {
    if (position === 'Ring1' || position === 'Ring2') return allowed.has('ring');
    if (position === 'MainWeapon' && allowed.has('weapon')) return true;
    return allowed.has(position.toLowerCase());
  });
}

export function useRunEquipmentMutation() {
  const store = useRunStore();
  const busy = ref(false);
  const error = ref('');
  async function change(runId: string, characterId: string, position: string, itemId: string | null, upgradeFromKey?: string): Promise<boolean> {
    if (busy.value) return false;
    busy.value = true;
    error.value = '';
    try {
      const { run } = await (upgradeFromKey
        ? inventoryApi.changeRunEquipment(runId, characterId, position, itemId, upgradeFromKey)
        : inventoryApi.changeRunEquipment(runId, characterId, position, itemId));
      if (store.currentRun?.id === runId) store.currentRun = run;
      return true;
    } catch (issue) {
      error.value = issue instanceof Error ? issue.message : 'Le changement d’équipement a échoué.';
      return false;
    } finally {
      busy.value = false;
    }
  }

  return { busy, error, change };
}
