// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { expect, it } from 'vitest';
import DepthInspector from './DepthInspector.vue';
import { piece } from './scenery';

it('previews and resets numeric depth without changing the route footprint', async () => {
  const shape = {ellipse: [0,-5,12,8]} as const;
  const props = {
    pieces: [
      piece('tent','big-body','canvas',110,400,200,150,{footprint:shape,depth:-10}),
      piece('canopy','ferns','foreground',140,430,121,90,{depth:'front',flip:true}),
      piece('box','box','luggage',155,430,45,43,{footprint:{polygon:[0,0,20,0,20,12,0,12]}}),
    ],
    width: 900, height: 500, actor: {x: 150,y: 380},
  };
  const wrapper = mount(DepthInspector,{props});
  expect(wrapper.text()).toContain('seuil 390.0 · derrière');
  expect(wrapper.get('ellipse').attributes('rx')).toBe('12');
  expect(wrapper.get('polygon').attributes('points')).toBe('0 0 20 0 20 12 0 12');
  expect(wrapper.get('line').attributes('y1')).toBe('390');
  await wrapper.get('input').setValue('');
  expect(wrapper.emitted('preview')).toBeUndefined();
  await wrapper.get('input').setValue('12.5');
  expect(wrapper.emitted('preview')).toEqual([['tent',12.5]]);
  await wrapper.get('button').trigger('click');
  expect(wrapper.emitted('preview')).toEqual([['tent',12.5],['tent',undefined]]);
  expect(props.pieces[0]!.footprint).toEqual(shape);
  await wrapper.setProps({actor:{x:150,y:450}});
  expect(wrapper.text()).toContain('seuil 390.0 · devant');
  await wrapper.get('select').setValue('canopy');
  expect(wrapper.text()).toContain('front');
  expect(wrapper.find('input').exists()).toBe(false);
  await wrapper.setProps({pieces:[]});
  expect(wrapper.find('line').exists()).toBe(false);
  wrapper.unmount();
});
