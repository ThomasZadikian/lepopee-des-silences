import { expect, test } from '@playwright/test';
import { palaceFixture } from './palaceFixture.mjs';

test('the first Hall micro-event loops nearby, resumes and leaves to the next node', async ({ page }) => {
  const f = await palaceFixture(page, { room: 'hall', servant: true });
  await page.goto(f.url);
  await expect(page.locator('.graph')).toHaveAttribute('data-renderer', 'diorama');
  await expect(page.locator('[data-hall-servant="loop"]')).toHaveCount(1);
  await page.screenshot({path: test.info().outputPath('plateau-sur-la-carte.png')});
  await page.getByRole('button', { name: /Voie .*Le plateau fêlé/ }).click();
  const scene = page.getByRole('dialog', { name:'Le plateau fêlé' });
  await expect(scene.getByText('PLACEHOLDER · ouverture')).toBeVisible();
  await expect(page.locator('[data-hall-servant="loop"]')).toHaveCount(0);
  await page.reload();
  await expect(scene.getByText('PLACEHOLDER · ouverture')).toBeVisible();
  await page.screenshot({path: test.info().outputPath('plateau-rencontre.png')});
  await scene.getByRole('button', { name:/L’aider à ramasser/ }).click();
  await expect(scene.getByText('PLACEHOLDER · réponse')).toBeVisible();
  await page.reload();
  await expect(scene.getByText('PLACEHOLDER · réponse')).toBeVisible();
  await scene.getByRole('button', { name:'Reprendre la traversée' }).click();
  await expect(scene).toHaveCount(0);
  await expect(page.locator('[data-route-option="node-b"]')).toBeEnabled();
  expect(f.requests.filter(r => r.path.endsWith('/current-event/choice'))).toHaveLength(1);
  expect(f.pageErrors).toEqual([]);
});

test('the fallback keeps a still servant and an actionable choice with motion reduced', async ({ page }) => {
  await page.emulateMedia({ reducedMotion:'reduce' });
  const f = await palaceFixture(page, { room:'hall', servant:true, noWebGL:true });
  await page.goto(f.url);
  await expect(page.locator('.graph')).toHaveAttribute('data-renderer','flat');
  await expect(page.locator('[data-hall-servant="still"]')).toHaveCount(1);
  await page.getByRole('button', { name:/Voie .*Le plateau fêlé/ }).click();
  await expect(page.getByRole('dialog', { name:'Le plateau fêlé' }).getByRole('button', { name:/Poursuivre/ })).toBeVisible();
  expect(f.pageErrors).toEqual([]);
});
