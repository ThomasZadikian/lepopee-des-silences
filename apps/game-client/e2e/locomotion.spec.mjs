import { expect, test } from '@playwright/test';
import { palaceFixture } from './palaceFixture.mjs';

test('Camp · huit directions, arrêt et réduction des animations', async ({page}) => {
  const fixture = await palaceFixture(page, {noWebGL:true});
  await page.route(/\/api\/v2\/traversal-availability$/, route=>route.fulfill({json:{enabled:true}}));
  await page.route(/\/api\/v2\/runs\/open\?/, route=>route.fulfill({json:{run:null}}));
  await page.goto('/palais');
  await page.locator('[data-mode-discover]').click();
  await page.getByRole('button',{name:'Nouvelle traversée'}).click();
  const figures = page.locator('.camp canvas[data-bearing]');
  await expect(figures).toHaveCount(5);
  await expect.poll(()=>figures.evaluateAll(canvases=>canvases.every(c=>
    c.getContext('2d').getImageData(0,0,c.width,c.height).data.some(v=>v>0)
  ))).toBe(true);
  const hero = page.locator('[data-hero="porteur"] canvas');
  const bearings = await hero.evaluate(async canvas=>{
    // One small step at a time, alternating opposites on the narrow arrival path.
    const frame = ()=>new Promise(resolve=>requestAnimationFrame(resolve));
    const result = [];
    await frame();
    for(const keys of ['d','q','z','s','zd','sq','zq','sd']){
      for(const key of keys) window.dispatchEvent(new KeyboardEvent('keydown',{key}));
      await frame();
      for(const key of keys) window.dispatchEvent(new KeyboardEvent('keyup',{key}));
      await frame();
      result.push(Number(canvas.dataset.bearing));
    }
    return result;
  });
  expect(bearings).toEqual([2,-2,3,0,4,-1,-4,1]);
  await page.emulateMedia({reducedMotion:'reduce'});
  expect(await hero.evaluate(async c=>{
    const frame = ()=>new Promise(resolve=>requestAnimationFrame(resolve));
    await frame();
    const snapshot = c.toDataURL();
    await frame();
    await frame();
    return snapshot === c.toDataURL();
  })).toBe(true);
  expect(fixture.pageErrors).toEqual([]);
});
