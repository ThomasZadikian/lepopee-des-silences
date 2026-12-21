import { expect, test } from '@playwright/test';
import { palaceFixture } from './palaceFixture.mjs';

test('prologue facultatif, cinq conversations et confirmation du seuil', async ({page}) => {
  test.skip(process.env.VITE_CAMP_PREVIEW !== '1', 'Aperçu du scénario désactivé');
  const f = await palaceFixture(page, { noWebGL:true });
  await page.route(/\/api\/v2\/traversal-availability$/, route => route.fulfill({ json:{ enabled:true } }));
  await page.route(/\/api\/v2\/runs\/open\?/, route => route.fulfill({ json:{ run:{
    id:f.runId, seed:'AUBE', status:'Active', mode:'Normal', currentRoomNumber:1,
  } } }));
  await page.goto('/palais');
  await page.locator('[data-mode-discover]').click();
  const start = page.getByRole('button', {name:'Nouvelle traversée'});
  await start.click();
  const camp = page.locator('.camp');
  await expect(camp).toBeVisible();
  await camp.getByLabel('Quitter le camp').click();
  await expect(start).toBeFocused();
  await start.click();
  await expect(camp).toBeVisible();
  await page.keyboard.press('v');
  await expect(camp.locator('[aria-pressed]')).toHaveAttribute('aria-pressed','true');
  await page.keyboard.press('v');
  for(const name of ['Anselme','Iria','Silas','Nora','Basile']){
    await camp.getByLabel('Parler à '+name).click();
    const dialog = camp.getByRole('dialog');
    await expect(dialog.getByRole('heading')).toHaveText(name);
    await expect(dialog.locator('p')).toHaveText('PLACEHOLDER');
    await expect.poll(()=>dialog.locator('img').evaluate(i=>i.naturalWidth)).toBeGreaterThan(0);
    await page.keyboard.press('Escape');
  }
  await camp.locator('.ruins').click();
  await camp.getByText('Rester au camp').click();
  await page.keyboard.press('e');
  await camp.getByText('Franchir le seuil').click();
  await expect(page.getByRole('heading',{name:/Abandonner la traversée/})).toBeVisible();
  expect(f.requests.filter(r=>r.method!=='GET' && r.path.startsWith('/api/v2/runs'))).toEqual([]);
  expect(f.pageErrors).toEqual([]);
});
