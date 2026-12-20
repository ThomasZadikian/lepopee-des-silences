import { expect,test } from '@playwright/test'
import { readFileSync } from 'node:fs'
import { palaceFixture } from './palaceFixture.mjs'

const catalogue = JSON.parse(readFileSync(new URL('../../../services/catalog/src/Leds.Catalog.Domain/Gameplay/Palace.v2.json', import.meta.url)))
for (const state of catalogue) for (const room of ['hall','palier']) {
  test('Palais vivant ' + state.id + ' ' + room, async ({page}) => {
    const ambience = {version:2, theme:state.id,name:state.name,notice:state.notice,
      activity:state[room],intensity:4,offers:[],history:[],traces:[]}
    const broken = [], painted = new Set()
    page.on('response', r => {
      if (r.status() >= 400 && r.url().includes('.webp')) broken.push(r.url())
      const name = new URL(r.url()).pathname.match(/\/(flammes|socle-pierre|socle-angle|socle-ornement)(?:-[^/]+)?\.webp$/)?.[1]
      if (name && r.ok()) painted.add(name)
    })
    const fixture = await palaceFixture(page,{room,ambience})
    await page.addInitScript(()=>localStorage.setItem('iw.palace.quiet','true'))
    await page.goto(fixture.url)
    await expect(page.locator('.spatial-surface')).toHaveAttribute('data-renderer','diorama',{timeout:35000})
    await expect(page.locator('.nv-room')).toBeEnabled()
    await page.waitForLoadState('networkidle')
    await page.evaluate(()=>new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(()=>resolve()))))
    await page.screenshot({path:test.info().outputPath(room+'-'+state.id+'.png')})
    expect([...painted].sort()).toEqual(['flammes', 'socle-angle', 'socle-ornement', 'socle-pierre'])
    expect(broken).toEqual([])
    expect(fixture.pageErrors).toEqual([])
  })
}
