import { expect, test } from '@playwright/test';
import { palaceFixture } from './palaceFixture.mjs';
import { finishCampSpeech, talkToBasile } from './campQuestFixture.mjs';

test('Hizumi avant la fratrie, dialogues sans recrutement prématuré et confirmation du seuil', async ({page}) => {
  test.setTimeout(210000);
  await page.emulateMedia({reducedMotion:'reduce'});
  const f = await palaceFixture(page, { noWebGL:true });
  await page.route(/\/api\/v2\/traversal-availability$/, route => route.fulfill({ json:{ enabled:true } }));
  await page.route(/\/api\/v2\/runs\/open\?/, route => route.fulfill({ json:{ run:{
    id:f.runId, seed:'AUBE', status:'Active', mode:'Normal', currentRoomNumber:1,
  } } }));
  await page.route(/\/api\/v2\/account\/me$/,route=>route.fulfill({json:{
    accountId:'fixture',role:'Player',displayName:'Compte de test',
    characters:[{id:'fixture-character',displayName:'Alix',characterType:'Player'}],
  }}));
  await page.goto('/palais');
  await page.locator('[data-mode-discover]').click();
  const start = page.getByRole('button', {name:'Nouvelle traversée'});
  await start.click();
  const camp = page.locator('.camp');
  await expect(camp).toBeVisible();
  await expect(camp.locator('.stage')).toHaveAttribute('aria-busy','false');
  await expect(page.locator('[aria-label="Ouvrir le menu de session"]')).toHaveCount(0);
  await expect(camp).toHaveCSS('letter-spacing','normal');
  const iria = camp.getByLabel('Voir Iria');
  await iria.hover();
  await expect(camp.locator('.actor-hint')).toHaveText('Iria');
  await expect(camp.locator('.actor-hint')).toHaveCSS('background-image',/^url/);
  expect(await iria.evaluate(el => getComputedStyle(el,'::before').borderBottomColor))
    .toBe('rgba(255, 220, 127, 0.53)');
  await camp.getByRole('button',{name:'Menu',exact:true}).click();
  await camp.getByRole('button',{name:'Retour au menu',exact:true}).click();
  await expect(page.locator('[aria-label="Ouvrir le menu de session"]')).toBeVisible();
  await expect(start).toBeFocused();
  await start.click();
  await expect(camp).toBeVisible();
  await expect(camp.locator('.stage')).toHaveAttribute('aria-busy','false');
  await expect(camp.locator('.stage')).toHaveAttribute('data-view','wide');
  const notes=camp.locator('.quest-notes');
  await expect(notes).toContainText('Découvrez la zone');
  await expect(camp.locator('footer')).not.toContainText('ZQSD');
  const bounds=await camp.locator('.world').boundingBox();
  // Aim beside the NPC’s clickable sprite to exercise the approach trigger.
  await page.mouse.click(bounds.x+200*bounds.width/1672,bounds.y+840*bounds.height/941);
  const lookout=camp.getByRole('dialog',{name:'Anselme'});
  await expect(lookout).toContainText('Tu n’as pas regardé tes notes', {timeout:45000});
  await expect(notes).toHaveClass(/quest-notes--highlighted/);
  await lookout.getByRole('button',{name:/Continuer/}).click();
  await expect(lookout).toContainText('j’ai trouvé des babioles');
  await expect(camp.locator('.notice')).toContainText('Appuyez sur « V » pour changer de point de vue');
  // A slow reader can still act on the hint after closing the modal.
  await expect(camp.locator('.notice')).toHaveText('',{timeout:10000});
  await page.keyboard.press('Escape');
  await expect(lookout).not.toBeVisible();
  await expect(camp.locator('.notice')).toContainText('Appuyez sur « V » pour changer de point de vue');
  await page.keyboard.press('v');
  await expect(camp.getByRole('img',{name:'Cristal doré'})).toHaveCount(2);
  await page.keyboard.press('v');
  await expect(notes).toContainText('Découvrez la zone');
  await notes.getByRole('button').click();
  const briefing=camp.getByRole('dialog',{name:'Maître d’œuvre Basile'});
  await expect(briefing.locator('.spoken')).toContainText('Alix, je suis content',{timeout:45000});
  await expect(notes).toContainText('Découvrez la zone');
  await expect.poll(()=>briefing.locator('.camp-dialogue-text').getAttribute('data-pages').then(Number)).toBeGreaterThan(1);
  const first=await briefing.locator('.spoken').textContent();
  await briefing.locator('.speech-advance').click();
  await expect(briefing.locator('.camp-dialogue-text')).toHaveAttribute('data-page','2');
  await expect(briefing.locator('.spoken')).not.toHaveText(first);
  await expect(notes).toContainText('Découvrez la zone');
  await page.keyboard.press('Escape');
  await expect(briefing).not.toBeVisible();
  await expect(notes).toContainText('Découvrez la zone');
  await notes.getByRole('button').click();
  await expect(briefing.locator('.camp-dialogue-text')).toHaveAttribute('data-page','1');
  await finishCampSpeech(briefing);
  await expect(notes).toContainText('Recrutez Hizumi');
  await camp.locator('.ruins').click();
  await expect(camp.locator('.notice')).toContainText('Groupe incomplet', {timeout:45000});
  await expect(camp.locator('dialog[open]')).toHaveCount(0);
  const fratrie=camp.getByRole('button',{name:'Rejoindre Mina Rastre',exact:true});
  await fratrie.click();
  const early=camp.getByRole('dialog',{name:'Mina et Satyr'});
  await expect(early.getByRole('heading')).toHaveText('Mina Rastre',{timeout:45000});
  await expect(early.locator('.spoken')).toContainText('pourquoi une telle expédition');
  await early.locator('.speech-advance').click();
  await expect(early.getByRole('heading')).toHaveText('Satyr Rastre');
  await expect(early.locator('.spoken')).toContainText('membre du Conseil');
  await finishCampSpeech(early);
  await expect(camp.locator('output')).toHaveText('1 / 4');
  await expect(notes).toContainText('Recrutez Hizumi');
  await notes.getByRole('button').click();
  const hizumi=camp.getByRole('dialog',{name:'Hizumi Mastore'});
  const advance=hizumi.locator('.speech-advance');
  await expect(hizumi.locator('.spoken')).toContainText('Bonjour… Hizumi',{timeout:45000});
  await advance.click();
  await expect(hizumi.getByRole('heading')).toHaveText('Hizumi Mastore');
  await page.keyboard.press('Escape');
  await expect(hizumi).not.toBeVisible();
  await expect(camp.locator('output')).toHaveText('1 / 4');
  await expect(notes).toContainText('Recrutez Hizumi');
  await notes.getByRole('button').click();
  await expect(hizumi.locator('.spoken')).toContainText('Bonjour… Hizumi');
  let lines=0;
  let mentionsName=0;
  for(let i=0;i<32;i++){
    const line=hizumi.locator('.camp-dialogue-text');
    const pageNumber=+(await line.getAttribute('data-page'));
    const pageText=await hizumi.locator('.spoken').textContent();
    if(pageNumber===1) lines++;
    if(pageText.includes('Alix')) mentionsName++;
    await expect(notes).toContainText('Recrutez Hizumi');
    await expect(camp.locator('output')).toHaveText('1 / 4');
    if(pageText.includes('hâtons-nous')){
      await expect(advance).toHaveText('Fermer');
      await advance.click();
      break;
    }
    await advance.click();
  }
  expect(lines).toBe(10);
  expect(mentionsName).toBe(2);
  await expect(hizumi).not.toBeVisible();
  await expect(camp.locator('output')).toHaveText('2 / 4');
  await expect(notes).toContainText('Recrutez Satyr et Mina');
  await expect(camp.locator('.notice')).toContainText('Hizumi a rejoint le groupe');
  await camp.getByRole('button',{name:'Rejoindre Satyr Rastre',exact:true}).click();
  await expect(camp.locator('output')).toHaveText('4 / 4',{timeout:45000});
  await expect(camp.locator('.hero.recruit')).toHaveCount(0);
  await expect(camp.locator('div.hero')).toHaveCount(1);
  for(const name of ['Iria','Silas','Nora']){
    await camp.getByLabel('Voir '+name).click();
    const dialog = camp.getByRole('dialog');
    await expect(dialog.getByRole('heading')).toHaveText(name);
    await expect(dialog.locator('.dialog-body')).toHaveCSS('border-top-color','rgba(203, 170, 105, 0.65)');
    await expect(dialog.locator('p')).toHaveCount(0);
    await expect.poll(()=>dialog.locator('img').evaluate(i=>i.naturalWidth)).toBeGreaterThan(0);
    await page.keyboard.press('Escape');
  }
  await expect(notes).toContainText('Retournez voir le Maître d’œuvre Basile');
  await notes.getByRole('button').click();
  await expect(briefing).toBeVisible({timeout:45000});
  await expect(notes).toContainText('Retournez voir le Maître d’œuvre Basile');
  await page.keyboard.press('Escape');
  await expect(briefing).not.toBeVisible();
  await expect(notes).toContainText('Retournez voir le Maître d’œuvre Basile');
  await talkToBasile(camp);
  await expect(notes).toContainText('Rejoignez les ruines');
  await camp.locator('.ruins').click();
  await expect(camp.getByRole('dialog')).toBeVisible({timeout:45000});
  await expect(camp.locator('div.hero')).toHaveCount(4);
  await camp.getByText('Rester au camp').click();
  await expect(camp.locator('div.hero')).toHaveCount(1);
  await camp.locator('.ruins').click();
  await camp.getByText('Entrer dans le temple').click();
  await expect(page.getByRole('region',{name:'Temple · prototype'})).toBeVisible();
  await expect(page.getByRole('heading',{name:/Abandonner la traversée/})).toHaveCount(0);
  expect(f.requests.filter(r=>r.method!=='GET' && r.path.startsWith('/api/v2/runs'))).toEqual([]);
  expect(f.pageErrors).toEqual([]);
});
