import {expect, it} from 'vitest';
import {campDialoguePages} from './campDialoguePages';

const within = (chars:number) => (text:string) => text.length<=chars;

it('stays on one page when it fits and follows a long reply without dropping text',()=>{
  expect(campDialoguePages(' Bonjour. ',within(12))).toEqual(['Bonjour.']);
  const text='Premier départ. Deuxième partie du trajet. Nous repartons ensuite ensemble.';
  const pages=campDialoguePages(text,within(27));
  expect(pages[0]).toBe('Premier départ.');
  expect(pages.every(within(27))).toBe(true);
  expect(pages.join(' ')).toBe(text);
});

it('can break a single overwide word without inserting spaces or breaking a grapheme',()=>{
  const text='A🧑‍🔬BCDE';
  const pages=campDialoguePages(text,s=>Array.from(new Intl.Segmenter('fr').segment(s)).length<=2);
  expect(pages[0]).toBe('A🧑‍🔬');
  expect(pages.join('')).toBe(text);
  expect(campDialoguePages('  ',within(8))).toEqual([]);
});
