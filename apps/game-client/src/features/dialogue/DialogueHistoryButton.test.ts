// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { defineComponent, h, nextTick, ref } from 'vue';
import { beforeEach, describe, expect, it } from 'vitest';
import DialogueHistoryButton from './DialogueHistoryButton.vue';
import { providePalaceDialogueHistory } from './dialogueHistory';

function openTraversal(runId = ref<string | null>('traversal-a')) {
  const view = mount(defineComponent({
    setup() {
      const history = providePalaceDialogueHistory(runId);
      const rest = history.conversation(() => 'Halte au feu du Hall');
      const combat = history.conversation(() => 'Combat · Hall du Palais');
      return () => [
        h('button', { 'data-first': '', onClick: () => rest({ speakerId: 'mane', expression: 'pensive', kind: 'thought', text: 'Première réplique.' }) }),
        h('button', { 'data-second': '', onClick: () => rest({ speakerId: 'mina', text: 'Deuxième réplique.' }) }),
        h('button', { 'data-third': '', onClick: () => combat({ speakerId: 'majordome', expression: 'calling', text: 'Venez m’aider, mes amis !' }) }),
        h(DialogueHistoryButton),
      ];
    },
  }), { attachTo: document.body });
  return { view, runId };
}

describe('Historique de L’Écho', () => {
  beforeEach(() => sessionStorage.clear());

  it('montre uniquement les répliques jouées, par scène, avec portrait et pensée', async () => {
    const { view } = openTraversal();
    await view.get('[data-first]').trigger('click');
    await view.get('[data-dialogue-history-open]').trigger('click');
    expect(view.get('dialog').attributes('open')).toBeDefined();
    expect(view.get('dialog').text()).toContain('Première réplique.');
    expect(view.get('dialog').text()).not.toContain('Deuxième réplique.');
    expect(view.get('dialog').text()).toContain('Pensée intérieure');
    expect(view.get('dialog img').attributes('src')).toContain('mane');
    await view.get('[data-dialogue-history-close]').trigger('click');
    expect(view.find('dialog').exists()).toBe(false);
    expect(document.activeElement).toBe(view.get('[data-dialogue-history-open]').element);
    await view.get('[data-second]').trigger('click');
    await view.get('[data-third]').trigger('click');
    await view.get('[data-dialogue-history-open]').trigger('click');
    expect(view.findAll('dialog h3').map(el => el.text())).toEqual(['Halte au feu du Hall', 'Combat · Hall du Palais']);
    expect(view.findAll('dialog li p').map(el => el.text())).toEqual(['Première réplique.', 'Deuxième réplique.', 'Venez m’aider, mes amis !']);
    view.unmount();
  });

  it('conserve les répliques après remontage, sans les mélanger avec une autre traversée', async () => {
    const initial = openTraversal();
    await initial.view.get('[data-first]').trigger('click');
    initial.view.unmount();
    const { view, runId } = openTraversal();
    await view.get('[data-dialogue-history-open]').trigger('click');
    expect(view.get('dialog').text()).toContain('Première réplique.');
    runId.value = 'traversal-b';
    await nextTick();
    expect(view.find('dialog').exists()).toBe(false);
    await view.get('[data-dialogue-history-open]').trigger('click');
    expect(view.get('dialog').text()).not.toContain('Première réplique.');
    expect(view.get('dialog').text()).toContain('Aucune réplique');
    view.unmount();
  });
});
