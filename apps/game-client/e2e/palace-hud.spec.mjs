import { expect, test } from '@playwright/test';
import { palaceFixture } from './palaceFixture.mjs';

const ordinary = {
  version: 2, theme: 'ordinaire', name: 'Ordinaire', intensity: 1,
  notice: 'Le service a repris.', activity: 'Le domestique attend', history: [], offers: [],
};

test('shows the mood next to the room title and keeps controls readable after zoom', async ({ page }) => {
  const f = await palaceFixture(page, { room: 'hall', ambience: ordinary, denseHall: true });
  await page.goto(f.url);
  await expect(page.locator('.graph')).toHaveAttribute('data-renderer', 'diorama');
  const title = page.locator('.run-way .room-title');
  await expect(title.getByRole('heading', { name: 'Hall du Palais' })).toBeVisible();
  const mood = title.getByRole('button', { name: /Humeur du Palais : Ordinaire/ });
  await expect(mood).toBeVisible();
  await page.screenshot({path:test.info().outputPath('hall-ouverture.png')});
  await page.getByRole('button', { name: 'Zoomer', exact: true }).click({ clickCount: 2 });
  await expect(mood).toBeVisible();
  const backdrops = await page.evaluate(() => ['.nocturne-hero', '.run-way .room-title', '.run-way > .route-preview', '.orbit-controls'].map(selector =>
    getComputedStyle(document.querySelector(selector)).backgroundImage));
  expect(backdrops.every(value => value.includes('linear-gradient'))).toBe(true);
  const clippedNames = await page.locator('.nocturne-hero-line strong').evaluateAll(names =>
    names.filter(name => name.scrollWidth > name.clientWidth).map(name => name.textContent));
  expect(clippedNames).toEqual([]);
  await page.screenshot({path:test.info().outputPath('hall-zoom.png')});
  await mood.click();
  const dialog = page.getByRole('dialog', { name: 'L’Écho du Palais' });
  await expect(dialog.getByRole('heading', { name: 'Ordinaire' })).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(dialog).toBeHidden();
  await page.getByRole('button', { name: 'Masquer l’interface' }).click();
  await expect(mood).toBeHidden();
  await page.keyboard.press('Escape');
  await expect(mood).toBeVisible();
  expect(f.pageErrors).toEqual([]);
});

test('legacy saves without server ambience are not shown a made-up mood', async ({ page }) => {
  const f = await palaceFixture(page, { room: 'hall', noWebGL: true });
  await page.goto(f.url);
  await expect(page.getByRole('heading', { name: 'Hall du Palais' })).toBeVisible();
  await expect(page.locator('.echo-trigger')).toHaveCount(0);
  expect(f.pageErrors).toEqual([]);
});

test('exposes an available event and opens it without WebGL', async ({ page }) => {
  const ambience = { ...ordinary, theme: 'deuil', name: 'Deuil', offers: [
    { id: 'seat', title: 'Un fauteuil reste vide', choices: [{ id: 'leave', label: 'Déposer les lys' }] },
  ] };
  const f = await palaceFixture(page, { room: 'palier', noWebGL: true, ambience });
  await page.goto(f.url);
  const mood = page.getByRole('button', { name: /Humeur du Palais : Deuil.*1 interaction disponible/ });
  await expect(mood).toBeVisible();
  await mood.click();
  await page.getByRole('button', { name: 'Déposer les lys' }).click();
  await expect(page.getByText('Un lys reste sur le fauteuil.')).toBeVisible();
  expect(f.requests.filter(r => r.path.endsWith('/palace/interactions'))).toHaveLength(1);
  expect(f.pageErrors).toEqual([]);
});
