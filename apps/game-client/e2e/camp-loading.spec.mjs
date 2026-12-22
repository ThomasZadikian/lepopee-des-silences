import {expect,test} from '@playwright/test';
import {palaceFixture} from './palaceFixture.mjs';

async function launchCamp(page) {
  const fixture=await palaceFixture(page,{noWebGL:true});
  await page.route(/\/api\/v2\/traversal-availability$/,route=>route.fulfill({json:{enabled:true}}));
  await page.route(/\/api\/v2\/runs\/open\?/,route=>route.fulfill({json:{run:null}}));
  await page.goto('/palais');
  await page.locator('[data-mode-discover]').click();
  await page.getByRole('button',{name:'Nouvelle traversée'}).click();
  return {camp:page.locator('.camp'),fixture};
}

test('le Camp ne devient jouable qu’après le décodage de son décor',async({page})=>{
  let release;
  const hold=new Promise(resolve=>{release=resolve;});
  let intercepted=false;
  await page.route(/\/assets\/terrain-[^/]+\.webp$/,async route=>{
    intercepted=true;
    await hold;
    await route.continue();
  });
  const {camp,fixture}=await launchCamp(page);
  try{
    await expect.poll(()=>intercepted).toBe(true);
    await expect(camp.getByRole('status',{name:'Préparation du Camp'})).toBeVisible({timeout:4000});
    const stage=camp.locator('.stage');
    await expect(stage).toHaveAttribute('inert','');
    await page.keyboard.press('v');
    await expect(stage).toHaveAttribute('data-view','wide');
    release();
    await expect(stage).not.toHaveAttribute('inert','');
    await expect(camp.getByRole('status',{name:'Préparation du Camp'})).toHaveCount(0);
    expect(await stage.locator('img[data-layer]').evaluateAll(imgs=>imgs.every(img=>img.complete && !!img.naturalWidth))).toBe(true);
    await page.keyboard.press('v');
    await expect(stage).toHaveAttribute('data-view','follow');
    expect(fixture.pageErrors).toEqual([]);
  } finally {release();}
});

test('une image manquante ne bloque pas le Camp',async({page})=>{
  let intercepted=false;
  await page.route(/\/assets\/terrain-[^/]+\.webp$/,route=>{
    intercepted=true;
    return route.abort();
  });
  const {camp,fixture}=await launchCamp(page);
  await expect.poll(()=>intercepted).toBe(true);
  await expect(camp.getByRole('button',{name:'Menu',exact:true})).toBeVisible();
  await expect(camp.locator('.stage')).not.toHaveAttribute('inert','');
  await expect(camp.getByRole('status',{name:'Préparation du Camp'})).toHaveCount(0);
  expect(fixture.pageErrors).toEqual([]);
});

test('le voile s’affiche avant même que le code du Camp soit prêt',async({page})=>{
  let release;
  const hold=new Promise(resolve=>{release=resolve;});
  let intercepted=false;
  await page.route(/\/assets\/CampScene-[^/]+\.js$/,async route=>{
    intercepted=true;
    await hold;
    await route.continue();
  });
  const {camp}=await launchCamp(page);
  try{
    await expect.poll(()=>intercepted).toBe(true);
    await expect(page.getByRole('status',{name:'Préparation du Camp'})).toBeVisible();
    await expect(camp).toHaveCount(0);
    release();
    await expect(camp.locator('.stage')).toHaveAttribute('aria-busy','false');
    await expect(page.getByRole('status',{name:'Préparation du Camp'})).toHaveCount(0);
  } finally {release();}
});
