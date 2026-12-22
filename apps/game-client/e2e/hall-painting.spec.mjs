import { expect, test } from '@playwright/test';
import { palaceFixture } from './palaceFixture.mjs';

test('the painted Hall frame leaves the map, camera and Tome interactive', async ({page}) => {
  await page.setViewportSize({width:1600,height:900});
  const fixture = await palaceFixture(page);
  await page.goto(fixture.url);
  const surface = page.getByRole('region', {name:/Carte du Hall/});
  const paper = page.locator('.hall-tableau-edge');
  await expect(surface).toHaveAttribute('data-renderer', 'diorama');
  await expect(surface).toHaveAttribute('data-map-view','wide');
  await expect(paper).toBeVisible();
  await expect(paper).toHaveCSS('pointer-events','none');
  await expect(paper).toHaveCSS('background-image',/^(?!none$)url\(/);
  const portrait = page.locator('.nv-team .nv-hero img').first();
  await expect.poll(async()=> (await portrait.boundingBox()).width).toBeGreaterThan(70);

  await page.getByRole('button',{name:'Suivre le Porteur · V'}).click();
  await expect(surface).toHaveAttribute('data-map-view','follow');
  await page.keyboard.press('v');
  await expect(surface).toHaveAttribute('data-map-view','wide');
  await page.getByRole('button',{name:'Carnet',exact:true}).click();
  await expect(page.getByRole('dialog',{name:'Carnet de la traversée'})).toBeVisible();
  await page.getByRole('button',{name:'Fermer le carnet'}).click();
  await surface.locator('canvas').click({position:{x:800,y:650}});
  await expect.poll(()=>fixture.requests.some(r=>r.path.endsWith('/commands')&&r.method==='POST')).toBe(true);
  expect(fixture.pageErrors).toEqual([]);
});

test('the Palier keeps its existing styling', async ({page}) => {
  await page.setViewportSize({width:1600,height:900});
  const fixture = await palaceFixture(page,{room:'palier'});
  await page.goto(fixture.url);
  await expect(page.locator('.spatial-surface')).toHaveAttribute('data-renderer','diorama');
  await expect(page.locator('.hall-tableau-edge')).toHaveCount(0);
  await expect.poll(async()=> (await page.locator('.nv-team .nv-hero img').first().boundingBox()).width).toBeLessThan(60);
  expect(fixture.pageErrors).toEqual([]);
});
