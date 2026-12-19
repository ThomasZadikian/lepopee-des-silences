import { expect, test } from '@playwright/test';
import { palaceFixture } from './palaceFixture.mjs';

test('the Hall keeps its entrance and the four opening choices when the camera orbits', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  const ambience = { version: 2, theme: 'deuil', name: 'Deuil', intensity: 3,
    notice: 'Les lys du Palais.', activity: 'Le domestique attend', history: [], offers: [] };
  const f = await palaceFixture(page, { room: 'hall', ambience, denseHall: true });
  await page.goto(f.url);
  await expect(page.locator('.graph')).toHaveAttribute('data-renderer', 'diorama');
  const start = page.locator('.route-overlay .point.active');
  const x = () => start.evaluate(node => Number.parseFloat(node.style.left));
  const frontX = await x();
  const choiceIds = () => page.locator('.route-overlay button[data-map-node]').evaluateAll(nodes =>
    nodes.map(node => node.dataset.mapNode));
  const initialChoices = await choiceIds();
  expect(initialChoices).toHaveLength(4);
  await page.screenshot({path:test.info().outputPath('hall-entree-face.png')});

  const right = page.getByRole('button', { name: 'Tourner à droite' });
  const left = page.getByRole('button', { name: 'Tourner à gauche' });
  for (let i=0; i<4; i++) await right.click();
  await expect.poll(async () => Math.abs(await x() - frontX)).toBeGreaterThan(12);
  await expect(page.locator('.graph')).toHaveAttribute('data-renderer', 'diorama');
  expect(await choiceIds()).toEqual(initialChoices);
  await page.screenshot({path:test.info().outputPath('hall-entree-de-cote.png')});

  for (let i=0; i<4; i++) await left.click();
  await expect.poll(async () => Math.abs(await x() - frontX)).toBeLessThan(0.5);
  expect(await choiceIds()).toEqual(initialChoices);
  expect(f.requests.filter(r => r.method === 'POST' && r.path.endsWith('/enter'))).toHaveLength(0);
  expect(f.pageErrors).toEqual([]);
});
