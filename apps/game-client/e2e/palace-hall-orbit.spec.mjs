import { expect, test } from '@playwright/test';
import { palaceFixture } from './palaceFixture.mjs';


test('La caméra tourne sans déplacer les quatre héros',async ({page})=>{
  const f=await palaceFixture(page);
  const paintedArt = [];
  page.on('response', response => {
    const file = new URL(response.url()).pathname.match(/\/(colonne|applique|flammes|socle-pierre|socle-angle|socle-ornement|pierre-flottante)(?:-[^/]+)?\.webp$/)?.[1];
    if (file && response.ok()) paintedArt.push(file);
  });
  await page.goto(f.url);
  await expect(page.locator('.spatial-surface')).toHaveAttribute('data-renderer','diorama');
  await expect.poll(() => [...new Set(paintedArt)].sort()).toEqual(['applique', 'colonne', 'flammes', 'pierre-flottante', 'socle-angle', 'socle-ornement', 'socle-pierre']);
  for(const name of ['Tourner à gauche','Tourner à droite','Recentrer la caméra']) {
    await page.getByRole('button',{name}).click();
    await expect(page.locator('.nv-hero')).toHaveCount(4);
    await expect(page.locator('.spatial-canvas canvas').first()).toBeVisible();
  }
  expect(f.requests.filter(r=>r.path.endsWith('/commands'))).toEqual([]);
  expect(f.pageErrors).toEqual([]);
});
