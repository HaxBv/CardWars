const test = require('node:test');
const assert = require('node:assert/strict');
const { handle, initialProfile, resolveProfile, candidateCatalog } = require('./GetOrCreateProfile').test;
const ids = [0, 2, 3, 4, 5, 6, 10, 12, 22, 29];
const context = playerId => ({ playerId, projectId: 'fixture', environmentName: 'development', accessToken: 'fake' });

test('starter matches approved counts and rejects duplicate or ineligible IDs', () => {
  const p = initialProfile(ids, candidateCatalog);
  assert.deepEqual([p.level, p.xp, p.coins, p.essence, p.trophies, p.matches, p.wins, p.losses, p.unopenedUniversalPacks], [1, 0, 300, 0, 0, 0, 0, 0, 3]);
  assert.equal(p.discoveredSecrets.length, 0);
  assert.equal(p.inventory.length, 10);
  assert.equal(p.savedDecks.length, 1);
  assert.equal(p.savedDecks[0].cardIds.length, 40);
  for (const item of p.inventory) {
    assert.equal(item.count, 4);
    assert.equal(p.savedDecks[0].cardIds.filter(x => x === item.cardId).length, 4);
  }
  for (const bad of [[...ids.slice(1), ids[1]], [...ids.slice(1), 999], ids.slice(1)])
    assert.throws(() => initialProfile(bad, candidateCatalog), /INVALID_STARTER/);
  for (const rarity of ['Token', 'Secret', 'AscendedDivine'])
    assert.throws(() => initialProfile(ids, { ...candidateCatalog, [ids[0]]: rarity }), /INVALID_STARTER/);
});

test('missing profile is blocked even if a writer is supplied without approval', async () => {
  const result = await resolveProfile({ read: async () => undefined, createIfAbsent: () => assert.fail('Unexpected write') }, null);
  assert.equal(result.status, 'initialization_blocked');
  assert.equal((await resolveProfile({ read: async () => undefined }, ids)).status, 'initialization_blocked');
});

test('manual fixture matches the approved starter and is readable without writing', async () => {
  const fixture = require('./Fixtures/development-player-profile-v1.json');
  assert.deepEqual(fixture, initialProfile(ids, candidateCatalog));
  const open = () => ({ read: async () => fixture, createIfAbsent: () => assert.fail('Unexpected write') });
  assert.deepEqual(await handle({ context: context('fixture-player') }, open), { status: 'loaded', profile: fixture });
});

test('reads derive identity from context, never parameters, and do not overwrite', async () => {
  const a = { ...initialProfile(ids, candidateCatalog), coins: 123 };
  const b = { ...a, coins: 456 };
  const open = c => ({ read: async () => c.playerId === 'a' ? a : b, createIfAbsent: () => assert.fail('Unexpected write') });
  assert.equal((await handle({ context: context('a') }, open)).profile.coins, 123);
  assert.equal((await handle({ context: context('b') }, open)).profile.coins, 456);
  assert.equal((await handle({ context: context('a') }, open)).profile.coins, 123);
  await assert.rejects(handle({ context: context('a'), params: { playerId: 'b' } }, open), /PROFILE_NO_PARAMETERS/);
  await assert.rejects(handle({ context: { ...context('a'), environmentName: 'production' } }, open), /PROFILE_AUTHORIZATION_REQUIRED/);
});

test('unknown schema is untouched and read errors are sanitized and retryable', async () => {
  assert.equal((await resolveProfile({ read: async () => ({ schemaVersion: 2 }), createIfAbsent: () => assert.fail() }, ids)).status, 'unsupported_schema');
  await assert.rejects(handle({ context: context('a') }, () => ({ read: async () => { throw Error('private detail'); } })), /^Error: PROFILE_STORE_UNAVAILABLE$/);
  assert.equal((await handle({ context: context('a') }, () => ({ read: async () => undefined }))).status, 'initialization_blocked');
});

test('concurrent initialization and retry with an atomic fake store grant once', async () => {
  let value;
  let writes = 0;
  const store = { read: async () => value, createIfAbsent: async candidate => {
    if (value !== undefined) return { created: false, value };
    value = candidate;
    writes++;
    return { created: true, value };
  } };
  const results = await Promise.all([resolveProfile(store, ids), resolveProfile(store, ids)]);
  assert.deepEqual(results.map(x => x.status).sort(), ['created', 'loaded']);
  value.coins = 17;
  assert.equal((await resolveProfile(store, ids)).profile.coins, 17);
  assert.equal(writes, 1);
});
