using HarmonyLib;
using UnityEngine;
using ValheimVehicles.BepInExConfig;
using ValheimVehicles.Components;

namespace ValheimVehicles.Patches;

public class GameCamera_CullingPatches
{
  public const float minimumMaxDistance = 6f;
  private static float savedMaxDistanceBeforeSteering = -1f;

  /// <summary>
  /// While the local player is at a vehicle's wheel, let the camera zoom out further
  /// (CameraConfig.VehicleSteeringCameraMaxDistance). The old limit comes back on letting go.
  /// </summary>
  [HarmonyPatch(typeof(GameCamera), nameof(GameCamera.UpdateCamera))]
  [HarmonyPrefix]
  public static void SteeringZoomOut(GameCamera __instance)
  {
    var player = Player.m_localPlayer;
    var steeringDistance = CameraConfig.VehicleSteeringCameraMaxDistance?.Value ?? 0f;
    var isSteering = player != null && steeringDistance > 0f && Player_Patch.HandleGetControlledShip(player) != null;

    if (isSteering)
    {
      if (savedMaxDistanceBeforeSteering < 0f) savedMaxDistanceBeforeSteering = __instance.m_maxDistance;
      __instance.m_maxDistance = Mathf.Max(savedMaxDistanceBeforeSteering, steeringDistance);
      return;
    }

    if (savedMaxDistanceBeforeSteering >= 0f)
    {
      __instance.m_maxDistance = savedMaxDistanceBeforeSteering;
      __instance.m_distance = Mathf.Min(__instance.m_distance, savedMaxDistanceBeforeSteering);
      savedMaxDistanceBeforeSteering = -1f;
    }
  }
  public static float originalMaxDistance = minimumMaxDistance;
  [HarmonyPatch(typeof(GameCamera), nameof(GameCamera.Awake))]
  [HarmonyPostfix]
  public static void InjectOcclusionComponent(GameCamera __instance)
  {
    if (CameraConfig.CameraZoomOverridesEnabled.Value)
    {
      originalMaxDistance = __instance.m_maxDistance;
    }

    if (CameraConfig.CameraOcclusionEnabled.Value)
    {
      VehicleCameraCullingComponent.AddOrRemoveCameraCulling();
    }
  }
}