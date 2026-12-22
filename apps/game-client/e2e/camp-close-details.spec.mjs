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
  await expect(camp.locator('.stage')).toHaveAttribute('aria-busy','false');
  const atmosphere = camp.locator('[data-atmosphere=camp]');
  await expect(atmosphere).toHaveCSS('pointer-events','none');
  await expect(atmosphere.locator('i')).toHaveCSS('transform', 'none');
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

  await page.keyboard.press('v');
  await expect(crystals).toHaveCount(0);
  await page.keyboard.press('v');
  await expect(crystals).toHaveCount(2);
  await page.keyboard.press('v');
  await expect(camp.locator('.stage')).toHaveAttribute('data-view','wide');
  await expect(crystals).toHaveCount(0);
  expect(fixture.pageErrors).toEqual([]);
});

test('le voile du camp ne bouge qu’en vue suivie et ne bloque pas la carte', async ({page}) => {
  const fixture = await palaceFixture(page, {noWebGL:true});
  await page.route(/\/api\/v2\/traversal-availability$/, route => route.fulfill({json:{enabled:true}}));
  await page.route(/\/api\/v2\/runs\/open\?/, route => route.fulfill({json:{run:null}}));
  await page.goto('/palais');
  await page.locator('[data-mode-discover]').click();
  await page.getByRole('button',{name:'Nouvelle traversée'}).click();

  const camp = page.getByRole('region',{name:'Camp des fouilles'});
  await expect(camp.locator('.stage')).toHaveAttribute('aria-busy','false');
  const layer = camp.locator('[data-atmosphere=camp] i');
  const rest = 'matrix(1, 0, 0, 1, 0, 0)';
  await expect(layer).toHaveCSS('transform',rest);
  await page.keyboard.press('v');
  await expect(layer).not.toHaveCSS('transform',rest);

  const walker = camp.locator('.hero[data-hero=porteur]');
  await expect.poll(() => walker.evaluate(el=>Number(el.style.getPropertyValue('--actor-scale')))).toBe(1);
  const start = await walker.getAttribute('style');
  await page.keyboard.down('ArrowUp');
  try {
    await expect.poll(() => walker.getAttribute('style')).not.toBe(start);
  } finally {
    await page.keyboard.up('ArrowUp');
  }
  expect(await walker.evaluate(el=>Number(el.style.getPropertyValue('--actor-scale')))).toBe(1);
  await page.keyboard.press('v');
  await expect(layer).toHaveCSS('transform',rest);
  expect(fixture.pageErrors).toEqual([]);
});
