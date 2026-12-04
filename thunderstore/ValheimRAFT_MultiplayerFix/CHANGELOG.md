# Changelog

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
