using BepInEx.Configuration;
using Jotunn.Managers;
using UnityEngine;
using ValheimVehicles.Helpers;
using ValheimVehicles.Prefabs.Registry;
using ValheimVehicles.SharedScripts;
using ValheimVehicles.Serialization;
using Zolantris.Shared;
namespace ValheimVehicles.BepInExConfig;

public class CannonPrefabConfig : BepInExBaseConfig<CannonPrefabConfig>
{
  public static ConfigEntry<bool> EnableCannons = null!;

  public static ConfigEntry<bool> Cannon_HasFireAudio = null!;
  public static ConfigEntry<bool> Cannon_ShowAimPreview = null!;
  public static ConfigEntry<bool> Cannon_ShowAutoFireTracer = null!;
  public static ConfigEntry<bool> Cannon_AutoFireRequiresLineOfSight = null!;
  public static ConfigEntry<float> Cannon_AutoFireMaxShipSpeed = null!;
  public static ConfigEntry<float> Cannon_ReloadTime = null!;
  public static ConfigEntry<float> CannonHandHeld_ReloadTime = null!;
  public static ConfigEntry<float> CannonHandHeld_ReloadStamina = null!;
  public static ConfigEntry<float> CannonHandHeld_AttackStamina = null!;
  public static ConfigEntry<bool> Cannonball_ExplosionAudio_Enabled = null!;
  public static ConfigEntry<bool> Cannonball_WindAudio_Enabled = null!;
  public static ConfigEntry<float> Cannonball_WindAudioVolume = null!;
  public static ConfigEntry<float> Cannonball_ExplosionAudioVolume = null!;
  public static ConfigEntry<float> Cannonball_ExplosiveRadius = null!;
  public static ConfigEntry<float> Cannonball_SolidBaseDamage = null!;
  public static ConfigEntry<float> Cannonball_ExplosiveBaseDamage = null!;
  public static ConfigEntry<bool> DEBUG_Cannonball_UnlimitedAmmo = null!;
  public static ConfigEntry<float> CannonBallInventoryWeight = null!;
  public static ConfigEntry<bool> Cannon_HasReloadAudio = null!;
  public static ConfigEntry<float> Cannon_ReloadAudioVolume = null!;
  public static ConfigEntry<float> Cannon_FiringDelayPerCannon = null!;
  public static ConfigEntry<float> CannonHandheld_AudioStartPosition = null!;
  public static ConfigEntry<float> Cannon_FireAudioVolume = null!;
  public static ConfigEntry<float> CannonAutoAimSpeed = null!;
  public static ConfigEntry<float> CannonAutoAimYOffset = null!;
  public static ConfigEntry<float> CannonAimMaxYRotation = null!;
  public static ConfigEntry<float> Cannon_FireVelocity = null!;

  // Crewed Ballista (fork)
  public static ConfigEntry<float> CrewedBallista_ReloadTime = null!;
  public static ConfigEntry<float> CrewedBallista_TurnSpeed = null!;
  public static ConfigEntry<float> CrewedBallista_MaxYaw = null!;
  public static ConfigEntry<float> CrewedBallista_MaxPitchUp = null!;
  public static ConfigEntry<float> CrewedBallista_MaxPitchDown = null!;
  public static ConfigEntry<string> CrewedBallista_AmmoTypes = null!;
  public static ConfigEntry<float> CrewedBallista_BoltSpeed = null!;
  public static ConfigEntry<float> CrewedBallista_CameraHeight = null!;
  public static ConfigEntry<bool> CrewedBallista_FixedCamera = null!;
  public static ConfigEntry<float> CrewedBallista_SpreadMultiplier = null!;

  // Crewed Cannon (fork)
  public static ConfigEntry<float> CrewedCannon_TurnSpeed = null!;
  public static ConfigEntry<float> CrewedCannon_MaxYaw = null!;
  public static ConfigEntry<float> CrewedCannon_MaxPitchUp = null!;
  public static ConfigEntry<float> CrewedCannon_MaxPitchDown = null!;
  public static ConfigEntry<float> CrewedCannon_SpreadMultiplier = null!;

  // Twin / Quad crewed cannons (fork)
  public static ConfigEntry<float> CrewedMultiCannon_BarrelInterval = null!;
  public static ConfigEntry<float> CrewedMultiCannon_ReloadPerExtraBarrel = null!;

  // Repeater Ballista (fork)
  public static ConfigEntry<float> Repeater_ShotsPerSecond = null!;
  public static ConfigEntry<float> Repeater_Damage = null!;
  public static ConfigEntry<float> Repeater_Range = null!;
  public static ConfigEntry<float> Repeater_SpreadDegrees = null!;
  public static ConfigEntry<float> Repeater_TurnSpeed = null!;

  // cannon control center
  public static ConfigEntry<float> CannonControlCenter_DiscoveryRadius = null!;
  public static ConfigEntry<float> CannonControlCenter_CannonTiltAdjustSpeed = null!;

  // left right rotation.
  public static ConfigEntry<float> CannonHandheld_AimYRotationMax = null!;
  public static ConfigEntry<float> CannonHandheld_AimYRotationMin = null!;

  public static ConfigEntry<float> CannonBarrelAimMaxTiltRotation = null!;
  public static ConfigEntry<float> PowderBarrelExplosiveChainDelay = null!;
  public static ConfigEntry<float> PowderBarrelExplosionRadius = null!;
  public static ConfigEntry<float> PowderBarrelExplosionDamage = null!;
  public static ConfigEntry<float> PowderBarrelExplodeAtHealthPercent = null!;
  public static ConfigEntry<bool> ExplosionsBlockedByWalls = null!;
  public static ConfigEntry<float> CannonBarrelAimMinTiltRotation = null!;
  public static ConfigEntry<Vector3> CannonAutoTargetVehicleProtectionRange = null!;
  public static ConfigEntry<float> CannonPlayerProtectionRangeRadius = null!;
  public static ConfigEntry<float> Cannonball_ShieldGeneratorDamageMultiplier = null!;


  private const string VehicleCannonsSection = "PrefabConfig: VehicleCannons";
  private const string CannonballsSection = "PrefabConfig: Cannonballs";
  private const string CannonHandheldSection = "PrefabConfig: CannonHandheld";
  private const string CannonControlCenterSection = "PrefabConfig: CannonControlCenter";
  private const string PowderBarrelSection = "PrefabConfig: PowderBarrel";

  public static void SyncHandheldItemData(ItemDrop.ItemData? itemData)
  {
    if (itemData == null) return;
    if (itemData.m_shared == null) return;
    if (itemData.m_shared.m_name != PrefabItemNameToken.CannonHandHeldName) return;
    if (itemData.m_shared.m_attack == null)
    {
      itemData.m_shared.m_attack = new Attack();
    }
    if (itemData.m_shared.m_secondaryAttack == null)
    {
      itemData.m_shared.m_secondaryAttack = new Attack();
    }
    itemData.m_shared.m_attack.m_reloadTime = CannonHandHeld_ReloadTime.Value;
    itemData.m_shared.m_attack.m_attackStamina = CannonHandHeld_AttackStamina.Value;
    itemData.m_shared.m_attack.m_reloadStaminaDrain = CannonHandHeld_ReloadStamina.Value;
  }

  public static void OnCannonHandheldItemUpdate()
  {
    if (PrefabManager.Instance != null && ItemManager.Instance != null)
    {
      var cannonHandheld = ItemManager.Instance.GetItem(PrefabNames.CannonHandHeldItem);
      if (cannonHandheld != null && cannonHandheld.ItemDrop != null && cannonHandheld.ItemDrop.m_itemData != null)
      {
        SyncHandheldItemData(cannonHandheld.ItemDrop.m_itemData);
      }
    }

    CannonController.CannonHandHeld_ReloadTime = CannonHandHeld_ReloadTime.Value;
  }

  public void SetupCannonHandheld(ConfigFile config)
  {
    CannonHandHeld_ReloadTime = config.BindUnique(CannonHandheldSection, "ReloadTime", 6f, ConfigHelpers.CreateConfigDescription("Allows setting cannon-handheld reload delays. This makes cannons reload longer or shorter. Shortest value is 100ms highest is 60seconds", true, false, new AcceptableValueRange<float>(0.1f, 60f)));

    CannonHandheld_AimYRotationMax = config.BindUnique(CannonHandheldSection, "CannonHandheld_AimYRotationMax", CannonHandHeldController.maxYaw, ConfigHelpers.CreateConfigDescription("Maximum Y, the  rotational a cannon can turn toward right. Too much will overlap player and look weird. But it would allow aiming left significantly more without needing to rotate body.", true, false, new AcceptableValueRange<float>(30f, 180f)));
    CannonHandheld_AimYRotationMin = config.BindUnique(CannonHandheldSection, "CannonHandheld_AimYRotationMin", CannonHandHeldController.minYaw, ConfigHelpers.CreateConfigDescription("Minimum Y rotational a cannon can turn, left. Too much will overlap player. But it would allow aiming left significantly more without needing to rotate body.", true, false, new AcceptableValueRange<float>(-180f, -30f)));

    CannonHandHeld_AttackStamina = config.BindUnique(CannonHandheldSection, "AttackStamina", 5f, ConfigHelpers.CreateConfigDescription("Allows setting cannon-handheld reload delays. This makes cannons reload longer or shorter. Shortest value is 100ms highest is 60seconds", true, false, new AcceptableValueRange<float>(0.1f, 60f)));

    CannonHandHeld_ReloadStamina = config.BindUnique(CannonHandheldSection, "ReloadStaminaDrain", 5f, ConfigHelpers.CreateConfigDescription("Allows setting cannon-handheld reload delays. This makes cannons reload longer or shorter. Shortest value is 100ms highest is 60seconds", true, false, new AcceptableValueRange<float>(0.1f, 60f)));

    CannonHandheld_AudioStartPosition = config.BindUnique(CannonHandheldSection, "AudioStartPosition", 0.25f, ConfigHelpers.CreateConfigDescription("Set set the audio start position. This will sound like a heavy flintlock if to close to 0f. Warning: the audio will be desynced it plays the click when the cannonball is already firing (0 - 0.15f)", false, true, new AcceptableValueRange<float>(0f, 1.5f)));


    CannonController.CannonHandHeld_ReloadTime = CannonHandHeld_ReloadTime.Value;
    CannonHandHeldController.maxYaw = CannonHandheld_AimYRotationMax.Value;
    CannonHandHeldController.minYaw = CannonHandheld_AimYRotationMin.Value;
    CannonController.CannonHandheld_FireAudioStartTime = CannonHandheld_AudioStartPosition.Value;

    CannonHandheld_AimYRotationMax.SettingChanged += (sender, args) => CannonHandHeldController.maxYaw = CannonHandheld_AimYRotationMax.Value;
    CannonHandheld_AimYRotationMin.SettingChanged += (sender, args) => CannonHandHeldController.minYaw = CannonHandheld_AimYRotationMin.Value;
    CannonHandHeld_ReloadTime.SettingChanged += (sender, args) => OnCannonHandheldItemUpdate();
    CannonHandHeld_ReloadStamina.SettingChanged += (sender, args) => OnCannonHandheldItemUpdate();
    CannonHandHeld_AttackStamina.SettingChanged += (sender, args) => OnCannonHandheldItemUpdate();
    CannonHandheld_AudioStartPosition.SettingChanged += (sender, args) =>
    {
      CannonController.CannonHandheld_FireAudioStartTime = CannonHandheld_AudioStartPosition.Value;
    };
  }

  public void SetupCannonPrefab(ConfigFile config)
  {
    Cannon_HasFireAudio = config.BindUnique(VehicleCannonsSection, "Cannon_HasFireAudio", true, ConfigHelpers.CreateConfigDescription("Allows toggling the cannon fire audio", false, false));
    Cannon_ShowAimPreview = config.BindUnique(VehicleCannonsSection, "Cannon_ShowAimPreview", true, ConfigHelpers.CreateConfigDescription("Shows the predicted path and landing spot of the selected manual cannon group while holding Block at a steering wheel or cannon control center. Only the player aiming sees it.", false, false));
    Cannon_ShowAutoFireTracer = config.BindUnique(VehicleCannonsSection, "Cannon_ShowAutoFireTracer", true, ConfigHelpers.CreateConfigDescription("Shows a faint, short trail of each shot fired by auto cannons (turrets).", false, false));
    Cannon_AutoFireRequiresLineOfSight = config.BindUnique(VehicleCannonsSection, "Cannon_AutoFireRequiresLineOfSight", true, ConfigHelpers.CreateConfigDescription("Turrets only fire when the predicted shot reaches the target, so they don't shoot into hills, trees or rocks in the way.", true, false));
    Cannon_AutoFireMaxShipSpeed = config.BindUnique(VehicleCannonsSection, "Cannon_AutoFireMaxShipSpeed", 20f, ConfigHelpers.CreateConfigDescription("Turrets on a ship moving faster than this (m/s) hold fire, to save ammo. 0 = no limit.", true, false, new AcceptableValueRange<float>(0f, 200f)));
    Cannon_HasReloadAudio = config.BindUnique(VehicleCannonsSection, "UNSTABLE_Cannon_HasReloadAudio", false, ConfigHelpers.CreateConfigDescription("Allows toggling the reload audio. Unstable b/c it does not sound great when many of these are fired together.", false, false));

    Cannon_FireVelocity = config.BindUnique(VehicleCannonsSection, "Cannon_FireVelocity", 90f, ConfigHelpers.CreateConfigDescription("Allows setting cannon firing velocity", true, false, new AcceptableValueRange<float>(90f, 300f)));

    CannonController.cannonballSpeed = Cannon_FireVelocity.Value;
    Cannon_FireVelocity.SettingChanged += (sender, args) =>
    {
      CannonController.cannonballSpeed = Cannon_FireVelocity.Value;
    };

    Cannon_FiringDelayPerCannon = config.BindUnique(VehicleCannonsSection, "Cannon_FiringDelayPerCannon", 0.1f, ConfigHelpers.CreateConfigDescription("Allows customizing cannon firing delays. The value is in seconds. Decimals are allowed. This makes cannons fire in a order and can allow easier strafing shots.", true, false, new AcceptableValueRange<float>(0f, 5f)));
    Cannon_ReloadTime = config.BindUnique(VehicleCannonsSection, "Cannon_ReloadTime", 6f, ConfigHelpers.CreateConfigDescription("Allows setting cannon reload delays. This makes cannons reload longer or shorter. Shortest value is 100ms highest is 60seconds", true, false, new AcceptableValueRange<float>(0.1f, 60f)));

    CannonAutoAimYOffset = config.BindUnique(VehicleCannonsSection, "CannonAutoAimYOffset", 0f, ConfigHelpers.CreateConfigDescription("Set the Y offset where auto cannons aim on a target. 0 aims at the center of the body (recommended: the aim already accounts for gravity), 1 aims at the top of the body.", true, false, new AcceptableValueRange<float>(-1f, 1f)));
    CannonAutoAimSpeed = config.BindUnique(VehicleCannonsSection, "CannonAutoAimSpeed", 10f, ConfigHelpers.CreateConfigDescription("Set how fast a cannon can adjust aim and fire. This speeds up both firing and animations. Lower values might not be able to fire cannons at all for smaller targets. Keep in mind sea swell will impact the aiming of cannons.", true, false, new AcceptableValueRange<float>(5f, 50f)));
    CannonAimMaxYRotation = config.BindUnique(VehicleCannonsSection, "CannonAimMaxYRotation", 15f, ConfigHelpers.CreateConfigDescription("Maximum Y rotational a cannon can turn. Left to right. Front to bow etc.", true, false, new AcceptableValueRange<float>(5f, 50f)));
    CannonControlCenter_DiscoveryRadius = config.BindUnique(CannonControlCenterSection, "DiscoveryRadius", 15f, ConfigHelpers.CreateConfigDescription("The radius in which a single cannon control center controls all cannons and detect and prevents other control radiuses from being placed. Requires a reload of the area when updating.", true, false, new AcceptableValueRange<float>(30f, 80f)));
    CannonControlCenter_CannonTiltAdjustSpeed = config.BindUnique(CannonControlCenterSection, "CannonTiltAdjustSpeed", 0.5f, ConfigHelpers.CreateConfigDescription("Tilt adjust speed for the manual cannons while using the control center. This is a percentage 0% is 10x slower than 100%", true, false, new AcceptableValueRange<float>(0f, 1f)));


    CannonBarrelAimMaxTiltRotation = config.BindUnique(VehicleCannonsSection, "CannonBarrelAimMaxTiltRotation", 180f, ConfigHelpers.CreateConfigDescription("Maximum X rotation the barrel of the cannon can turn. Left to right", true, false, new AcceptableValueRange<float>(5f, 50f)));
    CannonBarrelAimMinTiltRotation = config.BindUnique(VehicleCannonsSection, "CannonBarrelAimMinTiltRotation", -180f, ConfigHelpers.CreateConfigDescription("Min X rotation the barrel of the cannon can turn. This is the downwards rotation.", true, false, new AcceptableValueRange<float>(5f, 50f)));

    CannonPlayerProtectionRangeRadius = config.BindUnique(VehicleCannonsSection, "CannonPlayerProtectionRange", 15f, ConfigHelpers.CreateConfigDescription("Player protection range of vehicle. This will be applied the moment they enter the vehicle and leave the vehicle. Players nearby the vehicle will not be included (for now).", true, false, new AcceptableValueRange<float>(5f, 150f)));

    CannonAutoTargetVehicleProtectionRange = config.BindUnique(VehicleCannonsSection, "CannonVehicleProtectionRange", new SerializableVector3(Vector3.one).ToVector3(), ConfigHelpers.CreateConfigDescription("Vehicle Protection Range of Cannons. This is added on top of the current vehicle Box bounds in X, Y, Z. NOT YET CONNECTED. ZONE SYSTEMS NEED TO BE SUPPORTED FOR THIS TO WORK.", true, false));


    Cannon_ReloadAudioVolume = config.BindUnique(VehicleCannonsSection, "Cannon_ReloadAudioVolume", 1f, ConfigHelpers.CreateConfigDescription("Allows customizing cannon firing audio volume", false, false));
    Cannon_FireAudioVolume = config.BindUnique(VehicleCannonsSection, "Cannon_FireAudioVolume", 1f, ConfigHelpers.CreateConfigDescription("Allows customizing cannon reload audio volume", false, false));

    // assignments
    TargetController.UpdateCannonTiltSpeedLerp();
    TargetController.CannonControlCenterDiscoveryRadius = CannonControlCenter_DiscoveryRadius.Value;
    CannonController.ReloadTimeOverride = Cannon_ReloadTime.Value;
    // These were only applied in SettingChanged, so the config value was ignored until edited in-game.
    TargetController.MAX_DEFEND_SEARCH_RADIUS = CannonPlayerProtectionRangeRadius.Value;
    TargetController.FiringDelayPerCannon = Cannon_FiringDelayPerCannon.Value;
    CannonController.CannonAimingCenterOffsetY = CannonAutoAimYOffset.Value;
    CannonController.CannonAimSpeed = CannonAutoAimSpeed.Value;
    CannonController.MaxFiringRotationYOverride = CannonAimMaxYRotation.Value;
    CannonController.HasFireAudio = Cannon_HasFireAudio.Value;
    CannonController.CannonFireAudioVolume = Cannon_FireAudioVolume.Value;
    CannonController.HasReloadAudio = Cannon_HasReloadAudio.Value;
    CannonController.CannonReloadAudioVolume = Cannon_ReloadAudioVolume.Value;
    CannonAimPreview.IsEnabled = Cannon_ShowAimPreview.Value;
    CannonShotTracer.IsEnabled = Cannon_ShowAutoFireTracer.Value;
    CannonController.AutoFireRequiresLineOfSight = Cannon_AutoFireRequiresLineOfSight.Value;
    Cannon_AutoFireRequiresLineOfSight.SettingChanged += (sender, args) => CannonController.AutoFireRequiresLineOfSight = Cannon_AutoFireRequiresLineOfSight.Value;
    CannonController.AutoFireMaxShipSpeed = Cannon_AutoFireMaxShipSpeed.Value;
    Cannon_AutoFireMaxShipSpeed.SettingChanged += (sender, args) => CannonController.AutoFireMaxShipSpeed = Cannon_AutoFireMaxShipSpeed.Value;
    Cannon_ShowAutoFireTracer.SettingChanged += (sender, args) => CannonShotTracer.IsEnabled = Cannon_ShowAutoFireTracer.Value;
    Cannon_ShowAimPreview.SettingChanged += (sender, args) => CannonAimPreview.IsEnabled = Cannon_ShowAimPreview.Value;


    //events.
    Cannon_ReloadTime.SettingChanged += (sender, args) =>
    {
      CannonController.ReloadTimeOverride = Cannon_ReloadTime.Value;
    };
    CannonControlCenter_DiscoveryRadius.SettingChanged += (sender, args) =>
    {
      TargetController.CannonControlCenterDiscoveryRadius = CannonControlCenter_DiscoveryRadius.Value;
    };
    CannonControlCenter_CannonTiltAdjustSpeed.SettingChanged += (sender, args) =>
    {
      TargetController.UpdateCannonTiltSpeedLerp();
    };
    CannonPlayerProtectionRangeRadius.SettingChanged += (sender, args) => TargetController.MAX_DEFEND_SEARCH_RADIUS = CannonPlayerProtectionRangeRadius.Value;
    CannonAutoAimYOffset.SettingChanged += (sender, args) =>
    {
      CannonController.CannonAimingCenterOffsetY = CannonAutoAimYOffset.Value;
    };
    Cannon_HasFireAudio.SettingChanged += (sender, args) => CannonController.HasFireAudio = Cannon_HasFireAudio.Value;
    Cannon_FireAudioVolume.SettingChanged += (sender, args) => CannonController.CannonFireAudioVolume = Cannon_FireAudioVolume.Value;
    Cannon_HasReloadAudio.SettingChanged += (sender, args) => CannonController.HasReloadAudio = Cannon_HasReloadAudio.Value;
    Cannon_ReloadAudioVolume.SettingChanged += (sender, args) => CannonController.CannonReloadAudioVolume = Cannon_ReloadAudioVolume.Value;
    Cannon_FiringDelayPerCannon.SettingChanged += (sender, args) => TargetController.FiringDelayPerCannon = Cannon_FiringDelayPerCannon.Value;
    CannonAutoAimSpeed.SettingChanged += (sender, args) => CannonController.CannonAimSpeed = CannonAutoAimSpeed.Value;
    CannonAimMaxYRotation.SettingChanged += (sender, args) => CannonController.MaxFiringRotationYOverride = CannonAimMaxYRotation.Value;
    CannonBarrelAimMinTiltRotation.SettingChanged += (sender, args) => CannonController.MinFiringPitchOverride = CannonBarrelAimMinTiltRotation.Value;
    CannonBarrelAimMaxTiltRotation.SettingChanged += (sender, args) => CannonController.MaxFiringPitchOverride = CannonBarrelAimMaxTiltRotation.Value;
  }

  public void SetupPowderBarrel(ConfigFile config)
  {
    PowderBarrelExplosiveChainDelay = config.BindUnique(PowderBarrelSection, "PowderBarrelExplosiveChainDelay", 0.25f, ConfigHelpers.CreateConfigDescription("Set the powder barrel explosive chain delay. It will blow up nearby barrels but at a delayed fuse to make things a bit more realistic or at least cinematic.", false, false, new AcceptableValueRange<float>(0f, 2f)));
    PowderBarrel.BarrelExplosionChainDelay = PowderBarrelExplosiveChainDelay.Value;

    PowderBarrelExplosiveChainDelay.SettingChanged += (sender, args) =>
    {
      PowderBarrel.BarrelExplosionChainDelay = PowderBarrelExplosiveChainDelay.Value;
    };

    PowderBarrelExplosionRadius = config.BindUnique(PowderBarrelSection, "ExplosionRadius", 3.5f, ConfigHelpers.CreateConfigDescription("How far a powder barrel explosion reaches, in meters. The original value was 5.", true, false, new AcceptableValueRange<float>(1f, 8f)));
    PowderBarrelExplosionDamage = config.BindUnique(PowderBarrelSection, "ExplosionDamage", 35f, ConfigHelpers.CreateConfigDescription("Damage of a powder barrel explosion at its center. It falls off to 40% at the edge. The original was about 75.", true, false, new AcceptableValueRange<float>(0f, 300f)));
    PowderBarrelExplodeAtHealthPercent = config.BindUnique(PowderBarrelSection, "ExplodeAtHealthPercent", 0.2f, ConfigHelpers.CreateConfigDescription("A powder barrel explodes once its health drops to this fraction. The original was 0.75, which meant almost any hit set it off.", true, false, new AcceptableValueRange<float>(0f, 1f)));
    ExplosionsBlockedByWalls = config.BindUnique(PowderBarrelSection, "ExplosionsBlockedByWalls", true, ConfigHelpers.CreateConfigDescription("Walls, floors and hull pieces block explosions (powder barrels and monster area attacks), so pieces behind a wall are not damaged.", true, false));

    void ApplyBarrel()
    {
      PowderBarrel.ExplosionRadius = PowderBarrelExplosionRadius.Value;
      PowderBarrel.ExplosionDamage = PowderBarrelExplosionDamage.Value;
      PowderBarrel.ExplodeAtHealthPercent = PowderBarrelExplodeAtHealthPercent.Value;
      PowderBarrel.ExplosionsBlockedByWalls = ExplosionsBlockedByWalls.Value;
    }
    ApplyBarrel();
    PowderBarrelExplosionRadius.SettingChanged += (_, _) => ApplyBarrel();
    PowderBarrelExplosionDamage.SettingChanged += (_, _) => ApplyBarrel();
    PowderBarrelExplodeAtHealthPercent.SettingChanged += (_, _) => ApplyBarrel();
    ExplosionsBlockedByWalls.SettingChanged += (_, _) => ApplyBarrel();
  }

  public static void OnCannonballItemChange()
  {
    if (PrefabManager.Instance == null || ItemManager.Instance == null) return;
    var cannonballExplosive = ItemManager.Instance.GetItem(PrefabNames.CannonballExplosive);
    var cannonballSolid = ItemManager.Instance.GetItem(PrefabNames.CannonballSolid);

    if (cannonballSolid != null)
    {
      cannonballSolid.ItemDrop.m_itemData.m_shared.m_weight = CannonBallInventoryWeight.Value;
    }

    if (cannonballExplosive != null)
    {
      cannonballExplosive.ItemDrop.m_itemData.m_shared.m_weight = CannonBallInventoryWeight.Value;
    }
  }

  public void SetupCannonball(ConfigFile config)
  {
    Cannonball_ShieldGeneratorDamageMultiplier = config.BindUnique(CannonballsSection, "ShieldGeneratorDamageMultiplier", 0.25f, ConfigHelpers.CreateConfigDescription("Set the damage cannons do to shield generators. Shield generators should soak more damage to be balanced. So consider using a low number for cannonballs otherwise only ~3 hits can collapse a generator", true, false, new AcceptableValueRange<float>(0, 1)));
    CannonBallInventoryWeight = config.BindUnique(CannonballsSection, "InventoryWeight", 4f, ConfigHelpers.CreateConfigDescription("Set the weight of cannonballs. For realism 12-48lbs for these cannons.", true, false, new AcceptableValueRange<float>(0, 100)));

    Cannonball_ExplosiveRadius = config.BindUnique(CannonballsSection, "ExplosionRadius", 7.5f, ConfigHelpers.CreateConfigDescription("Allows customizing cannonball explosion radius/aoe. Large sizes will lag out objects like rocks", true, false, new AcceptableValueRange<float>(3f, 20f)));

    Cannonball_SolidBaseDamage = config.BindUnique(CannonballsSection, "SolidShell_BaseDamage", 85f, ConfigHelpers.CreateConfigDescription("Set the amount of damage a solid cannon ball does. This value is multiplied by the velocity of the cannonball around 90 at max speed decreasing to 20 m/s at lowest hit damage level.", true, false, new AcceptableValueRange<float>(25f, 500f)));
    Cannonball_ExplosiveBaseDamage = config.BindUnique(CannonballsSection, "ExplosiveShell_BaseDamage", 50f, ConfigHelpers.CreateConfigDescription("Allows customizing cannonball explosion hit AOE damage. The damage is uniform across the entire radius.", true, false, new AcceptableValueRange<float>(25f, 500f)));

    DEBUG_Cannonball_UnlimitedAmmo = config.BindUnique(CannonballsSection, "DEBUG_UnlimitedAmmo", false, ConfigHelpers.CreateConfigDescription("Allows unlimited ammo for cannons. This is meant for testing cannons but not realistic.", true, false));


    Cannonball_ExplosionAudioVolume = config.BindUnique(CannonballsSection, "ExplosionAudioVolume", 1f, ConfigHelpers.CreateConfigDescription("Allows customizing cannon reload audio volume", false, false));
    Cannonball_WindAudio_Enabled = config.BindUnique(CannonballsSection, "WindAudio_Enabled", true, ConfigHelpers.CreateConfigDescription("Allows enable cannonball wind audio - which can be heard if a cannonball passes nearby.", false, false));
    Cannonball_WindAudioVolume = config.BindUnique(CannonballsSection, "WindAudioVolume", 0.2f, ConfigHelpers.CreateConfigDescription("Allows customizing cannonball wind audio - which can be heard if a cannonball passes nearby. Recommended below 0.2f", false, false));
    Cannonball_ExplosionAudio_Enabled = config.BindUnique(CannonballsSection, "ExplosionAudio_Enabled", true, ConfigHelpers.CreateConfigDescription("Allows toggling the cannonball explosion/impact audio. Unstable b/c it does not sound great when many of these are fired together.", false, false));

    // setters
    Cannonball.ExplosionShellRadius = Cannonball_ExplosiveRadius.Value;
    CannonballHitScheduler.BaseDamageSolidCannonball = Cannonball_SolidBaseDamage.Value;
    CannonballHitScheduler.BaseDamageExplosiveCannonball = Cannonball_ExplosiveBaseDamage.Value;

    // events
    Cannonball_WindAudio_Enabled.SettingChanged += (sender, args) => Cannonball.HasCannonballWindAudio = Cannonball_WindAudio_Enabled.Value;
    CannonBallInventoryWeight.SettingChanged += (sender, args) => OnCannonballItemChange();
    Cannonball_ExplosiveRadius.SettingChanged += (sender, args) =>
    {
      Cannonball.ExplosionShellRadius = Cannonball_ExplosiveRadius.Value;
    };
    Cannonball_SolidBaseDamage.SettingChanged += (sender, args) =>
    {
      CannonballHitScheduler.BaseDamageSolidCannonball = Cannonball_SolidBaseDamage.Value;
    };
    Cannonball_ExplosiveBaseDamage.SettingChanged += (sender, args) =>
    {
      CannonballHitScheduler.BaseDamageExplosiveCannonball = Cannonball_ExplosiveBaseDamage.Value;
    };
    DEBUG_Cannonball_UnlimitedAmmo.SettingChanged += (sender, args) =>
    {
      AmmoController.HasUnlimitedAmmo = DEBUG_Cannonball_UnlimitedAmmo.Value;
    };

    Cannonball_WindAudioVolume.SettingChanged += (sender, args) => Cannonball.CannonballWindAudioVolume = Cannonball_WindAudioVolume.Value;
    Cannonball_ExplosionAudio_Enabled.SettingChanged += (sender, args) => Cannonball.HasExplosionAudio = Cannonball_ExplosionAudio_Enabled.Value;
    Cannonball_ExplosionAudioVolume.SettingChanged += (sender, args) => Cannonball.ExplosionAudioVolume = Cannonball_ExplosionAudioVolume.Value;
  }

  public static string PrefabSection = "Prefabs";

  private const string CrewedBallistaSection = "PrefabConfig: CrewedBallista";

  public void SetupCrewedBallista(ConfigFile config)
  {
    CrewedBallista_ReloadTime = config.BindUnique(CrewedBallistaSection, "CrewedBallista_ReloadTime", 3f, ConfigHelpers.CreateConfigDescription("Seconds between shots of the Crewed Ballista.", true, false, new AcceptableValueRange<float>(0.2f, 30f)));
    CrewedBallista_TurnSpeed = config.BindUnique(CrewedBallistaSection, "CrewedBallista_TurnSpeed", 120f, ConfigHelpers.CreateConfigDescription("How fast the Crewed Ballista turns toward where the gunner looks, in degrees per second.", true, false, new AcceptableValueRange<float>(10f, 720f)));
    CrewedBallista_MaxYaw = config.BindUnique(CrewedBallistaSection, "CrewedBallista_MaxYaw", 180f, ConfigHelpers.CreateConfigDescription("How far the Crewed Ballista can turn left or right from where it was placed facing, in degrees. 180 = all the way around.", true, false, new AcceptableValueRange<float>(10f, 180f)));
    CrewedBallista_MaxPitchUp = config.BindUnique(CrewedBallistaSection, "CrewedBallista_MaxPitchUp", 40f, ConfigHelpers.CreateConfigDescription("How far the Crewed Ballista can aim up, in degrees.", true, false, new AcceptableValueRange<float>(0f, 80f)));
    CrewedBallista_MaxPitchDown = config.BindUnique(CrewedBallistaSection, "CrewedBallista_MaxPitchDown", 30f, ConfigHelpers.CreateConfigDescription("How far the Crewed Ballista can aim down, in degrees.", true, false, new AcceptableValueRange<float>(0f, 80f)));
    CrewedBallista_AmmoTypes = config.BindUnique(CrewedBallistaSection, "CrewedBallista_AmmoTypes", "$ammo_turretbolt,$ammo_bolts", ConfigHelpers.CreateConfigDescription("Comma-separated ammo types the Crewed Ballista accepts from the gunner's inventory. $ammo_turretbolt = wooden and black metal missiles, $ammo_bolts = crossbow bolts, $ammo_arrows = arrows.", true, false));
    CrewedBallista_BoltSpeed = config.BindUnique(CrewedBallistaSection, "CrewedBallista_BoltSpeed", 120f, ConfigHelpers.CreateConfigDescription("Launch speed (m/s) for ammo that has no speed of its own, such as crossbow bolts and arrows (in vanilla the weapon gives them their speed). Ballista missiles use their own speed.", true, false, new AcceptableValueRange<float>(20f, 400f)));
    CrewedBallista_SpreadMultiplier = config.BindUnique(CrewedBallistaSection, "CrewedBallista_SpreadMultiplier", 0f, ConfigHelpers.CreateConfigDescription("Random spread of Crewed Ballista shots, as a multiple of the ammo's own vanilla spread. 0 = every shot lands on the crosshair, 1 = vanilla ballista spread.", true, false, new AcceptableValueRange<float>(0f, 2f)));
    CrewedBallista_FixedCamera = config.BindUnique(CrewedBallistaSection, "CrewedBallista_FixedCamera", true, ConfigHelpers.CreateConfigDescription("Used by the Crewed Ballista and Crewed Cannon. true: the gunner's camera sits fixed above the weapon and the mouse turns it (ship walls can't get in the way). false: the normal orbiting camera, raised above the ballista, with zoom. Takes effect the next time you man it.", false, false));
    CrewedBallista_CameraHeight = config.BindUnique(CrewedBallistaSection, "CrewedBallista_CameraHeight", 0.8f, ConfigHelpers.CreateConfigDescription("How far above the top of the Crewed Ballista or Crewed Cannon the gunner's camera sits, in meters.", false, false, new AcceptableValueRange<float>(0f, 5f)));
  }

  private const string CrewedCannonSection = "PrefabConfig: CrewedCannon";

  public void SetupCrewedCannon(ConfigFile config)
  {
    CrewedCannon_TurnSpeed = config.BindUnique(CrewedCannonSection, "CrewedCannon_TurnSpeed", 60f, ConfigHelpers.CreateConfigDescription("How fast the Crewed Cannon turns toward where the gunner looks, in degrees per second.", true, false, new AcceptableValueRange<float>(10f, 360f)));
    CrewedCannon_MaxYaw = config.BindUnique(CrewedCannonSection, "CrewedCannon_MaxYaw", 45f, ConfigHelpers.CreateConfigDescription("How far the Crewed Cannon can turn left or right from where it was placed facing, in degrees. 180 = all the way around.", true, false, new AcceptableValueRange<float>(5f, 180f)));
    CrewedCannon_MaxPitchUp = config.BindUnique(CrewedCannonSection, "CrewedCannon_MaxPitchUp", 20f, ConfigHelpers.CreateConfigDescription("How far the Crewed Cannon can aim up, in degrees.", true, false, new AcceptableValueRange<float>(0f, 60f)));
    CrewedCannon_MaxPitchDown = config.BindUnique(CrewedCannonSection, "CrewedCannon_MaxPitchDown", 30f, ConfigHelpers.CreateConfigDescription("How far the Crewed Cannon can aim down, in degrees.", true, false, new AcceptableValueRange<float>(0f, 60f)));
    // The first prototype default (10) was too little to hit targets below the ship; move untouched configs up.
    if (Mathf.Approximately(CrewedCannon_MaxPitchDown.Value, 10f)) CrewedCannon_MaxPitchDown.Value = 30f;
    CrewedCannon_SpreadMultiplier = config.BindUnique(CrewedCannonSection, "CrewedCannon_SpreadMultiplier", 0f, ConfigHelpers.CreateConfigDescription("Random spread of Crewed Cannon shots, as a multiple of the normal cannon spread. 0 = every shot lands on the crosshair. Reload time is the normal cannon reload time (Cannon_ReloadTime).", true, false, new AcceptableValueRange<float>(0f, 2f)));
  }

  private const string RepeaterSection = "PrefabConfig: RepeaterBallista";

  public void SetupRepeater(ConfigFile config)
  {
    Repeater_ShotsPerSecond = config.BindUnique(RepeaterSection, "Repeater_ShotsPerSecond", 6f, ConfigHelpers.CreateConfigDescription("Shots per second of the Repeater Ballista while Attack is held. Each shot uses one Repeater Bolt.", true, false, new AcceptableValueRange<float>(0.5f, 20f)));
    Repeater_Damage = config.BindUnique(RepeaterSection, "Repeater_Damage", 18f, ConfigHelpers.CreateConfigDescription("Pierce damage of each Repeater Ballista shot.", true, false, new AcceptableValueRange<float>(1f, 500f)));
    Repeater_Range = config.BindUnique(RepeaterSection, "Repeater_Range", 150f, ConfigHelpers.CreateConfigDescription("How far Repeater Ballista shots reach, in meters (instant hit, no drop).", true, false, new AcceptableValueRange<float>(20f, 400f)));
    Repeater_SpreadDegrees = config.BindUnique(RepeaterSection, "Repeater_SpreadDegrees", 1f, ConfigHelpers.CreateConfigDescription("Random spread of Repeater Ballista shots, in degrees. 0 = every shot on the crosshair.", true, false, new AcceptableValueRange<float>(0f, 10f)));
    Repeater_TurnSpeed = config.BindUnique(RepeaterSection, "Repeater_TurnSpeed", 150f, ConfigHelpers.CreateConfigDescription("How fast the Repeater Ballista turns toward where the gunner looks, in degrees per second. Turn and tilt limits are the Crewed Ballista's.", true, false, new AcceptableValueRange<float>(10f, 720f)));
  }

  private const string MultiCannonSection = "PrefabConfig: CrewedMultiCannon";

  public void SetupCrewedMultiCannon(ConfigFile config)
  {
    CrewedMultiCannon_BarrelInterval = config.BindUnique(MultiCannonSection, "CrewedMultiCannon_BarrelInterval", 0.15f, ConfigHelpers.CreateConfigDescription("Seconds between barrels when the Crewed Twin/Quad Cannon fires. 0 = all barrels at once.", true, false, new AcceptableValueRange<float>(0f, 1f)));
    CrewedMultiCannon_ReloadPerExtraBarrel = config.BindUnique(MultiCannonSection, "CrewedMultiCannon_ReloadPerExtraBarrel", 0.25f, ConfigHelpers.CreateConfigDescription("Extra reload time per extra barrel, as a fraction of the normal cannon reload. 0.25 = twin reloads 1.25x, quad 1.75x as long.", true, false, new AcceptableValueRange<float>(0f, 2f)));
  }

  public override void OnBindConfig(ConfigFile config)
  {
    SetupCrewedMultiCannon(config);
    SetupCannonPrefab(config);
    SetupCrewedBallista(config);
    SetupCrewedCannon(config);
    SetupRepeater(config);
    SetupCannonHandheld(config);
    SetupCannonball(config);
    SetupPowderBarrel(config);

    EnableCannons = config.BindUnique(PrefabConfig.PrefabConfigKey, "CannonPrefabs_Enabled", true, ConfigHelpers.CreateConfigDescription("Allows servers to enable/disable cannons feature and skip registering these items. Toggling this feature mid run might be unstable but it should register when going false -> true.", true, false));
    EnableCannons.SettingChanged += (_, _) =>
    {
      CannonPrefabs.Register();
      CannonPrefabs.OnEnabledChange();
    };
  }
}