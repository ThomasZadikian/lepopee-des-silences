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


const definition = (code, displayName = code, color = '#dac396') => ({ code, displayName, color, glyph: '◇' });
const future = () => new Date(Date.now() + 3_600_000).toISOString();

export async function palaceFixture(page, {room='hall', noWebGL=false, ambience, ambienceAfterChoice, camp, tray, archive=false, selectCharacter=true}={}) {
  const [name,roomKey,,depth]=rooms[room];
  const runId='c0476796-8d48-4aeb-82f5-ba45daab2fef', roomId='103ec730-d39c-4486-a3b6-a12bd198e596';
  let revision=1, movementRevision=1;
  const entry=camp?.site.approachCell ?? tray?.approachCell ?? {column:48,row:room==='hall'?75:72};
  let position=entry;
  let rested=false;
  const sites=[{landmark:'First',cell:entry,discovered:true,range:.75},
    {landmark:'Second',cell:{column:49,row:71},discovered:false,range:.75}];
  const requests = [];
  const pageErrors = [];
  page.on('pageerror', error => pageErrors.push(error.message));

  await page.addInitScript(({ noWebGL, selectCharacter }) => {
    if (selectCharacter) sessionStorage.setItem('leds.selected-character-id', 'fixture-character');
    // Match the OS setting and never override the reduced-motion preference.
    if (!matchMedia('(prefers-reduced-motion: reduce)').matches)
      localStorage.setItem('leds.infinite-way.hall.motion', 'on');
    if (noWebGL) {
      const getContext = HTMLCanvasElement.prototype.getContext;
      HTMLCanvasElement.prototype.getContext = function(name, ...args) {
        return /webgl/i.test(String(name)) ? null : getContext.call(this, name, ...args);
      };
    }

  }, {noWebGL, selectCharacter});
  function run() {
    const currentRoom={id:roomId,catalogRoomKey:roomKey,catalogName:name,state:'Active',depth,groundItems:[]};
    return {ambience,revision,id:runId,playerId:'player-fixture',status:'Active',mode:'Normal',
      explorationMode:archive?'legacyNode':'spatial',activeCombatId:null,
      currentDepth: depth, currentRoomIndex: depth, currentRoomNumber: depth + 1, currentRoom, rooms: [currentRoom],
      party: { members: allies.map(id => ({
        id, definitionKey: fighters[id][1], displayName: fighters[id][0], maxVitality: 60, currentVitality: id === 'p' && camp ? (rested ? 45 : 30) : 60,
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

    if (ambience && path.endsWith('/palace/choices')) {
      ambience = ambienceAfterChoice ?? { ...ambience, traces: [], offers: [], history: ["Un lys reste sur le fauteuil."] };
      return reply({status:'Applied',runRevision:++revision,ambience});
    }
    if (path === '/api/v2/account/refresh') return reply({ accountId: 'fixture', sessionId: 'fixture',
      accessToken: 'local-fixture-token', accessTokenExpiresAtUtc: future() });
    if (path === '/api/v2/account/me') return reply({ accountId: 'fixture', role: 'Player', displayName: 'Fixture', characters: [] });
    if (path.endsWith('/profile')) return reply({ playerId: 'player-fixture', characters: [], inventory: [],
      progression: { palaceShardCount: 0, palaceRelationshipHistory: [] } });
    if (path === '/api/v2/emotional-registers') return reply({ version: 'fixture', definitions: [
      { ...definition('Neutral', 'Neutre'), incomingAffinities: [{ incomingRegister: 'Neutral', outcome: 'Neutral', multiplier: 1 }] },
    ] });
    if (path === '/api/v2/item-types') return reply({ version: 'fixture', definitions: [definition('Consumable', 'Consommable')] });
    if (path === '/api/v2/item-effect-types') return reply({ version: 'fixture', definitions: [definition('Heal', 'Soin')] });
    if (path === '/api/v2/item-rarities') return reply({ version: 'fixture', definitions: [
      definition('Common', 'Commun'), definition('Legendary', 'Légendaire'),
    ].map(d => ({ ...d, palaceShardCost: 0 })) });
    if (path === `/api/v2/runs/${runId}`) return reply({ run: run() });

    if (path.endsWith('/session') || path.endsWith('/commands')) {
      if (path.endsWith('/commands')) { position=request.postDataJSON().target ?? position; movementRevision++; }
      return reply({roomInstanceId:roomId,layoutKey:room+'.spatial.1',geometryRevision:1,revision:movementRevision,
        lastReachedCell:position,...position,hasArrived:true,serverNowUtc:new Date().toISOString(),walk:null});
    }
    if (camp && path.endsWith('/spatial/rest')) {
      if (method === 'GET') return reply({ ...camp.site, used: rested, runRevision: revision });
      if (rested) return route.fulfill({ status: 409, json: { code: 'already_rested' } });
      rested = true;
      revision++;
      ambience = camp.ambienceAfterRest;
      return reply({ status: 'Rested', site: { ...camp.site, used: true, runRevision: revision }, run: run() });
    }
    if (path.endsWith('/encounters')) return reply({encounters:[]});
    if (tray && path.endsWith('/encounters/plateau-fele')) {
      if (method === 'GET') return reply(tray);
      const { choiceId } = request.postDataJSON();
      tray = { ...tray, state:'Resolved', runRevision:tray.runRevision+1,
        result:{choiceId,accepted:true,message:'Le service reprend.',narrativeFragments:[],appliedEffects:[]} };
      return reply({status:'Applied',view:tray});
    }
    if (ambience && path.endsWith('/palace')) return reply({sites,runRevision:revision,ambience});
    if (path.includes('/game-session/')) return reply({status:'Active',sessionId:'fixture',expiresAtUtc:future()});
    return route.fulfill({status:404,json:{}});
  });
  return {url:'/run/'+runId+'/'+room,runId,requests,pageErrors,runSnapshot:run};
}
