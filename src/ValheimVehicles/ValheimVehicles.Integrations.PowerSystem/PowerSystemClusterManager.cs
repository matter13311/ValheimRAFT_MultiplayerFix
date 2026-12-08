// ReSharper disable ArrangeNamespaceBody
// ReSharper disable NamespaceStyle

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ValheimVehicles.Helpers;
using ValheimVehicles.Integrations.PowerSystem;
using ValheimVehicles.Shared.Constants;
using ValheimVehicles.SharedScripts;
using ValheimVehicles.SharedScripts.PowerSystem;
using ValheimVehicles.SharedScripts.PowerSystem.Compute;
using ValheimVehicles.Structs;
using ZdoWatcher;
using Zolantris.Shared;

namespace ValheimVehicles.Integrations
{
  public static class PowerSystemClusterManager
  {
    internal static readonly HashSet<int> _powerHashes = new();
    internal static readonly Dictionary<int, string> _powerHashToName = new();
    internal static readonly Dictionary<string, int> _powerNameToHash = new();
    internal static readonly float MaxJoinDistance = 8f;
    internal static readonly float MaxJoinSqr = MaxJoinDistance * MaxJoinDistance;

    internal static readonly Dictionary<string, List<ZDO>> _networks = new();
    public static IReadOnlyDictionary<string, List<ZDO>> Networks => _networks;
    internal static readonly Dictionary<string, PowerSimulationData> _cachedSimulateData = new();

    public static void Init()
    {
      RegisterHashes();
      ZdoWatchController.OnDeserialize += zdo => RegisterPowerData(zdo);
      ZdoWatchController.OnLoad += zdo => RegisterPowerData(zdo);

      ZdoWatchController.OnReset += zdo => RemovePowerData(zdo);
      LoggerProvider.LogInfo("[PowerZDONetworkManager] Init complete.");
    }

    private static void RegisterHashes()
    {
      // power pylons/extenders/utility
      RegisterHash(PrefabNameHashes.Mechanism_Power_Pylon, PrefabNames.Mechanism_Power_Pylon);

      // power sources
      RegisterHash(PrefabNameHashes.Mechanism_Power_Source_Coal, PrefabNames.Mechanism_Power_Source_Coal);
      RegisterHash(PrefabNameHashes.Mechanism_Power_Source_Eitr, PrefabNames.Mechanism_Power_Source_Eitr);

      // power-conduits/activators
      RegisterHash(PrefabNameHashes.Mechanism_Power_Conduit_Charge_Plate, PrefabNames.Mechanism_Power_Conduit_Charge_Plate);
      RegisterHash(PrefabNameHashes.Mechanism_Power_Conduit_Drain_Plate, PrefabNames.Mechanism_Power_Conduit_Drain_Plate);

      // power-consumer mechanisms
      RegisterHash(PrefabNameHashes.Mechanism_Power_Consumer_Swivel, PrefabNames.SwivelPrefabName);
      RegisterHash(PrefabNameHashes.Mechanism_Power_Consumer_LandVehicle, PrefabNames.LandVehicle);

#if DEBUG
      // todo add for water vehicles
      // _powerHashes.Add(PrefabNameHashes.Mechanism_Power_Consumer_WaterVehicle);
#endif

      // power storages
      RegisterHash(PrefabNameHashes.Mechanism_Power_Storage_Eitr, PrefabNames.Mechanism_Power_Storage_Eitr);
    }

    public static void RegisterHash(int hash, string hashName)
    {
      _powerHashes.Add(hash);
      if (!_powerHashToName.ContainsKey(hash)) _powerHashToName[hash] = hashName;
      if (!_powerNameToHash.ContainsKey(hashName)) _powerNameToHash[hashName] = hash;
    }

    // --- Registration/Removal, all handled by PowerNetworkDataManager ---

    public static void RegisterPowerData(ZDO zdo)
    {
      if (zdo == null || !_powerHashes.Contains(zdo.m_prefab)) return;
      if (PowerSystemRegistry.ContainsZDO(zdo)) return; // already registered

      PowerSystemComputeData data = null;

      switch (zdo.m_prefab)
      {
        case var p when p == PrefabNameHashes.Mechanism_Power_Conduit_Charge_Plate:
        case var p2 when p2 == PrefabNameHashes.Mechanism_Power_Conduit_Drain_Plate:
          data = new PowerConduitData(zdo);
          break;
        case var p when p == PrefabNameHashes.Mechanism_Power_Storage_Eitr:
          data = new PowerStorageData(zdo);
          break;
        case var p when p == PrefabNameHashes.Mechanism_Power_Consumer_Swivel:
          data = new PowerConsumerData(zdo);
          break;
        // Fork: the land vehicle hash was registered as a power hash but had no case here, so land vehicles never
        // joined a power network and the power check (which passes when a consumer has no network) never blocked them.
        case var p when p == PrefabNameHashes.Mechanism_Power_Consumer_LandVehicle:
          var landVehicleData = new PowerConsumerData(zdo);
          landVehicleData.UpdateBasePowerConsumption();
          data = landVehicleData;
          break;
        case var p when p == PrefabNameHashes.Mechanism_Power_Source_Eitr:
        case var p2 when p2 == PrefabNameHashes.Mechanism_Power_Source_Coal:
          data = new PowerSourceData(zdo);
          break;
        case var p when p == PrefabNameHashes.Mechanism_Power_Pylon:
          data = new PowerPylonData(zdo);
          break;
        default:
          return;
      }

      if (data != null)
      {
        PowerSystemRegistry.Register(zdo, data);
      }
    }

    private static void RemovePowerData(ZDO? zdo)
    {
      if (zdo == null) return;
      if (!_powerHashes.Contains(zdo.m_prefab) || !PowerSystemRegistry.ContainsZDO(zdo)) return;
      PowerSystemRegistry.Unregister(zdo);
    }

    // --- Cluster/network rebuilds and logging ---

    // Fork: which network each power ZDO is in after the last rebuild, and where it was then.
    private static readonly Dictionary<ZDOID, string> _zdoToNetworkId = new();
    private static readonly Dictionary<ZDOID, Vector3> _positionsAtLastRebuild = new();
    private static readonly Dictionary<ZDOID, int> _vehicleIdsAtLastRebuild = new();
    private static int _countAtLastRebuild;
    private const float RebuildOnMoveDistanceSqr = 1f;

    public static bool TryGetNetworkId(ZDO? zdo, out string networkId)
    {
      networkId = string.Empty;
      if (zdo == null) return false;
      return _zdoToNetworkId.TryGetValue(zdo.m_uid, out networkId) && !string.IsNullOrEmpty(networkId);
    }

    private static string GetDeterministicNetworkId(List<ZDO> cluster)
    {
      var min = cluster[0].m_uid;
      foreach (var zdo in cluster)
      {
        var id = zdo.m_uid;
        if (id.UserID < min.UserID || id.UserID == min.UserID && id.ID < min.ID)
        {
          min = id;
        }
      }
      return $"net_{min.UserID}_{min.ID}";
    }

    /// <summary>
    /// Fork: clusters were only rebuilt when a power piece was registered or removed. A piece placed on a vehicle
    /// registers before its ZDO is moved to the vehicle position, so it stayed in its own network (no battery).
    /// Called about every 2 s: rebuilds if a power ZDO moved more than 1 m or the count changed.
    /// </summary>
    public static void RebuildIfNodesMoved()
    {
      var zdos = PowerSystemRegistry.GetAllZDOs();
      var needsRebuild = zdos.Count != _countAtLastRebuild;
      if (!needsRebuild)
      {
        foreach (var zdo in zdos)
        {
          if (!_positionsAtLastRebuild.TryGetValue(zdo.m_uid, out var lastPosition) ||
              (zdo.GetPosition() - lastPosition).sqrMagnitude > RebuildOnMoveDistanceSqr ||
              !_vehicleIdsAtLastRebuild.TryGetValue(zdo.m_uid, out var lastVehicleId) || lastVehicleId != GetVehicleId(zdo))
          {
            needsRebuild = true;
            break;
          }
        }
      }

      if (needsRebuild)
      {
        RebuildClusters();
      }
    }

    /// <summary>
    /// Fork: persistent id of the vehicle a power piece is built on (directly, or on a swivel on that vehicle).
    /// 0 when it is not on a vehicle.
    /// </summary>
    private static int GetVehicleId(ZDO zdo)
    {
      var vehicleId = zdo.GetInt(VehicleZdoVars.MBParentId, 0);
      if (vehicleId != 0) return vehicleId;

      var swivelId = zdo.GetInt(VehicleZdoVars.SwivelParentId, 0);
      if (swivelId == 0 || ZdoWatchController.Instance == null) return 0;
      var swivelZdo = ZdoWatchController.Instance.GetZdo(swivelId);
      return swivelZdo?.GetInt(VehicleZdoVars.MBParentId, 0) ?? 0;
    }

    public static void RebuildClusters()
    {
      _networks.Clear();
      _zdoToNetworkId.Clear();
      _positionsAtLastRebuild.Clear();
      _vehicleIdsAtLastRebuild.Clear();
      ResetPowerNetworkSimDataCache();

      var zdos = PowerSystemRegistry.GetAllZDOs();
      _countAtLastRebuild = zdos.Count;
      foreach (var zdo in zdos)
      {
        _positionsAtLastRebuild[zdo.m_uid] = zdo.GetPosition();
        _vehicleIdsAtLastRebuild[zdo.m_uid] = GetVehicleId(zdo);
      }
      var unvisited = new HashSet<ZDO>(zdos);

      while (unvisited.Count > 0)
      {
        // Pick any unvisited ZDO as the root for a new cluster
        var root = unvisited.First();
        var cluster = new List<ZDO>();
        var foundNetworkIds = new HashSet<string>();
        var pending = new Queue<ZDO>();

        pending.Enqueue(root);
        unvisited.Remove(root);

        // 1. Gather all ZDOs in the cluster and any persisted network IDs
        while (pending.Count > 0)
        {
          var current = pending.Dequeue();
          cluster.Add(current);

          var currentVehicleId = GetVehicleId(current);
          foreach (var other in unvisited.ToList())
          {
            // Fork: power pieces on the same vehicle always share a network, however big the vehicle is.
            if (currentVehicleId != 0 && currentVehicleId == GetVehicleId(other) ||
                (current.GetPosition() - other.GetPosition()).sqrMagnitude <= MaxJoinSqr)
            {
              pending.Enqueue(other);
              unvisited.Remove(other);
            }
          }
        }

        // 2. Determine which network ID to use for this cluster
        // Fork: was a new random Guid on every rebuild and on every peer, so ids changed all the time, peers
        // disagreed, and consumers kept checking a stale network (e.g. a swivel stuck on "Power Required").
        // The id is now derived from the cluster's lowest ZDOID: the same on every peer and stable across rebuilds.
        var networkId = GetDeterministicNetworkId(cluster);

        // 3. Assign the chosen network ID to every ZDO in the cluster
        foreach (var zdo in cluster)
        {
          _zdoToNetworkId[zdo.m_uid] = networkId;
          if (PowerSystemRegistry.TryGetByZdo(zdo, out var networkData))
          {
            networkData.Data.NetworkId = networkId;
          }
          if (zdo.IsOwner())
          {
            ValheimExtensions.SetDelta(zdo, VehicleZdoVars.PowerSystem_NetworkId, networkId);
          }
        }

        // 4. Register the cluster
        _networks[networkId] = cluster;

        // 5. (Optional) Warn if cluster is unusually large
        if (cluster.Count > 0)
        {
          var maxDist = cluster.Max(z => Vector3.Distance(z.GetPosition(), cluster[0].GetPosition()));
          if (maxDist > 250f)
            LoggerProvider.LogWarning($"[PowerZDONetworkManager] Large network {networkId} spans {maxDist:F1} units");
        }
      }

      // Fork: drop display data of networks that no longer exist, so nothing keeps reading a stale supply.
      var staleNetworkIds = PowerNetworkController.PowerNetworkDataInstances.Keys.Where(x => !_networks.ContainsKey(x)).ToList();
      foreach (var staleNetworkId in staleNetworkIds)
      {
        PowerNetworkController.PowerNetworkDataInstances.Remove(staleNetworkId);
      }

      NetworkRebuildLogger();
    }


    public static void NetworkRebuildLogger()
    {
      LoggerProvider.LogDebug($"[PowerZDONetworkManager] Rebuilt {_networks.Count} networks from {PowerSystemRegistry.GetAllZDOs().Count} ZDOs.");

#if DEBUG
      foreach (var keyValuePair in _networks)
      {
        var loggerString = $"[PowerZDONetworkManager] Network {keyValuePair.Key} has {keyValuePair.Value.Count} ZDOs.";
        var nearest = string.Empty;
        keyValuePair.Value.ForEach(zdo =>
        {
          if (zdo == null) return;
          if (!_powerHashToName.TryGetValue(zdo.m_prefab, out var prefabName))
          {
            prefabName = "Unknown";
          }
          if (nearest == string.Empty)
          {
            nearest = $"\nPosition: {zdo.GetPosition()}";
            loggerString += nearest;
          }
          loggerString += $"\n\tPrefabName: <{prefabName}>, Hash: <{zdo.m_prefab}>";
        });
        LoggerProvider.LogDebugDebounced(loggerString);
      }
#endif
    }

    // --- Simulation Data Caching/Rebuild ---

    public static bool TryBuildPowerNetworkSimData(string networkId, out PowerSimulationData simData, bool forceUpdate = false)
    {
      if (!_cachedSimulateData.TryGetValue(networkId, out simData) || forceUpdate)
      {
        if (!Networks.TryGetValue(networkId, out var zdos) || zdos == null)
        {
#if DEBUG
          LoggerProvider.LogDebugDebounced($"networkId: {networkId}, Network not found for zdos");
#endif
          return false;
        }

        BuildPowerNetworkSimData(networkId, zdos);
        simData = _cachedSimulateData[networkId]; // safe: just built
      }

      return simData != null;
    }

    public static void ResetPowerNetworkSimDataCache()
    {
      _cachedSimulateData.Clear();
    }

    public static void BuildPowerNetworkSimData(string networkId, List<ZDO> zdos)
    {
      var simData = new PowerSimulationData();

      // LoggerProvider.LogDev($"[SIM] Rebuilding {networkId} with {zdos.Count} ZDOs");

      foreach (var zdo in zdos)
      {
        var prefab = zdo.GetPrefab();

        if (prefab == PrefabNameHashes.Mechanism_Power_Source_Coal ||
            prefab == PrefabNameHashes.Mechanism_Power_Source_Eitr)
        {
          if (PowerSystemRegistry.TryGetData<PowerSourceData>(zdo, out var source))
            simData.Sources.Add(source);
        }
        else if (prefab == PrefabNameHashes.Mechanism_Power_Storage_Eitr)
        {
          if (PowerSystemRegistry.TryGetData<PowerStorageData>(zdo, out var storage))
            simData.Storages.Add(storage);
        }
        else if (prefab == PrefabNameHashes.Mechanism_Power_Consumer_Swivel || prefab == PrefabNameHashes.Mechanism_Power_Consumer_LandVehicle)
        {
          if (PowerSystemRegistry.TryGetData<PowerConsumerData>(zdo, out var consumer))
            simData.Consumers.Add(consumer);
        }
        else if (prefab == PrefabNameHashes.Mechanism_Power_Conduit_Charge_Plate ||
                 prefab == PrefabNameHashes.Mechanism_Power_Conduit_Drain_Plate)
        {
          if (PowerSystemRegistry.TryGetData<PowerConduitData>(zdo, out var conduit))
          {
            simData.Conduits.Add(conduit);
          }
        }
      }

      _cachedSimulateData[networkId] = simData;
    }
  }
}