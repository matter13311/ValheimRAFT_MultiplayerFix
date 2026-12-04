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
