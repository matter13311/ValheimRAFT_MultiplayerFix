using System.Collections.Generic;
using UnityEngine;
using ValheimVehicles.BepInExConfig;
using ValheimVehicles.Controllers;
using ValheimVehicles.SharedScripts;

namespace ValheimVehicles.Integrations;

/// <summary>
/// Repeater Ballista (fork): a smaller vanilla ballista that fires rapidly while Attack is held.
/// Shots are instant hit checks (raycasts), not physics projectiles: cheap even at ~6 shots/s.
///
/// The gunner's client does the raycast and applies the damage (with the gunner as attacker), then one RPC per
/// shot tells every peer to draw the tracer streak, play the shot sound and the impact effect.
/// Ammo: Repeater Bolts from the gunner's inventory, one per shot.
/// </summary>
public class CrewedRepeaterController : CrewedBallistaController
{
  // Set at registration from vanilla items (crossbow shot sound, iron bolt impact).
  public static EffectList? ShotSoundEffect;
  public static EffectList? ImpactEffect;

  // Shot sound played from this weapon's own AudioSource: the game's effect sound (ZSFX) has a per-sound
  // concurrency limit that ~6 shots/s can use up, after which the shots went silent.
  private AudioSource? shotAudio;
  private static bool shotSoundResolved;
  private static AudioClip[]? shotClips;
  private static AudioSource? shotTemplate;
  private static float shotMinPitch = 1f;
  private static float shotMaxPitch = 1f;
  private static float shotVolume = 1f;

  private static readonly int HitMask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "piece_nonsolid", "terrain", "vehicle", "character", "character_net", "character_ghost", "character_noenv", "hitbox");

  protected override string WeaponLabel => "repeater";
  protected override float ReloadTime => 1f / Mathf.Max(0.5f, CannonPrefabConfig.Repeater_ShotsPerSecond?.Value ?? 6f);
  protected override float TurnSpeed => CannonPrefabConfig.Repeater_TurnSpeed?.Value ?? 150f;
  protected override float MaxYaw => CannonPrefabConfig.CrewedBallista_MaxYaw?.Value ?? 180f;
  protected override float MaxPitchUp => CannonPrefabConfig.CrewedBallista_MaxPitchUp?.Value ?? 40f;
  protected override float MaxPitchDown => CannonPrefabConfig.CrewedBallista_MaxPitchDown?.Value ?? 30f;
  private static float Damage => CannonPrefabConfig.Repeater_Damage?.Value ?? 18f;
  private static float Range => CannonPrefabConfig.Repeater_Range?.Value ?? 150f;
  private static float Spread => CannonPrefabConfig.Repeater_SpreadDegrees?.Value ?? 1f;

  protected override void RegisterWeaponRpcs(ZNetView nv)
  {
    nv.Register<Vector3, Vector3, bool>(nameof(RPC_RepeaterShot), RPC_RepeaterShot);
  }

  /// <summary>The bolt always shows; toggling it at ~6 shots/s would flicker and spam the reload sound.</summary>
  protected override void UpdateWeaponVisuals() { }

  protected override string GetAmmoHoverText(Player? player)
  {
    var count = player != null ? CountAmmo(player) : 0;
    return $"<color=grey>Hold fire for rapid shots. Uses Repeater Bolts from your inventory ({count})</color>";
  }

  protected override string GetMountAmmoText(Player player)
  {
    return $"Ammo: {CountAmmo(player)} Repeater Bolts";
  }

  private static bool IsRepeaterBolt(ItemDrop.ItemData item)
  {
    if (item.m_dropPrefab != null && item.m_dropPrefab.name == PrefabNames.RepeaterBolt) return true;
    return item.m_shared.m_ammoType == PrefabNames.RepeaterBoltAmmoType;
  }

  private static ItemDrop.ItemData? FindRepeaterAmmo(Player player)
  {
    foreach (var item in player.GetInventory().GetAllItems())
    {
      if (IsRepeaterBolt(item)) return item;
    }
    return null;
  }

  private static int CountAmmo(Player player)
  {
    var count = 0;
    foreach (var item in player.GetInventory().GetAllItems())
    {
      if (IsRepeaterBolt(item)) count += item.m_stack;
    }
    return count;
  }

  protected override bool TryFireLocal(Player player)
  {
    var ammo = FindRepeaterAmmo(player);
    if (ammo == null)
    {
      player.Message(MessageHud.MessageType.Center, "No Repeater Bolts in your inventory");
      // Don't repeat the message every frame while Attack is held.
      reloadEndTime = Time.time + 0.5f;
      return false;
    }

    var muzzle = GetMuzzlePosition();
    // Straight at the crosshair (no drop for an instant hit), within the barrel limit.
    var direction = GetShotDirection(muzzle, 0f, 0f);
    if (Spread > 0f)
    {
      var axis = Vector3.Cross(direction, Vector3.up);
      if (axis.sqrMagnitude < 0.001f) axis = Vector3.right;
      direction = Quaternion.AngleAxis(Random.Range(-Spread, Spread), axis) * direction;
      direction = Quaternion.AngleAxis(Random.Range(-Spread, Spread), Vector3.up) * direction;
    }

    var end = muzzle + direction * Range;
    var didHit = false;
    if (TryFindHit(player, muzzle, direction, out var hit))
    {
      end = hit.point;
      didHit = true;
      ApplyHit(player, hit, direction);
    }

    player.GetInventory().RemoveItem(ammo, 1);
    m_nview!.InvokeRPC(ZNetView.Everybody, nameof(RPC_RepeaterShot), muzzle, end, didHit);
    return true;
  }

  /// <summary>Nearest hit along the shot, skipping this weapon, the gunner and the gunner's own ship.</summary>
  private bool TryFindHit(Player player, Vector3 origin, Vector3 direction, out RaycastHit result)
  {
    result = default;
    var ownVehicle = GetComponentInParent<VehiclePiecesController>();
    var ownVehicleRoot = ownVehicle != null ? ownVehicle.transform : null;
    var hits = Physics.RaycastAll(origin, direction, Range, HitMask, QueryTriggerInteraction.Ignore);
    var best = float.MaxValue;
    var found = false;
    foreach (var hit in hits)
    {
      if (hit.distance >= best) continue;
      var t = hit.collider.transform;
      if (t.IsChildOf(transform)) continue;
      if (t.IsChildOf(player.transform)) continue;
      if (ownVehicleRoot != null && t.IsChildOf(ownVehicleRoot)) continue;
      best = hit.distance;
      result = hit;
      found = true;
    }
    return found;
  }

  private static void ApplyHit(Player player, RaycastHit hit, Vector3 direction)
  {
    var hitObject = Projectile.FindHitObject(hit.collider);
    if (hitObject == null) return;
    var destructible = hitObject.GetComponent<IDestructible>();
    if (destructible == null) return;

    var hitData = new HitData
    {
      m_point = hit.point,
      m_dir = direction,
      m_hitCollider = hit.collider,
      m_pushForce = 2f,
      m_toolTier = 2,
      m_ranged = true,
      m_blockable = true,
      m_dodgeable = true,
      m_skill = Skills.SkillType.Crossbows,
      m_hitType = HitData.HitType.PlayerHit
    };
    hitData.m_damage.m_pierce = Damage;
    hitData.SetAttacker(player);
    destructible.Damage(hitData);
  }

  private void RPC_RepeaterShot(long sender, Vector3 start, Vector3 end, bool didHit)
  {
    reloadEndTime = Time.time + ReloadTime;
    var direction = end - start;
    var rotation = direction.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(direction) : Quaternion.identity;
    RepeaterTracers.Show(start, end);
    PlayShotSound(start, rotation);
    if (didHit) ImpactEffect?.Create(end, Quaternion.LookRotation(-direction.normalized));
  }

  /// <summary>Takes the clips and audio settings from the crossbow's shot sound effect (once).</summary>
  private static void ResolveShotSound()
  {
    if (shotSoundResolved) return;
    shotSoundResolved = true;
    if (ShotSoundEffect?.m_effectPrefabs == null) return;
    foreach (var effect in ShotSoundEffect.m_effectPrefabs)
    {
      if (effect == null || !effect.m_enabled || effect.m_prefab == null) continue;
      var sfx = effect.m_prefab.GetComponentInChildren<ZSFX>(true);
      if (sfx == null || sfx.m_audioClips == null || sfx.m_audioClips.Length == 0) continue;
      shotClips = sfx.m_audioClips;
      shotMinPitch = sfx.m_minPitch > 0f ? sfx.m_minPitch : 1f;
      shotMaxPitch = sfx.m_maxPitch > 0f ? sfx.m_maxPitch : shotMinPitch;
      shotVolume = sfx.m_maxVol > 0f ? (sfx.m_minVol + sfx.m_maxVol) * 0.5f : 1f;
      shotTemplate = sfx.GetComponent<AudioSource>();
      return;
    }
  }

  private void PlayShotSound(Vector3 position, Quaternion rotation)
  {
    ResolveShotSound();
    if (shotClips == null)
    {
      ShotSoundEffect?.Create(position, rotation);
      return;
    }

    if (shotAudio == null)
    {
      shotAudio = gameObject.AddComponent<AudioSource>();
      shotAudio.playOnAwake = false;
      shotAudio.loop = false;
      shotAudio.dopplerLevel = 0f;
      shotAudio.spatialBlend = 1f;
      shotAudio.rolloffMode = AudioRolloffMode.Linear;
      shotAudio.minDistance = 3f;
      shotAudio.maxDistance = 60f;
      if (shotTemplate != null)
      {
        shotAudio.outputAudioMixerGroup = shotTemplate.outputAudioMixerGroup;
        shotAudio.rolloffMode = shotTemplate.rolloffMode;
        shotAudio.minDistance = shotTemplate.minDistance;
        shotAudio.maxDistance = shotTemplate.maxDistance;
        shotAudio.spatialBlend = shotTemplate.spatialBlend;
        if (shotTemplate.rolloffMode == AudioRolloffMode.Custom)
        {
          shotAudio.SetCustomCurve(AudioSourceCurveType.CustomRolloff, shotTemplate.GetCustomCurve(AudioSourceCurveType.CustomRolloff));
        }
      }
    }

    shotAudio.pitch = Random.Range(shotMinPitch, shotMaxPitch);
    shotAudio.PlayOneShot(shotClips[Random.Range(0, shotClips.Length)], shotVolume);
  }
}

/// <summary>Pooled short-lived line streaks for repeater shots (local visuals only).</summary>
public class RepeaterTracers : MonoBehaviour
{
  private const float Lifetime = 0.08f;
  private const float Width = 0.05f;
  private static readonly Color TracerColor = new(1f, 0.85f, 0.45f, 0.9f);

  private static RepeaterTracers? _instance;
  private static Material? _material;

  private class Tracer
  {
    public LineRenderer line = null!;
    public float startTime;
    public bool active;
  }

  private readonly List<Tracer> _tracers = new();

  public static void Show(Vector3 start, Vector3 end)
  {
    if (_instance == null)
    {
      var go = new GameObject("ValheimVehicles_RepeaterTracers");
      DontDestroyOnLoad(go);
      _instance = go.AddComponent<RepeaterTracers>();
    }
    _instance.Add(start, end);
  }

  private static Material? GetMaterial()
  {
    if (_material != null) return _material;
    var shader = Shader.Find("Sprites/Default");
    if (shader == null) return null;
    _material = new Material(shader) { color = TracerColor, renderQueue = 3000 };
    return _material;
  }

  private void Add(Vector3 start, Vector3 end)
  {
    Tracer? tracer = null;
    foreach (var t in _tracers)
    {
      if (!t.active)
      {
        tracer = t;
        break;
      }
    }
    if (tracer == null)
    {
      if (_tracers.Count >= 64) return;
      var go = new GameObject("repeater_tracer");
      go.transform.SetParent(transform, false);
      var line = go.AddComponent<LineRenderer>();
      line.positionCount = 2;
      line.useWorldSpace = true;
      line.startWidth = Width;
      line.endWidth = Width * 0.5f;
      line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
      line.receiveShadows = false;
      line.material = GetMaterial();
      tracer = new Tracer { line = line };
      _tracers.Add(tracer);
    }

    tracer.line.SetPosition(0, start);
    tracer.line.SetPosition(1, end);
    tracer.line.startColor = TracerColor;
    tracer.line.endColor = TracerColor;
    tracer.line.gameObject.SetActive(true);
    tracer.startTime = Time.time;
    tracer.active = true;
  }

  private void Update()
  {
    foreach (var t in _tracers)
    {
      if (!t.active) continue;
      var age = (Time.time - t.startTime) / Lifetime;
      if (age >= 1f)
      {
        t.active = false;
        t.line.gameObject.SetActive(false);
        continue;
      }
      var color = TracerColor;
      color.a *= 1f - age;
      t.line.startColor = color;
      t.line.endColor = color;
    }
  }
}
