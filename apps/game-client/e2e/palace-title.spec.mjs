import { expect, test } from '@playwright/test';
import { palaceFixture } from './palaceFixture.mjs';
import { talkToBasile } from './campQuestFixture.mjs';

async function gather(page) {
  await page.emulateMedia({reducedMotion:'reduce'});
  const camp = page.getByRole('region',{name:'Camp des fouilles'});
  await expect(camp.locator('.stage')).toHaveAttribute('data-view','wide');
  await talkToBasile(camp,true);
  await camp.getByRole('button',{name:'Rejoindre Hizumi Mastore',exact:true}).click();
  await expect(camp.locator('output')).toHaveText('2 / 4',{timeout:45000});
  await camp.getByRole('button',{name:'Rejoindre Mina Rastre',exact:true}).click();
  await expect(camp.locator('output')).toHaveText('4 / 4',{timeout:45000});
  await talkToBasile(camp);
  await camp.locator('.ruins').click();
  await expect(camp.getByRole('dialog')).toBeVisible({timeout:45000});
  await camp.getByRole('button',{name:/Entrer dans le temple/}).click();
}

test('launches on the title without an incarnation, then opens the camp through discovery', async ({ page }) => {
  const fixture = await palaceFixture(page, { noWebGL: true, selectCharacter: false });
  await page.route(/\/api\/v2\/account\/me$/, route => route.fulfill({ json: {
    accountId: 'fixture', role: 'Player', displayName: 'Fixture',
    characters: [{ id: 'fixture-character', displayName: 'Aster', characterType: 'Player', archetypeKey: 'archetype.porteur' }],
  } }));
  await page.route(/\/api\/v2\/traversal-availability$/, route =>
    route.fulfill({ json: { enabled: true, message: null } }));
  await page.route(/\/api\/v2\/runs\/open\?/, route =>
    route.fulfill({ json: { run: null } }));

  await page.goto('/');
  await expect(page).toHaveURL(/\/palais$/);
  await expect(page.getByRole('heading', { name: 'Le tome des silences - Infinite way' })).toBeVisible();
  expect(await page.evaluate(() => sessionStorage.getItem('leds.selected-character-id'))).toBeNull();
  await page.getByRole('button', { name: 'Découvrir Le Palais', exact: true }).click();
  await expect(page.getByRole('heading', { name: 'Choisir un personnage' })).toBeVisible();
  await page.getByRole('button', { name: /Aster Hisore/ }).click();
  const start = page.getByRole('button', { name: 'Nouvelle traversée' });
  await expect(start).toBeEnabled();
  await start.click();
  await expect(page.locator('.camp')).toBeVisible();
  expect(fixture.pageErrors).toEqual([]);
});

test('title separates modes and preserves a saved traversal', async ({ page }) => {
  test.setTimeout(150000);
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
  const accueil = page.getByRole('heading', { name: 'Le tome des silences - Infinite way' });
  await expect(accueil).toBeVisible();
  await expect(page.locator('.threshold-screen')).toHaveCSS('background-image', /palace-arrival/);
  await expect(page.getByRole('button', { name: 'Infinity Way En construction' })).toBeDisabled();
  await expect(page.getByText('En construction', { exact: true })).toBeVisible();
  const mode = page.getByRole('button', { name: 'Découvrir Le Palais', exact: true });
  await mode.focus();
  await page.keyboard.press('Enter');
  await expect(page.getByRole('heading', { name: 'Le tome des silences - Infinite way' })).toBeFocused();
  const resume = page.getByRole('button', { name: 'Reprendre la traversée' });
  await expect(resume).toBeEnabled();

  await page.getByRole('button', { name: 'Nouvelle traversée' }).click();
  await gather(page);
  const temple = page.getByRole('region', { name: 'Temple · prototype' });
  await expect(temple).toBeVisible();
  await temple.getByRole('button', { name: 'Quitter le prototype' }).click();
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

test('Noctis Memoria loops, survives menu navigation and remembers silence', async ({ page }) => {
  await palaceFixture(page, { noWebGL: true });
  await page.addInitScript(() => {
    const original = HTMLMediaElement.prototype.play;
    let first = true;
    HTMLMediaElement.prototype.play = function () {
      if (this instanceof HTMLAudioElement && first) {
        first = false;
        return Promise.reject(new DOMException('Autoplay refused', 'NotAllowedError'));
      }
      return original.call(this);
    };
  });
  await page.route(/\/api\/v2\/traversal-availability$/, route =>
    route.fulfill({ json: { enabled: true, message: null } }));
  await page.route(/\/api\/v2\/runs\/open\?/, route =>
    route.fulfill({ json: { run: null } }));

  await page.goto('/palais');
  const music = page.getByRole('button', { name: 'Musique', exact: true });
  const audio = page.locator('audio');
  await expect(music).toHaveAttribute('aria-pressed', 'false');
  await music.click();
  await expect(music).toHaveAttribute('aria-pressed', 'true');
  await expect.poll(() => audio.evaluate(element => element.duration)).toBeCloseTo(120, 1);
  expect(await audio.evaluate(element => element.volume)).toBeCloseTo(0.22, 2);

  const firstPlayer = await audio.elementHandle();
  await page.getByRole('button', { name: 'Découvrir Le Palais', exact: true }).click();
  await expect(page.getByRole('heading', { name: 'Le tome des silences - Infinite way' })).toBeVisible();
  expect(await firstPlayer.evaluate(element => element.isConnected && !element.paused)).toBe(true);
  await audio.evaluate(element => { element.currentTime = element.duration - 0.25; });
  await expect.poll(() => audio.evaluate(element => element.currentTime)).toBeLessThan(3);
  await expect(music).toHaveAttribute('aria-pressed', 'true');

  await music.click();
  await expect(music).toHaveAttribute('aria-pressed', 'false');
  expect(await audio.evaluate(element => element.paused)).toBe(true);
  await page.reload();
  await expect(music).toHaveAttribute('aria-pressed', 'false');
  expect(await page.evaluate(() => localStorage.getItem('leds.infinite-way.title-music'))).toBe('off');
  expect(await audio.evaluate(element => element.paused)).toBe(true);
});

test('the prologue pauses the title music and does not play the old arrival film', async ({ page }) => {
  test.setTimeout(150000);
  const fixture = await palaceFixture(page, { noWebGL: true });
  await page.addInitScript(() => localStorage.setItem('leds.infinite-way.title-music', 'off'));
  await page.route(/\/api\/v2\/traversal-availability$/, route =>
    route.fulfill({ json: { enabled: true, message: null } }));
  await page.route(/\/api\/v2\/runs\/open\?/, route =>
    route.fulfill({ json: { run: null } }));
  await page.goto('/palais');
  const music = page.getByRole('button', { name: 'Musique', exact: true });
  await music.click();
  await expect(music).toHaveAttribute('aria-pressed', 'true');
  await page.getByRole('button', { name: 'Découvrir Le Palais', exact: true }).click();
  await page.getByRole('button', { name: 'Nouvelle traversée' }).click();
  await gather(page);
  await expect(page.getByRole('region', { name: 'Temple · prototype' })).toBeVisible();
  await expect(page.locator('video')).toHaveCount(0);
  expect(await page.locator('audio').evaluate(element => element.paused)).toBe(true);
  expect(fixture.requests.filter(r => r.method !== 'GET' && r.path.startsWith('/api/v2/runs'))).toEqual([]);
});
