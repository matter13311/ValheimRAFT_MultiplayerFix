# Changelog

## 1.1.4

- Explosive cannonballs now make 5 per craft instead of 1 (same cost: 1 Black Metal, 1 Coal at the forge).
  Solid cannonballs still make 10 per Bronze.

## 1.1.3

Multiplayer fixes. **Everyone on the server needs 1.1.3.**

- Fix the anchor key toggling the anchor of every nearby ship, not just the one you are steering
  (for example, anchoring your ship could un-anchor a friend's ship next to it).
- Fix cannonballs being sent over the network. Other players' games could not load them and logged
  "Missing prefab hash" thousands of times per second near turrets, which cost a lot of FPS.
  This also fixes some shots leaving no cannonball and doing no damage.

## 1.1.2

Turret and flight fixes, plus a cheaper one-barrel turret. **Everyone on the server needs 1.1.2.**

- New: **Auto Cannon**, a one-barrel turret that uses 1 cannonball per shot, with its own icon.
  Recipe: 8 Bronze, 2 Chain, 4 Iron, 2 Mechanical Spring.
- The two-barrel turret is now called **Double Auto Cannon** (2 cannonballs per shot) and costs 16 Bronze,
  4 Chain, 10 Iron, 4 Mechanical Spring. Configs that still have the old price (4 Bronze, 1 Chain, 2 Iron) are
  updated automatically; custom recipes are kept. Placed turrets are unchanged.
- New: turn a ship's turrets on/off at the steering wheel: hold Block and tap Run (Shift). The wheel's hover text
  shows the current state and keys. Holding Block stops Run from toggling the anchor.
- Fix cannon damage depending on who owns the ship. The player who fires now deals the damage; other players
  only see the shot (this also stops a hit counting once per player).
- Turrets only turn toward targets they can actually hit: inside their swing range (measured from the direction
  they were placed), within their barrel tilt, not behind a hill or tree, and while the ship is slower than
  `Cannon_AutoFireMaxShipSpeed` (default 20 m/s, 0 = no limit). `Cannon_AutoFireRequiresLineOfSight`
  turns off the hill/tree check.
- Turrets let go of targets they can't reach, switch to a much closer enemy, and swing back when idle.
  Previously a turret could follow one target all the way around and aim behind the ship.
- Fix turrets shooting into the ground when a target needed more tilt than the barrel allows.
- Fix turrets firing more shots at a creature that just died.
- The turret shot trail now follows the cannonball instead of drawing the whole path at once.
- Fix cannonballs from a fast-moving ship starting a few meters behind the barrel.
- Fix the ship continuing to climb for several seconds after switching from Jump (ascend) to Crouch (descend)
  while flying.

## 1.1.1

Cannon (turret) improvements.

- Turrets now hit moving creatures much more often: they aim ahead of the target (its speed x the cannonball's
  flight time), follow it every frame, fire along the exact angle needed, and re-aim as each cannon in a volley fires.
- Turrets fire once roughly aimed (within 3 degrees) instead of waiting for a near-perfect aim.
- The bright targeting lines are now off by default. The setting was renamed to `DEBUG_ShowCannonTargetingLines`
  so existing configs pick up the new default.
- New: a faint, short trail of each turret shot. Turn it off with `Cannon_ShowAutoFireTracer`.
- Explosive cannonballs from cannons on a ship no longer damage that ship, the players on it or tamed animals
  on it. Enemies that climb aboard and other ships are still hit.
- `CannonAutoAimYOffset` now defaults to 0 (aim at the center of the body). Existing configs keep their value;
  set it to 0 if turrets shoot over targets.

## 1.1.0

Cannons. **Everyone on the server needs 1.1.0** before placing the new Cannon (turret) piece.

- New: aim preview for manual cannons. While holding Block at the steering wheel or Cannon Control Center, each
  cannon in the selected group shows its flight path and a ring where it will land (green = ready to fire,
  red = reloading, no powder barrel nearby or no ammo). Only the player aiming sees it.
  Turn it off with `Cannon_ShowAimPreview`.
- New (experimental): the **Cannon (turret)** piece is enabled. It aims and fires by itself at creatures near the
  players on the ship. The original mod only includes it in debug builds. Recipe: 4 Bronze, 1 Chain, 2 Iron.
- Fix auto-firing turrets on ships never firing.
- Fix auto-fire not working when a client (not the host) owns the ship, and other players not seeing turret shots.
- Fix auto-fire breaking with 2 or more turrets.
- Fix cannons using up cannonballs when they could not fire (reloading or no powder barrel).
- Fix some cannon settings being ignored until changed in-game: `CannonPlayerProtectionRange`,
  `CannonAimMaxYRotation`, `CannonAutoAimYOffset`, `CannonAutoAimSpeed`, `Cannon_FiringDelayPerCannon`
  and the cannon audio settings. Note: `CannonPlayerProtectionRange` defaults to 15 m (30 m was used before).

## 1.0.1

- Fix text on the steering wheel showing raw keys like `valheim_vehicles_anchor_state_anchored`
  (1.0.0 was packaged wrong, so translation files and sail images were not installed in the right folders).
- Fix needing to press Interact several times to take the steering wheel.

## 1.0.0

Based on ValheimRAFT 5.1.3 by zolantris.

- Fix ship ownership handoff using the character id instead of the network id (host kept taking the ship back).
- Fix ascend/descend from a driver who is not the ship owner being overwritten every 2 seconds.
- Only the player at a ship's wheel can make it ascend/descend (Jump/Crouch no longer moves nearby ships).
- Fix auto-anchor delay being multiplied by 1000.
- Build fix for PlantEasily 2.3.x.
