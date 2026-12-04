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

- **Ship vanishes for ~0.5 s on the non-host's screen, and they fall through.** Probably the vehicle is being
  unloaded and reloaded on that client; it happens while flying near land, along with loading stutter. Not
  diagnosed yet. Next step: get the friend's `BepInEx/LogOutput.log` right after it happens.
- Not tested in game yet: the 1.0.1 wheel fix, and assets/translations loading with the new zip layout.
- Ideas: raise `AutoAnchorDelayTimeInSeconds` to ~60, since the delay works now. The user's ship is ~390 pieces,
  below `ClusterRenderingPieceThreshold` (500).

## Upstream

zolantris actively maintains ValheimRAFT (5.1.3 was released 2026-11-02). If an official update fixes these bugs, the
user could switch back. Porting new upstream versions means re-applying the fork commits onto the new tag.
