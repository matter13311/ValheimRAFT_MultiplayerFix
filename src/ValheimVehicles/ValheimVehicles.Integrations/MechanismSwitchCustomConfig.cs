// ReSharper disable ArrangeNamespaceBody
// ReSharper disable NamespaceStyle

using System;
using System.Collections.Generic;
using System.Linq;
using ValheimVehicles.Interfaces;
using ValheimVehicles.Shared.Constants;
using ValheimVehicles.SharedScripts.Interfaces;
using ValheimVehicles.Structs;
using ZdoWatcher;

namespace ValheimVehicles.SharedScripts
{
  public class MechanismSwitchCustomConfig : ISerializableConfig<MechanismSwitchCustomConfig, IMechanismSwitchConfig>, IPrefabConfig<MechanismSwitchCustomConfig>, IMechanismSwitchConfig
  {
    public MechanismAction SelectedAction = MechanismAction.None;
    public int TargetSwivelId = 0;
    public SwivelComponent? TargetSwivel;
    // Fork: all linked swivels (persistent ids), TargetSwivelId first.
    public List<int> TargetSwivelIds = new();
    public MechanismSwitchCustomConfig Config => this;

    public void ApplyFrom(IMechanismSwitchConfig component)
    {
      SelectedAction = component.SelectedAction;
      TargetSwivelId = component.TargetSwivel != null && component.TargetSwivel.TryGetComponent(out ZNetView view) && view.GetZDO() != null
        ? ZdoWatchController.Instance.GetOrCreatePersistentID(view.GetZDO())
        : 0;
      TargetSwivel = ResolveSwivel(component.TargetSwivelId);
      TargetSwivelIds = component.TargetSwivelIds != null ? new List<int>(component.TargetSwivelIds) : new List<int>();
      if (TargetSwivelId == 0 && component.TargetSwivelId != 0) TargetSwivelId = component.TargetSwivelId;
      Normalize();
    }

    /// <summary>
    /// Fork: keeps TargetSwivelId (what older versions read) and TargetSwivelIds consistent: no zeros or
    /// duplicates, TargetSwivelId is the first entry.
    /// </summary>
    public void Normalize()
    {
      TargetSwivelIds ??= new List<int>();
      TargetSwivelIds = TargetSwivelIds.Where(x => x != 0).Distinct().ToList();
      if (TargetSwivelId != 0)
      {
        TargetSwivelIds.Remove(TargetSwivelId);
        TargetSwivelIds.Insert(0, TargetSwivelId);
      }
      else if (TargetSwivelIds.Count > 0)
      {
        TargetSwivelId = TargetSwivelIds[0];
      }
    }

    public static string SerializeIds(List<int> ids)
    {
      return string.Join(",", ids);
    }

    public static List<int> ParseIds(string value)
    {
      var result = new List<int>();
      if (string.IsNullOrEmpty(value)) return result;
      foreach (var part in value.Split(','))
      {
        if (int.TryParse(part, out var id) && id != 0) result.Add(id);
      }
      return result;
    }

    public int GetStableHashCode()
    {
      unchecked
      {
        var hash = 17;
        hash = hash * 31 + SelectedAction.GetHashCode();
        hash = hash * 31 + TargetSwivelId;
        foreach (var id in TargetSwivelIds) hash = hash * 31 + id;
        return hash;
      }
    }

    public void ApplyTo(IMechanismSwitchConfig component)
    {
      component.SelectedAction = SelectedAction;
      component.TargetSwivelId = TargetSwivelId;
      component.TargetSwivel = ResolveSwivel(TargetSwivelId);
      component.TargetSwivelIds = new List<int>(TargetSwivelIds);
    }

    public MechanismSwitchCustomConfig Load(ZDO zdo, IMechanismSwitchConfig component, string[]? filterKeys)
    {
      var config = new MechanismSwitchCustomConfig
      {
        SelectedAction = ParseAction(zdo.GetString(VehicleZdoVars.ToggleSwitchAction, nameof(MechanismAction.CommandsHud))),
        TargetSwivelId = zdo.GetInt(VehicleZdoVars.Mechanism_Swivel_TargetId, 0),
        TargetSwivelIds = ParseIds(zdo.GetString(VehicleZdoVars.Mechanism_Swivel_TargetIds, ""))
      };
      // A version without the list (or one that only changed TargetId) keeps working: TargetId leads.
      config.Normalize();
      return config;
    }

    public void Save(ZDO zdo, MechanismSwitchCustomConfig config, string[]? filterKeys)
    {
      zdo.Set(VehicleZdoVars.ToggleSwitchAction, config.SelectedAction.ToString());
      config.Normalize();
      zdo.Set(VehicleZdoVars.Mechanism_Swivel_TargetId, config.TargetSwivelId);
      zdo.Set(VehicleZdoVars.Mechanism_Swivel_TargetIds, SerializeIds(config.TargetSwivelIds));
    }

    public void Serialize(ZPackage pkg)
    {
      pkg.Write((int)SelectedAction);
      pkg.Write(TargetSwivelId);
      // Fork: appended, so older versions (which stop reading after TargetSwivelId) still understand it.
      pkg.Write(SerializeIds(TargetSwivelIds));
    }

    public MechanismSwitchCustomConfig Deserialize(ZPackage pkg)
    {
      pkg.SetPos(0); // Always reset read pointer otherwise we start at end and fail.

      var config = new MechanismSwitchCustomConfig
      {
        SelectedAction = (MechanismAction)pkg.ReadInt(),
        TargetSwivelId = pkg.ReadInt()
      };
      if (pkg.GetPos() < pkg.Size())
      {
        config.TargetSwivelIds = ParseIds(pkg.ReadString());
      }
      config.Normalize();
      return config;
    }

    public static SwivelComponent? ResolveSwivel(int id)
    {
      var netView = ZdoWatchController.Instance.GetInstance(id);
      if (netView == null) return null;
      return netView.GetComponent<SwivelComponent>();
    }

    private static MechanismAction ParseAction(string actionString)
    {
      return Enum.TryParse(actionString, out MechanismAction result) ? result : MechanismAction.CommandsHud;
    }

    MechanismAction IMechanismSwitchConfig.SelectedAction
    {
      get => SelectedAction;
      set => SelectedAction = value;
    }

    int IMechanismSwitchConfig.TargetSwivelId
    {
      get => TargetSwivelId;
      set => TargetSwivelId = value;
    }

    List<int> IMechanismSwitchConfig.TargetSwivelIds
    {
      get => TargetSwivelIds;
      set => TargetSwivelIds = value ?? new List<int>();
    }

    SwivelComponent? IMechanismSwitchConfig.TargetSwivel
    {
      get => ResolveSwivel(TargetSwivelId); // optional caching if needed
      set => TargetSwivelId = value != null && value.TryGetComponent(out ZNetView view) && view.GetZDO() != null
        ? ZdoWatchController.Instance.GetOrCreatePersistentID(view.GetZDO())
        : 0;
    }
  }
}