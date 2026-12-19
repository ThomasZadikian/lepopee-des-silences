// The browser runs the actual /run route, renderers and animations. Only the
// HTTP service responses are fixtures; no renderer code is injected or mocked
// (except for the explicit no-WebGL scenario).
const fighters = {
  p: ['Le Porteur', 'character.player.self', 'front'],
  mina: ['Mina', 'character.mina', 'middle'],
  thomas: ['Thomas', 'character.thomas', 'middle'],
  mane: ['Mané', 'character.mane', 'back'],
  plateau: ['Porteur de Plateau', 'canon.enemy.porteur-plateau', 'front'],
  page: ['Page inachevée', 'canon.enemy.page-inachevee', 'middle'],
};
const rooms = {
  hall: ['Hall du Palais', 'room.halldentree', 'plateau', 0],
  palier: ['Le Palier', 'room.palier', 'page', 1],
};
const allies = ['p', 'mina', 'thomas', 'mane'];
export const attack = 'action.basic.attack';

const definition = (code, displayName = code, color = '#dac396') => ({ code, displayName, color, glyph: '◇' });
const future = () => new Date(Date.now() + 3_600_000).toISOString();
const node = {
  id: 'node-a', type: 'Combat', row: 1, lane: 3, riskLevel: 1, rewardProfile: 'Common',
  parentNodeIds: [], state: 'Available', isBoss: false, isInitial: true, hasChosenEventOption: false,
};

export async function palaceFixture(page, { room, resumeCombat = false, noWebGL = false, ambience, denseHall = false, ambienceAfterChoice, servant = false, servantHistory = [] }) {
  const [name, roomKey, enemy, depth] = rooms[room];
  const runId = `fixture-${room}`;
  const combatId = `combat-${room}`;
  const roomId = `room-${room}`;
  let phase = resumeCombat ? 'combat' : 'map';
  let progressed = false;
  let servantChoice;
  const servantId = 'cracked-tray';
  const servantProfile = 'event.hall.cracked-tray';
  function servantBenefits() {
    return servantChoice ? {
      deferredShards: servantChoice === 'help' ? 50 : servantChoice === 'watch' ? 25 : 0,
      bonusDamagePercent: servantChoice === 'help' ? 2 : 0,
      butlerProtectionPending: servantChoice === 'watch',
      escortFavorPending: servantChoice === 'report',
    } : null;
  }
  function servantDialogue() {
    if (servantChoice === 'report') return [{ speaker: 'Le Majordome', text: 'PLACEHOLDER · le Majordome' },
      { speaker: 'La servante', text: 'PLACEHOLDER · la servante' }];
    if (servantChoice === 'watch') return [{ speaker: 'La servante', text:
      'Le Majordome et ses satanées politesses. Et dire qu’il suffit de les lui rendre pour ne pas subir ses frappes entièrement.' }];
    return [{ speaker: 'La servante', text: servantChoice ? 'PLACEHOLDER · réponse' : 'Vous avez entendu le plateau. Vous n’avez pas vu l’enveloppe. D’accord ?' }];
  }
  function servantOutcome() {
    return { nodeId: servantId, eventTypes: ['Memory'], primaryEventType: 'Memory',
      resolutionKind: 'NarrativeFragmentRevealed', riskLevel: 0, rewardProfile: servantProfile,
      title: 'Le plateau fêlé', description: servantChoice ? 'Choix enregistré.' : 'Une rencontre sans combat.',
      requiresPlayerChoice: !servantChoice,
      choices: servantChoice ? [] : [
        ['help','L’aider discrètement','50 éclats au Palier · +2 % de dégâts dès maintenant'],
        ['watch','La regarder sans rien dire','25 éclats au Palier · Indice sur le Majordome'],
        ['report','Prévenir le Majordome','Faveur au prochain affrontement contre le Majordome'],
        ['pass','Ignorer la rencontre','Continuer sans gain ni souvenir'],
      ].map(([id,label,description]) => ({ id, label, description })),
      narrativeFragments: servantDialogue() };
  }
  const requests = [];
  const pageErrors = [];
  page.on('pageerror', error => pageErrors.push(error.message));

  await page.addInitScript(({ noWebGL }) => {
    sessionStorage.setItem('leds.selected-character-id', 'fixture-character');
    // Match the OS setting and never override the reduced-motion preference.
    if (!matchMedia('(prefers-reduced-motion: reduce)').matches)
      localStorage.setItem('leds.infinite-way.hall.motion', 'on');
    if (noWebGL) {
      const getContext = HTMLCanvasElement.prototype.getContext;
      HTMLCanvasElement.prototype.getContext = function(name, ...args) {
        return /webgl/i.test(String(name)) ? null : getContext.call(this, name, ...args);
      };
    }
    const history = [];
    window.presentationHistory = history;
    new MutationObserver(() => {
      const graph = document.querySelector('.graph');
      const overlays = [...document.querySelectorAll('[data-combat-handoff]')];
      const current = {
        map: graph?.dataset.renderer,
        combat: document.querySelector('dialog.side-battle .stage')?.dataset.renderer,
        oldMap: !!graph?.querySelector('.depth-fallback'),
        coverEntry: overlays.some(x => x.dataset.combatHandoff === 'entry' && x.dataset.handoffFrame === 'cover'),
        revealEntry: overlays.some(x => x.dataset.combatHandoff === 'entry' && x.dataset.handoffFrame === 'reveal'),
        coverReturn: overlays.some(x => x.dataset.combatHandoff === 'return' && x.dataset.handoffFrame === 'cover'),
        revealReturn: overlays.some(x => x.dataset.combatHandoff === 'return' && x.dataset.handoffFrame === 'reveal'),
      };
      if (JSON.stringify(history.at(-1)) !== JSON.stringify(current)) history.push(current);
    }).observe(document, { subtree: true, childList: true, attributes: true });
  }, { noWebGL });

  function unit(id, side, index) {
    const [displayName, sourceKey, rank] = fighters[id];
    const currentVitality = side === 'Enemy' && phase === 'resolved' ? 0 : 60;
    const legalTargetIds = side === 'Player' ? [enemy] : allies;
    return {
      rank, slot: index, skillCooldowns: {}, hasActed: false, canInspect: true,
      basicAttack: { damage: 60, category: 'Physical', legalTargetIds,
        targetPreviews: legalTargetIds.map(targetId => ({ targetId, kind: 'Damage', amount: 60, effectiveness: 'Neutral' })) },
      combatant: {
        id, displayName, sourceKey, sourceDefinitionKey: sourceKey, side, archetype: 'Soldier',
        rarity: side === 'Enemy' ? room === 'palier' ? 'Legendary' : 'Common' : null,
        maxVitality: 60, currentVitality, guard: 0, mana: 25, maxMana: 30, charge: 2,
        status: currentVitality > 0 ? 'Active' : 'Defeated',
        naturalEmotionalRegister: 'Neutral', effectiveAttackRegister: 'Neutral', incomingAffinities: [], skills: [],
      },
    };
  }
  function combat() {
    return { id: combatId, status: phase === 'resolved' ? 'Completed' : 'Active', roundNumber: 1,
      activeCombatantId: phase === 'resolved' ? null : 'p', initiativeOrder: [...allies, enemy],
      allies: allies.map((id, i) => unit(id, 'Player', i)), enemies: [unit(enemy, 'Enemy', 0)],
      usableBattleItems: [], usedOnceSkillKeys: [], canFlee: false };
  }
  // The actual Hall can put the eight-way split on rows 1, 2 or 3.
  const denseNodes = [];
  if (denseHall) {
    let previous = [];
    for (let row = 0; row < 8; row++) {
      const rowLanes = row === 3 ? [0, 2, 3, 4, 6, 7, 8, 10] : row === 4 ? [0, 3, 6, 10] : row >= 5 ? [3, 6] : [1, 3, 7, 9];
      const next = rowLanes.map((lane, i) => ({
        ...node, id: `hall-${row}-${lane}`, row, lane,
        type: row === 3 && i === 3 ? 'Rest' : 'Combat',
        isInitial: row === 0, state: row === 0 ? 'Available' : 'Locked',
        parentNodeIds: row === 0 ? [] : row === 3 ? [previous[Math.floor(i / 2)].id]
          : previous.length > rowLanes.length ? previous.slice(2 * i, 2 * i + 2).map(p => p.id) : [previous[i].id],
      }));
      denseNodes.push(...next);
      previous = next;
    }
    denseNodes.push({ ...node, id: 'exit-palier', row: 8, lane: 5, type: 'Exit', isInitial: false, state: 'Locked',
      parentNodeIds: previous.map(p => p.id), exitDestinationDisplayName: 'Palier' });
  }

  function run() {
    const current = { ...node, state: progressed || phase === 'resolved' ? 'Resolved' : phase === 'selected' ? 'Selected' : 'Available' };
    const next = { ...node, id: 'node-b', row: 2, parentNodeIds: [node.id], isInitial: false, state: progressed ? 'Available' : 'Locked' };
    const currentRoom = {
      id: roomId, depth, roomType: 'Main', theme: 'Memory',
      state: phase === 'selected' ? 'NodeSelected' : phase === 'resolved' ? 'NodeResolved' : 'Active',
      currentNodeDepth: progressed || phase !== 'map' ? 1 : 0,
      maxNodeDepth: denseHall ? 8 : 2, totalNodeCount: denseHall ? denseNodes.length : 2,
      bossPreview: null, nodes: denseHall ? denseNodes : [current, next],
      availableNodes: phase === 'map' ? denseHall ? denseNodes.filter(n => n.isInitial) : [progressed ? next : current] : [],
      groundItems: [], catalogRoomKey: roomKey, catalogName: name, canOpenEntranceMerchant: true,
    };
    if (servant) {
      const parent = { ...node, row: 0, state: 'Resolved' };
      const maid = { ...node, id: servantId, type: 'Memory', rewardProfile: servantProfile,
        row: 1, lane: 2, isInitial: false, parentNodeIds: [parent.id],
        state: progressed || phase === 'resolved' ? 'Resolved' : phase === 'selected' ? 'Selected' : 'Available',
        hasChosenEventOption: !!servantChoice };
      const after = { ...next, parentNodeIds: [maid.id] };
      currentRoom.nodes = [parent, maid, after];
      currentRoom.availableNodes = phase === 'map' ? [progressed ? after : maid] : [];
      currentRoom.totalNodeCount = 3;
    }
    return {
      ambience, revision: 1, hallCrackedTrayOutcome: servant && phase === 'resolved' ? servantOutcome() : null,
      hallCrackedTrayBenefits: servant ? servantBenefits() : null,
      id: runId, playerId: 'player-fixture', seed: 'stable-fixture', generatorVersion: 'fixture', markovMatrixVersion: 'fixture',
      status: 'Active', mode: 'Normal', activeCombatId: phase === 'combat' ? combatId : null,
      currentDepth: depth, currentRoomIndex: depth, currentRoomNumber: depth + 1, currentRoom, rooms: [currentRoom],
      party: { members: allies.map(id => ({
        id, definitionKey: fighters[id][1], displayName: fighters[id][0], maxVitality: 60, currentVitality: 60,
        guard: 0, mana: 25, maxMana: 30, charge: 0, isActive: true, isDefeated: false, skills: [],
      })) },
      activePalaceLaws: [], inventoryItems: [], runItemCapacity: 10,
    };
  }

  // Local smoke tests do not depend on third-party font availability.
  await page.route('https://fonts.googleapis.com/**', route => route.fulfill({ contentType: 'text/css', body: '' }));
  await page.route(url => url.pathname.startsWith('/api/'), async route => {
    const request = route.request();
    const path = new URL(request.url()).pathname;
    const method = request.method();
    requests.push({ method, path, body: request.postDataJSON() });
    const reply = json => route.fulfill({ status: 200, json });
    if (ambience && path.endsWith("/palace/interactions")) {
      ambience = ambienceAfterChoice ?? { ...ambience, traces: [], offers: [], history: ["Un lys reste sur le fauteuil."] };
      return reply({ ...run(), revision: 2 });
    }
    if (path === '/api/v2/account/refresh') return reply({ accountId: 'fixture', sessionId: 'fixture',
      accessToken: 'local-fixture-token', accessTokenExpiresAtUtc: future() });
    if (path === '/api/v2/account/me') return reply({ accountId: 'fixture', role: 'Player', displayName: 'Fixture', characters: [] });
    if (path.endsWith('/profile')) return reply({ playerId: 'player-fixture', characters: [], inventory: [],
      progression: { palaceShardCount: 0, palaceRelationshipHistory: [...servantHistory, ...(['help', 'report'].includes(servantChoice)
        ? [{ npcKey: 'servant', choice: servantChoice, occurredAtUtc: '2026-12-19T13:00:00Z', runId }] : [])] } });
    if (path === '/api/v2/emotional-registers') return reply({ version: 'fixture', definitions: [
      { ...definition('Neutral', 'Neutre'), incomingAffinities: [{ incomingRegister: 'Neutral', outcome: 'Neutral', multiplier: 1 }] },
    ] });
    if (path === '/api/v2/item-types') return reply({ version: 'fixture', definitions: [definition('Consumable', 'Consommable')] });
    if (path === '/api/v2/item-effect-types') return reply({ version: 'fixture', definitions: [definition('Heal', 'Soin')] });
    if (path === '/api/v2/item-rarities') return reply({ version: 'fixture', definitions: [
      definition('Common', 'Commun'), definition('Legendary', 'Légendaire'),
    ].map(d => ({ ...d, palaceShardCost: 0 })) });
    if (path === `/api/v2/runs/${runId}`) return reply({ run: run() });
    if (path.endsWith('/encounter-previews')) return reply({ roomId, previews: (denseHall ? denseNodes.filter(n => n.type === 'Combat').map(n => n.id) : ['node-a', 'node-b']).map(nodeId => ({
      nodeId, enemyKey: fighters[enemy][1], displayName: fighters[enemy][0], rarity: room === 'palier' ? 'Legendary' : 'Common',
    })) });
    if (path.endsWith('/enter')) { phase = 'selected'; return reply({ run: run() }); }
    if (servant && path.endsWith('/current-event/choice')) {
      servantChoice = request.postDataJSON().choiceId;
      return reply({ run: run(), choiceResult: { choiceId: servantChoice, description: 'Choix enregistré.',
        narrativeFragments: servantOutcome().narrativeFragments } });
    }
    if (path.endsWith('/current-event/resolve')) {
      if (servant) { phase = 'resolved'; return reply({ run: run(), outcome: servantOutcome() }); }
      phase = 'combat';
      return reply({ run: run(), tacticalCombat: combat(), tacticalEvents: [], outcome: null });
    }
    if (path.endsWith('/tactical-combat')) return reply(combat());
    if (path.endsWith('/skill')) {
      const { actorId, targetCombatantId, skillKey } = request.postDataJSON();
      phase = 'resolved';
      return reply({ combat: combat(), events: [{
        kind: 'Skill', actorId, actorName: fighters[actorId][0], skillKey, skillName: 'Attaque',
        targetId: targetCombatantId, visual: 'sword',
        impacts: [{ combatantId: targetCombatantId, vitalityDelta: 60, defeated: true, missed: false }],
      }], logEntries: [] });
    }
    if (path.endsWith('/progress')) { phase = 'map'; progressed = true; return reply({ run: run() }); }
    if (path.includes('/game-session/')) return reply({ status: 'Active', sessionId: 'fixture', expiresAtUtc: future() });
    throw new Error(`Requête non prévue par la fixture : ${method} ${path}`);
  });
  return { enemy, requests, pageErrors, url: `/run/${runId}` };
}
