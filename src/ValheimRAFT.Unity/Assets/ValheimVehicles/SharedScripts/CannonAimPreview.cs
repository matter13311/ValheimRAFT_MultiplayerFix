// ReSharper disable ArrangeNamespaceBody
// ReSharper disable NamespaceStyle

#region

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zolantris.Shared;

#endregion

namespace ValheimVehicles.SharedScripts
{
  /// <summary>
  /// Local-only aim preview for manually fired cannons.
  /// While the player holds Block at a steering wheel or cannon control center, this draws the predicted
  /// cannonball arc for every cannon in the selected group, plus a ring where each shot lands.
  /// The arc uses the same launch speed, gravity and drag as a fired cannonball, so it matches the real shot
  /// apart from the small random spread (under 1 m/s and 0.15 degrees).
  /// Green arc = this cannon will fire. Red arc = it will not (reloading, no powder barrel or no ammo).
  /// </summary>
  public class CannonAimPreview : MonoBehaviour
  {
    public static bool IsEnabled = true;

    /// <summary>How long the preview stays visible after Block was last held.</summary>
    public static float LingerTime = 2f;

    /// <summary>How often the arcs are recalculated, in seconds.</summary>
    public static float RecalculateInterval = 1f / 15f;

    /// <summary>Longest flight time that is simulated, in seconds.</summary>
    public static float MaxSimulationTime = 8f;

    public static Color ReadyColor = new(0.25f, 1f, 0.35f, 0.85f);
    public static Color NotReadyColor = new(1f, 0.3f, 0.2f, 0.6f);

    private const float PhysicsStep = 0.02f;
    private const int PhysicsStepsPerPoint = 2;
    private const int RingSegments = 32;
    private const float SolidRingRadius = 1.5f;

    private static CannonAimPreview? _instance;

    private TargetController? _targetController;
    private CannonDirectionGroup _group;
    private float _lastRequestTime = float.NegativeInfinity;
    private float _nextRecalculateTime;
    private bool _isShowing;

    private readonly List<LineRenderer> _arcs = new();
    private readonly List<LineRenderer> _rings = new();
    private readonly List<Vector3> _points = new();
    private static readonly RaycastHit[] _hitBuffer = new RaycastHit[16];
    private Material? _readyMaterial;
    private Material? _notReadyMaterial;

    /// <summary>
    /// Show (or keep showing) the preview for a group. Call every frame/tick while the player is aiming.
    /// </summary>
    public static void Request(TargetController targetController, CannonDirectionGroup group)
    {
      if (!IsEnabled || targetController == null) return;
      if (_instance == null)
      {
        var go = new GameObject("ValheimVehicles_CannonAimPreview");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<CannonAimPreview>();
      }

      if (_instance._targetController != targetController || _instance._group != group)
      {
        // recalculate immediately when switching groups.
        _instance._nextRecalculateTime = 0f;
      }

      _instance._targetController = targetController;
      _instance._group = group;
      _instance._lastRequestTime = Time.unscaledTime;
    }

    public static void HideNow()
    {
      if (_instance == null) return;
      _instance._lastRequestTime = float.NegativeInfinity;
      _instance.HideAll();
    }

    private void OnDestroy()
    {
      if (_instance == this) _instance = null;
      if (_readyMaterial != null) Destroy(_readyMaterial);
      if (_notReadyMaterial != null) Destroy(_notReadyMaterial);
    }

    private void Update()
    {
      if (!IsEnabled || _targetController == null || Time.unscaledTime - _lastRequestTime > LingerTime)
      {
        if (_isShowing) HideAll();
        return;
      }

      if (Time.unscaledTime < _nextRecalculateTime) return;
      _nextRecalculateTime = Time.unscaledTime + RecalculateInterval;
      Recalculate();
    }

    private void Recalculate()
    {
      var used = 0;
      var targetController = _targetController;
      if (targetController != null)
      {
        HashSet<CannonController>? cannons = null;
        try
        {
          cannons = targetController.GetCannonManualFiringGroup(_group);
        }
        catch (KeyNotFoundException)
        {
          // group was never initialized, nothing to draw.
        }

        if (cannons != null)
        {
          foreach (var cannon in cannons)
          {
            if (cannon == null || !cannon.isActiveAndEnabled || cannon.cannonShooterAimPoint == null) continue;
            DrawCannon(targetController, cannon, used);
            used++;
          }
        }
      }

      for (var i = used; i < _arcs.Count; i++)
      {
        _arcs[i].enabled = false;
        _rings[i].enabled = false;
      }

      _isShowing = used > 0;
    }

    private void DrawCannon(TargetController targetController, CannonController cannon, int index)
    {
      EnsureRenderers(index + 1);
      var arc = _arcs[index];
      var ring = _rings[index];

      var ammo = targetController.ammoController != null
        ? targetController.ammoController.GetAmmoAmountFromCannonballVariant(cannon.AmmoVariant)
        : 0;
      var isReady = cannon.CanFire(true, ammo);
      var material = isReady ? _readyMaterial : _notReadyMaterial;
      var color = isReady ? ReadyColor : NotReadyColor;

      var aimPoint = cannon.cannonShooterAimPoint;
      // average of the random 0..1 m/s speed bonus that each shot gets.
      var launchVelocity = aimPoint.forward.normalized * (CannonController.cannonballSpeed + 0.5f);
      var hasImpact = SimulatePath(cannon, aimPoint.position, launchVelocity, _points, out var impactPoint);

      arc.sharedMaterial = material;
      arc.startColor = color;
      arc.endColor = color;
      arc.positionCount = _points.Count;
      for (var i = 0; i < _points.Count; i++)
      {
        arc.SetPosition(i, _points[i]);
      }
      arc.enabled = _points.Count > 1;

      if (!hasImpact)
      {
        ring.enabled = false;
        return;
      }

      var radius = cannon.AmmoVariant == CannonballVariant.Explosive
        ? Mathf.Max(SolidRingRadius, Cannonball.ExplosionShellRadius)
        : SolidRingRadius;

      ring.sharedMaterial = material;
      ring.startColor = color;
      ring.endColor = color;
      ring.positionCount = RingSegments;
      for (var i = 0; i < RingSegments; i++)
      {
        var angle = i * Mathf.PI * 2f / RingSegments;
        ring.SetPosition(i, impactPoint + new Vector3(Mathf.Cos(angle) * radius, 0.15f, Mathf.Sin(angle) * radius));
      }
      ring.enabled = true;
    }

    /// <summary>
    /// Steps the same motion a fired cannonball has: the launch velocity, then gravity and Rigidbody linear
    /// damping each physics step. Stops at the first solid hit or the water surface.
    /// The cannon's own vehicle is ignored, like the real cannonball ignores it.
    /// </summary>
    public static bool SimulatePath(CannonController cannon, Vector3 origin, Vector3 launchVelocity, List<Vector3> points, out Vector3 impactPoint)
    {
      points.Clear();
      impactPoint = Vector3.zero;

      var position = origin;
      var velocity = launchVelocity;
      var gravity = Physics.gravity;
      var dampingFactor = Mathf.Clamp01(1f - Cannonball.CannonBallDrag * PhysicsStep);
      var waterLevel = GetWaterLevel();
      var mask = LayerHelpers.CannonHitLayers;

      points.Add(position);

      var maxSteps = Mathf.CeilToInt(MaxSimulationTime / PhysicsStep);
      for (var step = 0; step < maxSteps; step += PhysicsStepsPerPoint)
      {
        var segmentStart = position;
        for (var sub = 0; sub < PhysicsStepsPerPoint; sub++)
        {
          velocity += gravity * PhysicsStep;
          velocity *= dampingFactor;
          position += velocity * PhysicsStep;
        }

        var segment = position - segmentStart;
        var segmentLength = segment.magnitude;
        if (segmentLength < 0.0001f) break;

        // Solid hit (terrain, rocks, pieces, creatures). The cannon's own vehicle is ignored like the real cannonball.
        var hasSolidHit = TryGetFirstHit(cannon, segmentStart, segment / segmentLength, segmentLength, mask, out var solidHit);

        // Water surface crossing.
        var hasWaterHit = false;
        var waterHitPoint = Vector3.zero;
        if (segmentStart.y >= waterLevel && position.y < waterLevel)
        {
          var t = (segmentStart.y - waterLevel) / (segmentStart.y - position.y);
          waterHitPoint = Vector3.Lerp(segmentStart, position, t);
          hasWaterHit = true;
        }

        if (hasSolidHit && (!hasWaterHit || solidHit.distance <= Vector3.Distance(segmentStart, waterHitPoint)))
        {
          impactPoint = solidHit.point;
          points.Add(impactPoint);
          return true;
        }

        if (hasWaterHit)
        {
          impactPoint = waterHitPoint;
          points.Add(impactPoint);
          return true;
        }

        points.Add(position);
      }

      return false;
    }

    private static bool TryGetFirstHit(CannonController cannon, Vector3 origin, Vector3 direction, float distance, LayerMask mask, out RaycastHit bestHit)
    {
      bestHit = default;
      var count = Physics.RaycastNonAlloc(origin, direction, _hitBuffer, distance, mask, QueryTriggerInteraction.Ignore);
      var found = false;
      for (var i = 0; i < count; i++)
      {
        var hit = _hitBuffer[i];
        if (hit.collider == null) continue;
        if (found && hit.distance >= bestHit.distance) continue;
        if (IsIgnoredCollider(cannon, hit.collider)) continue;
        bestHit = hit;
        found = true;
      }
      return found;
    }

    private static bool IsIgnoredCollider(CannonController cannon, Collider col)
    {
      var t = col.transform;
      if (t.IsChildOf(cannon.transform)) return true;
      foreach (var root in cannon.IgnoredTransformRoots)
      {
        if (root != null && t.IsChildOf(root)) return true;
      }
#if VALHEIM
      // the player aiming stands on the ship and would otherwise block arcs that pass near them.
      if (Player.m_localPlayer != null && t.IsChildOf(Player.m_localPlayer.transform)) return true;
#endif
      return false;
    }

    private static float GetWaterLevel()
    {
#if VALHEIM
      if (ZoneSystem.instance != null) return ZoneSystem.instance.m_waterLevel;
#endif
      return 30f;
    }

    private void EnsureMaterials()
    {
      if (_readyMaterial != null && _notReadyMaterial != null) return;
      var baseMaterial = RuntimeDebugLineDrawer.DebugRayMaterial;
      if (baseMaterial == null)
      {
        var shader = Shader.Find("Sprites/Default");
        baseMaterial = shader != null ? new Material(shader) : null;
      }
      if (baseMaterial == null) return;

      _readyMaterial = new Material(baseMaterial) { color = ReadyColor, renderQueue = 3000 };
      _notReadyMaterial = new Material(baseMaterial) { color = NotReadyColor, renderQueue = 3000 };
    }

    private void EnsureRenderers(int count)
    {
      EnsureMaterials();
      while (_arcs.Count < count)
      {
        _arcs.Add(CreateLineRenderer("arc", false, 0.12f, 0.35f));
        _rings.Add(CreateLineRenderer("ring", true, 0.2f, 0.2f));
      }
    }

    private LineRenderer CreateLineRenderer(string lineName, bool loop, float startWidth, float endWidth)
    {
      var go = new GameObject($"CannonAimPreview_{lineName}");
      go.transform.SetParent(transform, false);
      var lr = go.AddComponent<LineRenderer>();
      lr.useWorldSpace = true;
      lr.loop = loop;
      lr.startWidth = startWidth;
      lr.endWidth = endWidth;
      lr.numCapVertices = 2;
      lr.shadowCastingMode = ShadowCastingMode.Off;
      lr.receiveShadows = false;
      lr.enabled = false;
      return lr;
    }

    private void HideAll()
    {
      foreach (var arc in _arcs)
      {
        if (arc != null) arc.enabled = false;
      }
      foreach (var ring in _rings)
      {
        if (ring != null) ring.enabled = false;
      }
      _isShowing = false;
    }
  }
}
