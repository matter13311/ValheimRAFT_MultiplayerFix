// ReSharper disable ArrangeNamespaceBody
// ReSharper disable NamespaceStyle

#region

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using JetBrains.Annotations;
using UnityEngine;
using Zolantris.Shared;

#endregion

namespace ValheimVehicles.SharedScripts
{
  public class PowderBarrel : MonoBehaviour
  {

    public const string BarrelExplosionColliderName = "barrel_explosion_collider";
    [SerializeField] private float destroyDeactivationDelayTimeInMs = 0.25f;
    [Tooltip("Hides the barrel mesh when the explosion hits the destroy deactivation timer.")]
    [SerializeField] public bool shouldHideBarrelMeshImmediatelyOnExplode = false;
    [SerializeField] public bool CanDestroyOnExplode = true;
    [SerializeField] public bool CanExplodeMultipleTimes = false;
    private readonly Collider[] allocatedColliders = new Collider[100];
    public static float BarrelExplosionChainDelay = 0.25f;
    // Nerfed defaults (config overrides these). Old values: 5 m radius, ~75 damage of each type per collider, explode at 75% health.
    public static float ExplosionRadius = 3.5f;
    public static float ExplosionDamage = 35f;
    public static float ExplodeAtHealthPercent = 0.2f;
    public static bool ExplosionsBlockedByWalls = true;
    private static readonly RaycastHit[] s_blockHits = new RaycastHit[32];
    private static LayerMask s_blockMask = 0;
    private CoroutineHandle _aoeRoutine;

    private CoroutineHandle _explosionRoutine;
    private AudioSource explosionAudio;
    private BoxCollider explosionCollider;
    private ParticleSystem explosionFx;
    private Transform explosionFxTransform;
    private Transform explosionTransform;
    private Transform meshesTransform;

    public static HashSet<PowderBarrel> ExplodingBarrels = new();

    public static float LastBarrelPlaceTime;
#if VALHEIM
    public WearNTear wearNTear;
#endif

    public Action<Collider> OnHitCollider = c =>
    {
      LoggerProvider.LogDev($"Hit collider {c.name}");
    };

    private void Awake()
    {
      _explosionRoutine = new CoroutineHandle(this);
      _aoeRoutine = new CoroutineHandle(this);
      explosionTransform = transform.Find("explosion");
      meshesTransform = transform.Find("meshes");
      explosionFxTransform = explosionTransform.Find("explosion_effect");
      explosionCollider = transform.Find(BarrelExplosionColliderName).GetComponent<BoxCollider>();

      explosionAudio = explosionTransform.GetComponent<AudioSource>();
      explosionFx = explosionFxTransform.GetComponent<ParticleSystem>();
#if VALHEIM
      wearNTear = GetComponent<WearNTear>();
#endif
    }

    private void Start()
    {
      LastBarrelPlaceTime = Time.fixedTime;
    }

    public void OnEnable()
    {
#if VALHEIM
      wearNTear = GetComponent<WearNTear>();
      if (wearNTear != null)
      {
        wearNTear.m_onDamaged += OnWearNTearDamage;
      }
#endif
    }

    public void OnDisable()
    {
#if VALHEIM
      wearNTear = GetComponent<WearNTear>();
      if (wearNTear != null)
      {
        wearNTear.m_onDamaged -= OnWearNTearDamage;
      }
#endif
    }

    public void OnExplodeDestroy()
    {
#if VALHEIM
      if (wearNTear == null) return;
      wearNTear.Destroy(null, true);
#else
          Destroy(gameObject);
#endif
    }

    /// <summary>
    /// Destroys the prefab on wearntear damage.
    /// </summary>
    public void OnWearNTearDamage()
    {
#if VALHEIM
      if (wearNTear == null) return;
      if (_explosionRoutine.IsRunning) return;
      if (wearNTear.m_healthPercentage <= ExplodeAtHealthPercent)
      {
        StartExplosion();
      }
#endif
    }

    /// <summary>
    /// update cannons nearby with slight delay.
    /// </summary>
    public void StartUpdateNearbyCannonsOnPlace()
    {
      Invoke(nameof(UpdateNearbyCannonsOnPlace), 0.5f);
    }

    [CanBeNull]
    public static List<PowderBarrel> UpdateNearbyCannonsOnPlace(Vector3 position, float radius)
    {
      // ReSharper disable once Unity.PreferNonAllocApi
      var colliders = Physics.OverlapSphere(position, CannonController.BarrelSupplyDistance, LayerHelpers.PieceLayerMask);
      var barrels = new List<PowderBarrel>();

      for (var i = 0; i < colliders.Length; i++)
      {
        var col = colliders[i];
        if (col.name != BarrelExplosionColliderName) continue;
        var controller = col.GetComponentInParent<CannonController>();
        if (controller != null)
        {
          controller.hasNearbyPowderBarrel = true;
        }
      }

      return barrels;
    }

    [CanBeNull]
    public static List<PowderBarrel> FindNearbyBarrels(Vector3 position, float radius)
    {
      // ReSharper disable once Unity.PreferNonAllocApi
      var colliders = Physics.OverlapSphere(position, radius, LayerHelpers.PieceLayerMask);
      var barrels = new List<PowderBarrel>();
      for (var i = 0; i < colliders.Length; i++)
      {
        var col = colliders[i];
        if (col.name != BarrelExplosionColliderName) continue;
        var powderBarrel = col.GetComponentInParent<PowderBarrel>();
        if (powderBarrel != null)
        {
          barrels.Add(powderBarrel);
        }
      }

      return barrels;
    }

    /// <summary>
    /// True when a solid piece (wall, floor, hull) other than the target and the source sits on the
    /// straight line between an explosion and the point it would hit. Used for barrel blasts and for
    /// vanilla area attacks (Aoe) so walls actually protect what is behind them.
    /// </summary>
    public static bool IsExplosionBlocked(Vector3 origin, Collider target, Vector3 targetPoint, Transform? ignoreRoot = null)
    {
      if (!ExplosionsBlockedByWalls || target == null) return false;
      var delta = targetPoint - origin;
      var distance = delta.magnitude;
      if (distance < 0.1f) return false;
      if (s_blockMask == 0)
      {
        s_blockMask = LayerMask.GetMask("Default", "Default_small", "piece", "static_solid", "vehicle") | LayerHelpers.CustomRaftLayerMask;
      }

      var count = Physics.RaycastNonAlloc(origin, delta / distance, s_blockHits, distance - 0.05f, s_blockMask, QueryTriggerInteraction.Ignore);
      var targetRoot = GetBlockingRoot(target);
      for (var i = 0; i < count; i++)
      {
        var col = s_blockHits[i].collider;
        if (col == null || col == target) continue;
        var root = GetBlockingRoot(col);
        if (root == null || root == targetRoot) continue;
        if (ignoreRoot != null && (root == ignoreRoot || root.IsChildOf(ignoreRoot))) continue;
        return true;
      }
      return false;
    }

    private static Transform? GetBlockingRoot(Collider col)
    {
#if VALHEIM
      var wnt = col.GetComponentInParent<WearNTear>();
      return wnt != null ? wnt.transform : null;
#else
      return col.transform.root;
#endif
    }

    private IEnumerator FindNearbyBarrelsToExplode()
    {
      if (!isActiveAndEnabled) yield break;
      yield return new WaitForFixedUpdate();

      var explosionOrigin = explosionCollider.bounds.center;
      var radius = Mathf.Max(0.5f, ExplosionRadius);
      var count = Physics.OverlapSphereNonAlloc(explosionOrigin, radius, allocatedColliders, LayerHelpers.CannonHitLayers);

      // Gather all barrels and distances.
      var barrels = new List<(PowderBarrel barrel, float distance)>(count);
      // one hit per object, not one per collider (a piece with 4 colliders used to take 4 hits).
      var damaged = new HashSet<Transform>();
      for (var i = 0; i < count; i++)
      {
        var col = allocatedColliders[i];
        if (col == null) continue;
        if (col.transform.IsChildOf(transform)) continue;
        var hitPoint = col.ClosestPointOnBounds(explosionOrigin);
        var dir = (hitPoint - explosionOrigin).normalized;
        var dist = Vector3.Distance(explosionOrigin, hitPoint);

        if (IsExplosionBlocked(explosionOrigin, col, hitPoint, transform)) continue;

        if (col.name == BarrelExplosionColliderName)
        {
          var powderBarrel = col.GetComponentInParent<PowderBarrel>();
          if (powderBarrel != null)
          {
            if (ExplodingBarrels.Add(powderBarrel))
            {
              barrels.Add((powderBarrel, dist));
            }
          }
          continue;
        }

#if VALHEIM
        var damageRoot = col.GetComponentInParent<IDestructible>() is Component destructibleComponent ? destructibleComponent.transform : col.transform;
#else
        var damageRoot = col.transform;
#endif
        if (!damaged.Add(damageRoot)) continue;

        var damageInfo = CannonballHitScheduler.GetDamageInfoForHit(col, hitPoint, dir, Vector3.zero, 90f, true);
        // falls off to 40% at the edge of the blast.
        damageInfo.damage = ExplosionDamage * Mathf.Lerp(1f, 0.4f, dist / radius);
        CannonballHitScheduler.AddDamageToQueue(damageInfo);

        // Not a barrel, invoke fallback
        OnHitCollider?.Invoke(col);
      }

      // Sort by distance (ascending: nearest first)
      barrels.Sort((a, b) => a.distance.CompareTo(b.distance));

      // Fire explosions in order
      foreach (var (barrel, _) in barrels)
      {
        barrel.StartExplosion();
#if DEBUG
        LoggerProvider.LogDev($"Triggered powder barrel explosion at {barrel.transform.position}");
#endif
        yield return new WaitForSeconds(BarrelExplosionChainDelay); // Adjust as needed
      }

      foreach (var (barrel, _) in barrels)
      {
        ExplodingBarrels.Remove(barrel);
      }
    }

    private IEnumerator Explode()
    {
      explosionFx.Play();
      explosionAudio.Play();

      var timer = Stopwatch.StartNew();

      if (destroyDeactivationDelayTimeInMs > 0)
      {
        yield return new WaitUntil(() => timer.ElapsedMilliseconds > destroyDeactivationDelayTimeInMs);
      }
      if (shouldHideBarrelMeshImmediatelyOnExplode && !CanExplodeMultipleTimes)
      {
        meshesTransform.gameObject.SetActive(false);
      }
      else
      {
        meshesTransform.localScale = new Vector3(1f, 0.1f, 1f);
      }

      var maxEffectsTimeInMs = Mathf.Max(explosionFx.totalTime, explosionAudio.clip.length) * 1000;

      // hide mesh transform (halfway through explosion.
      if (!shouldHideBarrelMeshImmediatelyOnExplode && !CanExplodeMultipleTimes)
      {
        yield return new WaitUntil(() => timer.ElapsedMilliseconds > maxEffectsTimeInMs / 2f);
        meshesTransform.gameObject.SetActive(false);
      }

      yield return new WaitUntil(() => timer.ElapsedMilliseconds > maxEffectsTimeInMs || !explosionFx.isPlaying && !explosionAudio.isPlaying);
      timer.Reset();
      OnExplodeDestroy();
      yield return null;
    }

    public void StartExplosion()
    {
      if (_explosionRoutine.IsRunning) return;
      _explosionRoutine.Start(Explode());
      _aoeRoutine.Start(FindNearbyBarrelsToExplode());
    }
  }
}