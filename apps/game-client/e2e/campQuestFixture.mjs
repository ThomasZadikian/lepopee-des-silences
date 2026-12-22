import {expect} from '@playwright/test';

export async function finishCampSpeech(dialog) {
  for(let i=0;i<64 && await dialog.isVisible();i++){
    const button=dialog.locator('.speech-advance');
    if(await button.count()) await button.click();
    else await dialog.getByRole('button',{name:/Fermer/}).click();
  }
  await expect(dialog).not.toBeVisible();
}

export async function talkToBasile(camp, briefing = false) {
  const basile=camp.getByRole('button',{name:'Voir Maître d’œuvre Basile',exact:true});
  await basile.hover();
  const label=camp.locator('.actor-hint');
  await expect(label).toHaveText('Maître d’œuvre Basile');
  expect(+(await label.evaluate(el=>getComputedStyle(el).zIndex))).toBeGreaterThan(
    +(await camp.locator('[data-scenery="east-awning"]').evaluate(el=>getComputedStyle(el).zIndex)));
  await basile.click();
  const dialog = camp.getByRole('dialog',{name:'Maître d’œuvre Basile'});
  await expect(dialog).toBeVisible({timeout:45000});
  if (briefing) await expect(dialog.locator('.spoken')).toContainText('je suis content');
  await finishCampSpeech(dialog);
}

export async function recruitHizumi(camp) {
  await camp.getByRole('button',{name:'Rejoindre Hizumi Mastore',exact:true}).click();
  const dialog=camp.getByRole('dialog',{name:'Hizumi Mastore'});
  await expect(dialog).toBeVisible({timeout:45000});
  await finishCampSpeech(dialog);
  await expect(camp.locator('output')).toHaveText('2 / 4');
}
