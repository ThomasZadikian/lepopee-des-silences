import { expect, test } from '@playwright/test';
import { palaceFixture } from './palaceFixture.mjs';

const feast = {
  version: 2, theme: 'fete', name: 'Fête', intensity: 3, notice: 'Les invités prennent place.',
  activity: 'Les invités rejoignent le buffet', history: [],
  nextStep: 'Poursuis jusqu’au Palier, puis rouvre L’Écho et choisis « Lire le registre ».',
  offers: [{ id: 'music', title: 'Le violoniste attend', hint: 'Le choix change l’ambiance du Hall, pas le parcours.',
    choices: [{ id: 'waltz', label: 'Demander une valse' }] }],
};

test('a finished side event does not remove the guidance for the active story', async ({ page }) => {
  const after = 'L’ambiance du Hall se met à jour. Aucun détour n’est nécessaire.';
  const f = await palaceFixture(page, { room: 'hall', ambience: feast, noWebGL: true,
    ambienceAfterChoice: { ...feast, offers: [], lastInteraction: after, history: ['La valse reprend.'] },
  });
  await page.goto(f.url);
  await page.getByRole('button', { name: /Humeur du Palais : Fête/ }).click();
  const echo = page.getByRole('dialog', { name: 'L’Écho du Palais' });
  await expect(echo.getByText('Le choix change l’ambiance du Hall, pas le parcours.')).toBeVisible();
  await echo.getByRole('button', { name: 'Demander une valse' }).click();
  await expect(echo.getByText(after)).toBeVisible();
  await expect(echo.getByText(feast.nextStep)).toBeVisible();
  await page.reload();
  await page.getByRole('button', { name: /Humeur du Palais : Fête/ }).click();
  await expect(echo.getByText(after)).toBeVisible();
  await expect(echo.getByText(feast.nextStep)).toBeVisible();
  expect(f.requests.filter(r => r.path.endsWith('/palace/interactions'))).toHaveLength(1);
  expect(f.pageErrors).toEqual([]);
});

test('an active vision explains how to return, including in reduced motion', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  const scene = {
    ...feast, theme: 'deuil', name: 'Deuil', traces: ['anomaly'],
    nextStep: 'Choisis « Revenir au Palais » ou « Passer la scène » pour reprendre la traversée.',
    offers: [{ id: 'vision', title: 'Le cinquième convive',
      choices: [{ id: 'finish', label: 'Revenir au Palais' }, { id: 'skip', label: 'Passer la scène' }] }],
  };
  const f = await palaceFixture(page, { room: 'palier', ambience: scene, noWebGL: true,
    ambienceAfterChoice: { ...scene, traces: [], offers: [], nextStep: null,
      lastInteraction: 'La vision est close. Tu peux reprendre ton chemin.' },
  });
  await page.goto(f.url);
  await page.getByRole('button', { name: /Humeur du Palais : Deuil/ }).click();
  const echo = page.getByRole('dialog', { name: 'L’Écho du Palais' });
  await expect(echo.getByText(scene.nextStep)).toBeVisible();
  await echo.getByRole('button', { name: 'Passer la scène' }).click();
  await expect(echo.getByText('La vision est close. Tu peux reprendre ton chemin.')).toBeVisible();
  await expect(echo.getByText(scene.nextStep)).toHaveCount(0);
  expect(f.pageErrors).toEqual([]);
});
