import { expect, test } from '@playwright/test';
import { palaceFixture } from './palaceFixture.mjs';

  const traySite = {
    siteId: 'plateau-fele', approachCell: { column: 33, row: 62 }, range: 1.25, runRevision: 17,
    state: 'Available', encounter: {
      resolutionKind: 'CrackedTray', title: 'Le plateau fêlé', description: 'Un plateau vient de se fendre.', requiresPlayerChoice: true,
      choices: [
        { choiceId: 'help', label: 'L’aider discrètement', consequencePreview: 'Aider à ramasser.' },
        { choiceId: 'watch', label: 'Se taire', consequencePreview: 'Écouter sans se faire remarquer.' },
        { choiceId: 'report', label: 'Prévenir le Majordome', consequencePreview: 'Faire venir le Majordome.' },
        { choiceId: 'pass', label: 'Ignorer', consequencePreview: 'Reprendre la traversée.' },
      ],
      narrativeFragments: [{ speaker: 'La servante', text: 'Il est fêlé…' }],
    },
  };

for (const choice of traySite.encounter.choices) {
  test('Plateau fêlé · ' + choice.label, async ({page}) => {
    const f = await palaceFixture(page, {tray:traySite, noWebGL:true});
    await page.goto(f.url);
    await page.getByRole('button',{name:'Observer',exact:true}).click();
    await page.locator('.nv-sheet').getByText(traySite.encounter.title).click();
    await page.locator('[data-spatial-tray-open]').click();
    await expect(page.locator('[data-servant-choice]')).toHaveCount(4);
    await expect(page.getByText('Il est fêlé…', {exact:false})).toHaveCSS('color', 'rgb(255, 241, 215)');
    const decisions = () => f.requests.filter(r => r.method==='POST' && r.path.endsWith('/plateau-fele'));
    expect(decisions()).toHaveLength(0);
    await page.locator('[data-servant-choice="'+choice.choiceId+'"]').click();
    await expect(page.locator('[data-servant-choice]')).toHaveCount(0);
    expect(decisions()).toHaveLength(1);
    expect(decisions()[0].body).toMatchObject({choiceId:choice.choiceId,expectedRunRevision:17,expectedMovementRevision:1});
    expect(f.pageErrors).toEqual([]);
  });
}
