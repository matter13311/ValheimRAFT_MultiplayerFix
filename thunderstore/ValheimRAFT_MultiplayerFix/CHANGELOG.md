# Changelog

## 1.2.4

Swivel fixes for servers. **Everyone on the server should update to 1.2.4, especially the host.**

- Fix swivels not moving, or jumping straight to their end position, when the host isn't the player using them.
  1.2.2 stopped the host from taking ownership of a swivel before saving its movement, so the owner's game could
  overwrite the move. The host takes ownership again, like 1.2.1 and the original mod. Same for swivel power use.
- Fix toggle switch panel changes not sticking for players who don't own the switch (an unticked swivel came
  back after Save). Settings sent back by the switch's owner are now applied, and the panel no longer reloads the
  old values right after saving.

## 1.2.3

Multi-swivel toggle switches. **Everyone on the server should update to 1.2.3.**

- One toggle switch can now control several swivels. In the switch's Shift+E panel, tick every swivel it should
  move (the old single "selected swivel" dropdown is now a checkbox list of nearby swivels). One press moves them
  all the same way as the first ticked (main) swivel; a swivel already there or on its way is left alone, and
  swivels without power are skipped with a message. The hover text shows how many swivels are linked, and every
  ticked swivel is outlined while the panel is open. Switches from older versions keep their one swivel.
- Fix a switch's action change not being saved (the switch kept its old action).

## 1.2.2

Land vehicles, levers, swivels and power. **Everyone on the server should update to 1.2.2.**

- Land vehicles now really need power: put a charged battery (Eitr storage) on the vehicle. Before, the power
  check never blocked, so land vehicles ran without a battery. Driving drains the battery (Half and Full speed
  use more). With no power the vehicle holds its brake. `LandVehicle_DoNotRequirePower` turns this off.
- Fix land vehicles not moving for a player who isn't the host: the brake was only released on the computer of
  the player who pressed the brake key, so the vehicle stayed braked when another player's game ran its physics.
  The brake now always follows the Braking/Idle state shown at the wheel.
- The player at the wheel now runs the land vehicle's physics, so steering, speed and brake respond to the driver
  directly instead of going through the host.
- Fix braked or stopped land vehicles sliding and turning by themselves. Braking now stops the vehicle within
  about a second, ignores the steering wheel, and holds it in place on slopes.
- Land vehicles climb much better: stronger drive (`LandVehicle_DriveAcceleration`, default 12, was 6), and
  treads are lifted over ledges and bumps up to 1 m while driving into them (`LandVehicle_StepAssistHeight`,
  `LandVehicle_StepAssistStrength`). The vehicle also no longer counts as airborne (no drive) on uneven ground.
- Levers: a new lever links to the nearest swivel within 8 m and controls it (press E to move it; no menu
  needed). With no swivel nearby it does nothing until you press it next to one or pick an action with Shift+E.
  Before, every new lever was stuck on "Edit Menu", which opened the vehicle debug commands menu. The lever's
  hover text shows which swivel it is linked to and how far away it is.
- Power fixes:
  - Generators burned eitr nonstop: a battery could never count as full, so the generator kept "charging" it
    and threw the energy away. Generators now stop once the batteries are full.
  - Adding eitr: only what the generator actually took is removed from your inventory (Shift+E used to take 10
    even when the generator had room for less, and stacked requests lost eitr). The fuel shows up right away,
    with a "Added N Eitr (fuel x/100)" message. Holding E adds one every 0.3 s. With no eitr you get "You have no
    Eitr" and no add animation; a full generator says so.
  - Swivels (and other power users) on a ship could stay on "Power Required" next to a charged battery: pieces
    join a power network before they are moved onto the ship, and networks were only rebuilt when a power piece
    was added or removed. Networks are now rebuilt when power pieces move, and every player computes the same
    network ids. All power pieces on the same vehicle now share one network, so a battery anywhere on a big
    ship powers its swivels (before, they had to be within 8 m of each other).
  - Changing `PowerStorageCapacity` filled every battery for free; it now changes the capacity.
- Swivel guide lines while the swivel settings panel is open: X (red), Y (green) and Z (blue) arrows at the
  swivel, and a preview of where it goes: for Move, the path and a box where the pieces stop; for Rotate, the
  turn arcs and a box showing the end position. The panel's X/Y/Z labels use the same colors. While a toggle
  switch's settings are open, the selected swivel gets a cyan box, an arrow above it and a line from the switch.
- Multiplayer: pressing a switch made the server (host) take ownership of the swivel, and only the swivel's owner
  keeps its position in sync. The host no longer takes swivels over, and when someone takes the wheel, every
  piece of that ship (including swivels and pieces built on swivels) now goes to the new driver.
- The vehicle commands and vehicle config menus now free the mouse so their buttons can be clicked, close with
  Escape, and their Show/Hide button shows the right label.
- Swivel (hold Shift+E) and lever (Shift+E) settings panels open on screen instead of mostly off it, free the
  mouse while open, close with Escape and save unsaved changes when closed. Opening a lever's panel no longer
  changes or clears the swivel it is linked to.

## 1.2.1

Fixes and tuning. **Everyone on the server should update to 1.2.1.**

- Powder barrels are much less fragile:
  - 400 health instead of 250, and a barrel only explodes once it is down to 20% health (it was 75%, so almost
    any hit set it off).
  - Smaller and weaker blast: 3.5 m instead of 5 m, about 35 damage at the center and less toward the edge,
    and each object is hit once (pieces used to be hit once per collider).
  - Settings are in the `PrefabConfig: PowderBarrel` config section.
- Walls, floors and hull pieces now block explosions. Powder barrel blasts and monster area attacks no longer
  damage barrels and ship pieces behind a wall. `ExplosionsBlockedByWalls` turns this off.
- The camera can zoom out to 30 m while steering a vehicle (`VehicleSteeringCameraMaxDistance` in the
  `Camera Zoom` section, 0 for the normal limit).
- Fix ships turning the opposite way when the wheel is held at full left or right. Ships also keep some speed
  at full lock instead of stalling.
- Fix rope ladders sometimes being very short or invisible. They now reach the water or the ground reliably.
  While flying and not anchored they still only reach the bottom of the hull.
- Crewed weapons: the camera no longer goes behind a ceiling or wall when aiming down; it stops in front of it.

## 1.2.0

New crewed ship weapons and an anchor fix. **Everyone on the server needs 1.2.0.**

- New: **crewed weapons** (vehicle hammer). Press E to man one: aim with the mouse, Attack fires, hold Block to
  zoom, E again to leave. Ammo comes from the gunner's inventory, and the gunner deals the damage.
  - **Crewed Ballista**: fires wooden/black metal ballista missiles or crossbow bolts.
    Recipe: 10 Fine Wood, 4 Bronze, 4 Iron, 2 Chain.
  - **Crewed Cannon**: fires cannonballs (Shift+E switches solid/explosive) and needs a powder barrel nearby.
    Recipe: 6 Bronze, 8 Wood, 1 Chain.
  - **Crewed Twin Cannon** and **Crewed Quad Cannon**: 2 or 4 barrels fired one after another, one cannonball
    per barrel, longer reload. Twin: 12 Bronze, 8 Iron, 10 Fine Wood, 2 Chain. Quad: 15 Black Metal, 15 Iron,
    10 Yggdrasil Wood, 4 Chain.
  - **Repeater Ballista**: hold Attack for rapid fire. Uses the new **Repeater Bolts** (50 per craft at the forge
    for 2 Wood and 1 Iron). Recipe: 10 Black Metal, 10 Yggdrasil Wood, 4 Mechanical Spring, 6 Iron.
  - Settings are in the `PrefabConfig: CrewedBallista`, `CrewedCannon`, `CrewedMultiCannon` and
    `RepeaterBallista` config sections.
- Fix anchored ships coming back un-anchored (and drifting) after logging out and back in. The anchor piece
  overwrote the ship's saved anchor state while the ship was loading.
- Fix logging out to the main menu after a cannonball had hit something: the world stayed loaded behind the
  menu (black screen, errors every frame) until the game was closed.
- Crewed weapons: a reload bar and countdown under the crosshair (not on the Repeater), the camera swings up
  when aiming down, each barrel of the Twin/Quad Cannon aims at the crosshair, and the Repeater keeps its sound.
- Fix crewed weapons disappearing for other players while a ship flies, which could also throw the gunner off.
- A portal loading screen that never ends now finishes by itself after 20 seconds, and the game log names the
  object that held it up.
- Fix a "lastUsedWheelComponent was null" error for other players when someone takes the wheel, and those
  players now also know who is steering.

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
