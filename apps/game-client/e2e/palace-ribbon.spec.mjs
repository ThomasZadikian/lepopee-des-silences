import { expect, test } from '@playwright/test';
import { palaceFixture } from './palaceFixture.mjs';

const ribbon = {
  version: 2, theme: 'bienveillant', name: 'Bienveillant', intensity: 3,
  notice: 'Une place vous est réservée.', activity: 'Une hôte propose un ruban', history: [],
  offers: [{ id: 'start', title: 'Le ruban prêté', choices: [{ id: 'accept', label: 'Confier le ruban' }] }],
};

test('shows the next room after lending the ribbon, including after reload', async ({ page }) => {
  await page.setViewportSize({ width: 1050, height: 560 });
  const hint = 'Ruban confié. Poursuis jusqu’au Palier, puis rouvre L’Écho du Palais.';
  const f = await palaceFixture(page, { room: 'hall', ambience: ribbon, noWebGL: true,
    ambienceAfterChoice: { ...ribbon, offers: [], nextStep: hint, history: ['Confier le ruban'] },
  });
  await page.goto(f.url);
  await page.getByRole('button', { name: /Humeur du Palais : Bienveillant.*Écho du Palais/ }).click();
  const echo = page.getByRole('dialog', { name: 'L’Écho du Palais' });
  const quests = echo.getByRole('region', { name: 'Interactions du Palais' });
  await expect(quests).toBeVisible();
  await expect(quests.getByText('Prochaine étape')).toHaveCount(0);
  await quests.getByRole('button', { name: 'Confier le ruban' }).click();
  await expect(quests.getByRole('status').filter({ hasText: hint })).toBeVisible();
  await expect(quests.getByText(hint)).toBeInViewport();
  await expect(quests.getByRole('button', { name: 'Confier le ruban' })).toHaveCount(0);
  await page.reload();
  await page.getByRole('button', { name: /Humeur du Palais : Bienveillant.*Écho du Palais/ }).click();
  await expect(quests.getByText(hint)).toBeVisible();
  expect(f.requests.filter(r => r.path.endsWith('/palace/choices'))).toHaveLength(1);
  expect(f.pageErrors).toEqual([]);
});

test('the register concludes the story and removes its reminder', async ({ page }) => {
  const f = await palaceFixture(page, { room: 'palier', noWebGL: true,
    ambience: { ...ribbon, nextStep: 'Choisis « Lire le registre » pour conclure.', offers: [
      { id: 'end', title: 'La reliure tient grâce au ruban', choices: [{ id: 'read', label: 'Lire le registre' }] },
    ]},
    ambienceAfterChoice: { ...ribbon, offers: [], nextStep: null,
      lastInteraction: 'Récit terminé. Tu peux reprendre ton chemin.',
      history: ['Le ruban réunit les feuillets.'] },
  });
  await page.goto(f.url);
  await page.getByRole('button', { name: /Humeur du Palais : Bienveillant.*Écho du Palais/ }).click();
  const echo = page.getByRole('dialog', { name: 'L’Écho du Palais' });
  const quests = echo.getByRole('region', { name: 'Interactions du Palais' });
  await expect(quests.getByText('Prochaine étape')).toBeVisible();
  await quests.getByRole('button', { name: 'Lire le registre' }).click();
  await expect(quests.getByRole('status')).toContainText('Récit terminé. Tu peux reprendre ton chemin.');
  await expect(echo.getByText('Le ruban réunit les feuillets.')).toBeVisible();
  await expect(quests.getByText('Prochaine étape')).toHaveCount(0);
  const event = f.requests.find(r => r.path.endsWith('/palace/choices'));
  expect(event?.body).toMatchObject({ offerId: 'end', choiceId: 'read' });
  expect(f.pageErrors).toEqual([]);
});
