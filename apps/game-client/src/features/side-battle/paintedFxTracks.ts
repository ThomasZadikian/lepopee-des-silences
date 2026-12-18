import { hasRecordedEffect } from './battleImpactPresentation';
import { tacticalSupportImpact } from './supportSignatures';
import { flight } from './paintedMotion';
import type { TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';
import type { BattlePose, Fighter } from './battle';
import type { BattleAnchors } from './formation';
import { minaSignatureImpact } from './minaSignatureImpact';
import { minaAtlasBeam, minaResultState, minaStatePlacement, type PaintedMinaState } from './paintedMinaStates';
import type { MinaEchoChoreography } from './minaEchoChoreography';
import { paintedEnemyEffectKeys, paintedEnemyGrandServiceSecondary, paintedEnemyVariant } from './paintedEnemyFx';
import { readingBookAnchor, readingPacketPlacement, readingPackets, type ReadingPacket } from './thomasReadingFlow';
import { readSubjects } from './thomasReading';
import { paintedHeroEventVariant, paintedHeroVariant } from './paintedHeroFx';
import { paintedLayers, paintedModule, type PaintedFxModule } from './paintedFxCatalog';
import { sentinelFractureMs } from './poses';
import type { CombatRank } from './ranks';
import type { TalentStageCue } from './talentStageEffects';
import { trayFlightPlacement, type TrayRebound, type TrayStage } from './paintedTrayFlight';
import { judgementCrest, judgementDestination } from './paintedManeFlow';

export type PaintedPhase = 'cast' | 'impact' | 'status' | 'spawn' | 'ground' | 'release';
export type PaintedBeat = {
  id: number;
  event: TacticalCombatEventDto;
  pose: BattlePose;
  start: number;
  settled?: number;
  trayRebound?: TrayRebound;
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
  minaEcho?: MinaEchoChoreography;
  minaState?: PaintedMinaState;
  approach?: boolean;
  shorten?: boolean;
  rank?: CombatRank;
  gate?: { far: {x:number;y:number}; near: {x:number;y:number}; width: number };
  fixed?: { x: number; y: number };
  cueKind?: TalentStageCue['kind'];
  maneFlow?: 'healing' | 'thorns';
  readingPacket?: ReadingPacket;
  readingIndex?: string;
  readingBook?: true;
  trayTravel?: TrayStage;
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
  // One throw for both techniques. Grand service alone can schedule a second flight.
  if (key === 'skill.hall.plateau.service' && (signal.kind === 'cast' || signal.kind === 'impact'))
    return paintedLayers('skill.hall.plateau.grand-service', 'primary');
  const skill = aliasKey(key);
  if (!skill) return [];
  return paintedLayers(skill, paintedHeroVariant(skill, signal) ?? paintedEnemyVariant(skill, signal));
}

function forImpact(event: TacticalCombatEventDto, impact: TacticalImpactDto, step: number, pose: BattlePose, cues: readonly TalentStageCue[]) {
  if (invalid(impact)) return impact.dodged ? [...paintedLayers(96, 'dodge')]
    : impact.effectiveness === 'Immune' ? [...paintedLayers(96, 'immune')] : [];
  if (pose.basicSignature)
    return impact.combatantId !== event.actorId && impact.vitalityDelta > 0 ? [pose.basicSignature === 'mina' ? 'pink' : 'bluehit'] : [];
  if (event.kind === 'Tick') {
    const key = impact.periodicEffect?.effectKey;
    if (impact.vitalityDelta !== 0 || (impact.guardAbsorbed ?? 0) > 0)
      return [...paintedLayers(93, key ?? undefined), ...(key === 'canon.skill.sursaut-memoriel:DamageOverTime' ? ['inktick'] : []),
        ...(key?.startsWith('item.hall.butler-tea') ? ['teatick'] : [])];
    return [];
  }
  if (event.skillKey === 'skill.mina.the-world') return []; // Suspension uses the replayed status snapshot.
  if (event.skillKey === 'skill.hall.plateau.service' && impact.combatantId !== (pose.plateauArt?.primaryId ?? pose.target)) return [];
  if (event.skillKey === 'skill.mane.brotherly-love') {
    // The guard can be granted even with healing blocked or the ally already at full HP.
    return [...(impact.vitalityDelta < 0 ? paintedLayers(event.skillKey, 'cover') : []),
      ...(hasRecordedEffect(impact, 'mane.brotherly-love.guard') ? paintedLayers(event.skillKey, 'support') : [])];
  }
  if (event.skillKey === 'skill.thomas.tactical-alert') {
    const signal = tacticalSupportImpact(event.skillKey, impact);
    return signal ? [...paintedLayers(event.skillKey, signal === 'alert-guard' ? 'ally' : 'enemy')] : [];
  }
  const effectKeys = paintedEnemyEffectKeys(impact);
  const meaningful = impact.vitalityDelta !== 0 || (impact.guardAbsorbed ?? 0) > 0 || (impact.guardGranted ?? 0) > 0
    || impact.defeated || effectKeys.length > 0 || !!minaSignatureImpact(event, impact);
  if (!meaningful) return [];
  let cue = resultCue(event, impact);
  const local = cues.filter(cue => cue.anchorId === impact.combatantId);
  const read = local.find(cue => cue.kind === 'analyst-reading');
  if (read?.kind === 'analyst-reading') {
    const harmful = impact.vitalityDelta > 0 || (impact.guardAbsorbed ?? 0) > 0;
    cue = effectKeys.includes('thomas.ally-protection') ? 'protect'
      : event.skillKey === 'skill.thomas.analyst' && harmful
        && impact.nonVitalityEffectsBefore?.some(effect => effect.key === 'thomas.analyzed') ? 'repeat'
      : event.skillKey === 'skill.thomas.synthesis' && harmful ? 'damage' : 'read';
  }
  if (local.some(cue => cue.kind === 'restoration')) cue = 'restoration';
  if (local.some(cue => cue.kind === 'mane-signature' && cue.variant === 'vengeance-retaliation')) cue = 'vengeance-retaliation';
  if (pose.porteurArt?.variant === 'rafale') {
    // Déchaîné is a self-status, not a fourth slash. Also exclude shared/return targets.
    if (!pose.porteurArt.contactIds.includes(impact.combatantId)) return [];
    cue = (['first', 'middle', 'end'] as const)[pose.porteurArt.beat ?? 0];
  }
  const thomas = local.find(cue => cue.kind === 'thomas-signature');
  if (thomas?.kind === 'thomas-signature') cue = thomas.variant;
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
    if (event.skillKey === 'skill.mina.restoration' && (id === 'cage' || id === 'violet')
      && !minaResultState(event, impact, id)) return false;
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
    const id = `${beat.id}:${phase}:${targetId}:${module}:${options.rank ?? ''}:${options.readingIndex ?? ''}${options.minaEcho?.trail ? ':trail' : ''}`;
    const existing = result.find(track => track.id === id);
    if (existing) { if (options.cueKind) existing.cueKind = options.cueKind; return; }
    result.push({ id, module, phase, source, target: targetId, start: at,
      duration: motion ? Math.min(900, Math.max(280, Math.round(m.frames * 1150 / m.fps))) : 330, ...options });
  }
  if (event.kind === 'Skill' && event.skillKey === 'skill.porteur.counter-guard')
    push('shield', 'cast', source, start, { duration: actionDuration });
  const firstSignature = event.impacts.map(impact => minaSignatureImpact(event, impact)).find(Boolean);
  const minaBeam = minaAtlasBeam(event);
  if (motion && minaBeam?.state === 'stitch' && shown?.targetId !== minaBeam.targetId)
    push('tiny', 'cast', minaBeam.targetId, start, { duration: Math.max(120, contactLead), minaState: 'stitch' });
  const castCue = firstSignature ?? (event.skillKey === 'skill.thomas.mutual-link' ? 'link'
    : event.skillKey === 'skill.thomas.alteration' && event.impacts.some(hit => paintedEnemyEffectKeys(hit).includes('thomas.altered')) ? 'alteration'
    : pose.standProud === 'heal' ? 'heal' : pose.standProud === 'strike' ? 'damage'
    : event.skillKey === 'skill.mane.compassion' ? 'compassion-prepare' : undefined);
  const signaled = { cue:castCue, visual: event.visual ?? pose.motion, targetCount: event.impacts.length };
  let castLayers = event.kind === 'Skill' || event.kind === 'Item' ? selected(event.skillKey, { ...signaled, kind:'cast' }) : [];
  // The large, split-hand illustration is drawn by MinaTimeSuspension.
  // Avoid a second low-resolution dial or a generic projectile under the illustration.
  if (event.skillKey === 'skill.mina.the-world' || (motion && pose.basicSignature)) castLayers = [];
  if (firstSignature?.startsWith('gold-')) castLayers = selected(event.skillKey, {...signaled,kind:'status'});
  if (pose.standProud === 'restoration') castLayers = paintedLayers('skill.mina.restoration','strike').filter(id => id === 'bear');
  if (pose.reading && event.kind === 'Skill') {
    // All tracks share the same book; source/target fields remain reader/subject
    // for contact lookups. The geometry explicitly travels the other way.
    castLayers = castLayers.filter(id => id !== 'letters' && id !== 'book');
    const { ids, variant } = readSubjects(event);
    const subjects = ids.filter(id => fighters.some(fighter => fighter.id === id));
    if (subjects.length) {
      push('book', 'cast', source, start, { readingBook: true, duration: actionDuration });
      for (const [subjectIndex, id] of subjects.entries())
        for (const [index, path] of readingPackets(variant, subjects.length, subjectIndex, actionDuration, motion).entries())
          push('letters', 'cast', id, start + path.delay, {
            readingPacket: path.packet, readingIndex: String(index),
            duration: path.duration, cueKind: 'analyst-reading',
          });
    }
  }
  const additionalCast = event.skillKey === 'skill.hall.butler.bow-fear' ? paintedLayers(event.skillKey ?? '', 'wave') : [];
  for (const id of [...castLayers, ...additionalCast]) {
    // A segment would leave a second, straight trail underneath the curved wake.
    if (id === 'trail' && castLayers.includes('tray') && pose.plateauArt) continue;
    const m = paintedModule(id);
    if (!m || m.phase === 'hold') continue;
    const isApparition = apparition.has(id);
    if (m.phase !== 'cast' && m.phase !== 'travel' && !isApparition && id !== 'clock' && !['spin1','spin2','spin3','woodarc','trayarc','sweep','oath','castle'].includes(id)) continue;
    let destination = target;
    if (id === 'wave' && event.skillKey === 'skill.mane.judgement') {
      destination = judgementDestination(fighters, source);
    } else if (formationWaves.has(id) && target === source) {
      const attacker = fighters.find(fighter => fighter.id === source);
      destination = fighters.filter(fighter => fighter.side !== attacker?.side && fighter.hp > 0)
        .sort((a, b) => Number(b.rank === 'back') - Number(a.rank === 'back'))[0]?.id ?? target;
    }
    const recipient = id === 'bud' && event.skillKey === 'skill.mane.compassion' && target !== source
      ? event.impacts.find(result => result.combatantId === target && !invalid(result) && result.vitalityDelta !== 0)
      : undefined;
    const compassion: PaintedTrack['maneFlow'] = recipient && (recipient.vitalityDelta < 0 ? 'healing' : 'thorns');
    const duration = compassion ? contactLead : m.phase === 'travel' ? contactLead : id === 'clock' ? actionDuration
      : isApparition ? actionDuration : Math.min(actionDuration, 715);
    if (id === 'goldbear' && minaBeam && (minaBeam.state === 'gold-travel' || minaBeam.state === 'gold-rise')) {
      push(id, 'cast', minaBeam.targetId, start, { duration: Math.max(120, duration), minaState: minaBeam.state });
      continue;
    }
    if ((event.skillKey === 'skill.mina.stand-proud' && (id === 'bear' || id === 'help'))
      || (event.skillKey === 'skill.mina.restoration' && id === 'bear')) {
      const variant = id === 'bear' ? 'strike' : 'heal';
      const contacts = targetRaw.some(hit => !invalid(hit) && (variant === 'strike'
        ? hit.vitalityDelta > 0 || (hit.guardAbsorbed ?? 0) > 0 : hit.vitalityDelta < 0));
      // A missed cast still recoils at its reveal. With no described target
      // (e.g. heal at full HP), settle simply ends the visual preparation.
      const resolved = shown?.targetId === destination ? shown.at : targetRaw.length === 0 || !contacts ? settled : undefined;
      const actualContact = resolved != null ? Math.max(0, resolved - start) : undefined;
      const minaEcho: MinaEchoChoreography = {
        variant, expectedContact: contactLead, actualContact,
        outcome: contacts ? 'contact' : contactInvalid ? 'avoid' : 'none',
      };
      const echoDuration = Math.max(120, duration, (actualContact ?? contactLead) + (motion ? 420 : 180));
      if (motion && variant === 'strike' && event.skillKey === 'skill.mina.stand-proud')
        push(id, 'cast', destination, start, { duration: echoDuration, minaEcho: { ...minaEcho, trail: true } });
      push(id, 'cast', destination, start, { duration: echoDuration, contactAt: contactLead, approach: contactInvalid, minaEcho });
      continue;
    }
    if (id === 'tray' && (pose.plateauArt?.variant === 'service' || pose.plateauArt?.variant === 'grand')) {
      const timing = { duration: Math.max(120, duration), shorten: contactInvalid };
      const primary = pose.plateauArt.primaryId;
      if (motion) push('trail', 'cast', primary, start, { ...timing, trayTravel: 'throw-sweep' });
      push('tray', 'cast', primary, start, { ...timing, trayTravel: 'throw' });
      continue;
    }
    push(id, 'cast', destination, start, { duration: Math.max(120, duration), shorten: id !== 'wave' && contactInvalid,
      ...(compassion && { maneFlow:compassion }),
      approach: isApparition && contactInvalid,
      ...(isApparition && { contactAt: contactLead }) });
  }
  // Replace only the procedural footprint. Keep bespoke travel, telegraphs,
  // multi-hit chains and reduced-motion cues intact.
  const tone = pose.spellFootprint;
  if (motion && tone && event.kind === 'Skill' && !pose.lanternStrike && !pose.basicSignature
    && !pose.flurryChain && !pose.riposteChain && !pose.standProud && !pose.porteurArt
    && !event.sentinelSeal && !event.groundRanks?.length
    && !['skill.mina.the-world', 'skill.mane.brotherly-love', 'skill.thomas.tactical-alert'].includes(event.skillKey ?? '')
    && !result.some(track => track.phase === 'cast')) {
    const variant = tone === 'mend' ? 'bloom' : tone === 'lantern' ? 'scan' : tone;
    for (const id of paintedLayers(99, variant))
      push(id, 'ground', source, start, { duration: Math.min(780, contactLead + 160) });
  }
  if (settled != null) {
    if (event.spawnedId && fighters.some(fighter => fighter.id === event.spawnedId && fighter.hp > 0))
      push('portal', 'spawn', event.spawnedId, settled);
    if (event.kind === 'Move') push('slide', 'ground', source, start, { duration: Math.max(220, Math.min(550, actionDuration)) });
    // The double seal grows directly from its persistent mark. A second,
    // free-running fault sprite would cover the doorway as it appears.
    if (event.sentinelSeal?.casterId === source && !(motion && event.skillKey === 'skill.hall.sentinel.gate')) {
      for (const rank of event.sentinelSeal.ranks)
        for (const id of paintedLayers(event.skillKey ?? '', 'mark')) push(id, 'ground', source, settled, { rank });
    }
    const gate = event.skillKey === 'skill.hall.sentinel.gate.release';
    if (event.groundRanks?.length && (event.skillKey === 'skill.hall.sentinel.seal.release' || gate)) {
      for (const rank of event.groundRanks) {
        if (gate && motion) {
          push('quake', 'ground', source, settled, { rank, duration: sentinelFractureMs });
        } else {
          for (const id of paintedLayers(event.skillKey ?? '', gate ? 'release' : 'break'))
            push(id, 'ground', source, settled, { rank, duration: 540 });
        }
      }
    }
    if (event.skillKey === 'skill.training.boss.entrance' || event.skillKey === 'skill.training.boss.tremor')
      push('tremor', 'ground', source, settled);
  }
  if (motion && beat.trayRebound) {
    const { from, to, start: departure, duration, shorten } = beat.trayRebound;
    for (const [module, trayTravel] of [['ricochet', 'rebound-sweep'], ['tray', 'rebound']] as const)
      push(module, 'cast', to, departure, { source:from, duration, shorten, trayTravel });
  }
  if (shown) {
    for (const raw of rawFor(shown.targetId)) {
      for (const id of forImpact(event, raw, shown.step, pose, cues)) {
        if (id === 'oath' && result.some(track => track.module === 'oath' && track.phase === 'cast')) continue;
        const minaState = minaResultState(event, raw, id);
        push(id, raw.dodged || paintedModule(id)?.phase === 'release' ? 'release' : 'impact', shown.targetId, shown.at,
          { contact:true, ...(minaState && { minaState }) });
      }
      if (!invalid(raw) && (raw.guardAbsorbed ?? 0) > 0
        && !event.allyRedirects?.some(r => r.protectorId === raw.combatantId && r.kind === 'CounterGuard'))
        push('catch', 'impact', shown.targetId, shown.at, { contact:true, cueKind:'guard-signature' });
      if (!invalid(raw) && raw.critical) push('crit', 'impact', shown.targetId, shown.at, { contact:true });
    }
  }
  // Existing presentation cues already vetted by the event replay are authoritative
  // for effects that are neither a cast nor a standalone damage number.
  for (const cue of cues) {
    if (!shown && settled == null) continue;
    const at = shown?.at ?? settled ?? start;
    if (cue.kind === 'thomas-signature' && cue.variant === 'link') {
      // The server logs the bond on Thomas. Seal both ends of the same thread once.
      if (!shown || shown.targetId === source || shown.targetId === cue.anchorId) {
        push('node', 'impact', source, at, { contact:true, cueKind:cue.kind });
        push('node', 'impact', cue.anchorId, at, { contact:true, cueKind:cue.kind });
      }
      continue;
    }
    // Status snapshots need not carry a numeric readout. A confirmed cue can
    // accompany another recipient's number or the settlement alone.
    if ((cue.kind === 'mane-signature' && cue.variant === 'brotherly-love')
      || (cue.kind === 'support-signature' && cue.variant.startsWith('alert-'))) {
      if (shown?.targetId !== cue.anchorId) for (const raw of rawFor(cue.anchorId)) {
        if (invalid(raw)) continue;
        // A visible amount or status has its own reveal step.
        if (shown && (raw.vitalityDelta || raw.guardGranted || raw.guardAbsorbed || raw.appliedEffects?.length)) continue;
        for (const id of forImpact(event, raw, shown?.step ?? 0, pose, cues))
          push(id, 'impact', cue.anchorId, at, { contact:true, cueKind:cue.kind });
      }
      continue;
    }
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
      case 'analyst-reading': break; // Directional travelling packets already belong to this action.
      case 'restoration': if (rawFor(cue.anchorId).some(raw => raw.appliedEffects?.some(effect => effect.key === 'mina.diamond.immobile')))
        names = paintedLayers('skill.mina.restoration', 'immobilized'); break;
      case 'watcher-pull': names = ['pull']; break;
      case 'tea-item-mend': names = ['teaheal']; break;
      case 'oath-contact': names = ['finish']; break;
      case 'support-signature': if (cue.variant === 'arrival' && event.spawnedId === cue.anchorId) names = ['portal']; break;
    }
    if (cue.kind === 'watcher-signature' && cue.variant === 'grace') names = ['grace'];
    for (const id of names) {
      const minaState = cue.kind === 'bomb' ? `burst-${cue.variant}` as const
        : cue.kind === 'restoration' ? id === 'cage' ? 'lattice' : id === 'violet' ? 'lattice-floor' : undefined : undefined;
      push(id, id === 'portal' ? 'spawn' : 'impact', cue.anchorId, at,
        { source:cueSource, contact:true, cueKind:cue.kind, ...(minaState && { minaState }) });
    }
  }
  return result;
}

const oriented = new Set(['bear','help','goldbear','blade','arc','back','finish','arrow','bolt','tray','bluetrail','ricochet','fire','thorn',
  'claws','staff','sweep','trayarc','cut','stonewave','mistwave','wave','fearwave','doom','time','jump','pull']);
const groundedWave = new Set(['wave', 'time', 'doom', 'fearwave', 'stonewave', 'mistwave']);

export function paintedPlacement(track: PaintedTrack, m: PaintedFxModule, points: BattleAnchors, width: number, height: number, progress: number, animated = true) {
  const from = points[track.source], to = points[track.target];
  if (!from || !to || width <= 0 || height <= 0) return;
  if (track.minaState) return minaStatePlacement(track.minaState, from, to, width, height, progress, m.widthInHeights, animated);
  if (track.trayTravel) return trayFlightPlacement(track.trayTravel, from, to, width, height, progress, !!track.shorten, animated);
  if (track.readingPacket) return readingPacketPlacement(track.readingPacket, from, to, width, height, progress, animated);
  if (track.readingBook) {
    const book = readingBookAnchor(from, width, height);
    const size = Math.max(35, book.size * 1.03);
    return { x: book.x, y: book.y, w: size, h: size, flip: false, rotation: 0,
      opacity: animated ? Math.max(.40, Math.min(1, (1 - progress) / .18)) : .9 };
  }
  if (track.module === 'wave' && track.phase === 'cast') {
    const wave = judgementCrest(track,points,animated ? progress : .11);
    if (!wave) return;
    return { x:wave.center[0]*width/1000, y:wave.center[1]*height/600, w:width*(.13+.20*wave.flight),
      h:height*(.13+.21*wave.flight), rotation:0, flip:wave.side<0, opacity:(.72+.28*wave.flight)*wave.present };
  }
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
      const reach = track.shorten ? .79 : 1;
      const shot = animated && flight(track.module, progress, figure, dx * reach, dy * reach);
      const p = (shot ? shot.p : progress) * reach;
      x = a.x + dx * p; y = a.y + dy * p - (shot ? shot.lift : 0);
      if (['jump','tray','ricochet'].includes(track.module)) y -= Math.sin(p * Math.PI) * figure * .32;
      rotation = (shot ? shot.angle : Math.atan2(dy, Math.max(1, Math.abs(dx)))) * direction;
    }
  } else if (track.module === 'thorn' || track.module === 'lily') {
    // Thorn cuts across the torso. Frame the healed figure inside the petals.
    w = h = figure * (track.module === 'thorn' ? 1.24 : 1.52);
    y = home.feet * height / 100 - figure * (track.module === 'thorn' ? .53 : .63);
  } else if (apparition.has(track.module) && from !== to) {
    x -= direction * figure * .58;
    y += figure * .055;
  }
  return { x, y, w, h, rotation, flip:direction < 0 && oriented.has(track.module),
    opacity: track.loop || progress < .79 ? 1 : Math.max(0, (1 - progress) / .21) };
}
