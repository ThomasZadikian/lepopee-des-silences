import { expect, test } from '@playwright/test';
import { attack, palaceFixture } from './palaceFixture.mjs';

const stage = page => page.locator('dialog.side-battle .stage');
const handoff = (page, direction) => page.locator(`[data-combat-handoff="${direction}"]`);
const currentGraph = page => page.locator('.graph');
const action = page => page.locator(`[data-action-key="${attack}"]`);

// Promise-based holds keep the assertion independent of disk and CI speed.
// Release in finally so a failed assertion never leaves an intercepted request open.
async function holdChunk(page, pattern) {
  let release, seen;
  const pending = new Promise(resolve => { release = resolve; });
  const requested = new Promise(resolve => { seen = resolve; });
  await page.route(pattern, async route => {
    seen();
    await pending;
    await route.continue();
  });
  return { release, requested };
}

async function startFromMap(page) {
  await page.locator('[data-map-node="node-a"]').click();
}

async function skipEntranceIfPresent(page) {
  await expect(page.locator('[data-skip-entrance]').or(action(page)).first()).toBeVisible();
  if (await page.locator('[data-skip-entrance]').isVisible()) await page.keyboard.press('Escape');
  await expect(action(page)).toBeEnabled();
}

async function win(page, fixture) {
  await skipEntranceIfPresent(page);
  await action(page).click();
  await page.locator(`[data-stage-target="${fixture.enemy}"]`).click();
  await expect(page.locator('.battle-verdict')).toBeVisible();
  await page.locator('.verdict-continue').click();
}

function expectOnePost(fixture, suffix) {
  expect(fixture.requests.filter(row => row.method === 'POST' && row.path.endsWith(suffix))).toHaveLength(1);
}

test('Palier : le voile ne découvre pas une scène de combat WebGL encore en chargement', async ({ page }) => {
  const fixture = await palaceFixture(page, { room: 'palier' });
  const scene = await holdChunk(page, /\/(?:side-battle\/scene\.ts|assets\/scene-[^/]+\.js)(?:\?.*)?$/);
  try {
    await page.goto(fixture.url);
    await expect(currentGraph(page)).toHaveAttribute('data-renderer', 'diorama');
    await startFromMap(page);
    await scene.requested;
    await expect(handoff(page, 'entry').first()).toHaveAttribute('data-handoff-frame', 'cover');
    await expect(stage(page).locator('canvas')).toHaveCount(0);
  } finally { scene.release(); }

  await expect(stage(page)).toHaveAttribute('data-renderer', 'three');
  const intro = page.locator('.encounter-intro');
  await expect(intro).toHaveAttribute('data-mode', 'duel');
  await expect(intro.locator('[data-opening-unit="page"]')).toBeVisible();
  await skipEntranceIfPresent(page);
  const history = await page.evaluate(() => window.presentationHistory);
  expect(history.some(row => row.revealEntry && row.combat === 'three')).toBe(true);
  expect(history.every(row => !row.revealEntry || row.combat === 'three')).toBe(true);
  expectOnePost(fixture, '/enter');
  expect(fixture.pageErrors).toEqual([]);

  await win(page, fixture);
  await expect(currentGraph(page)).toHaveAttribute('data-renderer', 'diorama');
  await expect(handoff(page, 'return')).toHaveCount(0);
  expectOnePost(fixture, '/progress');
});

test('Hall : au retour, le voile reste en place jusqu’au diorama, sans ancienne carte', async ({ page }) => {
  const fixture = await palaceFixture(page, { room: 'hall', resumeCombat: true });
  const map = await holdChunk(page, /\/(?:infinite-way\/hallDioramaBoard\.ts|assets\/hallDioramaBoard-[^/]+\.js)(?:\?.*)?$/);
  try {
    await page.goto(fixture.url);
    await expect(stage(page)).toHaveAttribute('data-renderer', 'three');
    await win(page, fixture);
    await map.requested;
    await expect(handoff(page, 'return').first()).toHaveAttribute('data-handoff-frame', 'cover');
    await expect(currentGraph(page)).toHaveAttribute('data-renderer', 'loading');
    // Exceed the old watchdog while the first frame is still pending.
    await page.waitForTimeout(9_000);
    await expect(page.getByText('Chargement de la carte…', { exact: true })).toBeVisible();
    await expect(currentGraph(page)).toHaveAttribute('data-renderer', 'loading');
    await expect(handoff(page, 'return').first()).toHaveAttribute('data-handoff-frame', 'cover');
  } finally { map.release(); }
  await expect(currentGraph(page)).toHaveAttribute('data-renderer', 'diorama');
  await expect(handoff(page, 'return')).toHaveCount(0);
  const history = await page.evaluate(() => window.presentationHistory);
  expect(history.some(row => row.revealReturn && row.map === 'diorama')).toBe(true);
  expect(history.every(row => !row.oldMap && row.map !== 'flat')).toBe(true);
  expectOnePost(fixture, '/progress');
  expect(fixture.pageErrors).toEqual([]);
});

test('Hall : sans WebGL et en mouvements réduits, le parcours reste jouable sans voile', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  const fixture = await palaceFixture(page, { room: 'hall', noWebGL: true });
  await page.goto(fixture.url);
  await expect(currentGraph(page)).toHaveAttribute('data-renderer', 'flat');
  await startFromMap(page);
  await expect(stage(page)).toHaveAttribute('data-renderer', 'flat');
  await win(page, fixture);
  await expect(currentGraph(page)).toHaveAttribute('data-renderer', 'flat');
  await expect(page.locator('[data-map-node="node-b"]')).toBeEnabled();
  const history = await page.evaluate(() => window.presentationHistory);
  expect(history.every(row => !row.coverEntry && !row.revealEntry && !row.coverReturn && !row.revealReturn)).toBe(true);
  expectOnePost(fixture, '/enter');
  expectOnePost(fixture, '/progress');
  expect(fixture.pageErrors).toEqual([]);
});

test('Hall : un atlas indisponible ne rejoue pas un ancien effet et ne bloque pas la victoire', async ({ page }) => {
  const fixture = await palaceFixture(page, { room: 'hall', resumeCombat: true });
  const errors = [];
  page.on('console', message => {
    if (message.type() === 'warning' && message.text().includes('[Effets du Palais]')) errors.push(message.text());
  });
  const blade = /\/(?:blade\.png|assets\/blade-[^/]+\.png)(?:\?.*)?$/;
  let artRequests = 0;
  await page.route(blade, async route => {
    artRequests++;
    await route.fulfill({ status:404 });
  });
  await page.goto(fixture.url);
  await skipEntranceIfPresent(page);
  await action(page).click();
  await page.locator(`[data-stage-target="${fixture.enemy}"]`).click();
  await expect(page.locator(`[data-impact-target="${fixture.enemy}"]`)).toContainText('60');
  await expect(stage(page).locator('[data-painted-fx="blade"], [data-native-strike], .spell-footprint')).toHaveCount(0);
  await expect(page.locator('.battle-verdict')).toBeVisible();
  expect(artRequests).toBeGreaterThan(0);
  expect(errors.filter(line => line.includes('blade'))).toHaveLength(1);
  expectOnePost(fixture, '/skill');
  expect(fixture.pageErrors).toEqual([]);
});
