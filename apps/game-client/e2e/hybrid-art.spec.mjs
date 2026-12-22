import { readFileSync } from 'node:fs';
import { test, expect } from '@playwright/test';
import { palaceFixture } from './palaceFixture.mjs';

// Local left, top, width, height of the non-transparent pixels in f02ac8c6.
// The attack may extend beyond the idle silhouette. Check every pose separately.
const originalBounds = [
  [59,27,78,105], [58,27,80,105], [58,27,80,105], [59,27,79,105],
  [61,29,66,103], [53,36,77,96], [55,30,79,102], [53,23,78,109],
  [57,28,83,104], [53,31,102,101], [51,34,105,98], [52,29,87,103],
  [46,29,82,103], [46,30,86,102], [56,43,83,89], [57,35,82,97],
];

test('Hizumi garde ses appuis et son encombrement sur les seize poses de combat', async ({page}) => {
  const file = readFileSync(new URL('../src/assets/hall-pixel/mane-canon.webp', import.meta.url));
  const result = await page.evaluate(async src => {
    const sheet = new Image();
    sheet.src = src;
    await sheet.decode();
    const canvas = document.createElement('canvas');
    canvas.width = sheet.width;
    canvas.height = sheet.height;
    const ctx = canvas.getContext('2d', { willReadFrequently:true });
    ctx.drawImage(sheet,0,0);
    const bounds = Array.from({length:16}, (_,i) => {
      const {data} = ctx.getImageData(i%4*192, Math.floor(i/4)*144, 192,144);
      let left=192, top=144, right=-1, bottom=-1;
      for(let y=0;y<144;y++) for(let x=0;x<192;x++){
        if(!data[(y*192+x)*4+3]) continue;
        left=Math.min(x,left); top=Math.min(y,top);
        right=Math.max(x,right); bottom=Math.max(y,bottom);
      }
      return [left,top,right-left+1,bottom-top+1];
    });
    return {width:sheet.width,height:sheet.height,bounds};
  }, 'data:image/webp;base64,'+file.toString('base64'));
  expect(result).toEqual({width:768,height:576,bounds:originalBounds});
});

for(const width of [960,1366]) {
  test('Tome en double page et neuf chapitres à '+width+' px', async ({page}) => {
    await page.setViewportSize({width,height:720});
    const fixture=await palaceFixture(page,{noWebGL:true});
    await page.goto(fixture.url);
    await page.locator('.nv-hero').last().click();
    const book=page.locator('.nv-carnet');
    await expect(book.getByRole('heading',{name:'Hizumi Mastore'})).toBeVisible();
    const chapters=book.getByRole('navigation',{name:'Chapitres'}).getByRole('button');
    await expect(chapters).toHaveCount(9);
    for(const chapter of await chapters.all()){
      await chapter.click();
      await expect(chapter).toHaveAttribute('aria-current','page');
      expect(await book.evaluate(e=>e.scrollWidth-e.clientWidth)).toBeLessThanOrEqual(1);
    }
    await page.keyboard.press('Escape');
    await expect(book).toBeHidden();
    expect(fixture.pageErrors).toEqual([]);
  });
}
