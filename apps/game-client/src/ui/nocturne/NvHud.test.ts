// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { expect, it, vi } from 'vitest';
import NvHud from './NvHud.vue';

function render() {
  return mount(NvHud, { props: {
    heroes: ['Porteur', 'Mina', 'Thomas', 'Mané'].map(name =>
      ({ name, id: name, hp: 80, maxHp: 120, mp: 5, maxMp: 10, face: '' })),
    room: 'Le Hall', mood: 'Deuil', places: [{ id: 'watcher', label: 'Le Veilleur' }],
    action: { id: 'stop', label: 'Arrêter' },
  } });
}

it('opens the selected hero and the current palace mood without moving', async () => {
  const view = render();
  expect(view.findAll('[data-spatial-party-member]')).toHaveLength(4);
  await view.get('[data-spatial-party-member="Mina"]').trigger('click');
  await view.get('.nv-room').trigger('click');
  expect(view.emitted('hero')).toEqual([['Mina']]);
  expect(view.emitted('open')).toEqual([['echo']]);
  expect(view.emitted('act')).toBeUndefined();
});

it('inspects an encounter without committing a movement or an attack', async () => {
  const view = render();
  const dialog = view.get('dialog').element as HTMLDialogElement;
  dialog.showModal = vi.fn();
  dialog.close = vi.fn();
  await view.get('[aria-label="Observer"]').trigger('click');
  await view.get('dialog .nv-line').trigger('click');
  expect(dialog.showModal).toHaveBeenCalledOnce();
  expect(dialog.close).toHaveBeenCalledOnce();
  expect(view.emitted('inspect')).toEqual([['watcher']]);
  expect(view.emitted('act')).toBeUndefined();
});

it('blocks repeat orders during a pending server confirmation', async () => {
  const view = render();
  await view.get('.nv-action').trigger('click');
  await view.setProps({ busy: true });
  await view.get('.nv-action').trigger('click');
  expect(view.emitted('act')).toEqual([['stop']]);
});
