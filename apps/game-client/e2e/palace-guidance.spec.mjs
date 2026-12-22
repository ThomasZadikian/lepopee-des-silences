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

test('Fête : accepter le pli, se reposer et retrouver immédiatement le choix dans l’Écho', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  const scene = { ...feast, nextStep: 'Accepte le pli.', offers: [{
    id: 'start', title: 'Une invitation cachetée', choices: [{ id: 'accept', label: 'Prendre le pli sans l’ouvrir' }],
  }] };
  const accepted = { ...scene, offers: [], nextStep: 'Rejoins le feu sans ouvrir le pli.' };
  const afterRest = { ...accepted, nextStep: 'Décide quoi faire du pli.', offers: [{
    id: 'fire', title: 'Au feu, Thomas reconnaît son écriture.',
    choices: [{ id: 'open', label: 'Ouvrir le pli' }, { id: 'keep', label: 'Garder le sceau intact' }],
  }] };
  const f = await palaceFixture(page, { ambience: scene, ambienceAfterChoice: accepted, camp: {
    site: { siteId: 'feu-du-hall', approachCell: { column: 21, row: 44 }, range: 1.25, recoveryPercent: 25 },
    ambienceAfterRest: afterRest,
  } });
  await page.goto(f.url);
  await expect(page.locator('.spatial-canvas canvas')).toBeVisible();
  const openEcho = () => page.locator('.nv-room').click();
  const echo = page.getByRole('dialog', { name: 'L’Écho du Palais' });
  await openEcho();
  await echo.getByRole('button', { name: 'Prendre le pli sans l’ouvrir' }).click();
  await expect(echo.getByText(accepted.nextStep)).toBeVisible();
  await echo.getByRole('button', { name: 'Fermer' }).click();

  await page.getByRole('button', { name: 'Observer', exact: true }).click();
  await page.getByRole('dialog', { name: 'Observer les environs' }).getByRole('button', { name: 'Feu de camp' }).click();
  const panel = page.locator('[data-spatial-rest-panel]');
  // A click on the explanatory panel and arrows while focus is on a native
  // action must not bubble into a floor movement.
  await panel.getByRole('heading', { name: 'Feu de camp' }).click();
  const rest = panel.getByRole('button', { name: 'Se reposer' });
  await expect(rest).toBeEnabled();
  await rest.focus();
  await expect(rest).toBeFocused();
  await page.keyboard.press('ArrowUp');
  expect(f.requests.filter(r => r.method === 'POST' && r.path.endsWith('/commands'))).toHaveLength(0);
  await page.keyboard.press('Enter');
  await expect(panel).toHaveAttribute('data-used', 'true');
  await expect(page.getByRole('button', { name: /Le Porteur · 45\/60 PV/ })).toBeVisible();

  await openEcho();
  await expect(echo.getByRole('button', { name: 'Ouvrir le pli' })).toBeVisible();
  await expect(echo.getByRole('button', { name: 'Garder le sceau intact' })).toBeVisible();
  expect(f.requests.filter(r => r.method === 'POST' && r.path.endsWith('/rest'))).toHaveLength(1);
  expect(f.requests.filter(r => r.method === 'POST' && r.path.endsWith('/palace/discoveries'))).toHaveLength(0);
  expect(f.pageErrors).toEqual([]);
});
