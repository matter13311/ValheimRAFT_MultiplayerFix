# Changelog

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
