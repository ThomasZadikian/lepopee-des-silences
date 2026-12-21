import { expect, test } from '@playwright/test';
import { palaceFixture } from './palaceFixture.mjs';


for (const room of ['hall','palier']) {
  test('Reprendre directement dans la salle · '+room, async ({page}) => {
    const f = await palaceFixture(page,{room,noWebGL:true});
    await page.goto('/run/'+f.runId);
    await expect(page).toHaveURL(new RegExp('/'+room+'$'));
    await expect(page.locator('.nv-room')).toContainText(room==='hall'?'Hall':'Palier');
    await page.reload();
    await expect(page.locator('.nv-hero')).toHaveCount(4);
    expect(f.requests.some(r=>r.path.includes('/nodes/'))).toBe(false);
    expect(f.pageErrors).toEqual([]);
  });
}
test('Une ancienne sauvegarde conserve ses données sans ouvrir de carte', async ({page}) => {
  const f = await palaceFixture(page,{archive:true});
  await page.goto('/run/'+f.runId);
  await expect(page.getByText(/Sa sauvegarde est conservée/)).toBeVisible();
  await expect(page.getByRole('button',{name:'Retour à l’accueil'})).toBeVisible();
  expect(f.requests.filter(r=>r.path.includes('/runs/') && r.method!=='GET')).toEqual([]);
  expect(f.pageErrors).toEqual([]);
});
