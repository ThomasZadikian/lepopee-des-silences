import { expect, test } from '@playwright/test';
import { palaceFixture } from './palaceFixture.mjs';

for (const room of ['hall', 'palier']) {
  test('Palais vivant · ' + room, async ({ page }) => {
    const ambience = {
      version: 2, theme: 'deuil', name: 'Deuil', intensity: 3, notice: 'Les lys du Palais.',
      activity: 'Le domestique attend', history: [],
      offers: [{ id: 'seat', title: 'Un fauteuil reste vide', choices: [{ id: 'leave', label: 'Déposer les lys' }] }],
    };
    const f = await palaceFixture(page, {room, ambience});
    await page.goto(f.url);
    await expect(page.locator('.graph')).toHaveAttribute('data-renderer', 'diorama');
    await page.locator('.echo-trigger').click();
    const dialog = page.getByRole('dialog', { name: 'L’Écho du Palais' });
    await expect(dialog.locator('.hero')).toHaveCount(4);
    await page.screenshot({path:test.info().outputPath(room + '.png')});
    await dialog.getByText('Déposer les lys').click();
    await expect(dialog.getByText('Un lys reste sur le fauteuil.')).toBeVisible();
    await page.keyboard.press('Escape');
    await expect(dialog).toBeHidden();
    expect(f.requests.filter(r => r.path.endsWith('/palace/interactions'))).toHaveLength(1);
    expect(f.pageErrors).toEqual([]);
  });
}
