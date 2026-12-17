// @vitest-environment jsdom
import { mount } from '@vue/test-utils'
import { expect, it } from 'vitest'
import { heroPortrait } from '../../side-battle/heroPortraits'
import HallCampfireScene from './HallCampfireScene.vue'

it('stages the four official full-body portraits, including with animations disabled', async () => {
  const scene = mount(HallCampfireScene, { props: { motion: true } })
  const variants = ['porteur', 'mina', 'thomas', 'mane-canon']
  const portraits = () => scene.findAll('svg image').map(image => image.attributes('href'))
  expect(portraits()).toEqual(variants.map(variant => heroPortrait(variant)?.figure))
  expect(scene.find('.campfire--still').exists()).toBe(false)

  await scene.setProps({ motion: false })
  expect(scene.find('.campfire--still').exists()).toBe(true)
  expect(portraits()).toEqual(variants.map(variant => heroPortrait(variant)?.figure))
})
