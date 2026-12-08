using System.Collections.Generic;
using UnityEngine;
using ValheimVehicles.BepInExConfig;

namespace ValheimVehicles.Integrations;

/// <summary>
/// Crewed Ballista (fork): the vanilla ballista model with its auto-targeting Turret removed, manned through
/// CrewedWeaponController. Missiles come from the gunner's inventory.
///
/// In the vanilla model BodyRotation is the bow (turns and tilts) and NeckRotation is the swivel on the tripod
/// (turns only). The gunner's client spawns the vanilla projectile (networked like turret/bow shots), so every
/// peer sees it and the gunner's client applies the damage.
/// </summary>
public class CrewedBallistaController : CrewedWeaponController
{
  // Filled at registration from the vanilla Turret component.
  public Transform turretBody = null!;
  public Transform turretNeck = null!;
  public Transform eye = null!;
  public GameObject? bodyArmed;
  public GameObject? bodyUnarmed;
  public List<GameObject> ammoVisuals = new();
  public EffectList? shootEffect;
  public EffectList? reloadEffect;
  public float hitNoise = 10f;

  private bool wasArmed = true;

  protected override string WeaponLabel => "ballista";
  protected override float ReloadTime => CannonPrefabConfig.CrewedBallista_ReloadTime?.Value ?? 3f;
  protected override float TurnSpeed => CannonPrefabConfig.CrewedBallista_TurnSpeed?.Value ?? 120f;
  protected override float MaxYaw => CannonPrefabConfig.CrewedBallista_MaxYaw?.Value ?? 180f;
  protected override float MaxPitchUp => CannonPrefabConfig.CrewedBallista_MaxPitchUp?.Value ?? 40f;
  protected override float MaxPitchDown => CannonPrefabConfig.CrewedBallista_MaxPitchDown?.Value ?? 30f;
  private static float SpreadMultiplier => CannonPrefabConfig.CrewedBallista_SpreadMultiplier?.Value ?? 0f;
  private static float FallbackBoltSpeed => CannonPrefabConfig.CrewedBallista_BoltSpeed?.Value ?? 120f;
  private static string AmmoTypesConfig => CannonPrefabConfig.CrewedBallista_AmmoTypes?.Value ?? "$ammo_turretbolt,$ammo_bolts";

  protected override bool SetupParts()
  {
    YawPart = turretNeck;
    PitchPart = turretBody;
    MuzzlePart = eye;
    return turretNeck && turretBody && eye;
  }

  protected override void RegisterWeaponRpcs(ZNetView nv)
  {
    nv.Register<Vector3, Vector3>(nameof(RPC_CrewedBallistaFired), RPC_CrewedBallistaFired);
  }

  protected override void UpdateWeaponVisuals()
  {
    var armed = Time.time >= reloadEndTime;
    if (armed == wasArmed) return;
    wasArmed = armed;
    if (bodyArmed) bodyArmed!.SetActive(armed);
    if (bodyUnarmed) bodyUnarmed!.SetActive(!armed);
    if (ammoVisuals.Count > 0 && ammoVisuals[0]) ammoVisuals[0].SetActive(armed);
    if (armed && reloadEffect != null && Player.m_localPlayer &&
        Vector3.Distance(Player.m_localPlayer.transform.position, transform.position) < 40f)
    {
      reloadEffect.Create(GetMuzzlePosition(), Quaternion.LookRotation(GetBarrelDirection()));
    }
  }

  protected override string GetAmmoHoverText(Player? player)
  {
    return "<color=grey>Uses wooden/black metal missiles or crossbow bolts from your inventory</color>";
  }

  protected override string GetMountAmmoText(Player player)
  {
    var ammo = FindAmmo(player, out var count);
    return "Ammo: " + (ammo != null ? $"{count} {Localization.instance.Localize(ammo.m_shared.m_name)}" : "none");
  }

  private static HashSet<string> GetAllowedAmmoTypes()
  {
    var set = new HashSet<string>();
    foreach (var part in AmmoTypesConfig.Split(','))
    {
      var trimmed = part.Trim();
      if (trimmed.Length > 0) set.Add(trimmed);
    }
    return set;
  }

  private static ItemDrop.ItemData? FindAmmo(Player player, out int totalCount)
  {
    totalCount = 0;
    var allowed = GetAllowedAmmoTypes();
    ItemDrop.ItemData? first = null;
    foreach (var item in player.GetInventory().GetAllItems())
    {
      var shared = item.m_shared;
      // Ballista missiles are AmmoNonEquipable, crossbow bolts and arrows are Ammo.
      if (shared.m_itemType != ItemDrop.ItemData.ItemType.Ammo &&
          shared.m_itemType != ItemDrop.ItemData.ItemType.AmmoNonEquipable) continue;
      if (!allowed.Contains(shared.m_ammoType)) continue;
      if (shared.m_attack == null || shared.m_attack.m_attackProjectile == null) continue;
      // Count every stack of the same item as the one that will be fired.
      if (first == null) first = item;
      if (item.m_shared.m_name == first.m_shared.m_name) totalCount += item.m_stack;
    }
    return first;
  }

  protected override bool TryFireLocal(Player player)
  {
    var ammo = FindAmmo(player, out _);
    if (ammo == null)
    {
      player.Message(MessageHud.MessageType.Center, "No wooden or black metal missiles (or crossbow bolts) in your inventory");
      return false;
    }

    var shared = ammo.m_shared;
    var attack = shared.m_attack;
    var projectileCount = Mathf.Max(1, attack.m_projectiles);
    // Crossbow bolts and arrows get their speed from the weapon, so their own speed is 0.
    var speed = attack.m_projectileVel > 10f ? attack.m_projectileVel : FallbackBoltSpeed;
    var projectilePrefab = attack.m_attackProjectile.GetComponent<Projectile>();
    var gravity = projectilePrefab != null ? projectilePrefab.m_gravity : 0f;
    var muzzle = GetMuzzlePosition();
    var shotDirection = GetShotDirection(muzzle, speed, gravity);

    for (var i = 0; i < projectileCount; i++)
    {
      var forward = shotDirection;
      var accuracy = attack.m_projectileAccuracy * SpreadMultiplier;
      if (accuracy > 0f)
      {
        var axis = Vector3.Cross(forward, Vector3.up);
        forward = Quaternion.AngleAxis(Random.Range(-accuracy, accuracy), axis) * forward;
        forward = Quaternion.AngleAxis(Random.Range(-accuracy, accuracy), Vector3.up) * forward;
      }

      var projectileGo = Instantiate(attack.m_attackProjectile, muzzle, Quaternion.LookRotation(forward));
      var hitData = new HitData
      {
        m_toolTier = (short)shared.m_toolTier,
        m_pushForce = shared.m_attackForce,
        m_backstabBonus = shared.m_backstabBonus,
        m_staggerMultiplier = attack.m_staggerMultiplier,
        m_dodgeable = shared.m_dodgeable,
        m_blockable = shared.m_blockable,
        m_skill = shared.m_skillType,
        m_ranged = true,
        m_hitType = HitData.HitType.Turret
      };
      hitData.m_damage.Add(shared.m_damages);
      if (shared.m_attackStatusEffect != null)
      {
        hitData.m_statusEffectHash = shared.m_attackStatusEffect.NameHash();
      }

      // No ship velocity added: shots go where the crosshair is, even while sailing.
      var projectile = projectileGo.GetComponent<IProjectile>();
      projectile?.Setup(player, forward * speed, hitNoise, hitData, null, ammo);
    }

    player.GetInventory().RemoveItem(ammo, 1);
    m_nview!.InvokeRPC(ZNetView.Everybody, nameof(RPC_CrewedBallistaFired), muzzle, shotDirection);
    return true;
  }

  private void RPC_CrewedBallistaFired(long sender, Vector3 position, Vector3 direction)
  {
    reloadEndTime = Time.time + ReloadTime;
    if (shootEffect != null)
    {
      shootEffect.Create(position, Quaternion.LookRotation(direction));
    }
  }
}
