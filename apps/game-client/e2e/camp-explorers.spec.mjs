import {expect,test} from '@playwright/test';
import {palaceFixture} from './palaceFixture.mjs';

test('le Carnet ouvre les statistiques du profil sans quitter le Camp',async({page})=>{
  await page.emulateMedia({reducedMotion:'reduce'});
  const fixture=await palaceFixture(page,{noWebGL:true});
  await page.route(/\/api\/v2\/traversal-availability$/,route=>route.fulfill({json:{enabled:true}}));
  await page.route(/\/api\/v2\/runs\/open\?/,route=>route.fulfill({json:{run:null}}));
  await page.route(/\/api\/v2\/players\/[^/]+\/profile$/,route=>route.fulfill({json:{
    id:'fixture',displayName:'Profil de test',permanentItems:[],progression:{palaceShardCount:0},
    characters:[{
      id:'fixture-character',definitionKey:'character.player.self',displayName:'Alix Hisore',characterType:'Standard',
      stats:{maxVitality:97,attackPower:37,defense:10,startingGuard:0,speed:14,focus:5,mana:9,charge:0},
      skills:[],items:[],maxEquippedSkills:4,maxEquippedItems:3,
    }],
  }}));
  await page.goto('/palais');
  await expect(page.getByRole('button',{name:'Carnet des explorateurs',exact:true})).toBeVisible({timeout:5000});
  await page.locator('[data-mode-discover]').click();
  await page.getByRole('button',{name:'Nouvelle traversée'}).click();
  const camp=page.locator('.camp');
  const stage=camp.locator('.stage');
  await expect(stage).toHaveAttribute('aria-busy','false');
  const open=camp.getByRole('button',{name:'Carnet des explorateurs',exact:true});
  await open.click();
  const book=camp.getByRole('dialog',{name:'Carnet des explorateurs'});
  await expect(book.getByRole('button',{name:'Statistiques',exact:true})).toHaveAttribute('aria-current','page');
  await expect(book.locator('.cst-row').filter({has:page.getByText('Attaque', {exact:true})})).toContainText('37');
  await book.getByRole('button',{name:'Équipe',exact:true}).click();
  await expect(book.getByText('Alix Hisore',{exact:true})).toBeVisible();
  await page.keyboard.press('v');
  await expect(stage).toHaveAttribute('data-view','wide');
  await page.keyboard.press('Escape');
  await expect(book).not.toBeVisible();
  await expect(open).toBeFocused();
  await page.keyboard.press('v');
  await expect(stage).toHaveAttribute('data-view','follow');
  await expect(page).toHaveURL(/\/palais$/);
  expect(fixture.requests.filter(req=>req.path.startsWith('/api/v2/runs') && req.method!=='GET')).toEqual([]);
  expect(fixture.pageErrors).toEqual([]);
});

test('le Tome pivote sur sa reliure et garde le profil sélectionné entre les feuillets',async({page})=>{
  const fixture=await palaceFixture(page,{noWebGL:true});
  await page.emulateMedia({reducedMotion:'no-preference'});
  await page.route(/\/api\/v2\/players\/[^/]+\/profile$/,route=>route.fulfill({json:{
    id:'fixture',displayName:'Profil de test',permanentItems:[],progression:{palaceShardCount:0},
    characters:['player.self','mane'].map((key,i)=>({
      id:i?'mage':'fixture-character',definitionKey:'character.'+key,displayName:i?'Mané':'Alix Hisore',
      characterType:i?'Companion':'Standard',stats:{maxVitality:97,attackPower:37,defense:10,startingGuard:0,speed:14,focus:5,mana:9,charge:0},
      skills:[],items:[],maxEquippedSkills:4,maxEquippedItems:3,
    })),
  }}));
  await page.goto('/palais');
  const open=page.getByRole('button',{name:'Carnet des explorateurs',exact:true});
  const book=page.locator('dialog.tome');
  await book.evaluate(dialog=>{
    window.tomeMotionHistory=[];
    new MutationObserver(records=>{
      for(const record of records) if(record.oldValue) window.tomeMotionHistory.push(record.oldValue);
      if(dialog.dataset.motion) window.tomeMotionHistory.push(dialog.dataset.motion);
    }).observe(dialog,{attributes:true,attributeFilter:['data-motion'],attributeOldValue:true});
  });
  const motionHistory=()=>page.evaluate(()=>[...window.tomeMotionHistory]);
  const expectMotion=kind=>expect.poll(motionHistory).toContain(kind);
  await open.click();
  await expectMotion('open');
  await book.getByRole('button',{name:'Hizumi Mastore'}).click();
  await expect(book.getByRole('heading',{name:'Hizumi Mastore'})).toBeVisible();
  await book.getByRole('button',{name:'Équipement',exact:true}).click();
  await expectMotion('next');
  await page.keyboard.press('ArrowLeft');
  await expectMotion('previous');
  await expect(book.getByRole('heading',{name:'Hizumi Mastore'})).toBeVisible();
  await page.keyboard.press('Escape');
  await expectMotion('close');
  await expect(book).not.toBeVisible();
  await expect(open).toBeFocused();
  const animatedHistory=await motionHistory();
  await page.emulateMedia({reducedMotion:'reduce'});
  await open.click();
  await expect(book).toBeVisible();
  expect(await book.getAttribute('data-motion')).toBeNull();
  await book.getByRole('button',{name:'Fermer le carnet'}).click();
  await expect(book).not.toBeVisible();
  expect(await motionHistory()).toEqual(animatedHistory);
  expect(fixture.pageErrors).toEqual([]);
});
