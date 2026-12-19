import { expect, test } from '@playwright/test';
import { palaceFixture } from './palaceFixture.mjs';

test('the first Hall micro-event loops nearby, resumes and leaves to the next node', async ({ page }) => {
  const f = await palaceFixture(page, { room: 'hall', servant: true, servantHistory: [
    { npcKey: 'servant', choice: 'report', occurredAtUtc: null, sourceRunStartedAtUtc: '2026-12-15T13:00:00Z',
      source: 'historical', runId: 'old-fixture-run' },
  ] });
  await page.goto(f.url);
  await expect(page.locator('.graph')).toHaveAttribute('data-renderer', 'diorama');
  await expect(page.locator('[data-hall-servant="loop"]')).toHaveCount(1);
  await page.screenshot({path: test.info().outputPath('plateau-sur-la-carte.png')});
  await page.getByRole('button', { name: /Voie .*Le plateau fêlé/ }).click();
  const scene = page.getByRole('dialog', { name:'Le plateau fêlé' });
  await expect(scene.getByText(/Vous n’avez pas vu l’enveloppe/)).toBeVisible();
  await expect(scene.getByText(/La dernière fois a suffi/)).toBeVisible();
  await expect(page.locator('[data-hall-servant="loop"]')).toHaveCount(0);
  await page.reload();
  await expect(scene.getByText(/Vous n’avez pas vu l’enveloppe/)).toBeVisible();
  await expect(page.locator('.graph')).toHaveAttribute('data-renderer', 'diorama');
  await page.screenshot({path: test.info().outputPath('plateau-rencontre.png')});
  await scene.getByRole('button', { name:/L’aider discrètement/ }).click();
  await expect(scene.getByText('PLACEHOLDER · réponse')).toBeVisible();
  await expect(scene.getByText(/50 éclats du Palais/)).toBeVisible();
  await expect(scene.getByText(/\+2 % de dégâts infligés/)).toBeVisible();
  await page.reload();
  await expect(scene.getByText('PLACEHOLDER · réponse')).toBeVisible();
  await scene.getByRole('button', { name:'Journal · Relations' }).click();
  await expect(scene).toHaveCount(0);
  const relations = page.getByRole('region', { name:'Relations du Palais' });
  await expect(relations.getByText('Reconnaissante, mais prudente', { exact: true })).toBeVisible();
  await expect(relations.getByText(/sans révéler l’enveloppe/)).toBeVisible();
  await expect(relations.getByText(/Ancienne traversée/)).toBeVisible();
  await page.screenshot({path: test.info().outputPath('relations-en-jeu.png')});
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
  const scene = page.getByRole('dialog', { name:'Le plateau fêlé' });
  await expect(scene.getByRole('button', { name:/Ignorer la rencontre/ })).toBeVisible();
  await scene.getByRole('button', { name:/La regarder sans rien dire/ }).click();
  await expect(scene.getByText(/il suffit de les lui rendre/)).toBeVisible();
  await expect(scene.getByText(/25 éclats du Palais/)).toBeVisible();
  await expect(scene.getByText(/−50 % de dégâts/)).toBeVisible();
  expect(f.pageErrors).toEqual([]);
});

test('reporting plays the exchange and then removes the servant without resubmitting', async ({ page }) => {
  const f = await palaceFixture(page, { room:'hall', servant:true, noWebGL:true });
  await page.goto(f.url);
  await page.getByRole('button', { name:/Voie .*Le plateau fêlé/ }).click();
  const scene = page.getByRole('dialog', { name:'Le plateau fêlé' });
  await scene.getByRole('button', { name:/Prévenir le Majordome/ }).click();
  await expect(page.locator('[data-hall-servant="arrival"]')).toHaveCount(1);
  await expect(scene.getByText(/PLACEHOLDER · le Majordome/)).toBeVisible();
  await expect(scene.getByText(/PLACEHOLDER · la servante/)).toBeVisible();
  await scene.getByRole('button', { name:'Continuer', exact:true }).click();
  await expect(page.locator('[data-hall-servant="vanish"]')).toHaveCount(1);
  await expect(scene.getByText(/Un Porteur de Plateau passe sa première action/)).toBeVisible();
  await expect(page.locator('[data-hall-servant="done"]')).toHaveCount(1);
  expect(f.requests.filter(r => r.path.endsWith('/current-event/choice'))).toHaveLength(1);
  expect(f.pageErrors).toEqual([]);
});
