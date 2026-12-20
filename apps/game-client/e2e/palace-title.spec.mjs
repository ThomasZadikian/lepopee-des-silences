import { expect, test } from '@playwright/test';
import { palaceFixture } from './palaceFixture.mjs';

test('title separates modes and preserves a saved traversal', async ({ page }) => {
  const fixture = await palaceFixture(page, { noWebGL: true });
  const writes = [];
  await page.route(/\/api\/v2\/traversal-availability$/, route =>
    route.fulfill({ json: { enabled: true, message: null } }));
  await page.route(/\/api\/v2\/runs\/open\?/, route =>
    route.fulfill({ json: { run: {
      id: fixture.runId, seed: 'AUBE', status: 'Active', mode: 'Normal', currentRoomNumber: 1,
    } } }));
  page.on('request', request => {
    if (request.method() !== 'GET' && /\/api\/v2\/runs(?:\/|$)/.test(new URL(request.url()).pathname)) writes.push(request.url());
  });

  await page.goto('/palais');
  const accueil = page.getByRole('heading', { name: 'Le Tome des Silences' });
  await expect(accueil).toBeVisible();
  await expect(page.locator('.threshold-screen')).toHaveCSS('background-image', /nocturne-night/);
  await expect(page.getByRole('button', { name: 'Scénario' })).toBeDisabled();
  const mode = page.getByRole('button', { name: 'Infinite Way', exact: true });
  await mode.focus();
  await page.keyboard.press('Enter');
  await expect(page.getByRole('heading', { name: 'Infinite Way' })).toBeFocused();
  const resume = page.getByRole('button', { name: 'Reprendre la traversée' });
  await expect(resume).toBeEnabled();

  await page.getByRole('button', { name: 'Nouvelle traversée' }).click();
  await expect(page.getByRole('heading', { name: /Abandonner la traversée/ })).toBeVisible();
  await page.getByRole('button', { name: 'Annuler' }).click();
  await page.getByRole('button', { name: 'Retour à l’accueil' }).click();
  await expect(accueil).toBeVisible();
  await expect(mode).toBeFocused();
  expect(writes).toEqual([]);

  await mode.click();
  await resume.click();
  await expect(page).toHaveURL(new RegExp('/run/' + fixture.runId + '/hall$'));
  await expect(page.locator('video')).toHaveCount(0);
  // Reopening the existing spatial session is expected; creating or abandoning never is.
  expect(writes.every(url => new URL(url).pathname.endsWith('/spatial/session'))).toBe(true);
  expect(fixture.pageErrors).toEqual([]);
});
