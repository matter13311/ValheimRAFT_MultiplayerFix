using UnityEngine;
using ValheimVehicles.BepInExConfig;
using ValheimVehicles.Helpers;
using Zolantris.Shared;

namespace ValheimVehicles.Integrations;

/// <summary>
/// Shared gunner seat for player-aimed weapons (fork): Crewed Ballista and Crewed Cannon.
/// A player mans it (E), aims with the mouse and fires with Attack; Block zooms; E again turns the weapon back to
/// its placed facing and then puts the gunner down behind it.
///
/// The weapon has a part that only turns (YawPart, the gunner stands on it) and a part that turns and tilts
/// (PitchPart). Both get absolute rotations every frame, so it doesn't matter how the model nests them.
///
/// Multiplayer:
/// - Aim is broadcast with an RPC (~10/s, plus a heartbeat) and every peer turns the model toward it.
///   No ZDO writes, so the gunner doesn't need to own the piece (the ship owner usually does).
/// - "Manned" is known from those aim RPCs: another player can't man it while the heartbeat is fresh.
/// - Firing is up to the subclass (TryFireLocal), run on the gunner's client.
/// </summary>
public abstract class CrewedWeaponController : MonoBehaviour, Hoverable, Interactable
{
  /// <summary>The weapon the local player is manning, if any.</summary>
  public static CrewedWeaponController? LocalGunner;

  private const float AimSendInterval = 0.1f;
  private const float HeartbeatInterval = 0.5f;
  private const float GunnerTimeout = 2f;
  private const float MaxAimDistance = 400f;
  private const float ReturnTimeout = 3f;
  private const float ZoomFov = 25f;
  /// <summary>Shots aim at the crosshair point if that is within this many degrees of the barrel.</summary>
  protected const float MaxShotCorrection = 15f;

  // Set by the subclass in SetupParts.
  protected Transform YawPart = null!;
  protected Transform PitchPart = null!;
  protected Transform MuzzlePart = null!;

  protected ZNetView? m_nview;
  protected Piece? m_piece;
  private Transform? attachPoint;

  // Top of the weapon above the piece base, for lifting the gunner's camera over it.
  private float weaponTopHeight = 1.5f;
  // Fixed gunner camera: sits above the weapon and is turned by the mouse (see UpdateFixedCamera).
  private Transform? cameraPoint;
  private bool usingFixedCamera;
  private bool isZoomed;
  private int dismountFrame = -10;
  private int mountFrame = -10;
  // Where the crosshair points (world), for aiming shots exactly there.
  protected Vector3 lastAimPoint;
  protected bool hasAimPoint;
  // Dismount: swing back to the placed facing first, then put the gunner down at the back.
  protected bool isReturningToRest;
  private float returnStartTime;
  private static Texture2D? crosshairTexture;

  // Rest rotations of the moving parts relative to the piece.
  private Quaternion yawPartRestRelative;
  private Quaternion pitchPartRestRelative;
  private Vector3 muzzleOffsetInPitchPart;
  private float savedCameraMaxDistance = -1f;
  private float restYaw;
  private float restPitch;
  private bool isCalibrated;

  // Joint angles (degrees) as commanded to the model, relative to the rest pose.
  private float currentYaw;
  private float currentPitch;
  private float targetYaw;
  private float targetPitch;

  protected float reloadEndTime;

  protected bool isLocalGunner;
  private long remoteGunnerPeer;
  private float remoteGunnerLastSeen = -100f;
  private float nextAimSendTime;
  private float lastSentYaw = float.NaN;
  private float lastSentPitch = float.NaN;
  private float lastHeartbeatTime;
  private float nextZdoSectorCheck;
  // Fixed camera: the camera point's rest position (attach point space) and how far it orbits when aiming down.
  private Vector3 cameraBaseLocal;
  private float cameraOrbitDistance = 3f;

  private static readonly int AimRayMask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "piece_nonsolid", "terrain", "vehicle", "character", "character_net", "character_ghost", "hitbox", "water");

  // Shared settings (in the Crewed Ballista config section, used by every crewed weapon).
  private static float CameraHeightAboveWeapon => CannonPrefabConfig.CrewedBallista_CameraHeight?.Value ?? 0.8f;
  private static bool UseFixedCamera => CannonPrefabConfig.CrewedBallista_FixedCamera?.Value ?? true;

  #region Subclass hooks

  /// <summary>Find YawPart, PitchPart and MuzzlePart. Return false if the model is missing them.</summary>
  protected abstract bool SetupParts();

  /// <summary>Lower-case name for messages, e.g. "ballista".</summary>
  protected abstract string WeaponLabel { get; }

  protected abstract float ReloadTime { get; }
  protected abstract float TurnSpeed { get; }
  /// <summary>Degrees left/right from the placed facing. 180 = all the way around.</summary>
  protected abstract float MaxYaw { get; }
  protected abstract float MaxPitchUp { get; }
  protected abstract float MaxPitchDown { get; }

  /// <summary>Fire from the gunner's client. Return true if a shot was fired (starts the reload timer).</summary>
  protected abstract bool TryFireLocal(Player player);

  /// <summary>Ammo line for the hover text (not manning).</summary>
  protected virtual string GetAmmoHoverText(Player? player) => "";

  /// <summary>Ammo line shown when the gunner mans the weapon.</summary>
  protected virtual string GetMountAmmoText(Player player) => "";

  /// <summary>Shift+E on the weapon while not manning it.</summary>
  protected virtual bool OnAltInteract(Player player) => false;

  protected virtual void RegisterWeaponRpcs(ZNetView nv) { }

  /// <summary>Runs every frame after the parts are rotated.</summary>
  protected virtual void UpdateWeaponVisuals() { }

  #endregion

  protected virtual void Awake()
  {
    m_piece = GetComponent<Piece>();
  }

  protected virtual void Start()
  {
    if (!SetupParts() || !YawPart || !PitchPart || !MuzzlePart)
    {
      LoggerProvider.LogError($"Crewed {WeaponLabel} {name}: missing parts (yaw {YawPart}, pitch {PitchPart}, muzzle {MuzzlePart}). Disabling.");
      enabled = false;
      return;
    }

    Calibrate();
    CreateAttachPoint();

    this.WaitForZNetView(nv =>
    {
      m_nview = nv;
      nv.Register<float, float>(nameof(RPC_CrewedWeaponAim), RPC_CrewedWeaponAim);
      nv.Register(nameof(RPC_CrewedWeaponLeave), RPC_CrewedWeaponLeave);
      RegisterWeaponRpcs(nv);
    });
  }

  protected virtual void OnDestroy()
  {
    if (isLocalGunner)
    {
      var player = Player.m_localPlayer;
      if (player && player.IsAttached() && player.m_attachPoint == attachPoint)
      {
        // The weapon is being unloaded under the gunner: put them down where they are, without the speed the
        // physics would give them (they could be launched off a moving ship).
        player.AttachStop();
        if (player.m_body)
        {
          player.m_body.linearVelocity = Vector3.zero;
          player.m_body.angularVelocity = Vector3.zero;
        }
      }
      SetZoom(false);
      RestoreCameraZoom();
      isLocalGunner = false;
    }
    if (LocalGunner == this) LocalGunner = null;
  }

  #region Model setup

  /// <summary>Muzzle direction in the piece's local frame as (yaw, pitch) degrees. Pitch is positive up.</summary>
  private Vector2 MeasureMuzzleAngles()
  {
    var d = transform.InverseTransformDirection(MuzzlePart.forward);
    var yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
    var pitch = Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) * Mathf.Rad2Deg;
    return new Vector2(yaw, pitch);
  }

  /// <summary>Records the rest pose. Must run before the parts are first rotated.</summary>
  private void Calibrate()
  {
    var inverse = Quaternion.Inverse(transform.rotation);
    yawPartRestRelative = inverse * YawPart.rotation;
    pitchPartRestRelative = inverse * PitchPart.rotation;
    muzzleOffsetInPitchPart = PitchPart.InverseTransformPoint(MuzzlePart.position);

    var rest = MeasureMuzzleAngles();
    restYaw = rest.x;
    restPitch = rest.y;
    isCalibrated = true;
    LoggerProvider.LogDebug($"Crewed {WeaponLabel} rest pose: yaw {restYaw:F1} pitch {restPitch:F1}, muzzle offset {muzzleOffsetInPitchPart}");
  }

  /// <summary>Turns YawPart by yaw, and turns then tilts PitchPart by pitch (positive up), each around its own pivot.</summary>
  private void ApplyJointRotations(float yaw, float pitch)
  {
    var pieceRotation = transform.rotation;
    var yawRotation = Quaternion.AngleAxis(yaw, Vector3.up);
    var pitchAxis = Quaternion.AngleAxis(restYaw + yaw, Vector3.up) * Vector3.right;
    var pitchRotation = Quaternion.AngleAxis(-pitch, pitchAxis);

    YawPart.rotation = pieceRotation * yawRotation * yawPartRestRelative;
    PitchPart.rotation = pieceRotation * pitchRotation * yawRotation * pitchPartRestRelative;
  }

  /// <summary>World direction the barrel points at the current joint angles.</summary>
  protected Vector3 GetBarrelDirection()
  {
    var local = Quaternion.AngleAxis(restYaw + currentYaw, Vector3.up) *
                Quaternion.AngleAxis(-(restPitch + currentPitch), Vector3.right) * Vector3.forward;
    return transform.TransformDirection(local);
  }

  protected Vector3 GetMuzzlePosition()
  {
    return PitchPart.TransformPoint(muzzleOffsetInPitchPart);
  }

  /// <summary>Renderers that count for the weapon's size (subclasses can skip loose parts like pooled cannonballs).</summary>
  protected virtual bool IncludeInBounds(Renderer r) => true;

  /// <summary>Puts the gunner's stand point behind the weapon, on the part that only turns.</summary>
  private void CreateAttachPoint()
  {
    ApplyJointRotations(0f, 0f);

    var restDir = Quaternion.AngleAxis(restYaw, Vector3.up) * Vector3.forward;

    // Rearmost point of the weapon along the barrel direction, and its top.
    var minAlong = 0f;
    var maxHeight = 1.5f;
    var hasBounds = false;
    foreach (var r in GetComponentsInChildren<Renderer>())
    {
      if (!IncludeInBounds(r)) continue;
      var b = r.bounds;
      if (b.size == Vector3.zero) continue;
      for (var i = 0; i < 8; i++)
      {
        var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
        var localCorner = transform.InverseTransformPoint(corner);
        var along = Vector3.Dot(localCorner, restDir);
        if (!hasBounds || along < minAlong) minAlong = along;
        if (localCorner.y > maxHeight) maxHeight = localCorner.y;
        hasBounds = true;
      }
    }
    if (!hasBounds) minAlong = -1f;

    var localPos = restDir * (minAlong - 0.6f);
    localPos.y = 0f;

    var go = new GameObject("crewed_weapon_attach");
    attachPoint = go.transform;
    attachPoint.position = transform.TransformPoint(localPos);
    attachPoint.rotation = transform.rotation * Quaternion.LookRotation(restDir, Vector3.up);
    // The yaw part only turns; the pitch part also tilts, which would tilt the gunner.
    attachPoint.SetParent(YawPart, true);

    weaponTopHeight = maxHeight;

    var cameraGo = new GameObject("crewed_weapon_camera");
    cameraPoint = cameraGo.transform;
    cameraPoint.SetParent(attachPoint, false);
    cameraPoint.position = attachPoint.position + transform.up * (maxHeight + CameraHeightAboveWeapon);
    cameraBaseLocal = cameraPoint.localPosition;
    // Orbit radius for aiming down: about the distance from the seat to the muzzle.
    var muzzleFlat = Vector3.ProjectOnPlane(GetMuzzlePosition() - attachPoint.position, transform.up);
    cameraOrbitDistance = Mathf.Clamp(muzzleFlat.magnitude + 1f, 3f, 8f);
  }

  /// <summary>
  /// How far to raise the local gunner's camera (GameCamera.GetCameraBaseOffset postfix), so it orbits above the
  /// weapon. Only for the orbit camera; the fixed camera uses a seat camera point instead.
  /// </summary>
  public static float GetLocalGunnerCameraLift(Player player)
  {
    var weapon = LocalGunner;
    if (weapon == null || !weapon.isLocalGunner || weapon.usingFixedCamera || player != Player.m_localPlayer) return 0f;
    const float playerEyeHeight = 1.7f;
    return Mathf.Max(0f, weapon.weaponTopHeight + CameraHeightAboveWeapon - playerEyeHeight);
  }

  #endregion

  #region Update

  protected virtual void Update()
  {
    if (!isCalibrated || attachPoint == null) return;
    KeepZdoWithPiece();

    if (isLocalGunner)
    {
      var player = Player.m_localPlayer;
      if (!player || !player.IsAttached() || player.m_attachPoint != attachPoint)
      {
        OnLocalGunnerLeft();
      }
      else
      {
        if (IsUsePressed() && Time.frameCount - mountFrame > 1)
        {
          BeginDismount();
        }
        if (!isReturningToRest)
        {
          UpdateLocalAim(player);
        }
        SendAimIfNeeded();
      }
    }

    var dt = Time.deltaTime;
    var turnSpeed = isReturningToRest ? TurnSpeed * 2f : TurnSpeed;
    currentYaw = Mathf.MoveTowardsAngle(currentYaw, targetYaw, turnSpeed * dt);
    currentPitch = Mathf.MoveTowards(currentPitch, targetPitch, turnSpeed * dt);

    if (isLocalGunner && isReturningToRest)
    {
      var atRest = Mathf.Abs(Mathf.DeltaAngle(currentYaw, 0f)) < 0.5f && Mathf.Abs(currentPitch) < 0.5f;
      if (atRest || Time.time - returnStartTime > ReturnTimeout)
      {
        currentYaw = 0f;
        currentPitch = 0f;
        ApplyJointRotations(0f, 0f);
        Dismount();
      }
    }
  }

  /// <summary>
  /// Fork: keeps this weapon's ZDO in the zone the weapon is really in. On a flying ship the vehicle only refreshes
  /// piece ZDO positions every few seconds on non-owners; a stale ZDO left behind the ship makes the game unload the
  /// weapon (it vanished, threw the gunner off, then came back). SetPosition on a ZDO we don't own is local only.
  /// </summary>
  private void KeepZdoWithPiece()
  {
    if (Time.time < nextZdoSectorCheck) return;
    nextZdoSectorCheck = Time.time + 0.5f;
    if (m_nview == null || !m_nview.IsValid()) return;
    var zdo = m_nview.GetZDO();
    if (zdo == null) return;
    var position = transform.position;
    if (ZoneSystem.GetZone(zdo.GetPosition()) == ZoneSystem.GetZone(position)) return;
    zdo.SetPosition(position);
  }

  /// <summary>
  /// Rotations are applied in LateUpdate, after coroutines (the cannon's recoil/reload animations rotate the
  /// barrel too and would otherwise win).
  /// </summary>
  protected virtual void LateUpdate()
  {
    if (!isCalibrated || attachPoint == null) return;
    ApplyJointRotations(currentYaw, currentPitch);
    if (isLocalGunner && usingFixedCamera) UpdateFixedCamera(Player.m_localPlayer);
    UpdateWeaponVisuals();
  }

  /// <summary>Interact (E / gamepad Use) leaves the weapon, wherever the gunner is looking.</summary>
  private static bool IsUsePressed()
  {
    if (!Player.m_localPlayer || Player.m_localPlayer.IsDead()) return false;
    if (InventoryGui.IsVisible() || Menu.IsVisible() || Console.IsVisible() || TextInput.IsVisible() || Minimap.IsOpen() ||
        Chat.instance != null && Chat.instance.HasFocus()) return false;
    return ZInput.GetButtonDown("Use") || ZInput.GetButtonDown("JoyUse");
  }

  /// <summary>Hold Block (right click) to zoom in.</summary>
  private void SetZoom(bool zoom)
  {
    var cam = GameCamera.instance;
    if (cam == null) return;
    // Re-applied while held, in case the temp FOV expires on its own.
    if (zoom) cam.SetTempFOV(ZoomFov, 0.2f);
    else if (isZoomed) cam.ResetTempFOV();
    isZoomed = zoom;
  }

  public void OnGUI()
  {
    if (!isLocalGunner) return;
    if (Event.current.type != EventType.Repaint) return;
    if (Hud.IsUserHidden() || InventoryGui.IsVisible() || Menu.IsVisible()) return;
    if (crosshairTexture == null)
    {
      crosshairTexture = new Texture2D(1, 1);
      crosshairTexture.SetPixel(0, 0, Color.white);
      crosshairTexture.Apply();
    }
    var cx = Screen.width / 2f;
    var cy = Screen.height / 2f;
    var reloading = IsReloadingForDisplay(out var progress, out var remaining);
    if (usingFixedCamera)
    {
      const float gap = 4f;
      const float length = 10f;
      const float thickness = 2f;
      DrawCrosshairLines(cx, cy, gap, length, thickness + 2f, new Color(0f, 0f, 0f, 0.6f));
      // Grey while reloading, white when ready to fire.
      DrawCrosshairLines(cx, cy, gap, length, thickness, reloading ? new Color(0.6f, 0.6f, 0.6f, 0.7f) : new Color(1f, 1f, 1f, 0.9f));
    }
    DrawReloadIndicator(cx, cy, reloading, progress, remaining);
  }

  #region Reload indicator

  // Reloads shorter than this (the repeater) get no bar: it would only flicker.
  private const float MinReloadForIndicator = 0.75f;
  private const float ReadyFlashSeconds = 0.8f;
  private static GUIStyle? reloadLabelStyle;
  private bool wasReloadingForDisplay;
  private float readyFlashEndTime;

  /// <summary>Weapon-side reload that can outlast the timer (the cannon waits for its reload sound).</summary>
  protected virtual bool IsWeaponStillLoading => false;

  /// <summary>True while the gunner can't fire yet. progress 0..1, remaining seconds (or -1 if only the weapon knows).</summary>
  private bool IsReloadingForDisplay(out float progress, out float remaining)
  {
    progress = 1f;
    remaining = 0f;
    var reloadTime = ReloadTime;
    if (reloadTime < MinReloadForIndicator) return false;

    var left = reloadEndTime - Time.time;
    if (left > 0f)
    {
      remaining = left;
      progress = Mathf.Clamp01(1f - left / reloadTime);
      return true;
    }
    if (IsWeaponStillLoading)
    {
      remaining = -1f;
      progress = 0.99f;
      return true;
    }
    return false;
  }

  private void DrawReloadIndicator(float cx, float cy, bool reloading, float progress, float remaining)
  {
    if (reloadLabelStyle == null)
    {
      reloadLabelStyle = new GUIStyle(GUI.skin.label)
      {
        alignment = TextAnchor.MiddleCenter,
        fontSize = 16,
        fontStyle = FontStyle.Bold
      };
    }

    if (wasReloadingForDisplay && !reloading) readyFlashEndTime = Time.time + ReadyFlashSeconds;
    wasReloadingForDisplay = reloading;
    var showReady = !reloading && Time.time < readyFlashEndTime;
    if (!reloading && !showReady) return;

    const float width = 140f;
    const float height = 8f;
    var barY = cy + 44f;
    var barX = cx - width / 2f;
    var previous = GUI.color;

    // Background, then the filled part (orange while loading, green when ready).
    GUI.color = new Color(0f, 0f, 0f, 0.6f);
    GUI.DrawTexture(new Rect(barX - 2f, barY - 2f, width + 4f, height + 4f), crosshairTexture);
    GUI.color = showReady ? new Color(0.35f, 0.9f, 0.35f, 0.95f) : new Color(1f, 0.7f, 0.2f, 0.95f);
    GUI.DrawTexture(new Rect(barX, barY, width * (showReady ? 1f : progress), height), crosshairTexture);

    var text = showReady ? "READY" : remaining >= 0f ? $"Reloading {remaining:0.0}s" : "Loading...";
    var labelRect = new Rect(cx - 100f, barY + height + 2f, 200f, 24f);
    GUI.color = new Color(0f, 0f, 0f, 0.8f);
    GUI.Label(new Rect(labelRect.x + 1f, labelRect.y + 1f, labelRect.width, labelRect.height), text, reloadLabelStyle);
    GUI.color = showReady ? new Color(0.5f, 1f, 0.5f, 1f) : Color.white;
    GUI.Label(labelRect, text, reloadLabelStyle);
    GUI.color = previous;
  }

  #endregion

  private static void DrawCrosshairLines(float cx, float cy, float gap, float length, float thickness, Color color)
  {
    var previous = GUI.color;
    GUI.color = color;
    var half = thickness / 2f;
    GUI.DrawTexture(new Rect(cx - gap - length, cy - half, length, thickness), crosshairTexture);
    GUI.DrawTexture(new Rect(cx + gap, cy - half, length, thickness), crosshairTexture);
    GUI.DrawTexture(new Rect(cx - half, cy - gap - length, thickness, length), crosshairTexture);
    GUI.DrawTexture(new Rect(cx - half, cy + gap, thickness, length), crosshairTexture);
    GUI.DrawTexture(new Rect(cx - half, cy - half, thickness, thickness), crosshairTexture);
    GUI.color = previous;
  }

  /// <summary>The player's mouse look direction (world), which keeps updating while attached.</summary>
  private static Vector3 GetMouseLookDirection(Player player)
  {
    return player.m_lookYaw * Quaternion.Euler(player.m_lookPitch, 0f, 0f) * Vector3.forward;
  }

  /// <summary>
  /// The seat camera point sets both the camera's position and its rotation, so turn it to the mouse look.
  /// The game camera then shows exactly where the gunner is aiming.
  /// </summary>
  private void UpdateFixedCamera(Player? player)
  {
    if (cameraPoint == null || player == null || attachPoint == null) return;
    var look = GetMouseLookDirection(player);
    cameraPoint.rotation = Quaternion.LookRotation(look, transform.up);

    // Aiming down: swing the camera up and forward around a point ahead of it (like an orbit camera), so it looks
    // down over the weapon instead of into it. Level or up: the normal seat camera.
    // Each leg is collision-checked (ceilings, walls) so the camera stops in front of them instead of behind.
    var head = attachPoint.position + transform.up * 1.5f;
    var basePosition = CameraStep(head, attachPoint.TransformPoint(cameraBaseLocal));
    var down = Mathf.Asin(Mathf.Clamp(-Vector3.Dot(look, transform.up), -1f, 1f));
    if (down <= 0f)
    {
      cameraPoint.position = basePosition;
      return;
    }
    var flat = Vector3.ProjectOnPlane(look, transform.up);
    flat = flat.sqrMagnitude > 0.0001f ? flat.normalized : Vector3.zero;
    var d = cameraOrbitDistance;
    // up first, then forward: under a low ceiling the rise is cut short but the camera still slides forward.
    var raised = CameraStep(basePosition, basePosition + transform.up * (d * Mathf.Sin(down)));
    cameraPoint.position = CameraStep(raised, raised + flat * (d * (1f - Mathf.Cos(down))));
  }

  private static readonly RaycastHit[] s_cameraHits = new RaycastHit[16];
  private static int s_cameraBlockMask;
  private const float CameraCollisionRadius = 0.25f;

  /// <summary>
  /// Moves from <paramref name="from"/> toward <paramref name="to"/>, stopping just before the first solid
  /// thing in the way (not this weapon, not characters).
  /// </summary>
  private Vector3 CameraStep(Vector3 from, Vector3 to)
  {
    var delta = to - from;
    var distance = delta.magnitude;
    if (distance < 0.01f) return to;
    if (s_cameraBlockMask == 0)
      s_cameraBlockMask = LayerMask.GetMask("Default", "Default_small", "piece", "static_solid", "terrain", "vehicle");

    var dir = delta / distance;
    var count = Physics.SphereCastNonAlloc(from, CameraCollisionRadius, dir, s_cameraHits, distance, s_cameraBlockMask, QueryTriggerInteraction.Ignore);
    var allowed = distance;
    for (var i = 0; i < count; i++)
    {
      var hit = s_cameraHits[i];
      var col = hit.collider;
      if (col == null || col.transform.IsChildOf(transform)) continue;
      if (col.GetComponentInParent<Character>() != null) continue;
      // distance 0 = the sphere started inside it; ignore so a camera already touching a piece isn't pinned.
      if (hit.distance <= 0f) continue;
      allowed = Mathf.Min(allowed, Mathf.Max(0f, hit.distance - 0.1f));
    }
    return from + dir * allowed;
  }

  /// <summary>
  /// Keeps the mouse look inside the weapon's turn range (measured from the placed facing, in the piece's frame),
  /// so the view never moves without the weapon following.
  /// </summary>
  private void ClampMouseLook(Player player)
  {
    // m_lookPitch is positive looking down. The barrel's limits are around its rest pitch (the cannon rests
    // tilted), so the mouse limits are too; otherwise the crosshair goes lower than the barrel can follow.
    player.m_lookPitch = Mathf.Clamp(player.m_lookPitch, -(restPitch + MaxPitchUp), MaxPitchDown - restPitch);
    if (MaxYaw >= 180f) return;

    var look = transform.InverseTransformDirection(GetMouseLookDirection(player));
    var lookYaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
    var relative = Mathf.DeltaAngle(restYaw, lookYaw);
    var clamped = Mathf.Clamp(relative, -MaxYaw, MaxYaw);
    if (Mathf.Approximately(clamped, relative)) return;

    var clampedLocal = Quaternion.AngleAxis(restYaw + clamped, Vector3.up) * Vector3.forward;
    var world = Vector3.ProjectOnPlane(transform.TransformDirection(clampedLocal), Vector3.up);
    if (world.sqrMagnitude > 0.001f) player.m_lookYaw = Quaternion.LookRotation(world.normalized, Vector3.up);
  }

  /// <summary>
  /// Aim the barrel at whatever the gunner is looking at. With the fixed camera the camera follows the weapon,
  /// so the aim comes from the mouse look (not the camera, which would only follow the barrel).
  /// </summary>
  private void UpdateLocalAim(Player player)
  {
    if (GameCamera.instance == null) return;
    Vector3 origin;
    Vector3 forward;
    if (usingFixedCamera && cameraPoint != null)
    {
      ClampMouseLook(player);
      origin = cameraPoint.position;
      forward = GetMouseLookDirection(player);
    }
    else
    {
      var cam = GameCamera.instance.transform;
      origin = cam.position;
      forward = cam.forward;
    }

    // Skip hits between the camera and the weapon (the gunner, the weapon itself, the deck right behind it).
    var muzzle = GetMuzzlePosition();
    var minDistance = Vector3.Distance(origin, muzzle) + 2f;
    var aimPoint = origin + forward * MaxAimDistance;
    var hits = Physics.RaycastAll(origin, forward, MaxAimDistance, AimRayMask, QueryTriggerInteraction.Ignore);
    var best = MaxAimDistance;
    foreach (var hit in hits)
    {
      if (hit.distance < minDistance || hit.distance >= best) continue;
      if (hit.collider.transform.IsChildOf(transform)) continue;
      if (Player.m_localPlayer && hit.collider.transform.IsChildOf(Player.m_localPlayer.transform)) continue;
      best = hit.distance;
      aimPoint = hit.point;
    }
    lastAimPoint = aimPoint;
    hasAimPoint = true;

    var dir = transform.InverseTransformDirection((aimPoint - muzzle).normalized);
    var wantYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
    var wantPitch = Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg;

    var yaw = Mathf.DeltaAngle(restYaw, wantYaw);
    if (MaxYaw < 180f) yaw = Mathf.Clamp(yaw, -MaxYaw, MaxYaw);
    var pitch = Mathf.Clamp(wantPitch - restPitch, -MaxPitchDown, MaxPitchUp);

    targetYaw = yaw;
    targetPitch = pitch;
  }

  private void SendAimIfNeeded()
  {
    if (m_nview == null || !m_nview.IsValid()) return;
    var now = Time.time;
    if (now < nextAimSendTime) return;

    var changed = float.IsNaN(lastSentYaw) ||
                  Mathf.Abs(Mathf.DeltaAngle(lastSentYaw, targetYaw)) > 0.2f ||
                  Mathf.Abs(lastSentPitch - targetPitch) > 0.2f;
    if (!changed && now - lastHeartbeatTime < HeartbeatInterval) return;

    nextAimSendTime = now + AimSendInterval;
    lastHeartbeatTime = now;
    lastSentYaw = targetYaw;
    lastSentPitch = targetPitch;
    m_nview.InvokeRPC(ZNetView.Everybody, nameof(RPC_CrewedWeaponAim), targetYaw, targetPitch);
  }

  #endregion

  #region Manning

  private bool IsMannedByOther()
  {
    return remoteGunnerPeer != 0L && Time.time - remoteGunnerLastSeen < GunnerTimeout;
  }

  private void Mount(Player player)
  {
    if (attachPoint == null) return;

    // Leave any other weapon first.
    if (LocalGunner != null && LocalGunner != this)
    {
      LocalGunner.Dismount();
    }
    if (player.IsAttached()) player.AttachStop();

    const string animation = "Standing Torch Idle right";
    usingFixedCamera = UseFixedCamera && cameraPoint != null;
    if (usingFixedCamera)
    {
      // Start looking where the barrel points, so the weapon doesn't swing on mount.
      var barrel = GetBarrelDirection();
      var flat = Vector3.ProjectOnPlane(barrel, Vector3.up);
      if (flat.sqrMagnitude > 0.001f) player.m_lookYaw = Quaternion.LookRotation(flat.normalized, Vector3.up);
      player.m_lookPitch = 0f;
      UpdateFixedCamera(player);
      player.AttachStart(attachPoint, gameObject, true, false, false, animation, new Vector3(0f, 0.5f, -0.5f), cameraPoint);
    }
    else
    {
      player.AttachStart(attachPoint, gameObject, true, false, false, animation, new Vector3(0f, 0.5f, -0.5f));
      WidenCameraZoom();
    }

    isLocalGunner = true;
    mountFrame = Time.frameCount;
    LocalGunner = this;
    lastSentYaw = float.NaN;
    nextAimSendTime = 0f;

    var ammoText = GetMountAmmoText(player);
    player.Message(MessageHud.MessageType.Center,
      Localization.instance.Localize($"Aim with the mouse, [<color=yellow><b>$KEY_Attack</b></color>] fire, [<color=yellow><b>$KEY_Block</b></color>] zoom, [<color=yellow><b>$KEY_Use</b></color>] leave" +
                                     (ammoText.Length > 0 ? $"\n{ammoText}" : "")));
  }

  /// <summary>
  /// Interact while manning: turn back to the placed facing, then dismount (Update), so the gunner lands
  /// behind the weapon where it was placed and not off the side of the ship.
  /// </summary>
  private void BeginDismount()
  {
    if (!isLocalGunner || isReturningToRest) return;
    isReturningToRest = true;
    returnStartTime = Time.time;
    targetYaw = 0f;
    targetPitch = 0f;
    SetZoom(false);
  }

  public void Dismount()
  {
    var player = Player.m_localPlayer;
    if (player && player.IsAttached() && player.m_attachPoint == attachPoint)
    {
      player.AttachStop();
    }
    OnLocalGunnerLeft();
  }

  private void OnLocalGunnerLeft()
  {
    if (!isLocalGunner) return;
    isLocalGunner = false;
    isReturningToRest = false;
    hasAimPoint = false;
    dismountFrame = Time.frameCount;
    SetZoom(false);
    RestoreCameraZoom();
    if (LocalGunner == this) LocalGunner = null;
    if (m_nview != null && m_nview.IsValid())
    {
      m_nview.InvokeRPC(ZNetView.Everybody, nameof(RPC_CrewedWeaponLeave));
    }
  }

  /// <summary>Lets the gunner zoom further out while manning, and starts zoomed out a bit.</summary>
  private void WidenCameraZoom()
  {
    var cam = GameCamera.instance;
    if (cam == null) return;
    if (savedCameraMaxDistance < 0f) savedCameraMaxDistance = cam.m_maxDistance;
    cam.m_maxDistance = Mathf.Max(savedCameraMaxDistance, 14f);
    cam.m_distance = Mathf.Max(cam.m_distance, 7f);
  }

  private void RestoreCameraZoom()
  {
    var cam = GameCamera.instance;
    if (cam == null || savedCameraMaxDistance < 0f) return;
    cam.m_maxDistance = savedCameraMaxDistance;
    cam.m_distance = Mathf.Min(cam.m_distance, savedCameraMaxDistance);
    savedCameraMaxDistance = -1f;
  }

  /// <summary>
  /// Called from the Player.SetControls prefix while the local player is attached here.
  /// Returns true if the input was handled (vanilla SetControls is skipped, so Attack doesn't swing or detach).
  /// Attack fires, Block (right click) zooms. Leaving is Interact (see Update and Interact).
  /// </summary>
  public static bool TryHandleGunnerControls(Player player, bool attack, bool block)
  {
    var weapon = LocalGunner;
    if (weapon == null || player != Player.m_localPlayer) return false;
    if (!player.IsAttached() || player.m_attachPoint != weapon.attachPoint) return false;

    player.m_moveDir = Vector3.zero;
    weapon.SetZoom(block && !weapon.isReturningToRest);
    if (attack && !weapon.isReturningToRest && Time.time >= weapon.reloadEndTime &&
        weapon.m_nview != null && weapon.m_nview.IsValid())
    {
      if (weapon.TryFireLocal(player))
      {
        weapon.reloadEndTime = Time.time + weapon.ReloadTime;
      }
    }
    return true;
  }

  #endregion

  #region Shot direction helpers

  /// <summary>
  /// Direction from the muzzle that lands on the crosshair point: aimed straight at it, raised for gravity drop
  /// (low arc, no drag). Falls back to the barrel direction if that is far off (barrel still turning).
  /// </summary>
  protected Vector3 GetShotDirection(Vector3 muzzle, float speed, float gravity)
  {
    var barrel = GetBarrelDirection();
    if (!hasAimPoint) return barrel;

    var toTarget = lastAimPoint - muzzle;
    if (toTarget.sqrMagnitude < 1f) return barrel;
    var direction = toTarget.normalized;

    var flat = new Vector3(toTarget.x, 0f, toTarget.z);
    var horizontal = flat.magnitude;
    if (gravity > 0.01f && horizontal > 0.5f && speed > 1f)
    {
      var height = toTarget.y;
      var v2 = speed * speed;
      var root = v2 * v2 - gravity * (gravity * horizontal * horizontal + 2f * height * v2);
      // No solution: out of range, so shoot at 45 degrees toward it.
      var angle = root >= 0f
        ? Mathf.Atan((v2 - Mathf.Sqrt(root)) / (gravity * horizontal))
        : Mathf.PI / 4f;
      var flatDir = flat / horizontal;
      direction = (flatDir * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle)).normalized;
    }

    return Vector3.Angle(direction, barrel) <= MaxShotCorrection ? direction : barrel;
  }

  #endregion

  #region RPCs

  private void RPC_CrewedWeaponAim(long sender, float yaw, float pitch)
  {
    if (sender == ZDOMan.GetSessionID()) return;
    remoteGunnerPeer = sender;
    remoteGunnerLastSeen = Time.time;
    targetYaw = yaw;
    targetPitch = pitch;
  }

  private void RPC_CrewedWeaponLeave(long sender)
  {
    if (sender == remoteGunnerPeer)
    {
      remoteGunnerPeer = 0L;
      targetYaw = 0f;
      targetPitch = 0f;
    }
  }

  #endregion

  #region Hover / Interact

  public string GetHoverText()
  {
    var name = GetHoverName();
    if (isLocalGunner)
    {
      return Localization.instance.Localize($"{name}\n[<color=yellow><b>$KEY_Use</b></color>] Leave");
    }
    if (IsMannedByOther())
    {
      return Localization.instance.Localize($"{name}\n<color=grey>Manned</color>");
    }
    var ammo = GetAmmoHoverText(Player.m_localPlayer);
    return Localization.instance.Localize($"{name}\n[<color=yellow><b>$KEY_Use</b></color>] Man the {WeaponLabel}" +
                                          (ammo.Length > 0 ? $"\n{ammo}" : ""));
  }

  public string GetHoverName()
  {
    return m_piece != null ? Localization.instance.Localize(m_piece.m_name) : $"Crewed {WeaponLabel}";
  }

  public float GetHoverOffset()
  {
    return 0f;
  }

  public bool Interact(Humanoid user, bool hold, bool alt)
  {
    if (hold) return false;
    if (user is not Player player || player != Player.m_localPlayer) return false;

    // The same E press that dismounted (Update) must not mount again.
    if (Time.frameCount - dismountFrame <= 1) return false;
    if (isLocalGunner)
    {
      BeginDismount();
      return true;
    }
    if (alt)
    {
      return OnAltInteract(player);
    }
    if (IsMannedByOther())
    {
      player.Message(MessageHud.MessageType.Center, $"Someone is already manning this {WeaponLabel}");
      return false;
    }
    if (!isCalibrated || attachPoint == null) return false;

    Mount(player);
    return true;
  }

  public bool UseItem(Humanoid user, ItemDrop.ItemData item)
  {
    return false;
  }

  #endregion
}
