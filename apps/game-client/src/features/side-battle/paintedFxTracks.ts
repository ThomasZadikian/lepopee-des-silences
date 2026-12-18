import type { TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';
import type { BattlePose, Fighter } from './battle';
import type { BattleAnchors } from './formation';
import { minaSignatureImpact } from './minaSignatureImpact';
import { paintedEnemyEffectKeys, paintedEnemyGrandServiceSecondary, paintedEnemyVariant } from './paintedEnemyFx';
import { paintedHeroEventVariant, paintedHeroVariant } from './paintedHeroFx';
import { paintedLayers, paintedModule, type PaintedFxModule } from './paintedFxCatalog';
import type { CombatRank } from './ranks';
import type { TalentStageCue } from './talentStageEffects';

export type PaintedPhase = 'cast' | 'impact' | 'status' | 'spawn' | 'ground' | 'release';
export type PaintedBeat = {
  id: number;
  event: TacticalCombatEventDto;
  pose: BattlePose;
  start: number;
  settled?: number;
  impact?: { targetId: string; step: number; at: number };
};
export type PaintedTrack = {
  id: string;
  module: string;
  phase: PaintedPhase;
  source: string;
  target: string;
  start: number;
  duration: number;
  loop?: boolean;
  contact?: boolean;
  contactAt?: number;
  approach?: boolean;
  shorten?: boolean;
  rank?: CombatRank;
  fixed?: { x: number; y: number };
  cueKind?: TalentStageCue['kind'];
};
type Signal = { kind: PaintedPhase; cue?: string; effectKeys?: readonly string[]; targetIndex?: number;
  targetCount?: number; missed?: boolean; absorbed?: number; lethal?: boolean; visual?: string };

const apparition = new Set(['bear', 'help', 'goldbear']);
const formationWaves = new Set(['wave', 'time', 'doom', 'fearwave', 'mistwave']);

function invalid(impact: TacticalImpactDto) {
  return impact.missed || impact.dodged || impact.effectiveness === 'Immune' || impact.vitalityCapacityOnly;
}

function resultCue(event: TacticalCombatEventDto, impact: TacticalImpactDto) {
  return minaSignatureImpact(event, impact)
    ?? (impact.vitalityDelta < 0 ? 'heal' : impact.vitalityDelta > 0 ? 'damage' : (impact.guardGranted ?? 0) > 0 ? 'guard' : undefined);
}

const aliasKey = (key?: string | null) => key === 'skill.basic.strike' ? 'action.basic.attack' : key === 'action.basic.guard' ? 'skill.basic.guard' : key;
function selected(key: string | null | undefined, signal: Signal) {
  const skill = aliasKey(key);
  if (!skill) return [];
  return paintedLayers(skill, paintedHeroVariant(skill, signal) ?? paintedEnemyVariant(skill, signal));
}

function forImpact(event: TacticalCombatEventDto, impact: TacticalImpactDto, step: number, pose: BattlePose, cues: readonly TalentStageCue[]) {
  if (invalid(impact)) return impact.dodged ? [...paintedLayers(96, 'dodge')]
    : impact.effectiveness === 'Immune' ? [...paintedLayers(96, 'immune')] : [];
  if (event.kind === 'Tick') {
    if (impact.nonVitalityEffectsBefore?.some(effect => effect.key === 'mina.world.stop')
      && impact.nonVitalityEffectsAfter && !impact.nonVitalityEffectsAfter.some(effect => effect.key === 'mina.world.stop'))
      return ['resume'];
    const key = impact.periodicEffect?.effectKey;
    if (impact.vitalityDelta !== 0 || (impact.guardAbsorbed ?? 0) > 0)
      return [...paintedLayers(93, key ?? undefined), ...(key === 'canon.skill.sursaut-memoriel:DamageOverTime' ? ['inktick'] : []),
        ...(key?.startsWith('item.hall.butler-tea') ? ['teatick'] : [])];
    return [];
  }
  const effectKeys = paintedEnemyEffectKeys(impact);
  const meaningful = impact.vitalityDelta !== 0 || (impact.guardAbsorbed ?? 0) > 0 || (impact.guardGranted ?? 0) > 0
    || impact.defeated || effectKeys.length > 0 || !!minaSignatureImpact(event, impact);
  if (!meaningful) return [];
  let cue = resultCue(event, impact);
  const local = cues.filter(cue => cue.anchorId === impact.combatantId);
  const read = local.find(cue => cue.kind === 'analyst-reading');
  if (read?.kind === 'analyst-reading') cue = effectKeys.includes('thomas.ally-protection') ? 'protect'
    : event.skillKey === 'skill.thomas.analyst' && impact.vitalityDelta > 0
      && impact.nonVitalityEffectsBefore?.some(effect => effect.key === 'thomas.analyzed') ? 'repeat' : 'read';
  if (local.some(cue => cue.kind === 'restoration')) cue = 'restoration';
  if (local.some(cue => cue.kind === 'mane-signature' && cue.variant === 'vengeance-retaliation')) cue = 'vengeance-retaliation';
  if (pose.porteurArt?.variant === 'rafale') cue = (['first', 'middle', 'end'] as const)[pose.porteurArt.beat ?? 0];
  const thomas = local.find(cue => cue.kind === 'thomas-signature');
  if (thomas?.kind === 'thomas-signature' && ['link','alteration','alert-guard','alert-weakened'].includes(thomas.variant)) cue = thomas.variant;
  if (event.skillKey === 'skill.hall.plateau.grand-service') {
    if (impact.combatantId === paintedEnemyGrandServiceSecondary(event)) cue = 'rebounce';
    else if (impact.combatantId === event.targetId) cue = 'primary';
    else return [];
  }
  if (event.skillKey?.startsWith('skill.hall.butler.')) cue = cue === 'heal' ? 'healed' : cue === 'damage' || (impact.guardAbsorbed ?? 0) > 0 ? 'hurt' : cue;
  if (cue === 'guard' && !event.skillKey?.startsWith('skill.porteur') && !event.skillKey?.startsWith('skill.thomas')
    && !event.skillKey?.includes('basic.')) cue = 'guard-granted';
  const signal = { cue, effectKeys, targetIndex: step, targetCount: event.impacts.length, absorbed: impact.guardAbsorbed,
    lethal: event.impacts.some(hit => hit.defeated && !invalid(hit)), visual: event.visual ?? pose.motion };
  const base = [...new Set([...selected(event.skillKey, { ...signal, kind:'impact' }), ...selected(event.skillKey, { ...signal, kind:'status' })])];
  return [...base.filter(id => {
    const m = paintedModule(id);
    if (id === 'mirror' && !effectKeys.includes('hall.watcher.mirror')) return false;
    return m && (m.phase === 'ground' || m.phase === 'release' || (m.phase === 'impact' && !apparition.has(id)));
  })];
}

export function paintBattleBeat(beat: PaintedBeat, fighters: readonly Fighter[], cues: readonly TalentStageCue[], motion: boolean): PaintedTrack[] {
  const { event, pose, start, settled, impact: shown } = beat;
  const { actor: source, target } = pose;
  const result: PaintedTrack[] = [];
  const contactLead = motion ? pose.timing?.contactMs ?? 420 : 120;
  const actionDuration = motion ? pose.timing?.durationMs ?? 760 : 420;
  const rawFor = (id: string) => event.impacts.filter(impact => impact.combatantId === id);
  const targetRaw = rawFor(target);
  const contactInvalid = targetRaw.length > 0 && targetRaw.every(invalid);
  function push(module: string, phase: PaintedPhase, targetId: string, at: number,
    options: Partial<PaintedTrack> = {}) {
    const m = paintedModule(module);
    if (!m) return;
    const id = `${beat.id}:${phase}:${targetId}:${module}:${options.rank ?? ''}`;
    const existing = result.find(track => track.id === id);
    if (existing) { if (options.cueKind) existing.cueKind = options.cueKind; return; }
    result.push({ id, module, phase, source, target: targetId, start: at,
      duration: motion ? Math.min(780, Math.max(240, m.frames * 1000 / m.fps)) : 330, ...options });
  }
  const firstSignature = event.impacts.map(impact => minaSignatureImpact(event, impact)).find(Boolean);
  const castCue = firstSignature ?? (event.skillKey === 'skill.thomas.mutual-link' ? 'link'
    : event.skillKey === 'skill.thomas.alteration' && event.impacts.some(hit => paintedEnemyEffectKeys(hit).includes('thomas.altered')) ? 'alteration'
    : pose.standProud === 'heal' ? 'heal' : pose.standProud === 'strike' ? 'damage'
    : event.skillKey === 'skill.mane.compassion' ? 'compassion-prepare' : undefined);
  const signaled = { cue:castCue, visual: event.visual ?? pose.motion, targetCount: event.impacts.length };
  let castLayers = event.kind === 'Skill' || event.kind === 'Item' ? selected(event.skillKey, { ...signaled, kind:'cast' }) : [];
  if (firstSignature?.startsWith('gold-')) castLayers = selected(event.skillKey, {...signaled,kind:'status'});
  if (pose.standProud === 'restoration') castLayers = paintedLayers('skill.mina.restoration','strike').filter(id => id === 'bear');
  if (pose.reading && event.skillKey === 'skill.thomas.erudition' && target === source)
    castLayers = castLayers.filter(id => id !== 'letters'); // each real subject sends its own line at reveal
  const additionalCast = event.skillKey === 'skill.hall.butler.bow-fear' ? paintedLayers(event.skillKey ?? '', 'wave') : [];
  for (const id of [...castLayers, ...additionalCast]) {
    const m = paintedModule(id);
    if (!m || m.phase === 'hold') continue;
    const isApparition = apparition.has(id);
    if (m.phase !== 'cast' && m.phase !== 'travel' && !isApparition && id !== 'clock' && !['spin1','spin2','spin3','woodarc','trayarc','sweep','oath','castle'].includes(id)) continue;
    let destination = target;
    if (formationWaves.has(id) && target === source) {
      const attacker = fighters.find(fighter => fighter.id === source);
      destination = fighters.filter(fighter => fighter.side !== attacker?.side && fighter.hp > 0)
        .sort((a, b) => Number(b.rank === 'back') - Number(a.rank === 'back'))[0]?.id ?? target;
    }
    const duration = m.phase === 'travel' ? contactLead : id === 'clock' ? actionDuration
      : isApparition ? actionDuration : Math.min(actionDuration, 620);
    push(id, 'cast', destination, start, { duration: Math.max(120, duration), shorten: contactInvalid,
      approach: isApparition && contactInvalid,
      ...(isApparition && { contactAt: contactLead }) });
  }
  if (settled != null) {
    if (event.spawnedId && fighters.some(fighter => fighter.id === event.spawnedId && fighter.hp > 0))
      push('portal', 'spawn', event.spawnedId, settled);
    if (event.kind === 'Move') push('slide', 'ground', source, start, { duration: Math.max(220, Math.min(550, actionDuration)) });
    if (event.sentinelSeal && event.sentinelSeal.casterId === source) for (const rank of event.sentinelSeal.ranks)
      for (const id of paintedLayers(event.skillKey ?? '', 'mark')) push(id, 'ground', source, settled, { rank });
    if (event.groundRanks?.length && (event.skillKey === 'skill.hall.sentinel.seal.release'
      || event.skillKey === 'skill.hall.sentinel.gate.release')) for (const rank of event.groundRanks)
      for (const id of paintedLayers(event.skillKey, event.skillKey.endsWith('gate.release') ? 'release' : 'break'))
        push(id, 'ground', source, settled, { rank, duration: 540 });
    if (event.skillKey === 'skill.training.boss.entrance' || event.skillKey === 'skill.training.boss.tremor')
      push('tremor', 'ground', source, settled);
  }
  if (shown) {
    for (const raw of rawFor(shown.targetId)) {
      for (const id of forImpact(event, raw, shown.step, pose, cues)) {
        if (id === 'oath' && result.some(track => track.module === 'oath' && track.phase === 'cast')) continue;
        push(id, raw.dodged || paintedModule(id)?.phase === 'release' ? 'release' : 'impact', shown.targetId, shown.at, { contact:true });
      }
      if (!invalid(raw) && (raw.guardAbsorbed ?? 0) > 0
        && !event.allyRedirects?.some(r => r.protectorId === raw.combatantId && r.kind === 'CounterGuard'))
        push('catch', 'impact', shown.targetId, shown.at, { contact:true, cueKind:'guard-signature' });
      if (!invalid(raw) && raw.critical) push('crit', 'impact', shown.targetId, shown.at, { contact:true });
      if (event.targetId && paintedEnemyGrandServiceSecondary(event) === shown.targetId)
        push('ricochet', 'impact', shown.targetId, shown.at, { source:event.targetId, duration:320, shorten:invalid(raw) });
    }
  }
  // Existing presentation cues already vetted by the event replay are authoritative
  // for effects that are neither a cast nor a standalone damage number.
  for (const cue of cues) {
    if (!shown && settled == null) continue;
    const at = shown?.at ?? settled ?? start;
    if (shown && cue.anchorId !== shown.targetId && cue.kind !== 'support-signature'
      && cue.kind !== 'guard-signature' && cue.kind !== 'heroic-accent' && cue.kind !== 'analyst-reading') continue;
    let names: readonly string[] = [];
    const cueSource = 'sourceId' in cue && cue.sourceId ? cue.sourceId : source;
    switch (cue.kind) {
      case 'bomb': case 'heroic-accent': case 'periodic-signature': case 'reflection-signature': case 'guard-signature': case 'mane-signature': {
        const match = paintedHeroEventVariant({kind:cue.kind, variant:cue.variant, phase:'phase' in cue ? cue.phase : undefined});
        if (match) names = paintedLayers(match.actionId, match.variant);
        break;
      }
      case 'analyst-reading':
        if (cue.readerId !== cue.anchorId && cue.anchorId !== target)
          push('letters','impact',cue.anchorId,at,{source:cue.readerId,duration:540,cueKind:cue.kind});
        break;
      case 'restoration': if (rawFor(cue.anchorId).some(raw => raw.appliedEffects?.some(effect => effect.key === 'mina.diamond.immobile')))
        names = paintedLayers('skill.mina.restoration', 'immobilized'); break;
      case 'watcher-pull': names = ['pull']; break;
      case 'tea-item-mend': names = ['teaheal']; break;
      case 'oath-contact': names = ['finish']; break;
      case 'support-signature': if (cue.variant === 'arrival' && event.spawnedId === cue.anchorId) names = ['portal']; break;
    }
    if (cue.kind === 'watcher-signature' && cue.variant === 'grace') names = ['grace'];
    for (const id of names) push(id, id === 'portal' ? 'spawn' : 'impact', cue.anchorId, at,
      { source:cueSource, contact:true, cueKind:cue.kind });
  }
  return result;
}

const oriented = new Set(['bear','help','goldbear','blade','arc','back','finish','arrow','bolt','tray','bluetrail','ricochet','fire','thorn',
  'claws','staff','sweep','trayarc','cut','stonewave','mistwave','wave','fearwave','doom','time','jump','pull']);
const groundedWave = new Set(['wave', 'time', 'doom', 'fearwave', 'stonewave', 'mistwave']);

export function paintedPlacement(track: PaintedTrack, m: PaintedFxModule, points: BattleAnchors, width: number, height: number, progress: number) {
  const from = points[track.source], to = points[track.target];
  if (!from || !to || width <= 0 || height <= 0) return;
  const home = m.anchor === 'source' ? from : to;
  const figure = Math.max(24, (home.feet - home.y) * height / 100);
  const direction = to.x === from.x ? Number(from.x >= 50) * -2 + 1 : Math.sign(to.x - from.x);
  const torso = (point: typeof home) => ({ x: point.x * width / 100, y:(point.y * .53 + point.feet * .47) * height / 100 });
  let {x,y} = torso(home);
  let w = figure * m.widthInHeights, h = w * m.cell[1] / m.cell[0];
  let rotation = 0;
  if (track.fixed) {
    x = track.fixed.x * width / 100; y = track.fixed.y * height / 100;
  } else if (m.anchor === 'source') {
    x += direction * figure * .15;
    y += figure * .035;
  } else if (m.anchor === 'feet') {
    x = home.groundX * width / 100; y = home.feet * height / 100;
  } else if (m.anchor === 'shoulder') {
    x -= direction * figure * .30; y -= figure * .18;
  } else if (m.anchor === 'stage') {
    x = width * .50; y = height * .47; w = Math.min(width * .32, figure * m.widthInHeights); h = w;
  } else if (m.anchor === 'path' || m.anchor === 'segment') {
    let a = torso(from), b = torso(to);
    if (track.module === 'letters' || track.module === 'pull') [a, b] = [b, a];
    if (groundedWave.has(track.module)) {
      a.y = from.feet * height / 100 - figure * .10;
      b.y = to.feet * height / 100 - figure * .10;
      w = Math.min(width * .40, Math.max(w, figure * 2.45)); h = w * .60;
    }
    const dx = b.x - a.x, dy = b.y - a.y;
    if (m.anchor === 'segment') {
      x = (a.x + b.x) / 2; y = (a.y + b.y) / 2;
      w = Math.max(w * .50, Math.hypot(dx, dy) * 1.10);
      h = figure * .56;
      rotation = Math.atan2(dy, dx);
      if (rotation > Math.PI / 2) rotation -= Math.PI;
      if (rotation < -Math.PI / 2) rotation += Math.PI;
    } else {
      const p = progress * (track.shorten ? .79 : 1);
      x = a.x + dx * p; y = a.y + dy * p;
      if (['jump','tray','ricochet'].includes(track.module)) y -= Math.sin(p * Math.PI) * figure * .32;
      rotation = Math.atan2(dy, Math.max(1, Math.abs(dx))) * direction;
    }
  } else if (apparition.has(track.module) && from !== to) {
    x -= direction * figure * .58;
    y += figure * .055;
  }
  return { x, y, w, h, rotation, flip:direction < 0 && oriented.has(track.module),
    opacity: track.loop || progress < .79 ? 1 : Math.max(0, 1 - (progress - .79) * 3.2) };
}
