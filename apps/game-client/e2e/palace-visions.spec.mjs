import { expect,test } from '@playwright/test'
import { palaceFixture } from './palaceFixture.mjs'
import { readFileSync } from 'node:fs'

const catalogue = JSON.parse(readFileSync(new URL('../../../services/catalog/src/Leds.Catalog.Domain/Gameplay/Palace.v2.json', import.meta.url)))
for (const state of catalogue) {
  test('Palais vivant · vision sans WebGL · '+state.id, async ({page})=>{
    await page.emulateMedia({reducedMotion:'reduce'})
    const ambience = {version:2,theme:state.id,name:state.name,notice:state.notice,
      activity:state.hall,intensity:1,history:[state.scene],traces:['anomaly'],
      offers:[{id:'vision',title:state.anomaly,choices:[{id:'finish',label:'Revenir au Palais'}]}]}
    const f=await palaceFixture(page,{room:'hall',noWebGL:true,ambience})
    await page.goto(f.url)
    await expect(page.locator('.spatial-surface')).toHaveAttribute('data-renderer','accessible')
    await page.locator('.nv-room').click()
    await expect(page.locator('.vision i').first()).toBeVisible()
    await expect(page.locator('.vision')).not.toHaveClass(/playing/)
    await expect(page.locator('.vision i')).toHaveCount(state.id==='deuil'?5:state.id==='fete'?3:state.id==='melancolique'?2:1)
    await page.getByText('Revenir au Palais',{exact:true}).click()
    await expect(page.locator('.vision')).toHaveCount(0)
    expect(f.requests.find(r=>r.path.endsWith('/palace/choices')).body).toMatchObject({offerId:'vision',choiceId:'finish',expectedRunRevision:1})
    expect(f.pageErrors).toEqual([])
  })
}
