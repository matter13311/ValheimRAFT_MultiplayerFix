using HarmonyLib;

namespace ValheimVehicles.Patches;

/// <summary>
/// Compatibility Patches for the mod PlantEasy
/// </summary>
public class Advize_PlantEasily_Patch
{
  [HarmonyPatch(typeof(Advize_PlantEasily.PlantEasily), "CheckPlacementStatus")]
  [HarmonyPrefix]
  private static bool CheckPlacementStatus(
    Advize_PlantEasily.PlantEasily __instance,
    object __result)
  {
    // PlantEasily 2.3.x moved Status out of the PlantEasily class.
    __result = Advize_PlantEasily.Status.Healthy;
    return false;
  }
}