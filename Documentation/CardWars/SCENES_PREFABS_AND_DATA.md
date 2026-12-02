# Scenes, prefabs and authoring data

## Scene inventory

| Scene scope | On-disk scenes | Build/runtime status |
|---|---|---|
| CardWars | `Assets/CardWars/Scenes/SampleScene.unity` | Only build scene (index 0), only live scene, active and clean; 23 roots |
| Template | `Assets/Settings/Scenes/URP2DSceneTemplate.unity` | Not in build settings |
| Recovery | `Assets/_Recovery/0.unity`, `0 (1).unity`, `0 (2).unity` | Not in build settings; historical copies, not additional game modes |
| Imported Feel | 43 `.unity` scenes under `Assets/Feel/` | Not in build settings; third-party demos, outside gameplay hierarchy audit |

These are the tracked scene files (48 total); Git also reported no untracked scenes. Build list and live hierarchy were queried via MCP without opening other scenes.

## `SampleScene` wiring

| Root / path | Components and verified serialized links |
|---|---|
| `GameManager` | `GameManager`: board, combat and resolver linked; `player1UsesAllySide = true`; `Data/CardDataBase.asset` linked |
| `BoardManager` | `BoardManager.TroopPool → ToopsPool` (scene spelling); `PhasesSystem` on same root, linked to `Mapa` renderer and both period sprites. Saved round/step 1 and Alba; first priority is randomized at runtime. |
| `BattleSystem` | `CombatManager`, `BattleResolver`; scene move speed 40, max attack wait 3 s, Normal end delay 0.05 s, slot stagger 0.1 s, inter-lane/phase delays 0.05 s. Resolver idle warning 5 s, test trigger OnDeploy. |
| `Canvas/CardsInHand` | `DeckHandManager`: database, `Card.prefab`, own rect and `CardsPool`; initial 4, scene max **999** (script default 8), spacing 100, hide distance 350/0.4 s, drag lowering 150/0.25 s; serialized deck empty. |
| `Canvas/PassTurn`, `Canvas/DrawCard` | uGUI button persistent calls to `PhasesSystem.AvanzarTurno` and `DeckHandManager.DrawCard` respectively. |
| `Canvas/CardInspectorManager`, `Canvas/Panel` | `CardInspector` points to panel, preview `CardDisplay`, description, phrase, character image and Animator. Panel children: `Card`, `CardExtraInformation`; the latter's Canvas has `CardDesing`, `CardDescription`, `CardPhrase`, `CharInGame`. Both inspector child Canvases also have `CardDrag`; extra-information Canvas is not under a `CardDisplay`. `CardInspector.Awake` hides panel in play. |
| `Canvas/PortalHealths`, `PortalPlayer1`, `PortalPlayer2` | Two TMP portal labels and two `Portals` roots (50 max HP each). Eight anchor children per side, one per lane. |
| `SelectionSystem` | `SelectionManager`, `SelectionTester` (ally source, Both candidates, damage 3). |
| `Main Camera`, `Global Light 2D`, `Mapa`, `Space` | Camera + Physics2DRaycaster; 2D light; map sprite; space collider. |
| `EventSystem` | `InputSystemUIInputModule` points to package `DefaultInputActions.inputactions`, resolved via its GUID, not the project-generated C# wrapper. |
| `CardsPool`, `ToopsPool`, `TroopContainer` | Empty in edit mode. The pools are runtime stacks, create on demand and reparent/deactivate returned roots. `TroopContainer` is the shared live parent, not a pool. |

Eight lane roots carry `LandLane`, `BoxCollider2D` and `SpriteRenderer`. Their four child slots (`AllyFirstSlot`, `AllySecondSlot`, `EnemyFirstSlot`, `EnemySecondSlot`) are linked; each lane has two serialized portal anchors, the shared `TroopContainer` and the same troop prefab.

| Lane ID | Object | Terrain |
|---:|---|---|
| 1 | `Highground1` | Highground |
| 2 | `Highground2` | Highground |
| 3 | `Land1` | Land |
| 4 | `Land2` | Land |
| 5 | `Land3` | Land |
| 6 | `Land4` | Land |
| 7 | `Acuatic` | Aquatic |
| 8 | `Aquatic2` | Aquatic |

Only the board, hand, card inspector, in-board stats, pass/draw controls and portal health were identified as gameplay UI. No deck-builder, matchmaking, account, leaderboard, victory or defeat screen in the active gameplay scene.

## Gameplay prefabs

Both in `Assets/CardWars/Resources/Prefabs/`, verified using MCP hierarchy and YAML.

| Prefab | Structure and bindings |
|---|---|
| `Card.prefab` (11 objects) | Root with `CardDisplay`, `CardDrag`, `CardVisualDimmer`, `CardInspectorClick`. Display links database and `InkMan` troop preview asset; click links root display. Canvas includes image, rarity frame, name/cost/weight/attack/health TMP labels and initially hidden description panel. Hand supplies real runtime instance; drag can add CanvasGroup dynamically. |
| `TroopInGame.prefab` (16 objects) | Root transform, `Troop` child with `TroopInGame`, `TroopDisplay`, collider, Animator, renderer and `CardInspectorClick`. Child stats canvas has attack/health plus Overstrike, Armor and Shield indicators (with secondary shield armor value). Display links renderer/animator, icon database, labels and indicator fields. Attack callbacks land on same child as Animator. |

## Databases and IDs

`Assets/CardWars/Data/CardDataBase.asset` uses Odin serialization nodes. IDs below were read from dictionary integer keys and joined through `ReferencedUnityObjects` indices and GUIDs. Values are **asset filenames** (not necessarily displayed names). There are 51 indexed cards (33 troop, 13 spell, 5 domain), plus `Assets/CardWars/Data/InkMan.asset` (an `AbilityAsset`, distinct from `ScriptableObjects/Troop/InkMan.asset`) and `TroopIconDatabase.asset`. Card assets live in `Assets/CardWars/Data/ScriptableObjects/{Troop,Spell,Domain}/`. Rarities present across all 51: Common (13), Rare (12), Epic (10), Mythic (9), Legendary (5), Token (2: CommonRat and Zombie); no Divine/Secret entries. Do not use a category-local ID as a global ID.

| Global `CardsByID` | Asset | Category-local ID |
|---:|---|---|
| 0 | BaseballPlayer | Troop 0 |
| 1 | Bomb | Troop 1 |
| 2 | CrystallizingStone | Troop 7 |
| 3 | Builder | Troop 2 |
| 4 | Canon | Troop 3 |
| 5 | Catapult | Troop 4 |
| 6 | Chef | Troop 5 |
| 7 | CommonRat | Troop 6 |
| 8 | DemolitionTurtle | Troop 8 |
| 9 | DrKatAndDoggy | Troop 32 |
| 10 | FlyingRider | Troop 9 |
| 11 | InkMan | Troop 10 |
| 12 | JellyMonster | Troop 11 |
| 13 | Konquest | Troop 12 |
| 14 | LittleChef | Troop 13 |
| 15 | MagicRat | Troop 14 |
| 16 | MaxTheKangaroo | Troop 15 |
| 17 | Phoenix | Troop 16 |
| 18 | PirateShip | Troop 17 |
| 19 | KingRat | Troop 18 |
| 20 | Scorpion3000 | Troop 19 |
| 21 | Shark | Troop 20 |
| 22 | SlimeBlob | Troop 21 |
| 23 | SlimeHead | Troop 22 |
| 24 | SmilingShade | Troop 23 |
| 25 | SquireRat | Troop 24 |
| 26 | TrainingRobot | Troop 25 |
| 27 | WarriorRat | Troop 26 |
| 28 | Wendy | Troop 27 |
| 29 | WoodenStatue | Troop 28 |
| 30 | XBow | Troop 29 |
| 31 | Zombie | Troop 30 |
| 32 | ZombieQueen | Troop 31 |
| 33 | AcesUpYourSleeve | Spell 0 |
| 34 | Bandages | Spell 1 |
| 35 | BeastMode | Spell 2 |
| 36 | BelowZero | Spell 3 |
| 37 | ExtraCrystal | Spell 5 |
| 38 | FruitJar | Spell 6 |
| 39 | KingsRoar | Spell 7 |
| 40 | Monstrification | Spell 8 |
| 41 | Poltergeist | Spell 9 |
| 42 | Resurrection | Spell 10 |
| 43 | ToyTaxi | Spell 12 |
| 44 | InfestedPond | Domain 4 |
| 45 | Paradise | Domain 0 |
| 46 | RealmOfFury | Domain 1 |
| 47 | RoyalBanquet | Domain 2 |
| 48 | UnderConstruction | Domain 3 |
| 49 | TheMeg | Spell 11 |
| 50 | Chaos | Spell 4 |

The prototype deck is generated from the troop dictionary only (105 instances: 9×5 Common, 7×4 Rare, 6×3 Epic, 5×2 Mythic, 4×1 Legendary; two tokens excluded). The role, rarity, family and cost indexes/fields are authoring data, not evidence that every listed card ability executes.

## Animators and Animation Events

34 controllers and 119 clips under `Assets/CardWars/Resources/Animations/`. Controllers: `BaseballPlayer_0`, `Bomb_0`, `Builder_0`, `Canon_0`, `Catapult_0`, `Chef_0`, `PiedraCristalizadora_0`, `DemolitionTurtle_0`, `DrCatAndDoggy_0`, `FlyingRider_0`, `InkMan_0`, `InkMan_5`, `JellyMonster_0`, `KingRat_0`, `Konquest_0`, `Chefsito_0`, `MagicMouse_0`, `MaxTheKangaroo_0`, `Phoenix_0`, `PirateBoat_0`, `Rat_0`, `Scorpion3000_0`, `Shark_0`, `PegotedeSlime_0`, `CabezadeSlime_0`, `SmilingShade_0`, `SquireMouse_0`, `TrainingBot_0`, `WarriorMouse_0`, `Wendy_0`, `WoodenStatue_0`, `XBow_0`, `Zombie_0`, `ZombieQueen_0` (all `.controller`). Troop data supplies the controller at spawn. Attack/Hurt are standard triggers; Catapult and XBow have Overstrike assets; MaxTheKangaroo has DoubleAttack. SpecialAbility trigger appears in BaseballPlayer, Builder, Chef, PiedraCristalizadora, Scorpion3000 and TrainingBot controllers; DestroyNear/Far also appear as trigger names in authored data. Trigger existence is not gameplay wiring.

Serialized clips have 37 `AttackImpact` and 37 `AttackEnd` entries, including dedicated Overstrike and DoubleAttack clips where authored. No `AbilityImpact` or `AbilityEnd` clip event found in this animation set. Source falls back to `Attack` if Overstrike/DoubleAttack trigger is absent; warning on missing callbacks without fallback damage. Runtime transitions and impact ordering were not exercised.

## Nulls and reference findings

- `DeckHandManager.phasesSystem` is null in the scene; `Start` searches for it and availability uses the singleton. Troop prefab Animator controller is null by design; all 33 troop cards have non-null serialized `anim` values, assigned during initialization.
- Troop prefab `CardInspectorClick.cardDisplay` is null (the troop fallback uses `TroopInGame`); `burnIndicator` is null and not used by `RefreshExtraStats`. Scene inspector's preview has null database/test card and receives an instance from `Open`.
- Active gameplay scene and both prefab hierarchies yielded no obvious missing script components. No serialized use of the deleted `Tropa.cs` GUID found in tracked scenes/prefabs/assets. Non-project GUIDs in the audited gameplay files include package UI/rendering/input components and assets; the default input, square sprites and URP material GUIDs resolved in package cache. This was not exhaustive sub-asset importer validation or a runtime pool/rebind test. Recovery/demo scenes were not loaded.
