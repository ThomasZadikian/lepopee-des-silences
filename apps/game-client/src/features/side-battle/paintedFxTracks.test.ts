import { readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';
import manifest from '../../assets/combat-fx/manifest.json';
import type { TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';
import type { Fighter } from './battle';
import { paintedFrame, paintedLayers, paintedModule } from './paintedFxCatalog';
import { paintBattleBeat, paintedPlacement, type PaintedBeat, type PaintedTrack } from './paintedFxTracks';
import type { TalentStageCue } from './talentStageEffects';

const fighter = (id: string, side: 'ally'|'enemy', rank: Fighter['rank']='front'): Fighter =>
  ({ id, side, figure:'porteur', name:id, rank, hp:90, maxHp:100 });
const fighters = [fighter('hero','ally'), fighter('other','ally','middle'), fighter('foe','enemy'), fighter('second','enemy','back')];
const hit = (combatantId:string, attrs:Partial<TacticalImpactDto>={}): TacticalImpactDto =>
  ({ combatantId, vitalityDelta:10, missed:false, defeated:false, ...attrs });
function event(skillKey: string | null, impacts: TacticalImpactDto[], change: Partial<TacticalCombatEventDto>={}): TacticalCombatEventDto {
  return { kind:'Skill', actorId:'hero', actorName:'Mina', targetId:'foe', skillName:skillKey, skillKey, impacts, ...change };
}
function beat(value: TacticalCombatEventDto, target?: string, step = 0): PaintedBeat {
  return { id:1, event:value, start:10, pose:{ actor:value.actorId, target:value.targetId ?? value.actorId, action:'strike', message:'',
    timing:{contactMs:500, durationMs:850}, standProud: value.skillKey === 'skill.mina.stand-proud' ? 'strike' : undefined },
    ...(target && { settled:510, impact:{ targetId:target, step, at:510 } }) };
}
const names = (value: PaintedBeat, cues: TalentStageCue[] = []) => paintBattleBeat(value,fighters,cues,true).map(fx=>fx.module);

describe('atlas source ASTRA', () => {
  it('validates all 100 rows, variants, RGBA sheets and cell boundaries', () => {
    expect(manifest.actions).toHaveLength(100);
    expect(Object.keys(manifest.modules)).toHaveLength(158);
    expect(manifest.actions.flatMap(row=>row.variants)).toHaveLength(254);
    for (const row of manifest.actions) for (const variant of row.variants) {
      expect(paintedLayers(row.id,variant.variant)).toEqual(variant.layers);
      for (const id of variant.layers) {
        const m = paintedModule(id)!;
        expect(m).toBeDefined();
        const png = readFileSync(fileURLToPath(new URL('../../assets/combat-fx/' + m.file, import.meta.url)));
        expect(png.readUInt32BE(16)).toBe(m.columns*m.cell[0]);
        expect(png.readUInt32BE(20)).toBe(Math.ceil(m.frames/m.columns)*m.cell[1]);
        expect(png[25]).toBe(6);
      }
    }
  });
  it('reads row-major, uses the artwork contact frame, ends and wraps only when explicitly held', () => {
    expect(paintedFrame('pink',0,false,{contact:true})).toBe(2);
    expect(paintedFrame('pink',2000,false)).toBe(-1);
    expect(paintedFrame('bear',600,false,{approach:true})).toBe(11);
    expect(paintedFrame('bear',600,true,{approach:true})).toBe(11);
    expect(paintedFrame('tiny',850,false,{loop:true})).toBe(1);
    expect(paintedFrame('tiny',850,false)).toBe(-1);
  });
});

describe('painted tracks and known authority', () => {
  it('plays Rémanence from Mina and releases its contact only at the actual target reveal', () => {
    const action = event('skill.mina.stand-proud',[hit('foe')]);
    const opening = paintBattleBeat(beat(action),fighters,[],true);
    expect(opening.map(track => track.module)).toEqual(['call','bear','bear']);
    expect(opening.find(track=>track.module === 'bear' && !track.minaEcho?.trail)).toMatchObject({
      source:'hero', target:'foe', minaEcho: { variant:'strike', outcome:'contact', expectedContact:500, actualContact:undefined },
    });
    const onTarget = {...beat(action,'foe'), impact:{ targetId:'foe', step:0, at:547 }};
    const contacts = paintBattleBeat(onTarget,fighters,[],true);
    expect(contacts.filter(track => track.module === 'pink')).toHaveLength(1);
    expect(contacts.find(track=>track.module === 'pink')?.start).toBe(547);
    expect(contacts.find(track=>track.module === 'bear' && !track.minaEcho?.trail)?.minaEcho?.actualContact).toBe(537);
    expect(paintBattleBeat(onTarget,fighters,[],false).some(track=>track.minaEcho?.trail)).toBe(false);
  });
  it('retreats before punch on a dodge and does not invent a painted hit', () => {
    const missed = event('skill.mina.stand-proud',[hit('foe',{vitalityDelta:0,dodged:true})]);
    const tracks = paintBattleBeat(beat(missed,'foe'),fighters,[],true);
    expect(tracks.find(track=>track.module === 'bear' && !track.minaEcho?.trail)).toMatchObject({
      approach:true, contactAt:500, minaEcho: { outcome:'avoid', actualContact:500 },
    });
    expect(tracks.some(track=>track.module === 'pink')).toBe(false);
    expect(tracks.filter(track=>track.module === 'dodge')).toHaveLength(1);
  });
  it('does not detonate after planting, then distinguishes confirmed detonation types', () => {
    const action = event('skill.mina.miniature',[hit('foe',{vitalityDelta:0, appliedEffects:[{key:'mina.miniature',name:'Écho',kind:'Debuff'}]})]);
    expect(names(beat(action))).toEqual(['tiny','call']);
    expect(names(beat(action,'foe'))).toEqual(['call']);
    expect(names(beat(event(null,[hit('foe')],{ kind:'Tick' }),'foe'),
      [{id:1,kind:'bomb',variant:'miniature',anchorId:'foe'}])).toEqual(['small']);
    expect(names(beat(event(null,[hit('second')],{ kind:'Tick' }),'second'),
      [{id:2,kind:'bomb',variant:'spread',anchorId:'second'}])).toEqual(['medium']);
  });
  it('plays only the currently revealed result of a mixed Judgement (and its wave)', () => {
    const action = event('skill.mane.judgement',[hit('other',{vitalityDelta:-8}),hit('foe'),hit('second',{vitalityDelta:0,dodged:true})],
      {targetId:'hero'});
    expect(names(beat(action))).toEqual(['wave']);
    expect(names(beat(action,'other'))).toEqual(['wave','lily']);
    expect(names(beat(action,'foe',1))).toEqual(['wave','ruby']);
    expect(names(beat(action,'second',2))).toEqual(['wave','dodge']);
  });
  it('shows a single Serment seal with its separate ground contact', () => {
    const action = event('skill.porteur.last-oath',[hit('hero',{vitalityDelta:0,
      appliedEffects:[{key:'porteur.last-oath.armed',name:'Dernier serment',kind:'Buff'}]})],{targetId:'hero'});
    const tracks = paintBattleBeat(beat(action,'hero'),fighters,[],true);
    expect(tracks.filter(track => track.module==='oath')).toHaveLength(1);
    expect(tracks.filter(track => track.module==='base')).toHaveLength(1);
  });

  it('uses the captured outcome for absorption and unknown legacy preserves fallback', () => {
    expect(names(beat(event('action.basic.attack',[hit('foe',{vitalityDelta:0,guardAbsorbed:3})],{visual:'sword'}),'foe')))
      .toEqual(['catch']);
    expect(names(beat(event('skill.unmigrated',[hit('foe')]),'foe'))).toEqual([]);
  });
  it('floors and renforts are driven by their own event, including an empty rank', () => {
    const value = event('skill.hall.sentinel.gate.release',[],{ groundRanks:['front','back'] });
    const tracks = paintBattleBeat({...beat(value),settled:515},fighters,[],true);
    expect(tracks.filter(track=>track.module==='quake').map(track=>track.rank)).toEqual(['front','back']);
    const summoned = event('skill.hall.butler.call',[],{ spawnedId:'second' });
    expect(names({...beat(summoned),settled:515})).toContain('portal');
    expect(names({...beat({...summoned,spawnedId:'unavailable'}),settled:515})).not.toContain('portal');
  });
  it('puts the apparition on the actual source side of the recipient, with both facings', () => {
    const a = {x:23,y:30,feet:46,groundX:23}, b = {x:76,y:37,feet:54,groundX:76};
    const track:PaintedTrack = {id:'1',module:'bear',source:'hero',target:'foe',phase:'cast',start:0,duration:800};
    const m=paintedModule('bear')!;
    const l=paintedPlacement(track,m,{hero:a,foe:b},1440,810,.5);
    const r=paintedPlacement(track,m,{hero:b,foe:a},1440,810,.5);
    expect(l?.x).toBeLessThan(1440*.76);
    expect(r?.x).toBeGreaterThan(1440*.23);
    expect(l?.flip).toBe(false);
    expect(r?.flip).toBe(true);
  });
});
