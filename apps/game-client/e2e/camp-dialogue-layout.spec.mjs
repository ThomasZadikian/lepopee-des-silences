import {expect,test} from '@playwright/test';
import {palaceFixture} from './palaceFixture.mjs';

test('la discussion du Camp laisse voir la carte sans réduire la lisibilité',async({page})=>{
  await page.setViewportSize({width:1280,height:720});
  await page.emulateMedia({reducedMotion:'reduce'});
  const fixture=await palaceFixture(page,{noWebGL:true});
  await page.route(/\/api\/v2\/traversal-availability$/,route=>route.fulfill({json:{enabled:true}}));
  await page.route(/\/api\/v2\/runs\/open\?/,route=>route.fulfill({json:{run:null}}));
  await page.goto('/palais');
  await page.locator('[data-mode-discover]').click();
  await page.getByRole('button',{name:'Nouvelle traversée'}).click();
  const camp=page.locator('.camp');
  await camp.getByRole('button',{name:'Voir Anselme',exact:true}).click();
  const dialog=camp.getByRole('dialog',{name:'Anselme'});
  await expect(dialog).toBeVisible({timeout:45000});
  const read=()=>dialog.evaluate(el=>{
    const panel=el.querySelector('.dialog-body'),body=getComputedStyle(panel),box=el.getBoundingClientRect();
    const line=panel.querySelector('.spoken'),button=panel.querySelector('.speech-advance');
    return {width:panel.getBoundingClientRect().width,height:box.height,left:box.left,right:box.right,font:parseFloat(body.fontSize),
      washOpacity:Number(getComputedStyle(panel,'::before').opacity),
      backdrop:getComputedStyle(el,'::backdrop').backgroundColor,
      lines:line.getBoundingClientRect().height/parseFloat(getComputedStyle(line).lineHeight),
      button:button.getBoundingClientRect().height};
  });
  const desktop=await read();
  expect(desktop.width).toBeGreaterThanOrEqual(700);
  expect((desktop.left+desktop.right)/2).toBeCloseTo(640,0);
  expect(desktop.height).toBeLessThan(180);
  expect(desktop.font).toBeGreaterThanOrEqual(16);
  expect(desktop.washOpacity).toBeCloseTo(.8);
  expect(desktop.backdrop).toContain('rgba(9, 8, 16, 0.125)');
  expect(desktop.button).toBeGreaterThanOrEqual(44);
  await expect.poll(async()=> (await read()).lines).toBeLessThan(3.1);
  await page.setViewportSize({width:640,height:540});
  await expect.poll(async()=> {const box=await read();return (box.left+box.right)/2;}).toBeCloseTo(320,0);
  expect((await read()).right).toBeLessThanOrEqual(626);
  expect((await read()).left).toBeGreaterThanOrEqual(14);
  await page.keyboard.press('Escape');
  await expect(dialog).not.toBeVisible();
  await expect(camp.getByRole('button',{name:'Suivre le Porteur'})).toHaveCount(0);
  const menu=camp.getByRole('button',{name:'Menu',exact:true});
  const hero=camp.locator('[data-hero="porteur"]');
  const position=await hero.getAttribute('style');
  await menu.click();
  const options=camp.getByRole('dialog',{name:'Menu du prologue'});
  await expect(options).toBeVisible();
  await page.keyboard.press('v');
  await expect(camp.locator('.stage')).toHaveAttribute('data-view','wide');
  await options.getByRole('button',{name:'Reprendre',exact:true}).click();
  await expect(options).not.toBeVisible();
  await expect(menu).toBeFocused();
  await expect(hero).toHaveAttribute('style',position);
  await page.keyboard.press('v');
  await expect(camp.locator('.stage')).toHaveAttribute('data-view','follow');
  await menu.click();
  await options.getByRole('button',{name:'Retour au menu',exact:true}).click();
  await expect(camp).not.toBeVisible();
  await expect(page.getByRole('button',{name:'Nouvelle traversée'})).toBeFocused();
  expect(fixture.pageErrors).toEqual([]);
});
