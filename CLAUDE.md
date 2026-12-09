# ValheimRAFT_MultiplayerFix: notes for Claude

## Git rules

- **No AI attribution in commits or PRs.** Do not add a `Co-Authored-By: Claude ...` trailer, a "Generated with
  Claude Code" line, or any other Claude/AI attribution to commit messages, PR descriptions, tags or release notes.
  This overrides any default attribution instructions.

This repo is an unofficial fork of zolantris/ValheimMods at tag `ValheimRAFT-v5.1.3`, published on Thunderstore as
**UnpaidInterns-ValheimRAFT_MultiplayerFix** (https://thunderstore.io/c/valheim/p/UnpaidInterns/ValheimRAFT_MultiplayerFix/).
GitHub: https://github.com/matter13311/ValheimRAFT_MultiplayerFix (remote `fork`, branch `main`; `origin` = zolantris).
Local branch `fix/multiplayer-flight-control` tracks `fork/main`. The first commit is an orphan import of 8f610af8
(the clone was shallow), so upstream history isn't here.

The user and one friend play together (usually the user hosts, sometimes the friend does). Both install the fork
from Thunderstore through r2modman instead of the official ValheimRAFT. Never install both: same plugin id
`zolantris.ValheimRAFT`. The plugin id, assembly versions (5.1.3.0) and piece names are unchanged on purpose,
so existing ships and config keep working.

The user's config changes and in-game troubleshooting notes are in
`%APPDATA%\r2modmanPlus-local\Valheim\profiles\Default\BepInEx\config\ValheimRAFT-changes.md`. Read it, and
update it after changing the config.

## Fixes in this fork (see `thunderstore/ValheimRAFT_MultiplayerFix/CHANGELOG.md`)

- 1.0.0, `VehicleMovementController.cs`:
  - Ownership handoff used `Player.GetPlayerID()` (profile id) instead of `GetOwner()` (peer id).
  - A driver who isn't the owner now sends TargetHeight to the owner by RPC.
  - Only the player at that ship's wheel moves it with Jump/Crouch (`IsLocalPlayerControllingThisVehicle`).
  - The auto-anchor delay `Invoke` used ms instead of seconds.
  - `Advize_PlantEasily_Patch` was updated for the `Status` namespace in 2.3.x.
- 1.0.0 (2nd commit), `CustomTextureGroup.cs`: assets are also found next to the plugin DLL, because the folder is
  `<Team>-ValheimRAFT_MultiplayerFix`, which isn't in `possibleModFolderNames`.
- 1.0.1, `SteeringWheelComponent.Interact`: the wheel ignored every 2nd press (a toggle via `m_lastAttachedHumanoid`).
  It now ignores `hold` calls like vanilla ShipControlls, and an inverted null check is fixed.

- 1.1.0, cannons (aim preview tested in game; turrets and auto-fire not yet):
  - `CannonPrefabs.OnRegister`: the Cannon (turret) piece is registered in release builds (upstream: DEBUG only).
  - `TargetController`: ship turrets never auto-fired (the vehicle's `m_nview` was only set by a manual fire). Also
    fixed: auto-fire RPC used `SendNearby` (server only), its receiver used `GetComponentInChildren` (misses vehicles),
    `AutoFireCannons` keyed a dictionary by bool (threw with 2+ turrets), auto-fire requested every idle turret every
    FixedUpdate (now only aimed turrets, throttled 0.5 s). Player defense radius now follows config.
  - `CannonFireData`: ammo was reserved before `CanFire`, so reloading/no-powder cannons used ammo.
  - `CannonPrefabConfig`: several settings (protection range, aim Y rotation, aim offset/speed, audio, firing delay)
    were only applied on SettingChanged. New `Cannon_ShowAimPreview`.
  - New `CannonAimPreview` (SharedScripts): local arc + landing ring for the selected manual group while holding
    Block at the wheel/control center.

- 1.1.1, turret feedback from 1.1.0 (not tested in game yet):
  - Targeting debug lines were on by default and very noisy: config key renamed `HasDebugCannonTargets` ->
    `DEBUG_ShowCannonTargetingLines` (default false). New `CannonShotTracer` + `Cannon_ShowAutoFireTracer`: faint
    0.6 s trail of each turret shot.
  - Turrets missed moving targets: `CannonController` now tracks the target live between 0.2 s target refreshes,
    leads it by velocity x flight time (`Character.GetVelocity`, drag-aware flight time), fires along the exact
    ballistic direction recomputed per barrel at fire time (max 5 deg from the barrel), and fires once the barrel is
    within 3 deg (was 0.5). `CannonAutoAimYOffset` default 1 -> 0 (center of body).

- 1.1.1 also: `Cannonball.IsOwnVehicleOrCrew` - explosive splash
  (`GetCollisionsFromExplosion`) and direct hits skip the firing cannon's own vehicle pieces and players/tamed
  creatures onboard it (via `VehicleOnboardController.GetCharacterVehicleMovementController`). Upstream splash hit
  everything in radius. Handheld cannons unchanged.

- 1.1.2 (released 2026-12-04, tested in game by the user, solo): in 1.1.1 testing no cannon did damage while the user
  was a client in the friend's world. Upstream set `CannonFireData.canApplyDamage` from the firer's ZDO ownership
  of the ship/cannon, so the firer often applied no damage. Now the peer that sends the fire RPC applies damage and
  all others only show the shot (`TargetController.ApplySenderDamageAuthority`, same in
  `CannonHandHeldController.RPC_FireHandHeldCannon`). Debug log line: `Cannon volley: sender=... local=...`.
  Also noted, not fixed (upstream): cannonball prefabs have a ZNetView but aren't in ZNetScene, so peers spam
  `Missing prefab hash: 361088428` and `ZNetScene.OnZDODestroyed` NREs. `StartManualGroupFiring` never stores
  its CoroutineHandle, so its IsRunning guard does nothing.
- Later in that session damage worked again on 1.1.1 (ownership had probably moved to the user), so the cause
  isn't proven; the sender-authority fix stays.
- Also in 1.1.2:
  - Turret on/off: hold Block at the wheel/control center and tap Run (Shift). Stored in the vehicle ZDO
    (`ValheimVehicles_TurretsEnabled`, default on), written by the ZDO owner via `ToggleTurrets_RPC`.
  - The instant full-path tracer is gone; auto shots get a `TrailRenderer` on the cannonball itself (0.3 s).
  - Turrets only fire if the barrel is within 5 deg of the true ballistic direction (the pitch clamp made
    "aligned" barrels shoot into the ground), if a simulated shot reaches the target within 3 m
    (`Cannon_AutoFireRequiresLineOfSight`, checked every 0.25 s) and if the ship is slower than
    `Cannon_AutoFireMaxShipSpeed` (20 m/s). The ball is moved to the muzzle right before launch (moving ship).
  - Turret toggle first clashed with the anchor (Run = anchor at the wheel): `OnAnchorKeyPress` now ignores Run
    while Block is held.
  - Targeting: the yaw limit was measured from the barrel's current yaw, so turrets followed one target around
    to behind the ship. Now `IsInTurretCone` measures from the rest direction (parent forward); turrets drop
    targets outside it, targets blocked for 1 s (skipped 2 s), and switch when a free target is < 60% as far.
    Turrets swing back to rest with no target.
  - Turrets only turn toward a target they can hit (cone, barrel pitch range, line of sight, ship speed are
    checked before rotating in `AdjustFiringAngle`); otherwise they return to rest (`ReturnToRest`).
  - The `run` argument of ApplyControlls is false at the wheel, so the toggle never fired; it now also reads
    `ZInput.GetButton("Run"/"JoyRun")` and logs `Turret toggle requested`. Hover key names go through
    `Localization.instance.Localize` (raw showed `$button_mouse1`).
  - New one-barrel `ValheimVehicles_Cannon_Turret_Tier1_Single` "Auto Cannon" (clone of the turret with extra
    `cannon_shooter_part*` removed, `CannonPrefabs.MakeSingleBarrel`). The old turret keeps its prefab name and is
    shown as "Double Auto Cannon" (plain-English names/descriptions in code, not the translation JSON). Ammo is
    one cannonball per barrel per shot. Recipes: Double = Bronze 16, Chain 4, Iron 10, MechanicalSpring 4;
    single = Bronze 8, Chain 2, Iron 4, MechanicalSpring 2. `PrefabRecipeConfig` rewrites the old turret default
    (`Bronze,4,true|Chain,1,true|Iron,2,true`) in existing configs; customized recipes are left alone.
    Auto Cannon icon is rendered at load from the one-barrel prefab (`RenderIconOrFallback`, Jotunn
    RenderManager); falls back to the turret sprite and logs a warning if rendering fails.
  - Toggle message is TopLeft (Center at the wheel got overwritten); the wheel hover text shows
    `Turrets (n): [ON/OFF] [Block] + [Run] to toggle` (hard-coded English, not in the translation JSON).
  - `CannonController.Fire` skips turret shots once the target is gone or dead (staggered volleys kept
    firing at the corpse).
  - Flight: holding Jump raised TargetHeight ~10 m/s while the ship climbs at most 6 m/s, so Crouch took seconds
    to take effect. `ClampFlightTargetHeightLead` keeps TargetHeight within 6 m of the ship and starts a reversal
    from the ship's height (`VehicleMovementController.Ascend/Descend`, flying only).

- 1.1.3 (packaged, not tested in game): cannonballs. In the friend's world on 1.1.2, manual shots sometimes fired
  with no cannonball and no damage. Cannonballs had a ZNetView + `VehicleZSyncTransform`, so each pooled ball got
  a networked ZDO. Other peers couldn't spawn them (`Missing prefab hash: 361088428` ~1000/s in the log), and
  when the local peer didn't own a ball's ZDO, `VehicleZSyncTransform.SetGravity/SetKinematic` turned gravity off
  and `ClientSync` pinned it to the ZDO position. Now `CannonController.InstantiateLocalCannonball` spawns them
  with `ZNetView.m_forceDisableInit` (no ZDO) and removes the sync component. Every peer already spawns its own
  copy of each shot from the fire RPC. The `NullReferenceException`s in that log are OdinArchitect's
  `MultiFloorElevator`, not this mod.
- 1.1.3: the anchor key was handled before the `IsLocalPlayerControllingThisVehicle()` guard in
  `OnControllingWithHotKeyPress` (and unguarded for land vehicles in `Update`), so one anchor press toggled every
  nearby ship. The host's log showed two "toggling vehicleShip anchor" lines per press. Now behind the guard.

- 1.1.4 (released 2026-12-04): explosive cannonball recipe makes 5 per craft
  (upstream 1; `ItemConfig.Amount` in `RegisterCannonballExplosiveItemPrefab`). Cost unchanged: 1 BlackMetal,
  1 Coal. Solid cannonballs already make 10 per Bronze (`Recipe_CannonballSolid`).

- 1.2.0 (packaged 2026-12-04, zip in `..\thunderstore-upload\`; anchor fix not yet tested in game): all crewed weapons
  below, plus the anchor-after-relog fix: `VehicleAnchorMechanismController.OnAnchorStateChange` sent every state
  change to the vehicle ZDO, including the Idle it got when added before the vehicle read its ZDO and the Recovered
  forced in `AnchorMechanismController.Start`, so the saved Anchored state was overwritten on every load. It now
  only sends finished drops/reels (`previousState` Lowering->Anchored, Reeling->Recovered).
  Anchor fix confirmed in a 2-player session (no Idle/Recovered on load).
  Also in 1.2.0 (after that session's log): logging out to the menu left the whole world loaded (ZNet OnDestroy
  only at app quit, CinematicsManager "same key" error, InstanceRenderer null mesh/material every frame, black
  screen). Cause (upstream): `CannonballHitScheduler.TryInit` adds the singleton to `Game.instance.gameObject` and
  `SingletonBehaviour.Awake` called `DontDestroyOnLoad(gameObject)` on it, after the first cannonball hit. It now
  overrides Awake (no DDOL, no destroying the GameObject on duplicates) and clears its static queues in OnDestroy.
  `OnControlsHandOff`: on peers that never used the wheel, `lastUsedWheelComponent` was null (logged as an error) and
  the driver wasn't marked controlling there. Now SetControlling always runs, the vehicle's `_steeringWheelPiece` is
  the fallback, and only the local player is attached. Both not yet tested in game.
  Known, not fixed: manual group fire from the wheel/control center by a non-owner of the ship doesn't use ammo
  (`TargetController` only charges ammo if `m_nview.IsOwner()`).
- Crewed weapons (first written as an unreleased prototype): **Crewed Ballista** `ValheimVehicles_Crewed_Ballista`, vehicle
  hammer > Tools. Clone of vanilla `piece_turret` with the `Turret` component (and its range ring) removed
  (`CannonPrefabs.RegisterCrewedBallistaPrefab`); `CrewedBallistaController` (Integrations) does the rest.
  E mans it (player attached behind the rotating part, turns with it), the barrel follows the camera's aim point,
  Attack fires, Jump or E leaves (hook at the top of `Player_Patch.SetControls`). Ammo comes from the gunner's
  inventory (`CrewedBallista_AmmoTypes`, default ballista + crossbow bolts); the gunner spawns the vanilla
  projectile (networked, gunner = owner, ship velocity added). Aim is broadcast by RPC ~10/s + 0.5 s heartbeat;
  "manned" = fresh heartbeat from another peer. No ZDO writes. Joint axes of the vanilla model are found by a
  test rotation at Start (`Calibrate`). Config section `PrefabConfig: CrewedBallista`. Recipe FineWood 10,
  Bronze 4, Iron 4, Chain 2.
- Crewed weapons, later state (ballista tested in game solo by the user, works): the seat logic is now the
  abstract `CrewedWeaponController` (Integrations); `CrewedBallistaController` and `CrewedCannonController` add
  parts + firing. Lessons from testing: vanilla ballista `NeckRotation` (swivel, yaw only) and `BodyRotation`
  (bow, yaw+pitch) are siblings and `Eye` is under the body, so parts get absolute world rotations in LateUpdate
  (no axis calibration). An `AttachStart` cameraPos locks the camera's rotation to that transform, so the fixed
  gunner camera (`CrewedBallista_FixedCamera`, default on) turns that point from `m_lookYaw/m_lookPitch` and aim
  comes from the mouse look, not the camera. Missiles are `ItemType.AmmoNonEquipable`; crossbow bolts have
  projectileVel 0 (fallback `CrewedBallista_BoltSpeed`). Shots aim at the crosshair raycast point (gravity
  solved, no ship velocity, spread setting default 0). E dismounts: weapon swings back to its placed facing, then
  the gunner is put down behind it. Block zooms (`GameCamera.SetTempFOV`), crosshair drawn in OnGUI.
- **Crewed Cannon** `ValheimVehicles_Cannon_Fixed_Tier1_Crewed` (NOT tested in game yet): cannon_fixed asset +
  plain `CannonController` (Manual, `isCrewed = true`, which `TargetController.AddCannon/RemoveCannon` skip so
  wheel group fire/auto-aim don't use it) + `CrewedCannonController` (yaw `rotational`, pitch `cannon_shooter`,
  muzzle `shooter_aim_point`). Cannonballs from the gunner's inventory (Shift+E picks solid/explosive first),
  powder barrel still required, reload = normal cannon reload. Fire = `CannonFireData` sent by a nview RPC to
  everybody, each peer `cannon.Fire`s its local ball, only the gunner's applies damage. Limits default yaw +-45,
  pitch +20/-30 (`PrefabConfig: CrewedCannon`; first default -10 was too little, untouched configs are moved to 30). Recipe Bronze 6, Wood 8, Chain 1.
  `CalculateBallisticAim`'s `fireDirection` is tilted the wrong way: build the direction from `angleDegrees`.
- **Crewed Twin / Quad Cannon** `..._Crewed_Twin` / `..._Crewed_Quad` (NOT tested in game yet): same as the Crewed
  Cannon, `SetBarrelCount` copies the cannon_fixed barrel (side by side / 2x2, spacing from mesh bounds). One click
  = one cannonball per barrel, fired 0.15 s apart via `CannonController.FireRipple` (fork). Reload x1.25 / x1.75
  (`PrefabConfig: CrewedMultiCannon`). Recipes: Twin Bronze 12, Iron 8, FineWood 10, Chain 2; Quad BlackMetal 15,
  Iron 15, YggdrasilWood 10, Chain 4.
- **Crewed weapons vanished for the non-host while the host flew** (2026-12-04, Player.log showed the weapons
  re-created every few seconds = unloaded by ZNetScene.RemoveObjects). Fixes: `CrewedWeaponController.KeepZdoWithPiece`
  moves the weapon's ZDO into its real zone every 0.5 s (local only when not owner); `ZNetScene_Patch` no longer
  trusts a cached parent id of 0 (ZDOs are pooled). Unload under the gunner zeroes their velocity (they got
  launched). Repeater shot sound now uses its own AudioSource (ZSFX concurrency limit silenced it). Multi-barrel
  cannons: `CannonController.crewedShotDirection` aims each barrel at the crosshair; RPC_CrewedCannonFire now
  also sends the aim point. Fixed camera orbits up/forward when aiming down. Root cause of the stale ZDO not proven.
- Gunner HUD (`CrewedWeaponController.OnGUI`): reload bar + "Reloading 2.4s" under the crosshair, grey crosshair
  while reloading, green READY flash. Skipped for reloads under 0.75 s (repeater). Cannon also waits on `cannon.IsReloading`.
- **Repeater Ballista** `ValheimVehicles_Repeater_Ballista` (NOT tested in game yet): same vanilla ballista clone
  (`RegisterVanillaBallistaClone<T>`) at scale 0.8 with `CrewedRepeaterController : CrewedBallistaController`.
  Hold Attack = instant-hit raycast shots (default 6/s, 18 pierce, 150 m, 1 deg spread; `PrefabConfig:
  RepeaterBallista`), skips its own ship. Gunner applies damage; RPC `RPC_RepeaterShot` draws a pooled
  LineRenderer tracer + Arbalest sound + iron bolt impact on every peer. Ammo: item `ValheimVehicles_Repeater_Bolt`
  (clone of BoltIron, ammo type `$ammo_valheimvehicles_repeaterbolt`, 50 per craft at the forge for Wood 2 + Iron 1).
  Recipe is late game on purpose: BlackMetal 10, YggdrasilWood 10, MechanicalSpring 4, Iron 6.

- 1.2.2 (panels tested in game): lever (Shift+E "Configure") and swivel (hold Shift+E) panels.
  User reported: opens off screen, can't be closed, confusing. Causes: panels are anchored bottom-left with a
  centered pivot, so the default `Gui.SwivelPanelLocation` (0.5, 0.5) put them mostly off screen; the cursor was
  never freed; Valheim repeats `Interact(hold: true)` and the alt-hold calls fell through to `OnAltPressHandler`,
  toggling the panel every repeat. Fixes: `PanelUtil.KeepPanelOnScreen` (centers a never-dragged panel, clamps in
  screen pixels) and `PanelUtil.SetInputBlocked` (per-owner `GUIManager.BlockInput`) run from `Update` in
  `SwivelUIPanelComponentIntegration` and `MechanismSelectorPanelIntegration`; Escape closes; unsaved edits are saved
  on close/rebind; `MechanismSwitch.Interact` ignores hold repeats; X button 48 px; lever mode dropdown shows
  localized names. Also: the lever's swivel dropdown was off by one ("N/A" is option 0) and called
  `OnMechanismSwivelSelected` on open, so opening the panel cleared/changed the lever's swivel. `Init()` of both panels
  added the singleton to `Game.instance.gameObject` (SingletonBehaviour.Awake = DontDestroyOnLoad, same logout bug
  as CannonballHitScheduler); now their own GameObject.

- **Land vehicles (1.2.2, tested in game by the user)**. User report: host drove with no battery;
  the client could toggle Braking/Idle but the vehicle didn't move; braked vehicles slid and turned by themselves.
  - Power: `PowerSystemClusterManager.RegisterPowerData` had no case for the LandVehicle hash (registered in
    `RegisterHashes`), so the vehicle never joined a network, and `HandleCanRunConsumerForDeltaTime` returns true
    with no network. Now registered; `VehicleManager.InitializePowerConsumerData` uses the registry's instance;
    `CanRunPoweredVehicle` uses the strict `PowerConsumerData.CanRunLandVehicleForDeltaTime` (no network = no
    power, network id read from the ZDO). The owner writes demand/intensity to the ZDO on change
    (`UpdateLandVehiclePowerDemand`: demanding when not braked and speed != Stop; Half = Medium, Full = High).
    Vehicle pieces' ZDOs sit at the vehicle position, so an on-board battery clusters with the vehicle (8 m join).
    Without power `GuardedFixedUpdate` no longer returns early (that skipped all land physics = free sliding);
    the brake is held instead.
  - Brake: `LandMovementController.IsBraking` was a local flag, released only by `ToggleAnchor` on the presser's
    peer and forced on by `UpdateAnchorVelocity`. Now `UpdateVehicleLandSpeed` sets it every tick from synced
    state: anchored (the wheel's Braking) or nobody on board or no power.
  - Driver ownership: `EnsureDriverOwnsLandVehicle` (from the land branch of `Update`, local driver only)
    re-claims the vehicle + pieces ZDOs for the driver, max once a second, with the handoff physics freeze. Logs
    `Land vehicle driver is not the owner ...`. The owner also applies `m_rudderValue` to the treads every tick
    in `UpdateControls` (was only via the 0.2 s rudder RPC).
  - `VehicleLandMovementController`: braking used the weak force path (8 m/s^2, rudder still turning). Now braking
    and idle both use `ApplyIdleStop` (brake 0.75 s, idle 3 s) plus a force cancelling gravity along the ground
    (treads are near frictionless, so it crept downhill). Idle is decided on the effective inputs (speed Stop
    zeroes them; a turned rudder used to make it non-idle with no hold at all).

- **Land vehicle climbing + lever menu (1.2.2, tested in game by the user)**. User: battery/brake
  fixes above work; vehicle stalls on small bumps; a lever on a swivel opened a menu that couldn't be clicked or
  closed, full of debug commands.
  - Climbing (`VehicleLandMovementController`): ground ray started 0.25 m below the tread bottom (inside terrain on
    bumps = "airborne", no drive); now starts 0.5 m above. Pitch damping split from roll (`pitchStabilization`
    2.5, roll keeps 8). `ApplyStepAssist`: per tread, a low ray (bottom + 0.15) ahead hitting something steeper
    than normal.y 0.9 with nothing at step height = AddForceAtPosition up at the leading edge (Acceleration,
    per tread, scaled down with speed). Config (PhysicsConfig, synced): `LandVehicle_DriveAcceleration` 12
    (sets max forward, reverse = 75%), `LandVehicle_StepAssistHeight` 1, `LandVehicle_StepAssistStrength` 8,
    applied in `VehicleManager.UpdateLandMovementControllerProperties`.
  - The "menu" was `VehicleGui`'s commands HUD: new levers default to `MechanismAction.CommandsHud` (ZDO default),
    and `MechanismSwitch.ScheduleIntendedAction` waited *while* enabled and restarted its timer every step, so
    the swivel auto-detect in `UpdateIntendedAction` never ran. Loop fixed; CommandsHud counts as unset there;
    swivel distance 1 -> 3 m (or the lever's parent is a swivel). Pressing E in Swivel mode just moves the swivel.
  - `VehicleGui.Update`: commands/config menus free the cursor (`PanelUtil.SetInputBlocked`), Escape closes both
    (`CloseAllMenus`), toggle button label follows the state; the Show/Hide buttons now update
    `hasCommandsWindowOpened`/`hasConfigPanelOpened` (were stale, so the next lever press toggled wrongly).

- **Swivel/lever/power (1.2.2, packaged 2026-12-08; zip in `..\thunderstore-upload\`; multiplayer parts NOT tested)**. User: generators eat eitr, adding eitr
  unclear/lossy, lever defaults to "Edit Menu", swivel on a ship says Power Required next to a charged battery.
  - `PowerStorageData.SetEnergy` compared the new value to capacity, not current energy, so a battery never became
    full and sources ran forever (0.1 fuel/s wasted). `SetCapacity` filled batteries for free; `UpdatePowerStorages`
    set energy instead of capacity.
  - Fueling (`PowerHoverComponent`, `PowerSystemRPC`): server accepts min(request, free space incl. PendingFuel),
    consolidates + saves at once and replies with the accepted count; client removes exactly that (player first,
    then containers), one request per generator at a time, hold = +1 every 0.3 s, no animation without eitr.
  - Clusters (`PowerSystemClusterManager`): network id = `net_<lowest ZDOID>` (was a new Guid per rebuild per peer),
    `TryGetNetworkId` map used by consumer power checks, `RebuildIfNodesMoved` every 2 s from
    `PowerNetworkControllerIntegration.Update` (pieces placed on a ship register before their ZDO moves to the ship
    position, so they sat in a battery-less network). Stale display data is dropped. First sim tick deltaTime was
    "seconds since launch"; now clamped. `PowerConsumerBridge.IsPowerDenied` missed a `!`.
    `RPC_UpdatePowerConsumer` registers a missing consumer instead of warning every tick.
  - Still "Power Required" in game on the big ship with a full battery (same session). Power pieces only joined
    within 8 m, and a big ship's battery and swivel can be farther apart. `RebuildClusters` now also joins pieces
    on the same vehicle (`GetVehicleId`: MBParentId, or the parent swivel's MBParentId); the 2 s check also
    rebuilds when that id changes. Confirmed working in game by the user.
  - Swivel guide lines (`ValheimVehicles.UI/SwivelGuideLines`, built, NOT tested in game): pooled LineRenderers
    (Sprites/Default, color in the material), drawn only on request each frame. Swivel panel open
    (`SwivelUIPanelComponentIntegration.Update`): X/Y/Z arrows at the pivot (red/green/blue, panel labels use the
    same colors via rich text), Move = colored offset legs + yellow arrow + box at the end pose, Rotate = one arc per
    enabled axis + path of the pieces' center + end-pose box, TargetWind = +/- max Y arc. Uses the panel's unsaved
    values. Lever panel open (`MechanismSelectorPanelIntegration.Update`): cyan box + arrow over the selected swivel
    and a line from the switch (no real outline shader).
  - Battery/generator explode check: neither has WearNTear (only the toggle switch gets `SetWearNTear`), so they
    can't be damaged at all; nothing explodes.
  - Ownership (built, NOT tested in multiplayer): the server took ownership of swivel ZDOs on every switch press
    (`TryClaimOwnership` in `SwivelPrefabConfigRPC.Internal_SetAndNotifyMotionState`/`WaitAndFinishMotion`) and
    on power consumer updates (`RPC_UpdatePowerConsumer` SetOwner). Removed: the server now writes without
    owning. Assumption, not verified by decompiling: Valheim only sends position changes from the ZDO owner, so a
    server-owned swivel on a ship driven by the friend would stay at an old position for other peers.
    `ClaimOwnershipAllPieces` (driver handoff) now also sets the owner of every registered piece ZDO of the
    vehicle (`m_allPieces`, guarded by `IsPieceOfVehicle`), so swivels and pieces on swivels follow the driver.
    Generator fueling and the power simulation already wrote without claiming ownership; the switch has no
    ownership code (config changes go to the owner by RPC).
  - `MechanismSwitch`: unset (None/CommandsHud) switches link the nearest swivel within 8 m
    (`TryLinkNearestSwivel`), else None (config default CommandsHud is mapped to None); pressing a None switch
    tries to link; hover shows the linked swivel and distance.
  - Not found: the "rogue eitr projectiles" the user saw near generators. The generator prefab only has one slow
    particle system (collision off) and no damage code was found in the power system.

- **Multi-swivel switches (1.2.3, packaged 2026-12-08, tested in game by the user)**: `MechanismSwitchCustomConfig`
  gained `TargetSwivelIds` (ZDO key `Mechanism_swivelTargetIds`, comma separated; appended to the RPC package,
  read only if present, so 1.2.2 peers ignore it). `TargetSwivelId` stays the first/main id (`Normalize`).
  `MechanismSwitch.TriggerSwivelAction` moves every loaded linked swivel whose next state equals the main swivel's
  next state; unpowered ones are skipped with a message. `MechanismSelectorPanel` lists nearby + linked swivels as
  toggle rows (`AddOrUpdateSwivelDropdown` now builds checkboxes); the integration highlights every checked one.
  Also fixed `MechanismSwitchConfigSync.HandleSetSelectedAction` committing the unchanged Config.

## Building

- Built with .NET SDK 9.0.202: `global.json` rollForward was changed to latestMajor.
- The `libs/` submodule (ValheimModsLibs) is private. Local copies of Jotunn, Advize_PlantEasily, ComfyGizmo and
  PlanBuild DLLs were put in `libs/` and are not committed.
- `build/.props` (gitignored) points GamePath, BepInExPath and ManagedDataPath at the local Steam Valheim and the
  r2modman Default profile.
- Command, from the repo root (Git Bash):
  `dotnet build src/ValheimRAFT/ValheimRAFT.csproj -c Release "-p:SolutionDir=$(cygpath -w "$PWD")\\"`
- Output goes to `build/bin/ValheimRAFT/Release/`: DynamicLocations, ValheimRAFT, ValheimVehicles, ZdoWatcher,
  Zolantris.Shared (.dll/.pdb). ServerSync.dll is unchanged.

## Packaging a Thunderstore release

- Thunderstore pages can't be edited on the website. Name, description, page text and icon all come from
  `thunderstore/ValheimRAFT_MultiplayerFix/` (manifest.json, README.md, CHANGELOG.md, icon.png).
- To release: bump `version_number` and the CHANGELOG, build, then zip. The user uploads the zip by hand.
- **The zip layout must match the official package**:
  - At the root: manifest.json, README.md, CHANGELOG.md, icon.png.
  - Everything else under `plugins/`: the DLLs/PDBs, `Assets/` (Translations, Sails, Patterns, Logos) and `docs/`.
  - Without `plugins/`, r2modman flattens every folder. 1.0.0 shipped that way, so translations broke and showed raw
    keys like `valheim_vehicles_anchor_state_anchored`.
  - Use forward slashes in zip entry names (Python zipfile, not PowerShell Compress-Archive).
- Staging folder with the full official file set plus the new DLLs: `..\package\ValheimRAFT\`. Leave out its
  official manifest/icon/README/CHANGELOG when filling `plugins/`.
- Output: `..\thunderstore-upload\ValheimRAFT_MultiplayerFix-<version>.zip`.
- New versions can take a while to appear in r2modman (Thunderstore's mod list cache).

## Open issues

- **Ship vanishes on the non-host's screen, and they fall through** (seen 2026-12-04 01:07:46 and 01:09:35, user
  was the client). In the client's log each event follows a multi-second freeze (no log lines at all, e.g.
  01:09:35-01:09:42, while the base area with many Magic Storage units loaded), then "Stop doodad controlls" and
  the ship's pieces being re-added (`WarnAboutDynamicRigidbodies` + "Convex Hull Generation Complete"). After the
  01:09 event the ship stayed invisible for the client (minimap pin still shown) while the host could see it.
  The host's log shows nothing unusual at that time. Root cause not found. The cannonball spam (fixed in 1.1.3)
  made the client much slower near the base, so retest on 1.1.3 first. Workaround: `vehicle fixNearbyVehiclePositions`
  or relog.
- The host's game crashed at ~01:11:16 that night. Both LogOutput.log and Player.log just stop, with no error, so
  it was a native crash; the crash dump would be in `%TEMP%\IronGate\Valheim\Crashes` on the host's PC.
- Both players have ValheimRAFT logging at "All" (debug), e.g. `OnCollisionStay` lines every frame. Adds log I/O.
- Not tested in game yet: the 1.0.1 wheel fix, and assets/translations loading with the new zip layout.
- Ideas: raise `AutoAnchorDelayTimeInSeconds` to ~60, since the delay works now. The user's ship is ~390 pieces,
  below `ClusterRenderingPieceThreshold` (500).

## Upstream

zolantris actively maintains ValheimRAFT (5.1.3 was released 2026-11-02). If an official update fixes these bugs, the
user could switch back. Porting new upstream versions means re-applying the fork commits onto the new tag.
- **Infinite portal loading screen** (2026-12-04 16:25, user = client, exit at a base with docked ships): log shows
  the exit area and 3 vehicles loaded, then nothing, no error. Vanilla `Player.UpdateTeleport` only ends when
  `ZNetScene.IsAreaReady(target)`, so one ZDO near the exit that never gets an instance blocks forever. Added
  `Teleport_Patch.Player_UpdateTeleport_ForceFinish`: after 20 s with the zone loaded it finishes the teleport and
  logs "Teleport blocked by unloaded object <prefab> ..." for each missing object. Root cause still unknown: read
  those lines next time it happens.

- **Swivels broke with a friend hosting (1.2.4, packaged 2026-12-08, NOT tested in game)**: worked while the friend hosted
  on 1.2.1, broke when they updated to 1.2.3 (lever did nothing, swivel jumped to its end pose, unticked swivel came
  back in the lever panel). Cause: 1.2.2 removed the server's ownership claims before writing swivel motion state
  (`SwivelPrefabConfigRPC`) and consumer power data (`PowerSystemRPC.RPC_UpdatePowerConsumer`). A non-owner's ZDO
  write can be overwritten by the owner's next update. Claims restored (upstream behaviour). Also:
  `PrefabConfigSync.RPC_Load` now applies the received config to the component (was stored only), and
  `MechanismSelectorPanelIntegration.OnPanelSave` no longer calls `Load()` right after a commit that may go to
  another peer (it read the old ZDO values back). The host needs this build for the ownership part.
