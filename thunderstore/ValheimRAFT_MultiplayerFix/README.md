# ValheimRAFT - Multiplayer Fix (unofficial fork)

**This is an unofficial, modified copy of [ValheimRAFT](https://thunderstore.io/c/valheim/p/zolantris/ValheimRAFT/) by zolantris.**
All credit for the mod goes to the original author. This fork only adds a few multiplayer bug fixes on top of
ValheimRAFT **5.1.3**. It is not made, endorsed or supported by zolantris - please do not report bugs from this
fork to the original author.

- Official mod: https://thunderstore.io/c/valheim/p/zolantris/ValheimRAFT/
- Original source: https://github.com/zolantris/ValheimMods
- This fork's source: https://github.com/matter13311/ValheimRAFT_MultiplayerFix

If the official mod already works for you, use the official mod.

## What this fork fixes

1. **Ship ownership handoff.** Taking the wheel assigned the ship to the player's character id instead of their
   network id, so the game kept giving the ship back to the nearest player (usually the host). Only the host could
   make the ship ascend/descend.
2. **Ascend/descend from a non-owner driver.** The driver's height changes were overwritten by the ship owner every
   2 seconds. They are now sent directly to the owner.
3. **Ships moving when nobody is steering.** Pressing Jump/Crouch near any ship with a steering wheel could make it
   go up/down, even when you were not at the wheel. Now only the player holding that ship's wheel controls it.
4. **Auto-anchor delay.** `AutoAnchorDelayTimeInSeconds` was multiplied by 1000 (10 s became ~2.8 hours).
5. **Steering wheel.** Taking the wheel needed several Interact presses.
6. **Cannons.** Auto-firing cannons on ships never fired, cannons used up cannonballs when they could not fire,
   and cannon damage depended on who owned the ship.
7. **Flight.** After holding Jump for a while, Crouch took several seconds to stop the climb.
8. **Anchor after relog.** Anchored ships came back un-anchored after logging out and back in.

This fork also adds:

- **Cannon aim preview.** Hold Block at the steering wheel to see where the selected cannon group will land.
- **Auto Cannon and Double Auto Cannon (turrets).** Auto-aiming cannons (the original mod only includes the
  two-barrel turret in debug builds). They lead moving targets, only aim at targets they can hit, and can be
  switched on/off at the steering wheel with Block + Run. Both need Mechanical Springs (Mistlands).
  Everyone on the server must run this fork before one is placed.
- **Crewed weapons.** Ballista, Cannon, Twin and Quad Cannon and a rapid-fire Repeater Ballista that a player
  mans (E) and aims with the mouse. Ammo comes from the gunner's inventory.

Everything else is identical to ValheimRAFT 5.1.3.

## Installing

- **Uninstall the official ValheimRAFT first. Never install both** - they are the same plugin
  (`zolantris.ValheimRAFT`) and will conflict.
- Swap them with the game closed, and do not start the game between uninstalling one and installing the other.
- **Everyone on the server needs this fork**, host and all players.
- Your existing ships, pieces and config carry over: the plugin id, version and all piece/item names are unchanged.
  Back up your world anyway.

## License

ValheimRAFT is licensed under the GNU GPL v3. This fork is distributed under the same license; the full source,
including the changes, is at https://github.com/matter13311/ValheimRAFT_MultiplayerFix.
