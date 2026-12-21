import { expect, test } from '@playwright/test';
import { palaceFixture } from './palaceFixture.mjs';

test('recrutement libre, fratrie inséparable et confirmation du seuil', async ({page}) => {
  test.setTimeout(160000);
  await page.emulateMedia({reducedMotion:'reduce'});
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
  await expect(page.locator('[aria-label="Ouvrir le menu de session"]')).toHaveCount(0);
  await expect(camp).toHaveCSS('letter-spacing','normal');
  const iria = camp.getByLabel('Voir Iria');
  await iria.hover();
  await expect(iria.locator('.label')).toHaveCSS('opacity','1');
  await expect(iria.locator('.label')).toHaveCSS('background-image',/^url/);
  expect(await iria.evaluate(el => getComputedStyle(el,'::before').borderBottomColor))
    .toBe('rgba(255, 220, 127, 0.53)');
  await camp.getByLabel('Quitter le camp').click();
  await expect(page.locator('[aria-label="Ouvrir le menu de session"]')).toBeVisible();
  await expect(start).toBeFocused();
  await start.click();
  await expect(camp).toBeVisible();
  await expect(camp.locator('[aria-pressed]')).toHaveAttribute('aria-pressed','true');
  await expect(camp.locator('.stage')).toHaveAttribute('data-view','wide');
  await camp.locator('.ruins').click();
  await expect(camp.locator('.notice')).toContainText('Groupe incomplet', {timeout:45000});
  await expect(camp.locator('dialog[open]')).toHaveCount(0);
  await camp.getByRole('button',{name:'Rejoindre Hizumi Mastore',exact:true}).click();
  await expect(camp.locator('output')).toHaveText('2 / 4',{timeout:45000});
  await camp.getByRole('button',{name:'Rejoindre Satyr Rastre',exact:true}).click();
  await expect(camp.locator('output')).toHaveText('4 / 4',{timeout:45000});
  await expect(camp.locator('.hero.recruit')).toHaveCount(0);
  await expect(camp.locator('div.hero')).toHaveCount(1);
  for(const name of ['Anselme','Iria','Silas','Nora','Basile']){
    await camp.getByLabel('Voir '+name).click();
    const dialog = camp.getByRole('dialog');
    await expect(dialog.getByRole('heading')).toHaveText(name);
    await expect(dialog.locator('.dialog-body')).toHaveCSS('border-top-color','rgba(203, 170, 105, 0.65)');
    await expect(dialog.locator('p')).toHaveCount(0);
    await expect.poll(()=>dialog.locator('img').evaluate(i=>i.naturalWidth)).toBeGreaterThan(0);
    await page.keyboard.press('Escape');
  }
  await camp.locator('.ruins').click();
  await expect(camp.getByRole('dialog')).toBeVisible({timeout:45000});
  await expect(camp.locator('div.hero')).toHaveCount(4);
  await camp.getByText('Rester au camp').click();
  await expect(camp.locator('div.hero')).toHaveCount(1);
  await camp.locator('.ruins').click();
  await camp.getByText('Entrer dans le temple').click();
  await expect(page.getByRole('region',{name:'Temple · prototype'})).toBeVisible();
  await expect(page.getByRole('heading',{name:/Abandonner la traversée/})).toHaveCount(0);
  expect(f.requests.filter(r=>r.method!=='GET' && r.path.startsWith('/api/v2/runs'))).toEqual([]);
  expect(f.pageErrors).toEqual([]);
});
