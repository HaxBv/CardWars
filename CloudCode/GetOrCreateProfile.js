// Deploy as a parameterless Cloud Code JavaScript script in development only.
const key = 'cardwars_player_profile';
const schemaVersion = 1;
const maxSavedDecks = 10;
// Proposal, not an approved starter configuration.
const candidateCatalog = Object.freeze({
  0: 'Rare', 2: 'Common', 3: 'Rare', 4: 'Common', 5: 'Rare',
  6: 'Common', 10: 'Common', 12: 'Common', 22: 'Common', 29: 'Common'
});

function initialProfile(ids, catalog) {
  const eligible = new Set(['Common', 'Rare', 'Epic', 'Mythic', 'Legendary', 'NaturalDivine']);
  if (!Array.isArray(ids) || ids.length !== 10 || new Set(ids).size !== 10 ||
      ids.some(id => !Number.isSafeInteger(id) || id < 0 || !eligible.has(catalog[id]))) {
    throw new Error('INVALID_STARTER_CONFIGURATION');
  }
  return {
    schemaVersion, displayName: 'Player', level: 1, xp: 0, coins: 300, essence: 0,
    trophies: 0, wins: 0, losses: 0, matches: 0, unopenedUniversalPacks: 3,
    discoveredSecrets: [], inventory: ids.map(cardId => ({ cardId, count: 4 })),
    savedDecks: [{ id: 'starter', name: 'Starter Deck', cardIds: ids.flatMap(id => [id, id, id, id]) }]
  };
}

function present(value) {
  if (!value || value.schemaVersion !== schemaVersion) return { status: 'unsupported_schema' };
  const numbers = ['level', 'xp', 'coins', 'essence', 'trophies', 'wins', 'losses', 'matches', 'unopenedUniversalPacks'];
  if (typeof value.displayName !== 'string' || numbers.some(field => !Number.isSafeInteger(value[field]) || value[field] < 0)
      || value.level < 1 || !Array.isArray(value.inventory) || !Array.isArray(value.discoveredSecrets)
      || !Array.isArray(value.savedDecks) || value.savedDecks.length > maxSavedDecks) return { status: 'invalid_profile' };
  return { status: 'loaded', profile: value };
}

// Contract for a future, verified server-side create-if-absent primitive. An upsert is not a valid adapter.
async function resolveProfile(store, approvedIds) {
  const current = await store.read();
  if (current !== undefined) return present(current);
  if (!approvedIds || typeof store.createIfAbsent !== 'function') return { status: 'initialization_blocked' };
  const candidate = initialProfile(approvedIds, candidateCatalog);
  const outcome = await store.createIfAbsent(candidate);
  if (!outcome || outcome.value === undefined) throw new Error('PROFILE_STORE_UNAVAILABLE');
  const result = present(outcome.value);
  if (result.status === 'loaded' && outcome.created === true) result.status = 'created';
  return result;
}

async function handle({ context, params }, openStore) {
  if (!context || context.environmentName !== 'development' || !context.playerId || !context.projectId || !context.accessToken)
    throw new Error('PROFILE_AUTHORIZATION_REQUIRED');
  if (params && Object.keys(params).length !== 0) throw new Error('PROFILE_NO_PARAMETERS');
  try {
    return await resolveProfile(openStore(context), null);
  } catch {
    // Do not leak request metadata, tokens, or identity in a forwarded SDK error.
    throw new Error('PROFILE_STORE_UNAVAILABLE');
  }
}

module.exports = async request => handle(request, context => {
  const { DataApi } = require('@unity-services/cloud-save-1.4');
  const api = new DataApi({ accessToken: context.accessToken });
  return { read: async () => {
    const response = await api.getProtectedItems(context.projectId, context.playerId, [key]);
    const item = response.data.results.find(entry => entry.key === key);
    return item ? item.value : undefined;
  } };
});
module.exports.params = {};
// Local test hooks; Cloud Code invokes only the exported function.
module.exports.test = { handle, resolveProfile, initialProfile, candidateCatalog };
