// @vitest-environment jsdom
import { mount } from '@vue/test-utils'
import { expect, it, vi } from 'vitest'
import PalaceEcho from './PalaceEcho.vue'
import { actorRow, cell, signFor, type PalaceView } from './palaceLife'
import { encounter, frameFor, routeFor, themes } from './choreography'
import { signals, enqueue } from './notifications'

const view: PalaceView = {
  version: 2, theme: 'deuil', name: 'Deuil', intensity: 3, notice: 'Cortège',
  activity: 'Le domestique attend', history: [],
  offers: [{ id: 'start', title: 'Les fleurs', choices: [{ id: 'accept', label: 'Aider' }] }],
}

it('maps the four companions without replacing unknown characters', () => {
  expect(['Le Porteur','Mina','Thomas','Mané','Élise'].map(actorRow)).toEqual([0,1,2,3,-1])
  expect(cell(15).backgroundPosition).toBe('100% 100%')
})

it('tests complete paths and keeps actors apart for the entire encounter', () => {
  for (const palier of [true,false]) for (const side of [-1,1]) {
    const obstacle = {x:side*8.6,z:0}
    const route = routeFor([obstacle],side,palier)!
    for (let t=0;t<23;t+=.1) {
      const pair = encounter(route,t)
      expect(pair.partner-pair.z).toBeGreaterThan(1.2)
      expect(Math.hypot(route.x-obstacle.x,pair.z)).toBeGreaterThan(1.9)
      if (pair.transfer) expect(pair.gesture).toBe(true)
    }
    expect(encounter(route,7).transfer).toBe(true)
    expect(encounter(route,23).z).toBe(route.start)
    expect(routeFor([-5,-2,0,2,5].map(z=>({...obstacle,z})),side,palier)).toBeNull()
  }
})
it('maps all bearings to a supported frame and all states to distinct symbols',()=>{
  expect(new Set(['ordinaire',...themes].map(signFor)).size).toBe(9)
  for(let i=0;i<8;i++) expect(frameFor(i*Math.PI/4,1,2).row).toBeLessThan(5)
})
it('prioritizes a conversation, drops expired offers and deduplicates messages',()=>{
  const active = {...view,offers:['fire','end','witness','anomaly'].map(id=>({id,title:id,choices:[]}))}
  const messages = signals(active,'hall',undefined)
  const pending = enqueue(messages,messages,active)
  expect(pending).toHaveLength(3)
  expect(pending[0]?.offer).toBe('fire')
  expect(enqueue(pending,[],view)).toEqual([])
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

it('names even the ordinary mood and distinguishes the available interactions', async () => {
  const ordinary = { ...view, theme: 'ordinaire', name: 'Ordinaire', offers: [] };
  const wrapper = mount(PalaceEcho, { props: { view: ordinary, instance: 'hall', members: [],
    motion: false, revision: 1, loading: false, blocked: false }, global: { stubs: { teleport: true } } });
  try {
    expect(wrapper.get('.echo-trigger').text()).toContain('Ordinaire');
    expect(wrapper.get('.echo-trigger').attributes('aria-label')).toBe('Humeur du Palais : Ordinaire');
    await wrapper.setProps({ view });
    expect(wrapper.get('.echo-trigger').attributes('aria-label')).toBe('Humeur du Palais : Deuil, 1 interaction disponible');
  } finally { wrapper.unmount(); }
});
