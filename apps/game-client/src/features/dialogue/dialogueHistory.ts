import { inject, provide, shallowRef, watch, type InjectionKey, type Ref } from 'vue';
import type { PalaceDialogueLine } from './palaceDialogue';

type Conversation = { title: string; lines: readonly PalaceDialogueLine[] };

function readHistory(key: string): Conversation[] {
  try {
    const saved: unknown = JSON.parse(sessionStorage.getItem(key) ?? '[]');
    return Array.isArray(saved) ? saved.filter((scene) =>
      scene && typeof scene.title === 'string' && Array.isArray(scene.lines)
      && scene.lines.length > 0 && scene.lines.every((line: PalaceDialogueLine | null) =>
        line && typeof line.speakerId === 'string' && typeof line.text === 'string'
        && (line.speakerName === undefined || typeof line.speakerName === 'string')
        && (line.expression === undefined || typeof line.expression === 'string')),
    ) : [];
  } catch {
    return [];
  }
}

function createHistory(runId: Readonly<Ref<string | null>>) {
  const conversations = shallowRef<readonly Conversation[]>([]);
  let key: string | null = null;
  watch(runId, (id) => {
    key = id ? `palace:dialogues:v1:${id}` : null;
    conversations.value = key ? readHistory(key) : [];
  }, { immediate: true, flush: 'sync' });

  function conversation(title: () => string) {
    let owner: string | null = null;
    let scene: Conversation | undefined;
    return (line: PalaceDialogueLine) => {
      if (!key || !line.text.trim() || (owner && owner !== key)) return;
      owner = key;
      const updated: Conversation = { title: scene?.title ?? title(), lines: [...(scene?.lines ?? []), { ...line }] };
      conversations.value = scene && conversations.value.includes(scene)
        ? conversations.value.map((entry) => entry === scene ? updated : entry)
        : [...conversations.value, updated];
      scene = updated;
      try {
        sessionStorage.setItem(key, JSON.stringify(conversations.value));
      } catch {
        // Storage being unavailable must never interrupt a scene.
      }
    };
  }

  return { runId, conversations, conversation };
}

type DialogueHistory = ReturnType<typeof createHistory> & {
  porteurName?: Readonly<Ref<string | undefined>>;
};
const historyKey: InjectionKey<DialogueHistory> = Symbol('palace-dialogue-history');

export function providePalaceDialogueHistory(runId: Readonly<Ref<string | null>>, porteurName?: DialogueHistory['porteurName']) {
  const history = { ...createHistory(runId), porteurName };
  provide(historyKey, history);
  return history;
}

export function usePalaceDialogueHistory() {
  return inject(historyKey, null);
}
