import { expect, test } from '@playwright/test';
import { palaceFixture } from './palaceFixture.mjs';


for (const width of [1280, 960]) {
  test('Groupe, carnet et inspection libre · '+width, async ({page}) => {
    await page.setViewportSize({width,height:720});
    const f = await palaceFixture(page,{noWebGL:true});
    await page.goto(f.url);
    await expect(page.locator('.nv-hero')).toHaveCount(4);
    for(const portrait of await page.locator('.nv-hero').all()) {
      await expect(portrait).toBeInViewport();
      await portrait.click();
      await expect(page.locator('.nv-carnet')).toBeVisible();
      await page.keyboard.press('Escape');
    }
    await page.getByRole('button',{name:'Observer',exact:true}).click();
    await expect(page.locator('.nv-sheet').getByText('Revenir à l’entrée')).toBeVisible();
    await page.keyboard.press('Escape');
    await expect(page.locator('.nv-sheet')).toBeHidden();
    expect(f.requests.filter(r=>r.path.endsWith('/commands'))).toHaveLength(0);
    await page.locator('.spatial-surface').focus();
    await page.keyboard.press('ArrowUp');
    await expect.poll(()=>f.requests.filter(r=>r.path.endsWith('/commands')).length).toBe(1);
    expect(f.pageErrors).toEqual([]);
  });
}
