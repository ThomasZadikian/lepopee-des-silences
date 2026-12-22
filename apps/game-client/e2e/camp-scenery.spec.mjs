import { expect, test } from '@playwright/test';
import { palaceFixture } from './palaceFixture.mjs';

test('le Porteur contourne la tente ouest et passe derrière puis devant la toile peinte', async ({page}) => {
  await page.emulateMedia({reducedMotion:'reduce'});
  const fixture = await palaceFixture(page, {noWebGL:true});
  await page.route(/\/api\/v2\/traversal-availability$/, route => route.fulfill({json:{enabled:true}}));
  await page.route(/\/api\/v2\/runs\/open\?/, route => route.fulfill({json:{run:null}}));
  await page.goto('/palais');
  await page.locator('[data-mode-discover]').click();
  await page.getByRole('button',{name:'Nouvelle traversée'}).click();
  const camp = page.locator('.camp');
  const world = camp.locator('.world');
  const hero = camp.locator('[data-hero="porteur"]');
  const size = () => hero.evaluate(el=>Number(el.style.getPropertyValue('--actor-scale')));
  const farNpc = camp.locator('[data-person="silas"]');
  const nearNpc = camp.locator('[data-person="anselme"]');
  const npcSize = (target) => target.evaluate(el=>Number(el.style.getPropertyValue('--actor-scale')));
  const tent = camp.locator('[data-scenery="west/tent"]');
  await expect(hero).toBeVisible();
  const plate = world.locator('.land');
  await expect.poll(() => plate.evaluate(img => img.complete && img.naturalWidth === 1672 && img.naturalHeight === 941)).toBe(true);
  await expect(plate).toHaveCSS('filter', 'none');
  await expect(world.locator('[data-atmosphere="camp"]')).toHaveCSS('pointer-events', 'none');
  await expect.poll(()=>tent.evaluate(img=>img.complete && img.naturalWidth===553)).toBe(true);
  await expect(tent).toHaveCSS('pointer-events','none');
  await expect(world.locator('[data-scenery]')).toHaveCount(187);
  await expect.poll(()=>world.locator('[data-scenery]').evaluateAll(imgs=>imgs.every(img=>img.complete && img.naturalWidth>0))).toBe(true);
  expect(await world.locator('[data-layer]').evaluateAll(nodes=>new Set(nodes.map(n=>n.dataset.layer)).size)).toBe(16);
  const position = () => hero.evaluate(el=>[parseFloat(el.style.left)*1672/100,parseFloat(el.style.top)*941/100]);
  async function walk(x,y) {
    const bounds = await world.boundingBox();
    await page.mouse.click(bounds.x+x/1672*bounds.width,bounds.y+y/941*bounds.height);
    await expect.poll(async()=>{const [a,b]=await position();return Math.hypot(a-x,b-y);},{timeout:20000,message:`Le Porteur atteint ${x},${y}`}).toBeLessThan(9);
    await expect(camp.locator('.target')).toHaveCount(0);
  }
  async function depth() {
    return +(await hero.evaluate(el=>getComputedStyle(el).zIndex));
  }
  const frontPlane = +(await tent.evaluate(el=>getComputedStyle(el).zIndex));
  const frontSize = await size();
  expect(await npcSize(farNpc)).toBeLessThan(await npcSize(nearNpc));
  await walk(152,600);
  await walk(368,552);
  expect(await depth()).toBeLessThan(frontPlane);
  expect(await size()).toBeLessThan(frontSize);
  // Same depth in the camera-follow view, without changing world coordinates.
  await page.keyboard.press('v');
  await expect(camp.locator('.stage')).toHaveAttribute('data-view','follow');
  expect(await depth()).toBeLessThan(frontPlane);
  expect(await size()).toBe(1);
  expect(await npcSize(farNpc)).toBe(1);
  expect(await npcSize(nearNpc)).toBe(1);
  await camp.getByRole('button',{name:'Vue d’ensemble',exact:true}).click();
  await expect(camp.locator('.stage')).toHaveAttribute('data-view','wide');
  await walk(520,536);
  await walk(368,552);
  await walk(152,600);
  await walk(352,760);
  expect(await depth()).toBeGreaterThan(frontPlane);
  expect(fixture.pageErrors).toEqual([]);
});
