// @vitest-environment jsdom
import { mount } from '@vue/test-utils'
import { expect, it, vi } from 'vitest'
import PalaceEcho from './PalaceEcho.vue'
import { actorRow, cell, signFor, type PalaceView } from './palaceLife'
import { slots } from './palaceLayer'

const view: PalaceView = {
  version: 2, theme: 'deuil', name: 'Deuil', intensity: 3, notice: 'Cortège',
  activity: 'Le domestique attend', history: [],
  offers: [{ id: 'start', title: 'Les fleurs', choices: [{ id: 'accept', label: 'Aider' }] }],
}

it('maps the four companions without replacing unknown characters', () => {
  expect(['Le Porteur','Mina','Thomas','Mané','Élise'].map(actorRow)).toEqual([0,1,2,3,-1])
  expect(cell(15).backgroundPosition).toBe('100% 100%')
})

it('keeps the historic scene empty and skips reserved positions', () => {
  expect(slots(undefined, false, [])).toEqual([])
  expect(slots({...view, version: 3}, true, [])).toEqual([])
  const plan = slots(view, false, [])
  expect(plan).toHaveLength(4)
  expect(slots(view, false, plan)).toEqual([])
})

it('covers every room and intensity with valid atlas coordinates', () => {
  const themes = ['ordinaire','deuil','fete','melancolique','hostile','assoupi','curieux','bienveillant','oublie']
  expect(new Set(themes.map(signFor)).size).toBe(9)
  for (const theme of themes) for (const palier of [true,false]) for (const intensity of [1,2,3,4]) {
    const plan = slots({...view,theme,intensity},palier,[])
    expect(plan.length).toBeGreaterThan(0)
    expect(plan.every(p => p.tile >= 0 && p.tile <= 15)).toBe(true)
  }
})

it('sends only an offered choice and reuses the request id on retry', async () => {
  const wrapper = mount(PalaceEcho, { props: { view, instance: 'hall', members: [], motion: false,
    revision: 1, loading: false, blocked: false }, global: {stubs: { teleport: true }} })
  try {
    const dialog = wrapper.get('dialog').element as HTMLDialogElement
    dialog.showModal = vi.fn()
    await wrapper.get('.echo-trigger').trigger('click')
    await wrapper.get('section button').trigger('click')
    await wrapper.get('section button').trigger('click')
    const events = wrapper.emitted('decide')!
    expect(events[0]).toEqual(['start','accept',expect.any(String)])
    expect(events[0]).toEqual(events[1])
    await wrapper.setProps({loading:true})
    expect(wrapper.get('section button').attributes('disabled')).toBeDefined()
  } finally { wrapper.unmount() }
})
