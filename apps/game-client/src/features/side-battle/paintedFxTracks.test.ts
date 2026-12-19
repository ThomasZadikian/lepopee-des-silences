import { readFileSync } from 'node:fs';
import { inkFrame, palaceInk } from './palaceInk';
import { impactTalentEffects } from './talentStageEffects';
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

describe('ornements du Palais', () => {
  const effects = (key: string) => [{ key, name: key, kind: 'Buff' }];
  const art = (action: PaintedBeat) => {
    const cues = impactTalentEffects(action.event).map((effect, id) => ({ ...effect, id }));
    return palaceInk(action, paintBattleBeat(action, fighters, cues, true));
  };
  it('projects every referenced atlas at both compact and ultrawide battle sizes', () => {
    const points = { hero: { x: 19, groundX: 19, y: 35, feet: 50 }, foe: { x: 79, groundX: 79, y: 41, feet: 56 } };
    for (const id of new Set(manifest.actions.flatMap(row => row.variants.flatMap(v => v.layers)))) {
      const m = paintedModule(id)!;
      const track: PaintedTrack = { id, module:id, phase:'cast', source:'hero', target:'foe', start:0, duration:650 };
      for (const width of [960, 1680]) for (const t of [0, .54, 1]) {
        const p = paintedPlacement(track, m, points, width, 720, t)!;
        expect([p.x, p.y, p.w, p.h, p.rotation, p.opacity].every(Number.isFinite), id).toBe(true);
        expect(p.w > 0 && p.h > 0 && p.opacity >= 0 && p.opacity <= 1, id).toBe(true);
      }
    }
  });
  it('uses the painted floor only for registered techniques and never adds one beneath a signature', () => {
    const cast = beat(event('skill.extra', [hit('foe')]));
    cast.pose.spellFootprint = 'sweep';
    expect(paintBattleBeat(cast, fighters, [], true)).toEqual([]);
    cast.event.skillKey = 'action.basic.attack';
    expect(paintBattleBeat(cast, fighters, [], true)).toMatchObject([{ module:'sweep', phase:'ground', target:'hero' }]);
    expect(paintBattleBeat(cast, fighters, [], false)).toEqual([]);
    cast.event.skillKey = 'skill.mane.brotherly-love';
    expect(names(cast)).not.toContain('sweep');
  });
  it('draws the counter guard even if activating it generates no numeric result', () => {
    const cast = beat(event('skill.porteur.counter-guard', [], { targetId:null }));
    expect(names(cast)).toContain('shield');
    const guard = art(cast).find(s => s.motif === 'bastion')!;
    expect(guard.target).toBe('hero');
    const points = { hero:{ x:20, y:36, groundX:20, feet:49 } };
    const at = (time:number) => inkFrame(guard, points, 1280, 720, time);
    expect(at(0)).toBeUndefined();
    expect(at(440)?.alpha).toBeGreaterThan(.9);
    expect(at(guard.start + guard.duration)).toBeUndefined();
  });
  it('retains the embrace when healing is blocked and only paints the confirmed protection', () => {
    const action = event('skill.mane.brotherly-love', [
      hit('other', { vitalityDelta:0, appliedEffects:effects('mane.brotherly-love.guard') }),
    ], { targetId:'other' });
    expect(art(beat(action))).toMatchObject([{ motif:'embrace', target:'other' }]);
    expect(names(beat(action,'other'))).toEqual(expect.arrayContaining([...paintedLayers(action.skillKey!, 'support')]));
    expect(art({ ...beat(action), settled:510 }).some(s => s.motif === 'petals')).toBe(true);
    expect(art(beat(event(action.skillKey,[hit('other',{vitalityDelta:0,missed:true})],{targetId:'other'}),'other')))
      .toHaveLength(1);
  });
  it('projects one alert per revealed unit, in the correct colour family', () => {
    const action = event('skill.thomas.tactical-alert', [
      hit('other', { vitalityDelta:0, guardGranted:6 }),
      hit('foe', { vitalityDelta:0, appliedEffects:effects('thomas.alert.weakened') }),
    ], { targetId:'hero' });
    expect(art(beat(action))).toMatchObject([{ motif:'compass', target:'hero' }]);
    expect(art(beat(action,'other'))).toMatchObject([{ motif:'compass' }, { motif:'vigil', target:'other' }]);
    expect(art(beat(action,'foe',1))).toMatchObject([{ motif:'compass' }, { motif:'expose', target:'foe' }]);
  });
  it('seals both ends of a confirmed link, then draws a single eclipse for a two-layer hit', () => {
    const link = event('skill.thomas.mutual-link', [
      hit('hero',{ vitalityDelta:0, appliedEffects:effects('thomas.link') }),
    ], { targetId:'other' });
    expect(art(beat(link,'hero'))).toMatchObject([{ motif:'thread', target:'hero' }, { motif:'thread', target:'other' }]);
    const sentence = event('skill.hall.watcher.inquisition',[hit('foe',{ appliedEffects:effects('hall.watcher.sentence') })]);
    expect(art(beat(sentence,'foe'))).toMatchObject([{ motif:'eclipse', target:'foe' }]);
    expect(art(beat({ ...sentence, impacts:[hit('foe',{vitalityDelta:0, effectiveness:'Immune'})] },'foe'))).toEqual([]);
  });
});
