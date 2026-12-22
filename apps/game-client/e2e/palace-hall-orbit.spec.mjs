import { expect,test } from '@playwright/test';
import { palaceFixture } from './palaceFixture.mjs';

for (const room of ['hall','palier']) {
  test('Carte peinte, suivi et clic au sol · '+room, async ({page})=>{
    const f=await palaceFixture(page,{room});
    const artwork=page.waitForResponse(r=>r.url().includes(room+'-painted') && r.ok());
    await page.goto(f.url);
    await artwork;
    const surface=page.locator('.spatial-surface');
    await expect(surface).toHaveAttribute('data-renderer','diorama');
    await expect(surface).toHaveAttribute('data-map-view','wide');
    await expect(page.locator('.nv-hero')).toHaveCount(4);
    const portrait = page.locator('.nv-hero img').first();
    const card = page.locator('.nv-hero').first();
    const observer = page.getByRole('button',{name:'Observer',exact:true});
    const cameraToggle = page.getByRole('button',{name:/Suivre le Porteur/});
    const widthOf = locator => locator.evaluate(el => el.getBoundingClientRect().width);
    const portraitWidth = await widthOf(portrait);
    if (room === 'hall') {
      // The reference painting enlarges only the Hall portraits on desktop.
      expect(portraitWidth).toBeGreaterThanOrEqual(50);
      expect(portraitWidth).toBeLessThanOrEqual(86);
    } else {
      expect(portraitWidth).toBeLessThan(42);
    }
    for (const control of [card, observer, cameraToggle]) {
      const area = await control.boundingBox();
      expect(area.width).toBeGreaterThanOrEqual(44);
      expect(area.height).toBeGreaterThanOrEqual(44);
    }
    await cameraToggle.focus();
    await expect(cameraToggle).toBeFocused();
    await page.getByRole('button',{name:/Suivre le Porteur/}).click();
    await expect(surface).toHaveAttribute('data-map-view','follow');
    await page.getByRole('button',{name:/Vue d’ensemble/}).click();
    await expect(surface).toHaveAttribute('data-map-view','wide');
    await expect(page.locator('.spatial-orbit')).toHaveCount(0);
    const commands=()=>f.requests.filter(r=>r.path.endsWith('/commands'));
    expect(commands()).toHaveLength(0);
    await page.emulateMedia({reducedMotion:'reduce'});
    await page.waitForTimeout(500);
    await page.locator('.spatial-canvas canvas').click({position:{x:640,y:440}});
    await expect.poll(()=>commands().length).toBe(1);
    expect(commands()[0].body.target.column).toBe(48);
    expect(commands()[0].body.target.row).toBeLessThan(50);
    await expect(surface).toHaveAttribute('data-map-view','wide');
    // The widened Hall uses near-profile doors on the outer sides, not the old rear openings.
    const landmark = room === 'hall' ? {x: 50, y: 324} : {x:243,y:140};
    await page.locator('.spatial-canvas canvas').click({position:landmark});
    await expect.poll(()=>commands().length).toBe(2);
    expect(commands()[1].body.target).toEqual(room==='hall'?{column:6,row:43}:{column:17,row:4});
    await page.keyboard.press('v');
    await expect(surface).toHaveAttribute('data-map-view','follow');
    expect(commands()).toHaveLength(2);
    if (room === 'hall') {
      await expect(page.locator('[data-map-merchant],[data-spatial-merchant]')).toHaveCount(0);
      await page.getByRole('button',{name:'Observer',exact:true}).click();
      await expect(page.getByRole('dialog',{name:'Observer les environs'})).not.toContainText('Comptoir');
      expect(f.requests.filter(r=>r.path.endsWith('/merchant'))).toEqual([]);
    }
    expect(f.pageErrors).toEqual([]);
  });
}
