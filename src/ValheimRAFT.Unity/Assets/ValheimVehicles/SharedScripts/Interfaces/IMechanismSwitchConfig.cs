// ReSharper disable ArrangeNamespaceBody
// ReSharper disable NamespaceStyle

using System.Collections.Generic;

namespace ValheimVehicles.SharedScripts.Interfaces
{
  public interface IMechanismSwitchConfig
  {
    MechanismAction SelectedAction { get; set; }
    SwivelComponent? TargetSwivel { get; set; }
    int TargetSwivelId { get; set; }
    /// <summary>
    /// Fork: every swivel this switch controls (persistent ids), TargetSwivelId first. Empty when none.
    /// </summary>
    List<int> TargetSwivelIds { get; set; }
  }
}