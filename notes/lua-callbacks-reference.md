# Lua Callbacks — full reference

Source: ADVR Wiki `Lua_Callbacks` page, saved 2026-08-01. All Lua callback functions (events) the game calls into mods. Most can be prefixed `ADVR.function_name`. See [`advr-modding.md`](advr-modding.md) for which of these matter most for the Archipelago integration.

## Global callbacks (usable in any mod Lua file)

| Name | Returns | Fires when | Params |
|---|---|---|---|
| onLoad | any | file loaded into game | none |
| onGlobalTick | any | repeatedly, every 0.5s by default (set `globalTickDelay` in onLoad) | none |
| onPrimaryHitEntity | number (damage) | entity hit by primary weapon; return (modified) damage | (HitInfos hitInfos) |
| onSecondaryHitEntity | number (damage) | entity hit by secondary weapon | (HitInfos hitInfos) |
| onWeaponHitEntity | number (damage) | entity hit by either weapon | (HitInfos hitInfos) |
| onMeleeHitEntity | number (damage) | entity hit by melee weapon | (HitInfos hitInfos) |
| onRangedHitEntity | number (damage) | entity hit by ranged weapon | (HitInfos hitInfos) |
| onDungeonGenerated | any | first room of a floor generated & player teleported in (fires twice if alt floor spawns) | (WorldGeneratorEvolved) |
| onAfterBossAreaGenerated | any | beast killed, player teleported to after-boss area | (WorldGeneratorEvolved) |
| onPreDungeonGenerated | any | right before a floor generates | (WorldGeneratorEvolved) |
| onEntityDeath | any | entity died (set `entityDeathListeners` in onLoad to filter, for perf) | (LivingBase, PlayerRef killer, DamageType attackType) |
| onPlayerDeath | any | player died | (PlayerLiving) |
| onPartyDeath | any | whole party died | none |
| onPlayerRevive | any | player revived by another player (**multiplayer only**) | none |
| onRangedWeaponCollide | any | thrown/shot projectile hits object | (ADVRNetworkBehaviourSimple, Collision) |
| onMeleeWeaponCollide | any | melee weapon hits object | (ADVRNetworkBehaviourSimple, Collision) |
| onPlayerHit | number (damage) | player gets hit; return (modified) damage | (int damage, GameObject source, DamageType, Vector3 hitPosition, bool isStatsProbe) |
| onPlayerEvade | any | player evades a hit | none |
| onKnifeThrow | any | player shoots/throws ranged weapon | none |
| onObjectGrab | any | player grabs interactable (food, climbing rings) | (BaseInteract, PlayerHand) |
| onObjectCollide | any | object collides with surroundings (needs `CollisionModdingHelper` component) | (CollisionModdingHelper, Collision) |
| onSaveLoaded | any | player loads a previous save | none |
| onPickupTaken | any | player picks up a relic during a run | (ItemUpgrade) |
| onSwordSwing | any | player swings sword past a force threshold + cooldown | (Vector3 velocity) |
| onPlayerValueChanged | any | a player stat changes (health, maxHealth, etc.) | (string statID — swordDamage, knifeDamage, swordCritChance, knifeCritChance, critDamage, luck, evasionChance, shopDiscount, moveSpeed, mortality, currentCash, currentKeys, probabilityForChampionEnemy, maxHealth, health, etherealHealth, playerScale) |
| onRunComplete | any | beast defeated (before death anim finishes) | none |
| onPlayerDeathOrRunComplete | any | either death or run completion | none |
| onEnteredNGPlus | any | player enters New Game+ | (int ngPlusLevel) |
| onSpawnInHomeBase | any | teleported to home base | none |
| onSlotMachineGamble | any | player uses a slot machine | (string gambleType: coins_to_key/coins_to_protection/random_reward/key_to_coins, bool didWin) |
| onProgressBought | any | player buys a progression upgrade (weapon augment, insight upgrade) from an NPC | (string npcID, ProgressDiskRepresentation) |
| onVersionUpgrade | any | game version upgraded since last play | (int oldVersion, int newVersion) |
| onPreBossFoodSpawn | any | right before post-boss food spawns | (GameObject itemToSpawn, Vector3 position) |
| onVoidClearerDestroyed | any | "void clearer" destroys an object | (GameObject) |
| onKnifeInHand | any | ranged projectile returned to player | none |
| onItemBought | any | player buys an item in a shop | (NetworkObject spawnedItem, Vector3 position) |
| onFoodEaten | any | player eats food | (ItemFood) |
| onPreGameReload | any | game about to reload (run ended, before changes applied) — **fires in SP and MP** | none |
| onPostGameReload | any | game reloaded, changes applied, back in home base — **fires in SP and MP** | none |
| onObjectCollect | any | key or coin picked up | (string objectType) |
| onPreObjectCollect | number | key/coin about to be collected; return amount (≤0 cancels) | (string objectType, int amount) |
| onButtonPress | any | motion controller button pressed | (string buttonID: rightTrigger/leftTrigger/rightGrip/leftGrip/rightButtonOne(A)/rightButtonTwo(B)/leftButtonOne(X)/leftButtonTwo(Y), bool pressed) |
| onRoomEntered | any | player enters a room for the first time this run (fires again for duplicate room instances) | (RoomCreator.RoomFile) |
| onPreObjectSpawn | GameObject\|nil | prefab about to instantiate — can override (must pre-register objects of interest) | (GameObject prefab, GameObject override, Vector3, Quaternion) |
| onPostObjectSpawn | any | prefab instantiated (must pre-register objects of interest) | (GameObject prefab, GameObject object) |
| onWandCharged | any | wand charged up | none |
| onTomeSweep | any | tome sweep ability used | (Vector3 sweepPosition, Vector3 forwardDirection) |
| onWandCast | any | wand spell cast | (PlayerMagicOrbProjectile) |
| onBombThrown | any | bomb thrown | (FlailBombBase) |
| onBombExploded | any | bomb exploded | (FlailBombBase) |
| onBombReassemble | any | bomb reassembles after explosion | (FlailBombBase) |
| onPreRunStart | any | right before run starts, before dungeon gen | (bool loadedRun) |
| onRunStart | any | right after run starts, after dungeon gen | (bool loadedRun) |
| onManaReturn | any | mana orb returns to tome | none |
| onPreMarkTriggered | any | mark triggered, before mark logic (set `currentCharge = 0` to cancel) | (PickupDiskRepresentation relic) |
| onPostMarkTriggered | any | mark triggered, after mark logic | (PickupDiskRepresentation relic) |
| onGameInitialized | any | game initialized, player spawned in main menu | none |
| onPlayerServerInfoLoaded | any | local player's server info (role/cosmetics) loaded from UGS, after onGameInitialized | none |
| onPreScryingGlassDonation | PropDonationScryingGlass | right before a scrying glass donation | none |
| onPostScryingGlassDonation | PropDonationScryingGlass | right after a scrying glass donation | none |
| onPotionEffectStarted | any | potion/orb effect instance created; check `effectInstance.affectedPlayer ~= nil` for local player | (PotionDiskRepresentation, PotionEffectInstance) |
| onModSettingsInit | any | create settings for your mod | (settingsObject) |
| onRPCReceived | any | uncertain/undocumented | (eventID, sourcePlayer) — cannot use `ADVR.` prefix |

## Specific callbacks (only usable in the relevant content-type Lua file)

| Name | Returns | Fires when | Params | Usable in |
|---|---|---|---|---|
| GetProgressInfo | (currentProgress, neededProgress) | game fetches quest progress | none | Quests |
| onPickup | any | your relic is picked up | none | Relics |
| onPickupProxies | any | your relic picked up, fired on *other* clients (**multiplayer sync**) | (originalPlayerRef) | Relics |
| onPickupActivate | any | your active relic (mark) activated | none | Relics |
| RelicEvents.onShapeLoaded | any | unknown/undocumented | (sprite shape, networkedPlayerInventory, playerInventory) | Relics |
| isAllowedToSpawn | bool | check if your arena curse relic can spawn | none | Relics: Curses |
| JournalEvents.onPageCollected | any | journal page collected | none | Journal Pages |
| PotionEvents.onPotionBreak | any | your orb breaks | (ItemPotion, PotionEffectInstance, bool stateAuthority) | Orbs |
| PotionEvents.onPotionRunOut | any | `potion.effectTime` reached | (PotionEffectInstance) | Orbs |
| PotionEvents.canSpawnPotion | bool | game checks if your orb can spawn | none | Orbs |
| ProgressEvents.onBuy | any | insight upgrade / augment bought | none | Insight Upgrades, Weapon Augments |
| ModifierEvents.getFinalValue | any | game needs the display value for your hard-mode modifier | none | Hard Mode Modifiers |
| SpeechbubbleEvents.onSpeechbubbleOpen | any | speech bubble first opened | none | Speech Bubbles |
| SpeechbubbleEvents.onDialogFinished | any | dialog finished | (dialogID) | Speech Bubbles |
| WeaponComboEvents.isUnlocked | bool | check if weapon is unlocked | none | Weapons |
| WeaponComboEvents.onWeaponComboSelected | any | run started, combo applied to player (apply default stats) | none | Weapons |
| WeaponComboEvents.onRunStart | any | run started for this combo (equip weapon) | none | Weapons |
| WeaponComboEvents.onSecondaryButtonPressed | any | secondary button pressed | (weaponBase, PlayerHand) | Weapons |
| WeaponComboEvents.onTriggerPressed | any | either trigger pressed | (weaponBase, PlayerHand, bool isEmpty) | Weapons |
| WeaponComboEvents.onTriggerReleased | any | either trigger released | (weaponBase, PlayerHand) | Weapons |
| CreateAugmentView | any | player selects weapon on augment board | none | Weapons |
| POIEvents.onFound | any | player enters a point of interest | (bool firstVisit) | Points of Interest |
