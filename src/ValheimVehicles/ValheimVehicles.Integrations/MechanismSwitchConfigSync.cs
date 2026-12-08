// ReSharper disable ArrangeNamespaceBody
// ReSharper disable NamespaceStyle

using System;
using System.Collections.Generic;
using ValheimVehicles.Components;
using ValheimVehicles.BepInExConfig;
using ValheimVehicles.Helpers;
using ValheimVehicles.SharedScripts;
using ValheimVehicles.SharedScripts.Interfaces;
using ValheimVehicles.Structs;
using ZdoWatcher;

namespace ValheimVehicles.Integrations;

public class MechanismSwitchConfigSync : PrefabConfigSync<MechanismSwitchCustomConfig, IMechanismSwitchConfig>
{
  private void HandleSetSelectedAction(MechanismAction action)
  {
    var config = new MechanismSwitchCustomConfig();
    config.ApplyFrom(Config);
    config.SelectedAction = action;
    // Fork: committed the unchanged Config instead of the copy with the new action.
    CommitConfigChange(config);
  }

  public void HandleSetSelectedSwivelId(int persistentSwivelId)
  {
    var config = new MechanismSwitchCustomConfig();
    config.ApplyFrom(Config);
    config.TargetSwivelId = persistentSwivelId;
    // Fork: setting one swivel replaces the whole list (0 clears it).
    config.TargetSwivelIds = persistentSwivelId != 0 ? new List<int> { persistentSwivelId } : new List<int>();

    CommitConfigChange(config);
  }

  /// <summary>
  /// Fork: link several swivels at once. The first id becomes TargetSwivelId.
  /// </summary>
  public void HandleSetSwivelTargetIds(List<int> ids)
  {
    var config = new MechanismSwitchCustomConfig();
    config.ApplyFrom(Config);
    config.TargetSwivelIds = new List<int>(ids);
    config.TargetSwivelId = ids.Count > 0 ? ids[0] : 0;
    config.Normalize();
    CommitConfigChange(config);
  }

  public void Request_SetSwivelTargetIds(List<int> ids)
  {
    if (!this.IsNetViewValid(out var netView)) return;

    if (netView.IsOwner())
    {
      HandleSetSwivelTargetIds(ids);
    }
    else
    {
      var pkg = new ZPackage();
      pkg.Write(MechanismSwitchCustomConfig.SerializeIds(ids));
      netView.InvokeRPC(netView.GetZDO().GetOwner(), nameof(RPC_SetSwivelTargetIds), pkg);
    }
  }

  private void RPC_SetSwivelTargetIds(long sender, ZPackage pkg)
  {
    if (!this.IsNetViewValid(out var netView) || !netView.IsOwner()) return;
    pkg.SetPos(0);
    HandleSetSwivelTargetIds(MechanismSwitchCustomConfig.ParseIds(pkg.ReadString()));
  }

  public void Request_SetSelectedAction(MechanismAction action)
  {
    if (!this.IsNetViewValid(out var netView)) return;

    if (netView.IsOwner())
    {
      HandleSetSelectedAction(action);
    }
    else
    {
      var pkg = new ZPackage();
      pkg.Write((int)action);
      netView.InvokeRPC(netView.GetZDO().GetOwner(), nameof(RPC_SetSelectedAction), pkg);
    }
  }

  public void Request_SetSwivelTargetId(int persistentSwivelId)
  {
    if (!this.IsNetViewValid(out var netView)) return;

    if (netView.IsOwner())
    {
      HandleSetSelectedSwivelId(persistentSwivelId);
    }
    else
    {
      var pkg = new ZPackage();
      pkg.Write(persistentSwivelId);
      netView.InvokeRPC(netView.GetZDO().GetOwner(), nameof(RPC_SetSwivelTargetId), pkg);
    }
  }

  public void Request_ClearSwivelId()
  {
    Request_SetSwivelTargetId(0);
  }

  private void RPC_SetSelectedAction(long sender, ZPackage pkg)
  {
    if (!this.IsNetViewValid(out var netView)) return;
    if (!netView.IsOwner() || !ZNet.instance.IsServer()) return;

    pkg.SetPos(0);

    var action = (MechanismAction)pkg.ReadInt();
    HandleSetSelectedAction(action);
  }

  private void RPC_SetSwivelTargetId(long sender, ZPackage pkg)
  {
    if (!this.IsNetViewValid(out var netView) || !netView.IsOwner()) return;
    pkg.SetPos(0);

    var persistentSwivelId = pkg.ReadInt();
    HandleSetSelectedSwivelId(persistentSwivelId);
  }

  public override void RegisterRPCListeners()
  {
    base.RegisterRPCListeners();

    rpcHandler?.Register<ZPackage>(nameof(RPC_SetSelectedAction), RPC_SetSelectedAction);
    rpcHandler?.Register<ZPackage>(nameof(RPC_SetSwivelTargetId), RPC_SetSwivelTargetId);
    rpcHandler?.Register<ZPackage>(nameof(RPC_SetSwivelTargetIds), RPC_SetSwivelTargetIds);
  }
}