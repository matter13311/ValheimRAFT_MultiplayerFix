using UnityEngine;
using ValheimVehicles.BepInExConfig;
using ValheimVehicles.SharedScripts;
using ValheimVehicles.SharedScripts.Structs;
using Zolantris.Shared;

namespace ValheimVehicles.Integrations;

/// <summary>
/// Crewed Cannon (fork): the mod's fixed cannon model, manned through CrewedWeaponController.
/// "rotational" turns (limited arc), "rotational/cannon_shooter" tilts, "shooter_aim_point" is the muzzle.
///
/// Loading, firing, sound, flash and the cannonball itself are the mod's CannonController (manual mode, kept out of
/// the ship's TargetController groups via CannonController.isCrewed). Cannonballs come from the gunner's
/// inventory and a powder barrel must be within reach, like other ship cannons.
///
/// Multiplayer: the gunner sends the CannonFireData to everybody; each peer fires its own local copy of the
/// cannonball (cannonballs have no ZDO), and only the gunner's copy applies damage.
/// </summary>
public class CrewedCannonController : CrewedWeaponController
{
  private CannonController cannon = null!;

  /// <summary>Seconds between barrels for multi-barrel cannons (set at registration). 0 = all barrels at once.</summary>
  public float rippleInterval;

  // Crosshair point of the shot being fired (from the gunner's fire RPC), for each barrel's own direction.
  private Vector3 firedAimPoint;
  private bool hasFiredAimPoint;

  /// <summary>Which cannonball the local player prefers (Shift+E on the cannon). The other is used if this one runs out.</summary>
  private static CannonballVariant preferredVariant = CannonballVariant.Solid;

  private int BarrelCount => cannon != null ? Mathf.Max(1, cannon.GetBarrelCount()) : 1;
  protected override string WeaponLabel => BarrelCount switch { 1 => "cannon", 2 => "twin cannon", _ => $"{BarrelCount}-barrel cannon" };
  /// <summary>Extra barrels take longer to reload (CrewedMultiCannon_ReloadPerExtraBarrel).</summary>
  protected override float ReloadTime => (cannon != null ? cannon.ReloadTime : 5f) *
                                         (1f + (BarrelCount - 1) * (CannonPrefabConfig.CrewedMultiCannon_ReloadPerExtraBarrel?.Value ?? 0.25f));
  protected override bool IsWeaponStillLoading => cannon != null && (cannon.IsReloading || cannon.IsFiring);
  private float RippleInterval => CannonPrefabConfig.CrewedMultiCannon_BarrelInterval?.Value ?? rippleInterval;
  protected override float TurnSpeed => CannonPrefabConfig.CrewedCannon_TurnSpeed?.Value ?? 60f;
  protected override float MaxYaw => CannonPrefabConfig.CrewedCannon_MaxYaw?.Value ?? 45f;
  protected override float MaxPitchUp => CannonPrefabConfig.CrewedCannon_MaxPitchUp?.Value ?? 20f;
  protected override float MaxPitchDown => CannonPrefabConfig.CrewedCannon_MaxPitchDown?.Value ?? 30f;
  private static float SpreadMultiplier => CannonPrefabConfig.CrewedCannon_SpreadMultiplier?.Value ?? 0f;

  protected override bool SetupParts()
  {
    cannon = GetComponent<CannonController>();
    if (cannon == null) return false;
    YawPart = cannon.cannonRotationalTransform;
    PitchPart = cannon.cannonShooterTransform;
    MuzzlePart = cannon.cannonShooterAimPoint != null ? cannon.cannonShooterAimPoint : cannon.cannonShooterTransform;
    cannon.crewedShotDirection = GetBarrelShotDirection;
    return YawPart && PitchPart && MuzzlePart;
  }

  /// <summary>Pooled/loaded cannonballs are children too; they shouldn't count for where the gunner stands.</summary>
  protected override bool IncludeInBounds(Renderer r)
  {
    return r.GetComponentInParent<Cannonball>() == null;
  }

  protected override void RegisterWeaponRpcs(ZNetView nv)
  {
    nv.Register<ZPackage, Vector3, bool>(nameof(RPC_CrewedCannonFire), RPC_CrewedCannonFire);
  }

  #region Ammo

  private static bool IsCannonballItem(ItemDrop.ItemData item, CannonballVariant variant)
  {
    var prefabName = variant == CannonballVariant.Explosive ? PrefabNames.CannonballExplosive : PrefabNames.CannonballSolid;
    if (item.m_dropPrefab != null && item.m_dropPrefab.name == prefabName) return true;
    return item.m_shared.m_name == prefabName;
  }

  private static ItemDrop.ItemData? FindCannonball(Player player, CannonballVariant variant, out int count)
  {
    count = 0;
    ItemDrop.ItemData? first = null;
    foreach (var item in player.GetInventory().GetAllItems())
    {
      if (!IsCannonballItem(item, variant)) continue;
      first ??= item;
      count += item.m_stack;
    }
    return first;
  }

  /// <summary>The preferred cannonball if the gunner has one, otherwise the other kind.</summary>
  private static ItemDrop.ItemData? FindAmmo(Player player, out CannonballVariant variant)
  {
    variant = preferredVariant;
    var item = FindCannonball(player, variant, out _);
    if (item != null) return item;
    variant = preferredVariant == CannonballVariant.Solid ? CannonballVariant.Explosive : CannonballVariant.Solid;
    return FindCannonball(player, variant, out _);
  }

  private static string VariantName(CannonballVariant variant)
  {
    return variant == CannonballVariant.Explosive ? "explosive" : "solid";
  }

  private string GetAmmoSummary(Player player)
  {
    FindCannonball(player, CannonballVariant.Solid, out var solid);
    FindCannonball(player, CannonballVariant.Explosive, out var explosive);
    return $"Cannonballs: {solid} solid, {explosive} explosive (firing {VariantName(preferredVariant)} first)";
  }

  protected override string GetAmmoHoverText(Player? player)
  {
    var s = player != null ? GetAmmoSummary(player) : "Uses cannonballs from your inventory";
    s += $"\n{ModTranslations.SharedKeys_InteractAlt} Switch cannonball type";
    if (cannon != null && !cannon.hasNearbyPowderBarrel)
    {
      s += $"\n<color=red>Needs a powder barrel within {CannonController.BarrelSupplyDistance:0} m</color>";
    }
    return s;
  }

  protected override string GetMountAmmoText(Player player)
  {
    var s = GetAmmoSummary(player);
    if (BarrelCount > 1) s += $"\n{BarrelCount} barrels: one cannonball each per shot";
    if (!cannon.hasNearbyPowderBarrel)
    {
      s += $"\n<color=red>Needs a powder barrel within {CannonController.BarrelSupplyDistance:0} m</color>";
    }
    return s;
  }

  protected override bool OnAltInteract(Player player)
  {
    preferredVariant = preferredVariant == CannonballVariant.Solid ? CannonballVariant.Explosive : CannonballVariant.Solid;
    player.Message(MessageHud.MessageType.Center, $"Cannon will fire {VariantName(preferredVariant)} cannonballs first");
    return true;
  }

  #endregion

  #region Firing

  protected override bool TryFireLocal(Player player)
  {
    if (cannon.IsReloading || cannon.IsFiring) return false;

    var ammo = FindAmmo(player, out var variant);
    FindCannonball(player, variant, out var available);
    if (ammo == null)
    {
      player.Message(MessageHud.MessageType.Center, "No cannonballs in your inventory");
      return false;
    }
    if (!cannon.hasNearbyPowderBarrel)
    {
      player.Message(MessageHud.MessageType.Center, $"Needs a powder barrel within {CannonController.BarrelSupplyDistance:0} m");
      return false;
    }

    // Set the variant before building the fire data (it is read from the controller).
    cannon.AmmoVariant = variant;
    // One cannonball per barrel; with fewer cannonballs only that many barrels fire.
    var barrels = Mathf.Clamp(available, 1, BarrelCount);
    var fireData = CannonFireData.CreateCannonFireData(cannon, barrels);
    if (!fireData.HasValue)
    {
      LoggerProvider.LogWarning("Crewed cannon: could not create fire data.");
      return false;
    }

    var data = fireData.Value;
    var origin = cannon.shootingBarrelParts.Count > 0 && cannon.shootingBarrelParts[0] != null
      ? cannon.shootingBarrelParts[0].projectileLoader.position
      : GetMuzzlePosition();
    data.shootingDirection = GetCannonShotDirection(origin, lastAimPoint, hasAimPoint);
    // Spread: the cannon's own small random sideways arc and speed, scaled by the setting (0 = exact).
    data.randomArcValue = CannonController.GetRandomCannonArc * SpreadMultiplier;
    data.randomVelocityValue = CannonController.GetRandomCannonVelocity * SpreadMultiplier;

    var pkg = CannonFireData.WriteToPackage(data);
    m_nview!.InvokeRPC(ZNetView.Everybody, nameof(RPC_CrewedCannonFire), pkg, lastAimPoint, hasAimPoint);
    player.GetInventory().RemoveItem(ammo.m_shared.m_name, barrels);
    return true;
  }

  /// <summary>Ballistic direction to the crosshair point using the cannonball's speed and drag.</summary>
  /// <summary>Each barrel aims at the crosshair point from its own muzzle (side by side barrels would otherwise miss to the side).</summary>
  private Vector3? GetBarrelShotDirection(Vector3 origin)
  {
    if (!hasFiredAimPoint) return null;
    return GetCannonShotDirection(origin, firedAimPoint, true);
  }

  private Vector3 GetCannonShotDirection(Vector3 origin, Vector3 aimPoint, bool hasAim)
  {
    var barrel = GetBarrelDirection();
    if (!hasAim) return barrel;

    var delta = aimPoint - origin;
    var dirXZ = new Vector3(delta.x, 0f, delta.z);
    // Nearly straight up/down: aim straight at it.
    if (dirXZ.sqrMagnitude < 1f) return ClampToBarrel(delta.normalized, barrel);
    dirXZ.Normalize();

    if (!CannonController.CalculateBallisticAim(origin, aimPoint, CannonController.cannonballSpeed, Cannonball.CannonBallDrag, out _, out var angleDegrees))
    {
      return barrel;
    }
    // CalculateBallisticAim's own fireDirection is tilted the wrong way (positive angles point down), so build the
    // direction from the angle like CannonController.TryGetBallisticDirection does: angleDegrees is positive up,
    // and rotating around (up x dirXZ) by a negative angle tilts up.
    var direction = (Quaternion.AngleAxis(-angleDegrees, Vector3.Cross(Vector3.up, dirXZ)) * dirXZ).normalized;
    return ClampToBarrel(direction, barrel);
  }

  private static Vector3 ClampToBarrel(Vector3 direction, Vector3 barrel)
  {
    return Vector3.Angle(direction, barrel) <= MaxShotCorrection ? direction : barrel;
  }

  private void RPC_CrewedCannonFire(long sender, ZPackage pkg, Vector3 aimPoint, bool hasAim)
  {
    firedAimPoint = aimPoint;
    hasFiredAimPoint = hasAim;
    pkg.SetPos(0);
    var data = CannonFireData.ReadFromPackage(pkg);
    var isLocalSender = sender == ZDOMan.GetSessionID();
    // Only the gunner's copy of the cannonball applies damage (same rule as TargetController.ApplySenderDamageAuthority).
    data.canApplyDamage = isLocalSender;
    reloadEndTime = Time.time + ReloadTime;
    var fired = data.allocatedAmmo > 1 && RippleInterval > 0f
      ? cannon.FireRipple(data, data.allocatedAmmo, RippleInterval, isLocalSender)
      : cannon.Fire(data, data.allocatedAmmo, true, isLocalSender);
    if (!fired)
    {
      LoggerProvider.LogDebug($"Crewed cannon: shot from {sender} not fired here (reloading {cannon.IsReloading}, firing {cannon.IsFiring}, powder {cannon.hasNearbyPowderBarrel}).");
    }
  }

  #endregion
}
