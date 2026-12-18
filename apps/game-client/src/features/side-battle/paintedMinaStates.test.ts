import { describe, expect, it } from 'vitest';
import type { TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';
import type { BattleAnchors } from './formation';
import { minaAtlasBeam, minaResultState, minaStatePlacement, minaStateTrace } from './paintedMinaStates';
import { paintBattleBeat, type PaintedBeat } from './paintedFxTracks';
import type { TalentStageCue } from './talentStageEffects';

const state = (key:string) => ({key,name:key,kind:'Debuff'});
const hit = (combatantId:string, extra:Partial<TacticalImpactDto>={}):TacticalImpactDto =>
  ({ combatantId, vitalityDelta: 0, defeated: false, missed: false, ...extra });
const event = (skillKey:string, impacts:TacticalImpactDto[]):TacticalCombatEventDto =>
  ({ kind:'Skill', actorId:'mina', actorName:'Mina', targetId:'foe', skillName:skillKey, skillKey, impacts });
const anchors: BattleAnchors = {
  mina: {x: 24,y: 30,feet: 48,groundX: 24}, foe: {x: 72,y: 36,feet: 55,groundX: 72},
};

describe('painted Mina states', () => {
  it('only carries miniature to the recorded marked recipient, never from targeting alone', () => {
    const miss = hit('foe',{missed:true,appliedEffects:[state('mina.miniature')]});
    const marked = hit('other',{appliedEffects:[state('mina.miniature')]});
    expect(minaAtlasBeam(event('skill.mina.miniature',[miss]))).toBeUndefined();
    expect(minaAtlasBeam(event('skill.mina.miniature',[miss,marked])))
      .toEqual({targetId:'other', state:'stitch'});
    expect(minaAtlasBeam(event('skill.mina.miniature',[hit('foe')]))).toBeUndefined();
  });

  it('puts protective Gold on Mina instead of the selected enemy, and does not infer a blessing from PV alone', () => {
    const e = event('skill.mina.gold-experience',[hit('foe'),hit('mina',{appliedEffects:[state('mina.gold.guard')]})]);
    expect(minaAtlasBeam(e)).toEqual({targetId:'mina', state:'gold-rise'});
    expect(minaAtlasBeam(event('skill.mina.gold-experience',[hit('foe',{vitalityDelta:-8})]))).toBeUndefined();
    expect(minaAtlasBeam(event('skill.mina.gold-experience',[hit('friend',{appliedEffects:[state('mina.gold.heal')]})])))
      .toEqual({targetId:'friend',state:'gold-travel'});
  });

  it('assembles only on immobilization and matches Gold to the exact effect', () => {
    const cage = event('skill.mina.restoration',[hit('foe',{vitalityDelta:12})]);
    expect(minaResultState(cage,cage.impacts[0]!,'cage')).toBeUndefined();
    const restrain = hit('foe',{appliedEffects:[state('mina.diamond.immobile')]});
    expect(minaResultState(cage,restrain,'cage')).toBe('lattice');
    expect(minaResultState(cage,restrain,'violet')).toBe('lattice-floor');
    expect(minaResultState(cage,{...restrain,dodged:true},'cage')).toBeUndefined();
    const gold = event('skill.mina.gold-experience',[hit('foe',{appliedEffects:[state('mina.gold.damage')]})]);
    expect(minaResultState(gold,gold.impacts[0]!,'burn')).toBe('gold-ember');
    expect(minaResultState(gold,gold.impacts[0]!,'bless')).toBeUndefined();
  });

  it('stitches a rising arc to the same final shoulder as the held miniature, in both directions', () => {
    const a=anchors.mina!, b=anchors.foe!;
    const start=minaStatePlacement('stitch',a,b,1280,720,0,.43)!;
    const mid=minaStatePlacement('stitch',a,b,1280,720,.70,.43)!;
    const end=minaStatePlacement('stitch',a,b,1280,720,1,.43)!;
    expect(start.x).toBeLessThan(mid.x);
    expect(mid.x).toBeLessThan(end.x);
    expect(mid.y).toBeLessThan(start.y);
    expect(end.x).toBeCloseTo(1280*.72 + 720*.19*.30);
    expect(end.y).toBeCloseTo(720*(.36*.53+.55*.47) - 720*.19*.18);
    expect(minaStatePlacement('stitch',b,a,1280,720,.65,.43)?.flip).toBe(true);
  });

  it('moves Gold in preparation but keeps each impact accent centered on its anchor', () => {
    const a=anchors.mina!, b=anchors.foe!;
    for (const t of [0,.18,.54,.90,1]) {
      const gold = minaStatePlacement('gold-travel',a,b,1280,720,t,1.65)!;
      expect(gold.x).toBeGreaterThan(1280*.72 - 720*.19);
      expect(gold.x).toBeLessThan(1280*.72);
      if (t === 0 || t === 1) expect(gold.opacity).toBeCloseTo(0);
    }
    expect(minaStatePlacement('gold-rise',a,a,1280,720,.9,1.65)?.y)
      .toBeLessThan(minaStatePlacement('gold-rise',a,a,1280,720,.12,1.65)!.y);
    expect(minaStatePlacement('gold-ember',a,b,1280,720,.5,1.04)?.x).toBeCloseTo(1280*.72);
    expect(minaStatePlacement('lattice-floor',a,b,1280,720,.5,1.75)?.y).toBeCloseTo(720*.55);
  });

  it('keeps distinct detonation motifs and a still accent with reduced motion', () => {
    expect(minaStateTrace('burst-primary',.2,true)?.flashes).toHaveLength(8);
    expect(minaStateTrace('burst-spread',.2,true)?.flashes).toHaveLength(5);
    expect(minaStateTrace('burst-miniature',.2,true)?.flashes).toHaveLength(3);
    expect(minaStateTrace('lattice',.1,true)?.rays).not.toEqual(minaStateTrace('lattice',.6,true)?.rays);
    expect(minaStateTrace('lattice',.1,false)).toEqual(minaStateTrace('lattice',.6,false));
    expect(minaStateTrace('stitch',.7,false)).toBeUndefined();
  });
});

function replay(event: TacticalCombatEventDto, target: string, shown: boolean, cues: TalentStageCue[] = [], motion = true) {
  const skill = event.skillKey;
  const beat: PaintedBeat = { id: 2, start: 17, event, pose: {
    actor: 'mina', target, action:'strike', message:'', timing:{contactMs:510, durationMs:850},
    standProud: skill === 'skill.mina.restoration' ? 'restoration' : undefined,
  }, ...(shown && {settled: 527, impact:{targetId:target, step:0, at:528}}) };
  return paintBattleBeat(beat,[],cues,motion);
}

describe('Mina tracks from sequential engine replay', () => {
  it('prepares the small Echo from a confirmed mark and never turns placement into a detonation', () => {
    const marked = event('skill.mina.miniature',[hit('other',{appliedEffects:[state('mina.miniature')]})]);
    const tracks = replay(marked,'foe',false);
    expect(tracks.find(track=>track.module === 'tiny')).toMatchObject({phase:'cast',target:'other',minaState:'stitch',duration:510});
    expect(tracks.some(track=>track.phase==='impact')).toBe(false);
    expect(replay(marked,'other',true).some(track=>track.minaState==='stitch')).toBe(false);
    expect(replay(marked,'other',true,[],false).some(track=>track.minaState==='stitch')).toBe(false);
  });

  it('marks each real detonation separately without duplicating damage flares', () => {
    const tick = {...event('skill.mina.stand-proud',[hit('foe',{vitalityDelta:12})]), kind:'Tick' as const};
    const tracks = replay(tick,'foe',true,[{id:2,kind:'bomb',anchorId:'foe',variant:'primary'},
      {id:3,kind:'bomb',anchorId:'other',variant:'spread'}]);
    expect(tracks.map(track=>[track.module,track.target,track.minaState,track.start]))
      .toEqual([['big','foe','burst-primary',528]]);
  });

  it('does not imprison a miss; the painted floor and cage coincide only with confirmed contact', () => {
    const e = event('skill.mina.restoration',[hit('foe',{vitalityDelta:12,appliedEffects:[state('mina.diamond.immobile')]})]);
    const cue:TalentStageCue = {id:3,kind:'restoration',anchorId:'foe'};
    const earlier = replay(e,'foe',false,[cue]);
    expect(earlier.find(track=>track.module==='bear')?.minaEcho?.outcome).toBe('contact');
    expect(earlier.some(track=>track.module==='cage')).toBe(false);
    const post = replay(e,'foe',true,[cue]);
    expect(post.filter(track=>track.module==='cage')).toMatchObject([{minaState:'lattice',target:'foe',start:528}]);
    expect(post.filter(track=>track.module==='violet')).toMatchObject([{minaState:'lattice-floor',target:'foe',start:528}]);
    const miss={...e,impacts:[hit('foe',{missed:true})]};
    expect(replay(miss,'foe',true).map(track=>track.module)).toEqual(['bear']);
  });

  it('anchors Gold to the actual recipient and uses distinct accents for guard, heal and damage', () => {
    for (const [actual,key,module,name] of [
      ['mina','mina.gold.guard','wings','gold-shield'],
      ['ally','mina.gold.heal','bless','gold-lift'],
      ['foe','mina.gold.damage','burn','gold-ember'],
    ]) {
      const e = event('skill.mina.gold-experience',[hit(actual!,{appliedEffects:[state(key!)]})]);
      expect(replay(e,'decoy',false).find(track=>track.module==='goldbear')?.target).toBe(actual);
      expect(replay(e,actual!,true).find(track=>track.module===module)?.minaState).toBe(name);
    }
  });
});
