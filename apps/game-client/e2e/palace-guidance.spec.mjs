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
  await page.getByRole('button', { name: /Humeur du Palais : Fête.*Écho du Palais/ }).click();
  const echo = page.getByRole('dialog', { name: 'L’Écho du Palais' });
  await expect(echo.getByText('Le choix change l’ambiance du Hall, pas le parcours.')).toBeVisible();
  await echo.getByRole('button', { name: 'Demander une valse' }).click();
  await expect(echo.getByText(after)).toBeVisible();
  await expect(echo.getByText(feast.nextStep)).toBeVisible();
  await page.reload();
  await page.getByRole('button', { name: /Humeur du Palais : Fête.*Écho du Palais/ }).click();
  await expect(echo.getByText(after)).toBeVisible();
  await expect(echo.getByText(feast.nextStep)).toBeVisible();
  expect(f.requests.filter(r => r.path.endsWith('/palace/choices'))).toHaveLength(1);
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
  await page.getByRole('button', { name: /Humeur du Palais : Deuil.*Écho du Palais/ }).click();
  const echo = page.getByRole('dialog', { name: 'L’Écho du Palais' });
  await expect(echo.getByText(scene.nextStep)).toBeVisible();
  await echo.getByRole('button', { name: 'Passer la scène' }).click();
  await expect(echo.getByText('La vision est close. Tu peux reprendre ton chemin.')).toBeVisible();
  await expect(echo.getByText(scene.nextStep)).toHaveCount(0);
  expect(f.pageErrors).toEqual([]);
});

test('resolving a story step updates the next step beside the new choice', async ({ page }) => {
  const prior = 'Dépose les lys pour accéder au registre.';
  const next = 'Choisis « Lire le registre » pour conclure le récit.';
  const scene = {
    ...feast, theme: 'deuil', name: 'Deuil', nextStep: prior,
    offers: [{ id: 'late', title: 'Une place pour les lys',
      choices: [{ id: 'leave', label: 'Déposer les lys' }] }],
  };
  const f = await palaceFixture(page, { room: 'palier', ambience: scene, noWebGL: true,
    ambienceAfterChoice: { ...scene, nextStep: next, offers: [
      { id: 'end', title: 'Le registre attend', choices: [{ id: 'read', label: 'Lire le registre' }] },
    ] },
  });
  await page.goto(f.url);
  await page.getByRole('button', { name: /Humeur du Palais : Deuil.*Écho du Palais/ }).click();
  const quests = page.getByRole('dialog', { name: 'L’Écho du Palais' })
    .getByRole('region', { name: 'Interactions du Palais' });
  await expect(quests.getByText(prior)).toBeVisible();
  await quests.getByRole('button', { name: 'Déposer les lys' }).click();
  await expect(quests.getByRole('status')).toContainText(next);
  await expect(quests.getByText(next)).toBeInViewport();
  await expect(quests.getByRole('button', { name: 'Lire le registre' })).toBeVisible();
  await expect(quests.getByText(prior)).toHaveCount(0);
  expect(f.pageErrors).toEqual([]);
});
