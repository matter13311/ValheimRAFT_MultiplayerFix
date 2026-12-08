using UnityEngine;
using ValheimVehicles.Helpers;
using ValheimVehicles.Integrations.PowerSystem.Interfaces;
using ValheimVehicles.Shared.Constants;
using ValheimVehicles.SharedScripts.PowerSystem;
namespace ValheimVehicles.SharedScripts.PowerSystem.Compute;

public partial class PowerConsumerData : IPowerComputeZdoSync
{
  public PowerConsumerData(ZDO zdo) : base(zdo)
  {
    this.zdo = zdo;
    PrefabHash = zdo.m_prefab; // allows for determining variants based on prefab hash.
    OnLoad += OnLoadZDOSync;
    OnSave += OnSaveZDOSync;
    CanRunConsumerForDeltaTime = HandleCanRunConsumerForDeltaTime;

    Load();
  }

  public bool HandleCanRunConsumerForDeltaTime(float deltaTime)
  {
    var nextRequiredEnergyAllotment = GetWattsForLevel(powerIntensityLevel) * deltaTime;
    // Fork: use the network this ZDO is in after the last local rebuild; the stored id could be stale.
    if (global::ValheimVehicles.Integrations.PowerSystemClusterManager.TryGetNetworkId(zdo, out var clusterNetworkId))
    {
      NetworkId = clusterNetworkId;
    }
    if (!PowerNetworkController.TryNetworkPowerData(NetworkId, out var powerSystemDisplayData))
    {
      return true;
    }
    return nextRequiredEnergyAllotment <= powerSystemDisplayData.NetworkPowerSupply;
  }

  /// <summary>
  /// Fork: strict check for land vehicles. Unlike HandleCanRunConsumerForDeltaTime, a vehicle that is not in a
  /// power network (no battery on board) cannot run. The network id is read from the ZDO because cluster rebuilds
  /// write it there and this instance is not always reloaded afterwards.
  /// </summary>
  public bool CanRunLandVehicleForDeltaTime(float deltaTime)
  {
    if (global::ValheimVehicles.Integrations.PowerSystemClusterManager.TryGetNetworkId(zdo, out var clusterNetworkId))
    {
      NetworkId = clusterNetworkId;
    }
    else if (zdo != null && zdo.IsValid())
    {
      NetworkId = zdo.GetString(VehicleZdoVars.PowerSystem_NetworkId, "");
    }

    if (string.IsNullOrEmpty(NetworkId) || NetworkId == NetworkIdUnassigned) return false;
    if (!PowerNetworkController.TryNetworkPowerData(NetworkId, out var powerSystemDisplayData)) return false;

    // Required energy at the current intensity, but at least the Low rate so an idle vehicle can't start on an
    // empty battery.
    var watts = Mathf.Max(GetWattsForLevel(powerIntensityLevel), GetWattsForLevel(PowerIntensityLevel.Low));
    return watts * deltaTime <= powerSystemDisplayData.NetworkPowerSupply;
  }

  public void OnSaveZDOSync()
  {
    WithIsValidCheck((validZdo) =>
    {
      foreach (var key in _dirtyFields)
      {
        switch (key)
        {
          case VehicleZdoVars.PowerSystem_BasePowerConsumption:
            ValheimExtensions.SetDelta(validZdo, key, BasePowerConsumption);
            break;
          case VehicleZdoVars.PowerSystem_Intensity_Level:
            ValheimExtensions.SetDelta(validZdo, key, (int)powerIntensityLevel);
            break;
          case VehicleZdoVars.PowerSystem_IsDemanding:
            ValheimExtensions.SetDelta(validZdo, key, IsDemanding);
            break;
        }
      }
      // shared config
      OnSharedConfigSave();
    });
  }

  public void OnLoadZDOSync()
  {
    WithIsValidCheck((validZdo) =>
    {
      // shared config
      OnSharedConfigSync();

      IsDemanding = validZdo.GetBool(VehicleZdoVars.PowerSystem_IsDemanding, false);
      var intensityInt = validZdo.GetInt(VehicleZdoVars.PowerSystem_Intensity_Level, (int)PowerIntensityLevel.Low);
      powerIntensityLevel = (PowerIntensityLevel)intensityInt;
    });
  }
}