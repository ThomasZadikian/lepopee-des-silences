import { computed, onBeforeUnmount, shallowRef, watch, type Ref } from 'vue';
import { finishContacts } from './paintedMotion';
import { defeatDuration } from './poses';
import type { TacticalCombatEventDto } from '../combat/types/combatContracts';
import { paintedEventAssets, paintedRosterAssets } from './paintedFxPreload';
import type { Fighter } from './battle';
import { sentinelFloorPhase } from './paintedGroundFx';
import { createPaintedAtlasCache, paintedLayers, paintedModule } from './paintedFxCatalog';
import { paintBattleBeat, type PaintedBeat, type PaintedTrack } from './paintedFxTracks';
import type { TalentStageCue } from './talentStageEffects';
import type { CombatRank } from './ranks';

const illustrations = import.meta.glob<string>('../../assets/combat-fx/signatures/*.webp', {
  import: 'default', query: '?url', eager: true,
});
const art = Object.fromEntries(Object.entries(illustrations).map(([path,url]) => [path.split('/').pop()!, url]));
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
  const revision = shallowRef(0);
  const logged = new Set<string>();
  const cache = createPaintedAtlasCache(() => { revision.value++; }, undefined, art, id => {
    if (logged.has(id)) return;
    logged.add(id);
    console.warn('[Effets du Palais] Ressource graphique indisponible :', id);
  });
  function prepare(event: TacticalCombatEventDto) {
    return cache.prepare(paintedEventAssets(event, input.fighters().find(fighter => fighter.id === event.actorId)));
  }
  // Pin the available artwork for the whole beat, including subsequent targets.
  // Persistent terrain, KO and dialogue cues have their own lifetimes.
  const atCast = shallowRef<Set<string>>();
  watch(() => input.beat?.value?.id, id => {
    const kind = input.beat?.value?.event.kind;
    atCast.value = id != null && input.motion() && (kind === 'Skill' || kind === 'Item') ? cache.snapshot() : undefined;
  }, { flush:'sync', immediate:true });
  const available = (id: string) => atCast.value?.has(id) ?? cache.ready(id);
  const heldSince = new Map<string, number>();
  const layers = computed(() => {
    if (!input.canPaint()) return [];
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
    // Begin on the server-marked lanes during the cast, then retain their start
    // times across the replay snapshot. The safe lane remains unpainted.
    const floorPhase = sentinelFloorPhase(beat?.event.skillKey);
    const incoming = beat && floorPhase === 'mark' && beat.settled == null
      && beat.event.sentinelSeal?.casterId === beat.event.actorId ? beat.event.sentinelSeal : null;
    const seals = incoming ? [...input.seals().filter(s => s.casterId !== incoming.casterId), incoming] : input.seals();
    for (const seal of seals) {
      if (!living.has(seal.casterId)) continue;
      for (const rank of new Set(seal.ranks)) {
        if (rank === seal.safeRank) continue;
        const key = `pending:${seal.casterId}:${rank}`;
        tracks.push({ id:key, module:'gatehold', phase:'status', source:seal.casterId, target:seal.casterId,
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
      if (track.module === 'gatehold' || (track.module === 'quake' && floorPhase === 'release')) {
        const { far, near } = lane;
        // Bound the doorway by the narrowest (far) gap, even on ultrawide stages.
        const width = Math.min(12, ...input.lanes().filter(other => other.side === 'ally' && other.rank !== lane.rank)
          .map(other => Math.abs(other.far.x - far.x))) * .89;
        return [{ ...track, gate: { far, near, width } }];
      }
      return [{ ...track, fixed: { x: lane.near.x * .64 + lane.far.x * .36, y: lane.near.y * .64 + lane.far.y * .36 } }];
    });
  });
  // Key by asset set, not by changing health/positions during replay. Reinforcements
  // can extend the set without re-enqueueing unrelated art on each impact.
  watch(() => JSON.stringify(paintedRosterAssets(input.fighters())), () => {
    for (const id of paintedRosterAssets(input.fighters())) cache.load(id);
  }, { immediate:true });
  watch(layers, tracks => { for (const track of tracks) cache.load(track.gate ? 'gate.webp' : track.module); }, { immediate:true });
  onBeforeUnmount(() => cache.dispose());
  const ready = computed(() => {
    void revision.value;
    // Skip an unavailable layer without selecting a different animation.
    // Book/letters and the two panels of the lattice are atomic.
    return layers.value.filter(track => (track.gate ? cache.ready('gate.webp') :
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
  function assetsReady(ids: readonly string[]) {
    void revision.value;
    return ids.every(available);
  }
  return { prepare, motes, below, ready, visible, assetsReady };
}
