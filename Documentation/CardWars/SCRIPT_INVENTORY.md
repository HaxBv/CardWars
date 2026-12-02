# Script inventory

Source audit: 43 handwritten files (40 directly in `Assets/CardWars/Scripts/`, two in `Abilities/`, one in `Assets/`). Each heading is an index entry. **API** lists declared public methods and properties, excluding inherited APIs; public fields and events are identified separately. **Serialized** lists authoring fields, including implicitly serialized public fields; Odin-only inspector display is not treated as persisted. Unless listed, a file has no serialized fields or event wiring. Asset references refer to the active gameplay setup (see [scene audit](SCENES_PREFABS_AND_DATA.md)); plain helpers have code callers rather than attached components.

### `Assets/CardWars/Scripts/Abilities/AbilityRegistry.cs`

Ten types implement the trigger-to-effect pipeline. Used by `BattleResolver`, `TargetResolver`, and `TroopInGame.TransformInto`.

| Type | Declared public API | Behavior, internals and limitations |
|---|---|---|
| `RegisteredAbility` | `RegisteredAbility(TroopInGame owner, CardInstance ownerInstance, AbilityData ability)`; `TroopInGame Owner`, `CardInstance OwnerInstance`, `AbilityData Ability`, `TriggerType Trigger` | Binds the ability to a specific deployed form. |
| `TriggerContext` | `TriggerContext(TriggerType trigger, TroopInGame eventTroop = null, CardInstance eventCard = null, TroopInGame attacker = null, TroopInGame victim = null, int damage = 0, int originLaneID = -1, int destinationLaneID = -1, bool? eventIsAlly = null)`; `TriggerType Trigger`, `TroopInGame EventTroop`, `CardInstance EventCard`, `TroopInGame Attacker`, `TroopInGame Victim`, `int Damage`, `int OriginLaneID`, `int DestinationLaneID`, `bool? EventIsAlly` | Defaults card and side from event troop. Several payload fields have no normal producer yet. |
| `AbilityContext` | `AbilityContext(RegisteredAbility registration, TriggerContext triggerContext)`; `RegisteredAbility Registration`, `TriggerContext Event`, `TroopInGame Owner`, `CardInstance OwnerInstance`, `AbilityData Ability`, `TriggerType Trigger`, `bool OwnerIsAlly`, `bool IsOwnerInstanceValid` | Checks that the pooled object still represents the expected card instance. |
| `TriggerDispatcher` | `TriggerDispatcher(AbilityRegistry registry)`; `List<AbilityContext> CollectAbilities(TriggerContext context)` | `CollectIndividual` selects event troop's abilities; `CollectGlobal` collects living registered owners. Accepted trigger enums do not imply a producer. |
| `FilterResolver` | `bool Evaluate(AbilityContext context)` | `MatchesFamily`, `IsTemporalTrigger`; evaluates event self/other, side and family, with temporal exception for `Self`. |
| `ConditionResolver` | `bool Evaluate(AbilityContext context)` | `EvaluateValue`, `Compare`, `GetOwnerLane`, `IsOnTerrain`, `EvaluateLaneCount`; supports damage, armor/shield, terrain and allied/enemy counts by radius/family/self-inclusion. Other conditions warn and fail. Depends on `BoardManager`, Unity math and live troops. |
| `CardSelectionResolver` | `TroopCardData GetRandomTroop(CardFamily family = CardFamily.None, CardRarity rarity = CardRarity.None, TroopCardData excludedCard = null)` | Reservoir samples database troops with Unity RNG; no player inventory, token exclusion or specific-ID selection. |
| `TransformationResolver` | `bool Resolve(TroopInGame target, EffectData effect)` | Only `Random` form selection, excludes current form, uses family/rarity and `TransformInto`. |
| `EffectResolver` | `bool Resolve(TroopInGame target, EffectData effect, TroopInGame source = null, LandLane selectedLane = null, int selectedSlot = -1)` | `Move`, `GrantAbility`, `ModifyStat`; transform, permanent ability grants, while-in-play stat changes, heal, destroy and move to own/random/selected lane. No generic scaling, expiry or most enumerated effects. |
| `AbilityExecutor` | `IEnumerator Execute(AbilityContext context)` | Uses `TargetResolver` and `EffectResolver`; sequential authored effects, chosen target cache by target type, coroutine for manual choice, revalidation after choice. Only self, selected/random ally/enemy and all-unit groupings. Own transformation updates expected instance. |
| `AbilityRegistry` | `int RegisteredTroopCount`; `bool RegisterTroop(TroopInGame troop)`, `bool UnregisterTroop(TroopInGame troop)`, `bool IsRegistered(TroopInGame troop)`, `List<AbilityData> GetAbilities(TroopInGame troop, TriggerType trigger)`, `List<RegisteredAbility> GetAbilities(TriggerType trigger)`, `void Clear()` | `IndexAbilities`, `RemoveIndexedAbilities`, `HandleAbilitiesChanged`; subscribes/unsubscribes `CardInstance.OnAbilitiesChanged` and reindexes. Indexes any non-None trigger; unsupported definitions can still be indexed. |

### `Assets/CardWars/Scripts/Abilities/AbilitySystem.cs`

`AbilitySystem : MonoBehaviour`. Empty private/default-access `Start()` and `Update()`; no API, fields, events or verified scene/prefab attachment. Placeholder; actual execution lives in the registry/resolvers above.

### `Assets/CardWars/Scripts/AbilityAsset.cs`

`AbilityAsset : ScriptableObject`; serialized public `AbilityData ability`. Asset menu `Cards/Ability`; `Data/InkMan.asset` is a verified instance. Read by `CardInstance.GrantPermanentAbility`, `EffectResolver`, and scanner. No execution itself.

### `Assets/CardWars/Scripts/AttackBuilder.cs`

`AttackBuilder`; API: `TroopInGame FindTarget(LandLane lane, bool attackerIsAlly, out int targetSlot)`, `void AddSideAttacks(LandLane lane, bool isAlly, List<AttackOrder> attacks)`, `AttackOrder BuildAttack(TroopInGame attacker, LandLane lane, GameObject root, TroopDisplay display, int slot = 0)`. Used by `CombatManager`. Scans slot 2 then 1, targets first living opposing troop or opposing portal, captures damage and home position. Building side attacks depends on display and animator component presence; normal orders are snapshots, not continuously retargeted.

### `Assets/CardWars/Scripts/AttackExecutor.cs`

`AttackExecutor`; API: `AttackExecutor(CombatMovement combatMovement, CombatDamageResolver damageResolver, float maxAttackWait)`, `IEnumerator ExecuteAttack(AttackOrder attack, bool isExtraAttack = false)`. `CombatManager` uses it for normal/extra hits. Subscribes to `TroopDisplay.OnAttackImpact` for one impact per execution; consumes stun, moves melee, waits for `AttackFinished`/timeout, returns melee home and requests Frenzy if eligible. No damage fallback for missing impact.

### `Assets/CardWars/Scripts/AttackOrder.cs`

`AttackOrder`; public fields `GameObject Root`, `TroopInGame Attacker, Target`, `TroopDisplay Display`, `int Slot, TargetSlot, Damage`, `Vector3 HomePosition`, `Transform PortalAttackPoint`, `Portals PortalTarget`, `LandLane Lane`. Mutable Unity-coupled attack record used by builder, manager, executor, movement and combat resolvers. No persistence or stable entity identity.

### `Assets/CardWars/Scripts/BattleResolver.cs`

`BattleResolver : MonoBehaviour`, `BattleSystem` root; referenced by `GameManager`. API properties: `static BattleResolver Instance`, `AbilityRegistry AbilityRegistry`, `bool IsResolving`, `int PendingActions`, `bool IsQueueBusy`, `bool HasPendingReactions`. Methods:

```csharp
void DispatchTrigger(TriggerContext context)
void NotifyTroopAppearance(TroopInGame troop)
void RegisterAttackHandler(ICombatAttackHandler handler)
void UnregisterAttackHandler(ICombatAttackHandler handler)
void SetNormalDeathHold(bool hold)
void Enqueue(IEnumerator action)
void EnqueueReaction(IEnumerator reaction)
void BeginBatch()
void EndBatch()
void BeginAttackWindow()
void EndAttackWindow()
IEnumerator WaitUntilIdle()
void RequestDeath(TroopInGame troop)
void ScanBoard(Action<TroopInGame, LandLane> inspect)
void RegisterTroop(TroopInGame troop)
void UnregisterTroop(TroopInGame troop)
void RequestAttack(TroopInGame troop)
IEnumerator ResolveEndCombatEffects()
```

Serialized: `idleWarningSeconds`, `testTrigger`. Publishes static `Action<bool> OnQueueBusyChanged` (hand). Subscribes to `BoardManager.OnTroopMoved`, phase round/period/Alba/Ocaso start/end, and registered troops' `OnDeploy`, `OnDamaged`, `OnDeath`, `OnKill`. Private: `ResolveAbility`, `CompareAbilityOrder`, `GetAbilityOrder`, `GetAbilityIndex`, temporal handlers, `HandleTroopMoved`, `HandleTroopEnteredPlay`, `TryStartQueue`, `ResolveQueue`, `ResolveDeath`, `FinishDeath`, `InspectSide`, `HandleDeploy/Damaged/Death/Kill`, `ResolveRequestedAttack`, `RefreshQueueBusyState`; Odin probes `TestBatch`, `TestQueue`, `TestBoardScan`, `TestRegisteredAbilities`, `TestAllRegisteredAbilities`, `TestReactionPriority` and helper enumerators. Coordinates board order, movement/status resolvers, registered trigger pipeline and combat handler. Damage/kill/death trigger handlers log only; movement handles bleeding rather than general lane-change dispatch. Queue idle timeout only warns.

### `Assets/CardWars/Scripts/BoardManager.cs`

`BoardManager : MonoBehaviour`; private nested `TroopInfo` contains `TroopCardData CardData`, `int LaneID`, `bool IsAlly`. Serialized `SelectedLane` (public `LandLane`), `TroopPool`; public static field `BoardManager Instance`. Scene root `BoardManager`. Methods:

```csharp
LandLane GetLane(int laneID)
GameObject GetTroopFromPool(GameObject prefab, Vector3 position, Transform parent)
void ReturnTroopToPool(GameObject troop)
bool TryGetTroopData(GameObject troopObject, out TroopCardData cardData)
void RegisterTroop(GameObject troop, TroopCardData cardData, int laneID, bool isAlly)
void UnregisterTroop(GameObject troop)
bool HasTeam(CardInstance card)
bool HasTeamInLane(int laneID, bool isAlly)
void UpdateTroopLane(GameObject troop, int newLaneID)
bool CanShareLane(CardInstance incomingCard, int laneID, bool isAlly)
void SetSelectedLane(LandLane lane)
bool TryGetTroopLocation(TroopInGame troop, out GameObject troopRoot, out int laneID, out bool isAlly)
bool CanMoveTroop(TroopInGame troop, LandLane destination, int targetSlot)
LandLane GetTroopLane(TroopInGame troop)
int GetAutomaticSlot(TroopInGame troop, LandLane destination)
bool MoveTroop(TroopInGame troop, LandLane destination, int targetSlot)
IEnumerable<LandLane> GetOrderedLanes()
```

Static events: `Action<GameObject,int,int> OnTroopMoved` (resolver), `Action<GameObject> OnTroopRemoved` (selection); declared but never raised: `Action<GameObject> OnTroopDeployed`, `OnTroopDied`, `Action OnCombatStarted`, `OnCombatEnded`. Private `Awake`/`RegisterLanes` discover lanes and reject duplicate IDs; Odin `TestMoveTroop`/`ValidateBoard` exercise/check occupancy, registry, parent and pool. Moves detach/attach with rollback on failure, updates registry and emits event; board registration duplicates occupancy held by lanes. No player authorization. Pool is not keyed by prefab; current lanes share one prefab.

### `Assets/CardWars/Scripts/CardData.cs`

`CardData : ScriptableObject`, `[Serializable]` classes `AbilityData`, `EffectData`. All listed properties are getters over serialized fields except computed `MaxDeckCopies` (Common/Rare/Epic/Mythic/Legendary: 5/4/3/2/1; otherwise 0).

| Type | Public properties (type and name) | Serialized fields |
|---|---|---|
| `CardData` | `string CardName, DescriptionAbility, Phrase`; `int Cost, Weight, MaxDeckCopies`; `CardType Type`; `CardRol Role`; `CardRarity Rarity`; `List<CardFamily> Family`; `Sprite ImageType, ImageRarity, ImageCard`; `List<AbilityData> Abilities` | `cardName, cost, weight, descriptionAbility, phrase, type, role, rarity, family, imgType, imgRarity, imgCard, abilities` |
| `AbilityData` | `TriggerType Trigger`; `FilterType Filter`; `ConditionType Condition`; `SelfInclusion ConditionSelfInclusion`; `int ConditionLaneRadius, CompareValue`; `CardFamily ConditionFamily`; `StatType StatFilter`; `ComparisonType Comparison`; `List<EffectData> Effects` | `trigger, filter, condition, conditionSelfInclusion, conditionLaneRadius, conditionFamily, statFilter, comparison, compareValue, effects` |
| `EffectData` | `EffectType EffectType`; `ModifyType Modify`; `EffectDuration Duration`; `TargetType Target`; `SelfInclusion TargetSelfInclusion`; `ScalingType ScalingType`; `int LaneRadius, Value, Quantity`; `CardFamily FamilyTarget`; `CardRarity RarityTarget`; `LaneDestination LaneDestination`; `CardSelectionType CardSelection`; `List<AbilityPassive> AbilityPasiveToGrant`; `List<AbilityAsset> AbilitiesToGrant` | `effectType, modify, duration, target, targetSelfInclusion, scalingType, laneRadius, familyTarget, rarityTarget, laneDestination, cardSelection, value, quantity, abilityPasiveToGrant, abilitiesToGrant` |

Authoring schema used by derived card assets, `AbilityAsset`, instance factory, displays and ability pipeline. Cost/weight and many effect fields are data only; no level/XP schema.

### `Assets/CardWars/Scripts/CardDataBase.cs`

`CardDataBase : SerializedScriptableObject`; Odin dictionaries. For each row the public properties all return the corresponding serialized lower-camel field; no methods.

| `T` | `Dictionary<int,T>` | `Dictionary<CardRarity,List<T>>` | `Dictionary<CardFamily,List<T>>` | `Dictionary<int,List<T>>` |
|---|---|---|---|---|
| `CardData` | `CardsByID` | `CardsByQuality` | `CardsByFamily` | `CardsByCost` |
| `TroopCardData` | `TroopCardByID` | `TroopCardsByQuality` | `TroopCardsByFamily` | `TroopCardsByCost` |
| `SpellCardData` | `SpellCardByID` | `SpellCardsByQuality` | `SpellCardsByFamily` | `SpellCardsByCost` |
| `DomainCardData` | `DomainCardByID` | `DomainCardsByQuality` | `DomainCardsByFamily` | `DomainCardsByCost` |

`Data/CardDataBase.asset` referenced by `GameManager`, `DeckHandManager` and `Card.prefab` `CardDisplay`. Used for troop deck creation, random selection and previews. No automatic index consistency checks; different index namespaces.

### `Assets/CardWars/Scripts/CardDisplay.cs`

`CardDisplay : MonoBehaviour`; API: `CardInstance CardInstance`; `void SetCard(CardInstance card)`, `void ClearCard()`, `void MostrarTropaAleatoria()`, `void MostrarTropa(TroopCardData data)`, `void AplicarData()`, `void MostrarTropaPorID(int id)`. Serialized public fields: `DataBase`, `cardDataSO`, `CardName`, `CardCost`, `CardWeight`, `CardDescription`, `CardDescriptionPanel`, `CardAttack`, `CardHealth`, `CardImg`, `CardDesing`, `RaritySprites`. `Start` binds existing instance or test/default/random data; `AplicarRareza` picks art using base rarity. Card prefab and scene panel preview; depends on factory, database, TMP and uGUI. Displays non-troops without ATK/HP, but that does not make them playable. `ClearCard` clears model, not graphics; no model-change subscription.

### `Assets/CardWars/Scripts/CardDrag.cs`

`CardDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler`. API: `bool WasDraggedThisPress`; `void SetDraggable(bool value)`, `void ResetDragClickFlag()`, `void OnBeginDrag(PointerEventData eventData)`, `void OnDrag(PointerEventData eventData)`, `void OnEndDrag(PointerEventData eventData)`. Private `Awake`, `UpdateLaneHighlight`, `ShowDescription`, `HideAllLanes`, `OnDisable`, `GetWorldPosition`. `Card.prefab` and two scene objects; relies on event system, camera, card display, lane colliders, board and hand. Previews slots, changes card raycast/sibling/position, attempts troop deploy and recycles successful card. No spell/domain dispatch, turn ownership, cost validation or fresh `canDrag` check on release.

### `Assets/CardWars/Scripts/CardInspector.cs`

`CardInspector : MonoBehaviour`; public static field `CardInspector Instance`; `void Open(CardInstance card)`, `void Close()`. Serialized `inspectorPanel`, `cardPreview`, `cardDescription`, `cardPhrase`, `characterImage`, `characterAnimator`. `Awake` hides panel; `AdjustCharacterImage` adjusts pivot/size; `Update` closes on later left mouse press via Input System or legacy compiler branch. Mounted at `Canvas/CardInspectorManager`; used by click and selection components. No backend or action selection.

### `Assets/CardWars/Scripts/CardInspectorClick.cs`

`CardInspectorClick : MonoBehaviour, IPointerDownHandler, IPointerClickHandler`; API `void OnPointerDown(PointerEventData eventData)`, `void OnPointerClick(PointerEventData eventData)`. Serialized `cardDisplay`; `Awake` finds drag, display and/or troop. Both gameplay prefabs. Left click picks a candidate in selection mode, otherwise opens inspector; drag suppresses click. No right-click or independent actor context.

### `Assets/CardWars/Scripts/CardInstance.cs`

`[Serializable] CardInstance`; runtime copy of card metadata, with authored ability definitions shared by reference. API properties `CardData CardData`, `int CurrentCost, CurrentWeight`, `CardRarity CurrentRarity`, `IReadOnlyList<CardFamily> CurrentFamilies`, `IReadOnlyList<AbilityAsset> PermanentAbilities`, `IReadOnlyList<AbilityData> CurrentAbilities`, `string CurrentDescription, CurrentPhrase`. Methods:

```csharp
CardInstance(CardData data)
void ModifyCost(int amount)
void ModifyWeight(int amount)
void SetDescription(string description)
void SetPhrase(string phrase)
void SetRarity(CardRarity rarity)
bool HasFamily(CardFamily family)
void AddFamily(CardFamily family)
void RemoveFamily(CardFamily family)
bool HasAbility(AbilityData ability)
bool AddAbility(AbilityData ability)
bool RemoveAbility(AbilityData ability)
void ClearAbilities()
bool GrantPermanentAbility(AbilityAsset asset)
void CopyPermanentAbilitiesFrom(CardInstance source)
```

Publishes `Action<CardInstance> OnAbilitiesChanged` when active list changes; `AbilityRegistry` subscribes. Used by deck, display, selection, lane deploy and transform. No persisted fields or account ownership; `Permanent` is in-match form inheritance, not account persistence.

### `Assets/CardWars/Scripts/CardInstanceFactory.cs`

`static CardInstanceFactory`; `static CardInstance Create(CardData data)`. Called by hand and display; null returns null, troop returns `TroopCardInstance`, others base `CardInstance`. No spell/domain-specific runtime model, instance ID or ownership.

### `Assets/CardWars/Scripts/CardVisualDimmer.cs`

`CardVisualDimmer : MonoBehaviour`; `void CacheOriginalColors()`, `void SetDarkened(bool darkened)`. Serialized `darkness`; `Awake` caches child `Graphic` colors, scales RGB and preserves alpha. On `Card.prefab`; driven by `DeckHandManager`. Visual only.

### `Assets/CardWars/Scripts/CombatAbilityResolver.cs`

`CombatAbilityResolver`; `CombatAbilityResolver(float maxAttackWait)`, `IEnumerator ResolveOverstrike(List<AttackOrder> attacks)`, `IEnumerator ResolveDoubleAttack(LandLane lane, bool isAlly)`. `CombatManager` calls Early/Late. Temporarily subscribes to `TroopDisplay.OnAttackImpact` for portal-only Overstrike; stun blocks without consumption. DoubleAttack scans living eligible slots 2→1, calls `TroopInGame.Attack`, waits for resolver. No TripleAttack or domain phases here.

### `Assets/CardWars/Scripts/CombatDamageResolver.cs`

`CombatDamageResolver`; `bool ApplyAttackImpact(AttackOrder attack)` (returns Frenzy kill flag). Private `ApplyTroopImpact`, `RegisterFrenzyKill`, `ApplyPiercingAttack`, `ApplyAreaDamage`, `ApplyBleedingAttack`, `ApplyPoisonAttack`, `ApplyBurnAttack`, `ApplyLethalAttack`. Called by attack executor; uses board, portals and troops. Implements hit routing/passives, checks effective HP/shield damage, no general `OnHit`/`OnPortalHit` trigger dispatch.

### `Assets/CardWars/Scripts/CombatManager.cs`

`CombatManager : MonoBehaviour, ICombatAttackHandler`; `IEnumerator ExecuteQueuedAttack(TroopInGame troop)`. Serialized `moveSpeed`, `movementCurve`, `maxAttackWait`, `delayCombatNormalEnd`, `firstSlotAttackDelay`, `nextLaneDelay`, `phaseDelay`. `BattleSystem` root; `GameManager` reference. `Awake` builds combat helpers; subscribes/unsubscribes `PhasesSystem.OnFaseCombateIniciada` and registers/unregisters resolver attack handler. Private `StartCombat`, `RegisterWithResolver`, `ResolveCombat`, `ResolveLane`, `ResolveEarlyPhase`, `ResolveNormalPhase`, `ResolveLatePhase`, `ResolveSideAttacks`, `ExecuteNormalOpportunity`, `RemoveAllDefeatedTroops`, `ExecuteExtraAttack`, `IsLaneEmpty`. Working automatic combat; future domain/pas­sive combat windows marked in code; a `GameObject`/animation/coroutine orchestrator.

### `Assets/CardWars/Scripts/CombatMovement.cs`

`CombatMovement`; `CombatMovement(float moveSpeed, AnimationCurve movementCurve)`, `IEnumerator SmoothMove(Transform troop, Vector3 destination)`, `Vector3 GetMeleeAttackPosition(AttackOrder attack)`. Called by executor. Uses side orientation, horizontal spacing, target/portal positions and scaled frame time. Presentation movement does not change lane occupancy.

### `Assets/CardWars/Scripts/DamageResult.cs`

`readonly struct DamageResult`; `DamageResult(int healthDamage, int shieldDamage, int blockedDamage, bool shieldDestroyed)`; `int HealthDamage, ShieldDamage, BlockedDamage`, `bool ShieldDestroyed, DamagedHealth`. Return value of `TroopInGame.TakeDamage`; no Unity dependencies. Summary of resolved damage, not a complete event record.

### `Assets/CardWars/Scripts/DeckHandManager.cs`

`DeckHandManager : MonoBehaviour`; public static field `DeckHandManager Instance`. API: `void RefreshCardAvailability()`, `void SetCardDragState(CardDisplay selectedCard, bool isDragging)`, `void DrawCard()`, `void SpecificCard(TroopCardData card)`, `void ReturnCardToPool(GameObject card)`, `int GetHandCount()`, `void RefreshHand()`, `void HideHand()`, `void ShowHand()`. Serialized `DataBase`, `CardPrefab`, `CardsInHand`, `InitialCards`, `MaxHandSize`, `CardSpacing`, `deck`, `HideDistance`, `AnimationDuration`, `CardPool`, `phasesSystem`, `OtherCardsLowerDistance`, `OtherCardsAnimationDuration`. `Canvas/CardsInHand`, draw button and pooled card prefab. Subscribes to phase changed, combat started, period start/end, selection state and queue busy. Private `CreateDeck`, `CanDragCard`, `AddCardToHand`, `HandleSelectionStateChanged`, `HandleQueueBusyChanged`, `OnPhaseChanged`, `StopCardAnimation`, `AnimateCard`, `MoveCard`, `AnimateHand`, `MoveHand`; `Awake`/`Start` initialize. One troop-only prototype deck, UI hierarchy is the hand, no discard/ownership/mana/bounce implementation. `SpecificCard` creates an instance without consuming a deck entry, but checks deck and hand size.

### `Assets/CardWars/Scripts/DomainCardData.cs`

`DomainCardData : CardData`; no new members; create-asset/Odin editor metadata only. Five indexed domain assets; no placement, slot or domain effect lifecycle.

### `Assets/CardWars/Scripts/Enums.cs`

Declares `CardType`, `PlayerTurn`, `ConditionType`, `FilterType`, `CardRarity`, `CardFamily`, `TroopDeathType`, `TriggerType`, `EffectType`, `AbilityPassive`, `AbilityIconCategory`, `TargetType`, `LaneDestination`, `TurnPhase`, `PeriodType`, `Team`, `MarkType`, `ComparisonType`, `StatType`, `EffectDuration`, `ModifyType`, `ScalingType`, `CardSelectionType`, `CardRol`, `TimeOfDay`, `LaneTerrain`, `SelectionSide`, `SelectionMode`, `SelfInclusion`. No methods, properties, subscriptions or asset attachment. Schema shared across data, combat, board, scheduling and selection; many values are vocabulary only (see [architecture](ARCHITECTURE.md)). Unity YAML stores numeric values; reordering is a data migration, not a cosmetic edit.

### `Assets/CardWars/Scripts/GameManager.cs`

`GameManager : MonoBehaviour`; API `static GameManager Instance`, `bool AllyHasPriority`, `BoardManager Board`, `CombatManager Combat`, `BattleResolver Resolver`, `CardDataBase Database`. Serialized `boardManager`, `combatManager`, `battleResolver`, `player1UsesAllySide`, `cardDataBase`. `Awake` establishes singleton; scene root and dependency hub. Priority maps `PhasesSystem.CurrentPriority` to board side; no player lifecycle, `Start`, save, terminal state or progression.

### `Assets/CardWars/Scripts/Interfaces.cs`

`ICombatAttackHandler`; `IEnumerator ExecuteQueuedAttack(TroopInGame troop)`. Implemented by `CombatManager`; `BattleResolver` registers/delegates. Only current interface; future interfaces comment is a placeholder.

### `Assets/CardWars/Scripts/LandLane.cs`

`LandLane : MonoBehaviour`, requires `BoxCollider2D`; eight scene instances. Serialized `LaneID`, `Terrain`, `AllyFirstSlot`, `AllySecondSlot`, `EnemyFirstSlot`, `EnemySecondSlot`, `TroopsContainer`, `TroopPrefab`, `LaneRenderer`, `AvailableColor`, `SelectedColor`, `SlotAvailableColor`, `SlotSelectedColor`, `allyPortalAttackPoint`, `enemyPortalAttackPoint`. API:

```csharp
Transform GetPortalAttackPoint(bool attackerIsAlly)
bool CanDeployOnTerrain(CardInstance card)
bool CanDeployOnTerrain(TroopInGame troop)
void SetPreviewCard(CardInstance card)
bool ContainsPosition(Vector2 worldPosition)
bool IsAllySide(Vector2 worldPosition)
void UpdateSlotHighlight(Vector2 worldPosition)
Transform GetSlotTransform(bool isAlly, int slot)
void ShowMovementSlots(TroopInGame troop)
int UpdateMovementSlotHighlight(TroopInGame troop, Vector2 worldPosition)
bool DeployTroop(CardInstance card, Vector2 worldPosition)
void ShowAvailable()
void Highlight()
void RemoveHighlight()
void HideHighlight()
GameObject GetTroop(bool isAlly, int slot)
bool AttachTroop(GameObject troopRoot, bool isAlly, int targetSlot)
bool DetachTroop(GameObject troopRoot)
Transform GetOccupiedSlot(GameObject troopRoot)
void RemoveDefeatedTroop(TroopInGame troop)
```

Private `Awake`, `ShowSideSlots`, `RefreshTroopPositions` (intentional no-op), `IsSlotSelected`, `SetSlotColor`, `HideSlotHighlights`, `HandleTroopDeath`. Removes legacy `OnDeath` subscription; no corresponding add, resolver invokes explicit removal. Collider-based placement and mirrored terrain/Team logic; depends on board, pool, resolver, troop prefab/slots and portal anchors. Spawn, highlight and occupancy share one component. `firstTroop == null` also covers second-only occupancy and bypasses deployment's Team check (unlike movement); verify desired behavior before extracting rules.

### `Assets/CardWars/Scripts/MovementAbilityResolver.cs`

`MovementAbilityResolver`; `IEnumerator ResolveHunter(TroopInGame hunter, TroopInGame target)`, `IEnumerator ResolveCharm(TroopInGame charmer, TroopInGame target)`, `IEnumerator ResolveBleeding(TroopInGame troop, int damage)`. Private `CanReact` checks living opposing participants and source passive. Called by resolver; uses board legality, current lane/auto slot and troop damage. Bleed does not trigger Burn.

### `Assets/CardWars/Scripts/PhasesSystem.cs`

`PhasesSystem : MonoBehaviour`; public static field `PhasesSystem Instance`. API `int CurrentRound, CurrentStep`, `bool IsCombatInProgress, IsTransitioning`, `TimeOfDay CurrentTimeOfDay`, `TurnPhase CurrentPhase`, `PlayerTurn CurrentPlayerTurn, CurrentPriority`; `void AvanzarTurno()`, `void CompleteCombat()`. Serialized `currentRound`, `currentTimeOfDay`, `pasoTurnoActual`, `currentPhase`, `currentPlayerTurn`, `firstRoundPriority`, `currentPriority`, `mapRenderer`, `albaMap`, `ocasoMap`. Static `Action` events `OnFinDeTurno`, `OnFaseCombateIniciada`, `OnFinDelCombate`, `OnRoundStarted/Ended`, `OnTimeOfDayStarted/Ended`, `OnAlbaStarted/Ended`, `OnOcasoStarted/Ended`; `Action<TurnPhase> OnPhaseChanged`. Consumers: combat, resolver, hand. Private `Awake`, `Start`, `ActualizarMapa`, `IniciarRonda`, `FinalizarRonda`, `IniciarMomentoDelDia`, `FinalizarMomentoDelDia`, `ActualizarEstadoTurno`, `CompleteCombatRoutine`, `ObtenerOponente`, `WaitForAbilities`. Scene `BoardManager`; PassTurn button. Implemented temporal state machine with RNG, coroutines, map swap and gates; no active-actor command validation or match teardown.

### `Assets/CardWars/Scripts/Portals.cs`

`Portals : MonoBehaviour`; API `int MaxHealth, CurrentHealth, RemainingShields, MegaCardsUnlocked`, `bool IsAlive`; `void Initialize()`, `void TakeDamage(int damage)`, `void Heal(int amount)`, `void IncreaseMaxHealth(int amount)`. Serialized `maxHealth`, `currentHealth`, `remainingShields`, `healthText`. `Awake`, `GetNextThreshold`, `ConfirmDestruction`, `RefreshDisplay`. Publishes `Action<Portals> OnMegaCardRequested`, `OnPortalDestroyed`; no project subscriber. `PortalPlayer1/2` roots; referenced indirectly through lane anchors. Three thresholds absorb excess per hit; destruction idempotent; no mega-card delivery, winner or combat stop.

### `Assets/CardWars/Scripts/SelectionManager.cs`

`SelectionManager : MonoBehaviour`; API `static SelectionManager Instance`, `SelectionMode CurrentMode`, `bool IsSelecting`, `TroopInGame SelectedTroop`, `IReadOnlyList<TroopInGame> SelectableTroops`; `bool CanSelectTroop(TroopInGame troop)`, `bool TrySelectTroop(TroopInGame troop)`, `void BeginSelection(IEnumerable<TroopInGame> candidates)`, `bool BeginSlotSelection(TroopInGame troop)`, `void CancelSelection()`, `bool TrySelectSlot(LandLane lane, int slot)`. Publishes static `Action<bool> OnSelectionStateChanged` and instance `Action<TroopInGame> OnTroopSelected`, `Action<LandLane,int> OnSlotSelected`. Subscribes `BoardManager.OnTroopRemoved`. Private `HandleTroopRemoved`, `SetSelectionMode`, `ClearTroopSelection`, `ClearSlotSelection`, `SetTroopOutline`, `Update`, `UpdateSlotHover`, lifecycle methods. Mounted on `SelectionSystem`. Only troop/slot modes implemented; depends on board, outline, inspector, mouse/camera for slot hover and press. Public selectors can be called without mouse, but are not actor-aware or stable-ID commands.

### `Assets/CardWars/Scripts/SelectionTester.cs`

`SelectionTester : MonoBehaviour`; no declared public API. Serialized `sourceIsAlly`, `side`, `damage`. Private Odin `TestSelection`, `TestDealDamage`, `TestDestroy`, `TestMove`, `CancelSelection`; `HandleDamageTarget`, `HandleDestroyTarget`, `HandleMoveTarget`, `HandleMoveDestination`, `ClearSelectionCallbacks`, `OnDisable`. Uses selection/target resolver, board and troops. Subscribes to troop and slot selections; callback cleanup removes troop handlers only, leaving `HandleMoveDestination` subscribed after successful selection or cancellation. Debug surface on `SelectionSystem`, not a gameplay action layer.

### `Assets/CardWars/Scripts/SpellCardData.cs`

`SpellCardData : CardData`; no new members; create-asset/Odin editor metadata only. Thirteen indexed spell assets; no activation, cost transaction or spell target/resolve path.

### `Assets/CardWars/Scripts/StatusEffectResolver.cs`

`StatusEffectResolver`; `IEnumerator ResolvePoison(TroopInGame troop)`. Called by `BattleResolver.ResolveEndCombatEffects`: for a living poisoned troop consumes one duration and applies one true damage without consuming Burn. Other status rules are in `TroopInGame`, damage and movement handlers.

### `Assets/CardWars/Scripts/TargetResolver.cs`

`TargetResolver`; API `List<TroopInGame> GetValidTroops(SelectionSide side, bool sourceIsAlly)`, `TroopInGame ResolveSelf(TroopInGame owner)`, `List<TroopInGame> GetMovableTroops(SelectionSide side, bool sourceIsAlly)`, `List<TroopInGame> GetAbilityTargets(AbilityContext context, EffectData effect)`, `bool IsValidAbilityTarget(AbilityContext context, EffectData effect, TroopInGame target)`, `IEnumerator SelectTroop(List<TroopInGame> candidates, Action<TroopInGame> onCompleted)`, `IEnumerator SelectSlot(TroopInGame troop, Action<LandLane,int> onCompleted)`. Private `CollectTroops`, `HasValidDestination`, `EvaluateStatFilter`. Subscribes temporarily to selection troop/slot events, cleans up in `finally`. Called by ability executor and tester; uses board and current stats/family/rarity/terrain. No portal/card targets or lane-radius targeting; selection waits without timeout.

### `Assets/CardWars/Scripts/TroopCardData.cs`

`TroopCardData : CardData`; properties `bool IsMelee`, `List<AbilityPassive> AbilityPassives`, `int Attack, Health, Armor, Shield, ShieldArmor, Burn, Overstrike`, `Sprite ImgCharInGame`, `RuntimeAnimatorController Anim`, `float AttackSpacing`. Serialized `isMelee`, `attack`, `health`, `armor`, `shield`, `shieldArmor`, `burn`, `overstrike`, `imgCharInGame`, `anim`, `abilityPassives`, `attackSpacing`. Used by 33 troop assets and troop/card visuals, instances and combat. Base stats, not leveling.

### `Assets/CardWars/Scripts/TroopCardInstance.cs`

`[Serializable] TroopCardInstance : CardInstance`; properties `int CurrentAttack, CurrentHealth, CurrentArmor, CurrentShield, CurrentShieldArmor, CurrentBurn, CurrentOverstrike`, `IReadOnlyList<AbilityPassive> CurrentPassives`; `TroopCardInstance(TroopCardData data)`, `bool HasPassive(AbilityPassive passive)`, `void AddPassive(AbilityPassive passive)`, `void RemovePassive(AbilityPassive passive)`, `void ModifyAttack(int amount)`, `void ModifyHealth(int amount)`. Factory/hand/lane use it; deployment copies stats and passives into board state. In-hand stats and combat HP are distinct; no synchronization back on damage, no card XP.

### `Assets/CardWars/Scripts/TroopDisplay.cs`

`TroopDisplay : MonoBehaviour`; `bool ImpactTriggered, AttackFinished, AbilityImpactTriggered, AbilityFinished`; `void Initialize(TroopCardData data, bool isAlly)`, `void RefreshStats(int attack, int health, int maxHealth = -1)`, `void RefreshPassiveIcons(IReadOnlyList<AbilityPassive> passives)`, `void RefreshExtraStats(int overstrike, int shield, int shieldArmor, int armor)`, `void PlayAttack()`, `void AttackImpact()`, `void AttackEnd()`, `void AbilityImpact()`, `void AbilityEnd()`, `void PlayHurt()`, `void PlayOverstrike()`, `void PlayDoubleAttack()`, `void ShowOutline()`, `void HideOutline()`, `bool HasAnimationTrigger(string triggerName)`, `bool PlaySpecialAbility()`, `bool PlayDestroyNear()`, `bool PlayDestroyFar()`. Serialized `TroopRenderer`, `TroopAnimator`, `outlineColor`, `outlineThickness`, `CardData`, `IsAlly`, `AttackText`, `HealthText`, `increasedStatColor`, `decreasedStatColor`, `missingStatColor`, `attackIcon`, `healthIcon`, `iconDatabase`, `overstrikeIndicator`, `shieldIndicator`, `armorIndicator`, `burnIndicator`, `normalShieldSprite`, `armoredShieldSprite`, public `bool attackFinished`. Emits `Action OnAttackImpact` for executor and Overstrike. Private `Awake`, `OnDisable`, `ResolveStatColor`, `SetIcon`, `ClearExtraStats`, `SetOutline`, `TryPlayAnimation`. Mounted on troop prefab's `Troop` child; uses Animator, TMP, UI, icon asset and outline shader properties. `burnIndicator` unused; special/death visual helpers are not integrated into resolver. Controller only assigned when data has one; validate stale controller behavior when reusing a pooled object with incomplete data.

### `Assets/CardWars/Scripts/TroopIconDataBase.cs`

`TroopIconCategory` enum (`Offensive`, `Defensive`, `Utility`); `TroopIconDatabase : ScriptableObject` and `[Serializable]` nested `PassiveIcon` (serialized public `AbilityPassive Passive`, `TroopIconCategory Category`, `Sprite Icon`). Database serialized fields `DefaultAttack`, `DefaultHealth`, `MultipleOffensive`, `MultipleDefensive`, `PassiveIcons`. API `bool TryGetPassive(AbilityPassive passive, out PassiveIcon result)`, `Sprite ResolveIcon(IReadOnlyList<AbilityPassive> passives, TroopIconCategory category)`. Private `IsExtraStat` checks string names (some do not match `ArmoredShield`). `Data/TroopIconDatabase.asset` bound to troop prefab; visual fallback treats Utility as non-offensive; current callers request only offensive/defensive.

### `Assets/CardWars/Scripts/TroopInGame.cs`

`TroopInGame : MonoBehaviour`; troop prefab `Troop` child; used by board, lane, selection, combat, status/ability resolvers. Public properties: `TroopCardData CardData`, `TroopCardInstance CardInstance`, `bool IsAlly`, `int CurrentCost`, `CardRarity CurrentRarity`, `IReadOnlyList<CardFamily> CurrentFamilies`, `int CurrentAttack, CurrentHealth, MaxHealth, CurrentArmor, CurrentShield, MaxShield, CurrentShieldArmor, CurrentBurn, CurrentOverstrike`, `bool IsAlive, HasAttackOpportunity`, `TroopInGame Killer`, `TroopDeathType DeathType`, `bool IsStunned`, `int FrostLevel, BurnMark, PoisonRemainingPeriods`, `bool IsPoisoned, IsBleeding, CanAttack`, `IReadOnlyList<AbilityPassive> CurrentPassives`. Methods:

```csharp
bool HasFamily(CardFamily family)
bool HasPassive(AbilityPassive passive)
void AddPassive(AbilityPassive passive)
void RemovePassive(AbilityPassive passive)
void GrantAttackOpportunity()
void RemoveAttackOpportunity()
void Initialize(TroopCardInstance card, bool isAlly)
void NotifyDeploy()
void Attack()
DamageResult TakeDamage(int damage, TroopInGame attacker = null, bool trueDamage = false, bool triggersBurn = true)
void Heal(int amount)
bool ModifyStat(EffectType effectType, ModifyType modify, int amount)
bool ConfirmDeath()
void DestroyTroop(TroopInGame attacker = null)
void Execute(TroopInGame attacker = null)
bool TransformInto(TroopCardData newData)
void ApplyStun()
void ApplyFrost(int amount = 1)
bool ConsumeStun()
void ApplyBurn(int amount)
int ConsumeBurn()
void ApplyPoison(int duration)
bool ConsumePoisonPeriod()
void ApplyBleeding()
bool ConsumeBleeding()
```

Serialized `currentAttack`, `currentHealth`, `maxHealth`, `currentArmor`, `currentShield`, `maxShield`, `currentShieldArmor`, `currentBurn`, `currentOverstrike`, `isStunned`, `frostLevel`, `burnMark`, `poisonRemainingPeriods`, `isBleeding`, `currentPassives`. Emits `Action<TroopInGame> OnDeploy, OnDeath`, `Action<TroopInGame,int,TroopInGame> OnDamaged`, `Action<TroopInGame,TroopInGame> OnKill` (resolver). Private `CalculateModifiedValue`, `DefeatImmediately`, `RefreshDisplay`, `TestDestroyTroop`, `TestExecuteTroop`; `deferDeathDuringCombat` is unused state. Implemented core state and status logic, coupled to animator/display, resolver and pooling. Transform reinitializes stats/status, retains side and permanent abilities, reindexes and dispatches appearance, but does not update BoardManager's cached `TroopInfo.CardData` or revalidate terrain.

### `Assets/CardWars/Scripts/TroopStatIndicator.cs`

`TroopStatIndicator : MonoBehaviour`; `void SetValue(int value)`, `void SetIcon(Sprite sprite)`, `void SetSecondaryValue(int value)`. Serialized `valueText`, `iconImage`, `secondaryValueText`. Attached to troop prefab's Overstrike/Armor/Shield UI; called by display; nonpositive values hide their indicator. Secondary value optional.

### `Assets/ScanOnDeploy.cs`

`static OnDeployScanner`; `static void Scan()` (`CardWars/Abilities/Scan OnDeploy`). UnityEditor `AssetDatabase` reads all `TroopCardData`, formats `OnDeploy` condition/filter/effects, copies to system clipboard and logs. No component reference; production build risk from unguarded `UnityEditor` use at `Assets/` root (not an Editor folder); no player build performed. The menu was not executed for this audit.

## Generated separately: `Assets/InputSystem_Actions.cs`

Generated from `Assets/InputSystem_Actions.inputactions`; partial `InputSystem_Actions : IInputActionCollection2, IDisposable`, nested `PlayerActions`/`UIActions` structs and `IPlayerActions`/`IUIActions` interfaces. Creates an `InputActionAsset` from embedded JSON and exposes `asset`, `bindingMask`, `devices`, `controlSchemes`, `bindings`, enumeration, `Contains`, `FindAction`, `FindBinding`, `Enable`, `Disable`, `Dispose`, `Player`, `UI` and keyboard/mouse, gamepad, touch, joystick, XR scheme getters. Map wrappers expose actions, map access, enable/disable, implicit map conversion and `AddCallbacks`/`RemoveCallbacks`/`SetCallbacks` for started/performed/canceled events. Player: Move, Look, Attack, Interact, Crouch, Jump, Previous, Next, Sprint. UI: Navigate, Submit, Cancel, Point, Click, RightClick, MiddleClick, ScrollWheel, TrackedDevicePosition, TrackedDeviceOrientation. No handwritten caller found; scene UI uses the package's `DefaultInputActions` through `InputSystemUIInputModule`, while selection/inspector read mouse directly. Regenerate from input asset if needed, rather than edit wrapper. `Tropa.cs` is deleted in the working tree and excluded from the inventory.
