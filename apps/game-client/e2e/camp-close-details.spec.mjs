import { expect, test } from '@playwright/test';
import { palaceFixture } from './palaceFixture.mjs';

test('le camp révèle deux cristaux dorés en suivi et les masque en vue d’ensemble', async ({page}) => {
  await page.emulateMedia({reducedMotion:'reduce'});
  const fixture = await palaceFixture(page, {noWebGL:true});
  await page.route(/\/api\/v2\/traversal-availability$/, route => route.fulfill({json:{enabled:true}}));
  await page.route(/\/api\/v2\/runs\/open\?/, route => route.fulfill({json:{run:null}}));
  await page.goto('/palais');
  await page.locator('[data-mode-discover]').click();
  await page.getByRole('button',{name:'Nouvelle traversée'}).click();

  const camp = page.getByRole('region',{name:'Camp des fouilles'});
  const crystals = camp.getByRole('img',{name:'Cristal doré',exact:true});
  await expect(camp.locator('.stage')).toHaveAttribute('data-view','wide');
  await expect(crystals).toHaveCount(0);

  await page.keyboard.press('v');
  await expect(camp.locator('.stage')).toHaveAttribute('data-view','follow');
  await expect(crystals).toHaveCount(2);
  for (const crystal of await crystals.all()) {
    await expect(crystal).toBeInViewport();
    await expect(crystal).toHaveCSS('pointer-events','none');
  }

  await camp.getByRole('button',{name:'Vue d’ensemble'}).click();
  await expect(crystals).toHaveCount(0);
  await camp.getByRole('button',{name:'Suivre le Porteur'}).click();
  await expect(crystals).toHaveCount(2);
  await page.keyboard.press('v');
  await expect(camp.locator('.stage')).toHaveAttribute('data-view','wide');
  await expect(crystals).toHaveCount(0);
  expect(fixture.pageErrors).toEqual([]);
});
