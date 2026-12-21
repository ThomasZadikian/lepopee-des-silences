import {expect} from '@playwright/test';

export async function talkToBasile(camp, briefing = false) {
  await camp.getByRole('button',{name:'Voir Maître d’œuvre Basile',exact:true}).click();
  const dialog = camp.getByRole('dialog',{name:'Maître d’œuvre Basile'});
  await expect(dialog).toBeVisible({timeout:45000});
  if (briefing) await expect(dialog).toContainText('je suis content que tu participes à cette expédition');
  await dialog.getByRole('button',{name:/Fermer/}).click();
}
