import { computed, onBeforeUnmount, shallowRef, watch, type Ref } from 'vue';
import { finishContacts } from './paintedMotion';
import { defeatDuration } from './poses';
import type { TacticalCombatEventDto } from '../combat/types/combatContracts';
import { isReadingTechnique } from './thomasReading';
import { basicSignature } from './nativeStrikeArt';
import type { Fighter } from './battle';
import { sealedRankArt } from './paintedGroundFx';
import { createPaintedAtlasCache, paintedLayers, paintedModule, paintedPreloadLayers } from './paintedFxCatalog';
import { paintBattleBeat, type PaintedBeat, type PaintedTrack } from './paintedFxTracks';
import type { TalentStageCue } from './talentStageEffects';
import type { CombatRank } from './ranks';

const illustrations = import.meta.glob<string>('../../assets/combat-fx/signatures/*.webp', {
  import: 'default', query: '?url', eager: true,
});
const art = Object.fromEntries(Object.entries(illustrations).map(([path,url]) => [path.split('/').pop()!, url]));
const signatureParts: Readonly<Record<string, readonly string[]>> = {
  mina: ['clock','echo','star'],
  thomas: ['grimoire','dial','prism'],
  'sentinelle-seuil': ['gate'],
};

type RankLane = { side: Fighter['side']; rank: CombatRank; near: {x:number;y:number}; far: {x:number;y:number} };
type Seal = { casterId:string; ranks:readonly CombatRank[]; safeRank?:CombatRank | null };
type Rewrite = { actorId: string; phase: 'cast'|'distortion'|'dialogue'|'wave'|'release'; step: number };

export function usePaintedBattleFx(input: {
  beat: Ref<PaintedBeat | null> | undefined;
  fighters: () => readonly Fighter[];
  defeats?: () => readonly Fighter[];
  cues: () => readonly TalentStageCue[];
  lanes: () => readonly RankLane[];
  seals: () => readonly Seal[];
  rewrite: () => Rewrite | null;
  motion: () => boolean;
  canPaint: () => boolean;
}) {
  const enabled = typeof window !== 'undefined' && new URLSearchParams(location.search).get('painted-fx') !== 'off';
  const revision = shallowRef(0);
  const cache = createPaintedAtlasCache(() => { revision.value++; }, undefined, art);
  function prepare(event: TacticalCombatEventDto) {
    if (!enabled || !event.skillKey) return;
    const ids = paintedPreloadLayers(event.skillKey);
    if (isReadingTechnique(event.skillKey)) ids.push('letters', 'book');
    if (event.impacts.some(hit => hit.critical)) ids.push('crit');
    if (event.impacts.some(hit => hit.dodged)) ids.push('dodge');
    if (event.impacts.some(hit => (hit.guardAbsorbed ?? 0) > 0)) ids.push('catch');
    if (event.impacts.some(hit => hit.effectiveness === 'Immune')) ids.push(...paintedLayers(96, 'immune'));
    const actor = input.fighters().find(fighter => fighter.id === event.actorId);
    const hero = actor && basicSignature(event, actor);
    if (hero === 'mina') ids.push('echo.webp','star.webp','pink');
    if (hero === 'thomas') ids.push('grimoire.webp','dial.webp','prism.webp','bluehit');
    if (event.skillKey === 'skill.mina.the-world') ids.push('clock.webp');
    if (event.skillKey === 'skill.hall.sentinel.gate' || event.skillKey === 'skill.hall.sentinel.gate.release')
      ids.push('gate.webp');
    return cache.prepare(ids);
  }
  // Pin the available artwork for the whole beat, including subsequent targets.
  // Persistent terrain, KO and dialogue cues have their own lifetimes.
  const atCast = shallowRef<Set<string>>();
  watch(() => input.beat?.value?.id, id => {
    atCast.value = id != null && input.beat?.value?.event.kind === 'Skill' ? cache.snapshot() : undefined;
  }, { flush:'sync', immediate:true });
  const available = (id: string) => atCast.value?.has(id) ?? cache.ready(id);
  const heldSince = new Map<string, number>();
  const layers = computed(() => {
    if (!enabled || !input.canPaint()) return [];
    const beat = input.beat?.value;
    const fighters = input.fighters();
    const tracks = beat ? paintBattleBeat(beat, fighters, input.cues(), input.motion()) : [];
    if (input.motion()) for (const fighter of input.defeats?.() ?? []) {
      if (fighter.defeatAt == null) continue;
      for (const module of paintedLayers(100, 'ko'))
        tracks.push({ id: 'ko:' + fighter.id, module, phase:'release', source:fighter.id, target:fighter.id,
          start:fighter.defeatAt, duration:defeatDuration });
    }
    const held = new Set<string>();
    const now = performance.now();
    const started = (id: string) => {
      held.add(id);
      let value = heldSince.get(id);
      if (value == null) heldSince.set(id, value = now);
      return value;
    };
    if (input.motion()) for (const fighter of fighters) {
      if (!fighter.hp || ![...fighter.otherEffects ?? [], ...fighter.periodicEffects ?? []].some(effect => effect.key === 'mina.miniature')) continue;
      const key = `miniature:${fighter.id}`;
      tracks.push({ id:key, module:'tiny', phase:'status', source:fighter.id, target:fighter.id, loop:true,
        start:started(key), duration:800 });
    }
    const living = new Set(fighters.filter(f => f.hp > 0).map(f => f.id));
    // Announce the server's two lanes during the cast, then retain their start
    // times across the replay snapshot. A single-rank seal keeps its old timing.
    const incoming = beat?.event.skillKey === 'skill.hall.sentinel.gate' && beat.settled == null
      && beat.event.sentinelSeal?.casterId === beat.event.actorId ? beat.event.sentinelSeal : null;
    const seals = incoming ? [...input.seals().filter(s => s.casterId !== incoming.casterId), incoming] : input.seals();
    if (input.motion()) for (const seal of seals) {
      if (!living.has(seal.casterId)) continue;
      for (const rank of new Set(seal.ranks)) {
        if (rank === seal.safeRank) continue;
        const key = `pending:${seal.casterId}:${rank}`;
        tracks.push({ id:key, module:sealedRankArt(seal), phase:'status', source:seal.casterId, target:seal.casterId,
          rank, loop:true, start:started(key), duration:800 });
      }
    }
    const rewrite = input.rewrite();
    if (rewrite) {
      const row = 'skill.hall.himlit.rewrite';
      const names = rewrite.phase === 'cast' ? [...paintedLayers(row,'rise'),...paintedLayers(row,'summon')]
        : paintedLayers(row, {distortion:'distort', dialogue:'dialogue', wave:'final', release:'release'}[rewrite.phase]);
      for (const module of names) {
        const id = `rewrite:${rewrite.step}:${module}`;
        tracks.push({ id, module, phase:rewrite.phase === 'cast' ? 'cast' : 'release',
          source:rewrite.actorId, target:rewrite.actorId, start:started(id),
          ...(rewrite.phase === 'dialogue' && {loop:true}), duration:rewrite.phase === 'cast' ? module === 'sigil' ? 1800 : 780 : 530,
          ...(module === 'sigil' ? {fixed:{x:50,y:45}} : module === 'vortex' ? {fixed:{x:50,y:48}}
            : module === 'doom' ? {fixed:{x:50,y:55}} : {}) });
      }
    }
    for (const key of heldSince.keys()) if (!held.has(key)) heldSince.delete(key);
    return tracks.flatMap(track => {
      if (!track.rank) return [track];
      const lane = input.lanes().find(lane => lane.side === 'ally' && lane.rank === track.rank);
      if (!lane) return [];
      if (input.motion() && (track.module === 'gatehold'
        || (track.module === 'quake' && beat?.event.skillKey === 'skill.hall.sentinel.gate.release'))) {
        const { far, near } = lane;
        // Bound the doorway by the narrowest (far) gap, even on ultrawide stages.
        const width = Math.min(12, ...input.lanes().filter(other => other.side === 'ally' && other.rank !== lane.rank)
          .map(other => Math.abs(other.far.x - far.x))) * .89;
        return [{ ...track, gate: { far, near, width } }];
      }
      return [{ ...track, fixed: { x: lane.near.x * .64 + lane.far.x * .36, y: lane.near.y * .64 + lane.far.y * .36 } }];
    });
  });
  // The first cast may be shorter than a network round trip. Warm only the
  // figures that entered this fight, including later reinforcements.
  watch(() => input.fighters().map(fighter => fighter.figure), figures => {
    if (!enabled) return;
    for (const figure of figures) for (const part of signatureParts[figure] ?? [])
      cache.load(part + '.webp');
  }, { immediate:true });
  const preloadSignature = computed(() => new Set(input.fighters().flatMap(fighter => Object.keys(fighter.spellRegisters ?? {})).sort()));
  watch(preloadSignature, keys => {
    if (!enabled) return;
    for (const id of new Set([
      ...[...keys].flatMap(paintedPreloadLayers), 'bear','help','goldbear','tiny','small','pink','mint','cage','violet','bless','burn','wings',
      'big','medium','call','bud','wave','lily','ruby','book','letters','scan','confirm','portal','crack','gatehold',
      'fault','gatefault','quake','rock','slide','hit','blade','staff','punch','claws','catch','dodge','grace',
      'tray','trail','brass','ricochet','shield','glass','leaf','ward','weaken','knot','node','link','shadow','eye',
      'base','readfloor','ash','bloom','sweep','fade',
      'bluehit','arc','back','finish','ember','land','arrow','bolt','fire','quill','paper','prism',
    ])) cache.load(id);
  }, { immediate:true });
  watch(layers, tracks => { for (const track of tracks) cache.load(track.module); }, { immediate:true });
  onBeforeUnmount(() => cache.dispose());
  const ready = computed(() => {
    revision.value;
    // Treat the paired reading art atomically: a missing book or glyph atlas
    // leaves the SVG reading trace available instead of showing a half effect.
    return layers.value.filter(track => (track.gate ||
      (track.phase === 'cast' || track.phase === 'impact' ? available(track.module) : cache.ready(track.module)))
      && (!(track.readingPacket || track.readingBook) || available('letters') && available('book'))
      && ((track.minaState !== 'lattice' && track.minaState !== 'lattice-floor') || available('cage') && available('violet')));
  });
  const visible = computed<readonly PaintedTrack[]>((previous) => {
    const beat = input.beat?.value;
    if (!beat || !input.motion() || !input.canPaint()) return ready.value;
    return finishContacts(ready.value, previous ?? [], beat.id, performance.now());
  });
  const motes = computed(() => visible.value.filter(track => paintedModule(track.module)?.layer === 'foreground'));
  const below = computed(() => {
    const low = visible.value.filter(track => paintedModule(track.module)?.layer !== 'foreground');
    const ground = (track: PaintedTrack) => paintedModule(track.module)?.layer === 'ground';
    return [...low.filter(ground), ...low.filter(track => !ground(track))];
  });
  const replaces = (phase: PaintedTrack['phase'], target?: string, only?: readonly string[]) =>
    ready.value.some(track => track.phase === phase && (!target || track.target === target) && (!only || only.includes(track.module)));
  const replacesCue = (cue: TalentStageCue) =>
    ready.value.some(track => track.cueKind === cue.kind && track.target === cue.anchorId)
      || (cue.kind === 'thomas-signature' && cue.variant === 'link' && replaces('cast',undefined,['link']))
      || (cue.kind === 'support-signature' && cue.variant.startsWith('alert-') && replaces('impact',cue.anchorId,['ward','weaken']))
      || (cue.kind === 'mane-signature' && cue.variant === 'brotherly-love' && replaces('impact',cue.anchorId,['glass','leaf','grace']))
      || (cue.kind === 'watcher-signature' && ['inquisition','sentence'].includes(cue.variant) && replaces('impact',cue.anchorId,['shadow','eye']))
      || (cue.kind === 'judgement' && replaces('cast',undefined,['wave']))
      || (cue.kind === 'tea-item-cast' && replaces('cast',undefined,['tea']))
      || (cue.kind === 'mina-signature' && cue.variant === 'echo-armed' && replaces('status',cue.anchorId,['tiny']))
      || (['skill-art','glyph','mina-signature','hall-signature','training-signature'].includes(cue.kind) && replaces('impact',cue.anchorId));
  function assetsReady(ids: readonly string[]) {
    revision.value;
    return enabled && ids.every(available);
  }
  return { prepare, motes, below, ready, visible, enabled, replaces, replacesCue, assetsReady };
}
