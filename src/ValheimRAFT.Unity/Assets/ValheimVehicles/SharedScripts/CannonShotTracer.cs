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
  /// Short-lived, faint trail of a cannonball's flight path, drawn when an auto cannon (turret) fires.
  /// Replaces the always-on targeting debug lines for normal play: you only see a line when a shot is fired,
  /// and it fades out quickly.
  /// </summary>
  public class CannonShotTracer : MonoBehaviour
  {
    public static bool IsEnabled = true;
    public static float Duration = 0.6f;
    public static Color TracerColor = new(1f, 0.85f, 0.6f, 0.35f);

    private const float StartWidth = 0.05f;
    private const float EndWidth = 0.12f;

    private static CannonShotTracer? _instance;

    private class Tracer
    {
      public LineRenderer renderer = null!;
      public Material? material;
      public float startTime;
      public bool active;
    }

    private static Material? _trailMaterial;

    /// <summary>Shared material for the cannonball trails (CannonBall.ShowTrail).</summary>
    public static Material? GetTrailMaterial()
    {
      if (_trailMaterial != null) return _trailMaterial;
      var baseMaterial = RuntimeDebugLineDrawer.DebugRayMaterial;
      if (baseMaterial == null)
      {
        var shader = Shader.Find("Sprites/Default");
        if (shader != null) baseMaterial = new Material(shader);
      }
      if (baseMaterial == null) return null;
      var tint = TracerColor;
      tint.a = 0.6f;
      _trailMaterial = new Material(baseMaterial) { color = tint, renderQueue = 3000 };
      return _trailMaterial;
    }

    private readonly List<Tracer> _tracers = new();
    private readonly List<Vector3> _points = new();
    private Material? _material;

    public static void Show(CannonController cannon, Vector3 origin, Vector3 launchVelocity)
    {
      if (!IsEnabled || cannon == null) return;
      if (_instance == null)
      {
        var go = new GameObject("ValheimVehicles_CannonShotTracer");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<CannonShotTracer>();
      }
      _instance.AddTracer(cannon, origin, launchVelocity);
    }

    private void AddTracer(CannonController cannon, Vector3 origin, Vector3 launchVelocity)
    {
      CannonAimPreview.SimulatePath(cannon, origin, launchVelocity, _points, out _);
      if (_points.Count < 2) return;

      var tracer = GetFreeTracer();
      if (tracer == null) return;

      var lr = tracer.renderer;
      lr.positionCount = _points.Count;
      for (var i = 0; i < _points.Count; i++)
      {
        lr.SetPosition(i, _points[i]);
      }
      tracer.startTime = Time.time;
      tracer.active = true;
      SetAlpha(tracer, 1f);
      lr.enabled = true;
    }

    private void Update()
    {
      var now = Time.time;
      foreach (var tracer in _tracers)
      {
        if (!tracer.active || tracer.renderer == null) continue;
        var t = (now - tracer.startTime) / Mathf.Max(0.05f, Duration);
        if (t >= 1f)
        {
          tracer.active = false;
          tracer.renderer.enabled = false;
          continue;
        }
        SetAlpha(tracer, 1f - t);
      }
    }

    private static void SetAlpha(Tracer tracer, float fade)
    {
      var c = TracerColor;
      c.a *= fade;
      // Set both: the mod's line material tints by material color, other shaders by vertex color.
      if (tracer.material != null) tracer.material.color = c;
      tracer.renderer.startColor = c;
      tracer.renderer.endColor = c;
    }

    private Tracer? GetFreeTracer()
    {
      foreach (var tracer in _tracers)
      {
        if (!tracer.active && tracer.renderer != null) return tracer;
      }

      // Cap the pool so a big volley can't create unlimited renderers.
      if (_tracers.Count >= 48) return null;

      if (_material == null)
      {
        var baseMaterial = RuntimeDebugLineDrawer.DebugRayMaterial;
        if (baseMaterial == null)
        {
          var shader = Shader.Find("Sprites/Default");
          if (shader != null) baseMaterial = new Material(shader);
        }
        if (baseMaterial != null)
        {
          _material = new Material(baseMaterial) { color = Color.white, renderQueue = 3000 };
        }
      }

      var go = new GameObject("CannonShotTracer_line");
      go.transform.SetParent(transform, false);
      var lr = go.AddComponent<LineRenderer>();
      lr.useWorldSpace = true;
      lr.startWidth = StartWidth;
      lr.endWidth = EndWidth;
      lr.numCapVertices = 2;
      lr.shadowCastingMode = ShadowCastingMode.Off;
      lr.receiveShadows = false;
      Material? material = null;
      if (_material != null)
      {
        // one instance per line so each can fade on its own.
        material = new Material(_material);
        lr.sharedMaterial = material;
      }
      lr.enabled = false;

      var newTracer = new Tracer { renderer = lr, material = material };
      _tracers.Add(newTracer);
      return newTracer;
    }

    private void OnDestroy()
    {
      if (_instance == this) _instance = null;
      if (_material != null) Destroy(_material);
      foreach (var tracer in _tracers)
      {
        if (tracer.material != null) Destroy(tracer.material);
      }
    }
  }
}
