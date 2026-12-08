using System.Collections.Generic;
using UnityEngine;
using ValheimVehicles.SharedScripts;
using Zolantris.Shared;

namespace ValheimVehicles.UI;

/// <summary>
/// Fork: in-world guide lines for swivels, only drawn while a panel asks for them (swivel panel open, lever
/// panel open). Pooled LineRenderers, redrawn every frame so they follow a moving ship.
/// - Axis arrows at the swivel pivot: X red, Y green, Z blue (the same colors as the panel labels).
/// - Move: the X/Y/Z legs of the offset in their axis colors, a yellow arrow from start to end, and a box where
///   the attached pieces stop.
/// - Rotate: one arc per enabled hinge axis (axis color), the path of the attached pieces' center (yellow) and a
///   box showing their end pose.
/// - Wind tracking: the yaw range (+/- max Y) as a grey arc.
/// - Highlight: a cyan box around a swivel and its pieces, and an optional line to it (lever panel).
/// </summary>
public class SwivelGuideLines : MonoBehaviour
{
  public static readonly Color AxisXColor = new(1f, 0.3f, 0.3f);
  public static readonly Color AxisYColor = new(0.35f, 1f, 0.35f);
  public static readonly Color AxisZColor = new(0.35f, 0.6f, 1f);
  public static readonly Color PathColor = new(1f, 0.85f, 0.2f);
  public static readonly Color GhostColor = new(1f, 0.85f, 0.2f, 0.8f);
  public static readonly Color RangeColor = new(0.8f, 0.8f, 0.8f, 0.8f);
  public static readonly Color HighlightColor = new(0.2f, 1f, 1f);

  public const string AxisXHex = "#FF4D4D";
  public const string AxisYHex = "#59FF59";
  public const string AxisZHex = "#5999FF";

  private static SwivelGuideLines? _instance;
  private readonly List<LineRenderer> _lines = new();
  private readonly Dictionary<Color, Material> _materials = new();
  private int _usedThisFrame;
  private Material? _baseMaterial;

  // Cached local bounds of each swivel's pieces (in the animated transform's space), refreshed twice a second.
  private readonly Dictionary<SwivelComponent, (Bounds bounds, float time)> _boundsCache = new();

  private static SwivelGuideLines Instance
  {
    get
    {
      if (_instance == null)
      {
        _instance = new GameObject("ValheimVehicles_SwivelGuideLines").AddComponent<SwivelGuideLines>();
      }
      return _instance;
    }
  }

  // Requests are collected during Update and drawn in LateUpdate (after the swivel moved this frame).
  private readonly List<(SwivelComponent swivel, SwivelCustomConfig config)> _guideRequests = new();
  private readonly List<(SwivelComponent swivel, Transform? from)> _highlightRequests = new();

  /// <summary>Call every frame while the guides of this swivel should be visible.</summary>
  public static void RequestGuides(SwivelComponent swivel, SwivelCustomConfig config)
  {
    if (!swivel) return;
    Instance._guideRequests.Add((swivel, config));
  }

  /// <summary>Call every frame while this swivel should be highlighted.</summary>
  public static void RequestHighlight(SwivelComponent swivel, Transform? lineFrom = null)
  {
    if (!swivel) return;
    Instance._highlightRequests.Add((swivel, lineFrom));
  }

  private void LateUpdate()
  {
    _usedThisFrame = 0;

    foreach (var (swivel, config) in _guideRequests)
    {
      if (swivel) DrawGuides(swivel, config);
    }
    foreach (var (swivel, from) in _highlightRequests)
    {
      if (swivel) DrawHighlight(swivel, from);
    }
    _guideRequests.Clear();
    _highlightRequests.Clear();

    for (var i = _usedThisFrame; i < _lines.Count; i++)
    {
      if (_lines[i] && _lines[i].enabled) _lines[i].enabled = false;
    }
  }

  private void OnDestroy()
  {
    foreach (var material in _materials.Values)
    {
      if (material) Destroy(material);
    }
    _materials.Clear();
    if (_instance == this) _instance = null;
  }

  // --- drawing ---

  private void DrawGuides(SwivelComponent swivel, SwivelCustomConfig config)
  {
    var t = swivel.transform;
    var pivot = t.TransformPoint(swivel.startLocalPosition);
    var localBounds = GetPiecesLocalBounds(swivel);
    var size = Mathf.Clamp(localBounds.extents.magnitude, 1f, 4f);

    // Axis arrows (swivel space: X = right, Y = up, Z = forward).
    var axisLength = size * 0.9f;
    DrawArrow(pivot, pivot + t.right * axisLength, AxisXColor, 0.05f);
    DrawArrow(pivot, pivot + t.up * axisLength, AxisYColor, 0.05f);
    DrawArrow(pivot, pivot + t.forward * axisLength, AxisZColor, 0.05f);

    switch (config.Mode)
    {
      case SwivelMode.Move:
        DrawMoveGuides(swivel, config, localBounds);
        break;
      case SwivelMode.Rotate:
        DrawRotateGuides(swivel, config, localBounds, size);
        break;
      case SwivelMode.TargetWind:
        DrawYawRange(swivel, config, size);
        break;
    }
  }

  private void DrawMoveGuides(SwivelComponent swivel, SwivelCustomConfig config, Bounds localBounds)
  {
    var t = swivel.transform;
    var start = swivel.startLocalPosition;
    var offset = config.MovementOffset;
    if (offset.sqrMagnitude < 0.0001f) return;

    // Offset legs in their axis colors: start -> +X -> +Y -> +Z.
    var a = start;
    var b = a + new Vector3(offset.x, 0f, 0f);
    var c = b + new Vector3(0f, offset.y, 0f);
    var d = c + new Vector3(0f, 0f, offset.z);
    if (Mathf.Abs(offset.x) > 0.01f) DrawLine(t.TransformPoint(a), t.TransformPoint(b), AxisXColor, 0.035f);
    if (Mathf.Abs(offset.y) > 0.01f) DrawLine(t.TransformPoint(b), t.TransformPoint(c), AxisYColor, 0.035f);
    if (Mathf.Abs(offset.z) > 0.01f) DrawLine(t.TransformPoint(c), t.TransformPoint(d), AxisZColor, 0.035f);

    // Straight path and the end pose of the pieces.
    DrawArrow(t.TransformPoint(start), t.TransformPoint(start + offset), PathColor, 0.08f);
    DrawLocalBox(t, start + offset, swivel.startRotation, localBounds, GhostColor, 0.04f);
  }

  private void DrawRotateGuides(SwivelComponent swivel, SwivelCustomConfig config, Bounds localBounds, float size)
  {
    var t = swivel.transform;
    var start = swivel.startLocalPosition;
    var endEuler = GetEndEuler(swivel, config);
    if (endEuler.sqrMagnitude < 0.0001f) return;

    var pivot = t.TransformPoint(start);
    var radius = size * 0.75f;

    // One arc per enabled axis, in the plane that axis turns.
    if (Mathf.Abs(endEuler.x) > 0.01f) DrawAxisArc(t, pivot, Vector3.right, Vector3.forward, endEuler.x, radius, AxisXColor);
    if (Mathf.Abs(endEuler.y) > 0.01f) DrawAxisArc(t, pivot, Vector3.up, Vector3.forward, endEuler.y, radius, AxisYColor);
    if (Mathf.Abs(endEuler.z) > 0.01f) DrawAxisArc(t, pivot, Vector3.forward, Vector3.up, endEuler.z, radius, AxisZColor);

    // Path of the pieces' center from start to end, then the end pose.
    var center = localBounds.center;
    if (center.sqrMagnitude < 0.25f) center = Vector3.forward * radius;
    const int segments = 24;
    var points = new Vector3[segments + 1];
    for (var i = 0; i <= segments; i++)
    {
      var rotation = Quaternion.Euler(Vector3.Lerp(Vector3.zero, endEuler, i / (float)segments));
      points[i] = t.TransformPoint(start + rotation * center);
    }
    DrawPolyline(points, PathColor, 0.08f);
    DrawArrowHead(points[segments - 1], points[segments], PathColor, 0.08f);
    DrawLocalBox(t, start, Quaternion.Euler(endEuler), localBounds, GhostColor, 0.04f);
  }

  private void DrawYawRange(SwivelComponent swivel, SwivelCustomConfig config, float size)
  {
    var t = swivel.transform;
    var pivot = t.TransformPoint(swivel.startLocalPosition);
    var maxYaw = Mathf.Abs(config.MaxEuler.y);
    if (maxYaw < 0.5f) return;
    var radius = size * 0.75f;
    const int segments = 32;
    var points = new Vector3[segments + 1];
    for (var i = 0; i <= segments; i++)
    {
      var angle = Mathf.Lerp(-maxYaw, maxYaw, i / (float)segments);
      points[i] = pivot + t.rotation * (Quaternion.AngleAxis(angle, Vector3.up) * Vector3.forward) * radius;
    }
    DrawPolyline(points, RangeColor, 0.04f);
    DrawLine(pivot, points[0], RangeColor, 0.03f);
    DrawLine(pivot, points[segments], RangeColor, 0.03f);
  }

  private void DrawHighlight(SwivelComponent swivel, Transform? from)
  {
    var bounds = GetWorldBounds(swivel.transform);
    DrawWorldBox(bounds, HighlightColor, 0.06f);
    var top = bounds.center + Vector3.up * (bounds.extents.y + 0.2f);
    DrawArrow(top + Vector3.up * 1.5f, top, HighlightColor, 0.08f);
    if (from)
    {
      DrawLine(from!.position, bounds.center, HighlightColor, 0.025f);
    }
  }

  private void DrawAxisArc(Transform t, Vector3 pivot, Vector3 localAxis, Vector3 localStartDir, float angle, float radius, Color color)
  {
    const int segments = 20;
    var points = new Vector3[segments + 1];
    for (var i = 0; i <= segments; i++)
    {
      var rotation = Quaternion.AngleAxis(angle * i / segments, localAxis);
      points[i] = pivot + t.rotation * (rotation * localStartDir) * radius;
    }
    DrawLine(pivot, points[0], color, 0.02f);
    DrawPolyline(points, color, 0.045f);
    DrawArrowHead(points[segments - 1], points[segments], color, 0.045f);
  }

  /// <summary>Same as SwivelComponent.CalculateRotationTarget(1), but from the (possibly unsaved) panel values.</summary>
  private static Vector3 GetEndEuler(SwivelComponent swivel, SwivelCustomConfig config)
  {
    var end = Vector3.zero;
    var max = config.MaxEuler;
    if ((config.HingeAxes & HingeAxis.X) != 0)
      end.x = (swivel.xHingeDirection == SwivelComponent.HingeDirection.Forward ? 1f : -1f) * max.x;
    if ((config.HingeAxes & HingeAxis.Y) != 0)
      end.y = (swivel.yHingeDirection == SwivelComponent.HingeDirection.Forward ? 1f : -1f) * max.y;
    if ((config.HingeAxes & HingeAxis.Z) != 0)
      end.z = (swivel.zHingeDirection == SwivelComponent.HingeDirection.Forward ? 1f : -1f) * max.z;
    return end;
  }

  // --- bounds ---

  private Bounds GetPiecesLocalBounds(SwivelComponent swivel)
  {
    if (_boundsCache.TryGetValue(swivel, out var cached) && Time.time - cached.time < 0.5f)
    {
      return cached.bounds;
    }

    var bounds = new Bounds(Vector3.zero, Vector3.one);
    var space = swivel.animatedTransform ? swivel.animatedTransform : swivel.transform;
    var root = swivel.piecesContainer ? swivel.piecesContainer : space;
    var hasAny = false;
    foreach (var renderer in root.GetComponentsInChildren<Renderer>())
    {
      if (!renderer.enabled || renderer is ParticleSystemRenderer || renderer is LineRenderer) continue;
      var worldBounds = renderer.bounds;
      var min = worldBounds.min;
      var max = worldBounds.max;
      for (var i = 0; i < 8; i++)
      {
        var corner = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
        var local = space.InverseTransformPoint(corner);
        if (!hasAny)
        {
          bounds = new Bounds(local, Vector3.zero);
          hasAny = true;
        }
        else
        {
          bounds.Encapsulate(local);
        }
      }
    }

    // Prune destroyed swivels now and then.
    if (_boundsCache.Count > 32)
    {
      var stale = new List<SwivelComponent>();
      foreach (var key in _boundsCache.Keys)
        if (!key) stale.Add(key);
      foreach (var key in stale) _boundsCache.Remove(key);
    }

    _boundsCache[swivel] = (bounds, Time.time);
    return bounds;
  }

  private static Bounds GetWorldBounds(Transform root)
  {
    var bounds = new Bounds(root.position, Vector3.one * 0.5f);
    var hasAny = false;
    foreach (var renderer in root.GetComponentsInChildren<Renderer>())
    {
      if (!renderer.enabled || renderer is ParticleSystemRenderer || renderer is LineRenderer) continue;
      if (!hasAny)
      {
        bounds = renderer.bounds;
        hasAny = true;
      }
      else
      {
        bounds.Encapsulate(renderer.bounds);
      }
    }
    bounds.Expand(0.1f);
    return bounds;
  }

  // --- primitives ---

  private static readonly int[,] BoxEdges =
  {
    { 0, 1 }, { 2, 3 }, { 4, 5 }, { 6, 7 },
    { 0, 2 }, { 1, 3 }, { 4, 6 }, { 5, 7 },
    { 0, 4 }, { 1, 5 }, { 2, 6 }, { 3, 7 }
  };

  /// <summary>Box from bounds in the animated space, placed at a local position/rotation relative to t.</summary>
  private void DrawLocalBox(Transform t, Vector3 localPosition, Quaternion localRotation, Bounds bounds, Color color, float width)
  {
    var corners = new Vector3[8];
    var min = bounds.min;
    var max = bounds.max;
    for (var i = 0; i < 8; i++)
    {
      var corner = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
      corners[i] = t.TransformPoint(localPosition + localRotation * corner);
    }
    DrawBoxEdges(corners, color, width);
  }

  private void DrawWorldBox(Bounds bounds, Color color, float width)
  {
    var corners = new Vector3[8];
    var min = bounds.min;
    var max = bounds.max;
    for (var i = 0; i < 8; i++)
    {
      corners[i] = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
    }
    DrawBoxEdges(corners, color, width);
  }

  private void DrawBoxEdges(Vector3[] corners, Color color, float width)
  {
    for (var i = 0; i < 12; i++)
    {
      DrawLine(corners[BoxEdges[i, 0]], corners[BoxEdges[i, 1]], color, width);
    }
  }

  private void DrawArrow(Vector3 from, Vector3 to, Color color, float width)
  {
    DrawLine(from, to, color, width);
    DrawArrowHead(from, to, color, width);
  }

  private void DrawArrowHead(Vector3 from, Vector3 to, Color color, float width)
  {
    var direction = to - from;
    if (direction.sqrMagnitude < 0.000001f) return;
    direction.Normalize();
    var camera = Camera.main;
    var view = camera ? (to - camera.transform.position).normalized : Vector3.up;
    var side = Vector3.Cross(direction, view);
    if (side.sqrMagnitude < 0.0001f) side = Vector3.Cross(direction, Vector3.up);
    if (side.sqrMagnitude < 0.0001f) side = Vector3.Cross(direction, Vector3.right);
    side.Normalize();
    var headLength = Mathf.Clamp(width * 6f, 0.2f, 0.5f);
    var back = to - direction * headLength;
    DrawLine(to, back + side * headLength * 0.5f, color, width);
    DrawLine(to, back - side * headLength * 0.5f, color, width);
  }

  private void DrawLine(Vector3 from, Vector3 to, Color color, float width)
  {
    var line = NextLine(color, width);
    if (!line) return;
    line.positionCount = 2;
    line.SetPosition(0, from);
    line.SetPosition(1, to);
  }

  private void DrawPolyline(Vector3[] points, Color color, float width)
  {
    var line = NextLine(color, width);
    if (!line) return;
    line.positionCount = points.Length;
    line.SetPositions(points);
  }

  private LineRenderer? NextLine(Color color, float width)
  {
    var material = GetMaterial(color);
    if (!material) return null;
    if (_usedThisFrame >= _lines.Count)
    {
      var go = new GameObject("SwivelGuideLine");
      go.transform.SetParent(transform, false);
      var newLine = go.AddComponent<LineRenderer>();
      newLine.useWorldSpace = true;
      newLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
      newLine.receiveShadows = false;
      newLine.numCapVertices = 2;
      newLine.textureMode = LineTextureMode.Stretch;
      _lines.Add(newLine);
    }

    var line = _lines[_usedThisFrame++];
    line.sharedMaterial = material;
    // The color is in the material; vertex colors stay white so the two don't multiply.
    line.startColor = Color.white;
    line.endColor = Color.white;
    line.startWidth = width;
    line.endWidth = width;
    if (!line.enabled) line.enabled = true;
    return line;
  }

  private Material? GetMaterial(Color color)
  {
    if (_materials.TryGetValue(color, out var material) && material) return material;
    if (_baseMaterial == null)
    {
      var shader = Shader.Find("Sprites/Default");
      _baseMaterial = shader != null ? new Material(shader) : RuntimeDebugLineDrawer.DebugRayMaterial;
    }
    if (_baseMaterial == null) return null;
    material = new Material(_baseMaterial) { color = color, renderQueue = 3100 };
    _materials[color] = material;
    return material;
  }
}
