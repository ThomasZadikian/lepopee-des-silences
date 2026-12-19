import { expect, test } from '@playwright/test';

test('the real Hall renderer can orbit, approach the cart and walk back to its starting point', async ({ page }) => {
  const pageErrors = [];
  const mutations = [];
  page.on('pageerror', error => pageErrors.push(String(error)));
  page.on('request', request => {
    if (['POST', 'PATCH', 'PUT', 'DELETE'].includes(request.method())) mutations.push(request.url());
  });
  await page.goto('/prototype/hall-libre');
  const status = page.locator('.spatial-status');
  const merchant = page.locator('[data-spatial-anchor="merchant"]');
  await expect(page.locator('.spatial-canvas canvas')).toBeVisible();
  await expect(merchant).toBeEnabled();
  const entry = [await status.getAttribute('data-x'), await status.getAttribute('data-z')];

  const canvas = (await page.locator('.spatial-canvas canvas').boundingBox());
  const x = canvas.x + canvas.width * .52;
  const y = canvas.y + canvas.height * .56;
  await page.mouse.move(x, y);
  await page.mouse.down();
  await page.mouse.move(x + 76, y + 20, { steps: 8 });
  await page.mouse.up();
  await expect(status).toHaveAttribute('data-walking', 'false');
  await expect(status).toHaveText('Clique sur le sol ou choisis un repère.');

  // Actual floor hit, not a landmark shortcut.
  await page.mouse.click(x, y);
  await expect(status).toHaveText('Arrivée au point choisi.');
  expect([await status.getAttribute('data-x'), await status.getAttribute('data-z')]).not.toEqual(entry);

  await merchant.click();
  await expect(status).toContainText('Arrivée :');
  expect([await status.getAttribute('data-x'), await status.getAttribute('data-z')]).not.toEqual(entry);
  await page.getByRole('button', { name: 'Revenir à l’entrée' }).click();
  await expect(status).toHaveText('Arrivée : Entrée.');
  await expect(status).toHaveAttribute('data-x', entry[0]);
  await expect(status).toHaveAttribute('data-z', entry[1]);
  expect(pageErrors).toEqual([]);
  expect(mutations).toEqual([]);
});

test('reduced motion goes straight to the safe destination and stays in the renderer', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await page.goto('/prototype/hall-libre');
  const gate = page.locator('[data-spatial-anchor="threshold"]');
  await expect(gate).toBeEnabled();
  await gate.click();
  const status = page.locator('.spatial-status');
  await expect(status).toContainText('Arrivée :');
  await expect(status).toHaveAttribute('data-walking', 'false');
  await expect(page).toHaveURL(/prototype\/hall-libre$/);
  await expect(page.locator('.spatial-canvas canvas')).toBeVisible();
});
