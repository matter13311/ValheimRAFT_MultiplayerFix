using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ValheimVehicles.Components;
using ValheimVehicles.BepInExConfig;
using ValheimVehicles.Constants;
using ValheimVehicles.Helpers;
using ValheimVehicles.SharedScripts;
using ValheimVehicles.SharedScripts.UI;
using ValheimVehicles.UI;
namespace ValheimVehicles.Integrations;

public class MechanismSelectorPanelIntegration : MechanismSelectorPanel
{
  private const string PanelName = "ValheimVehicles_MechanismSelectorPanel";
  public Unity2dViewStyles panelStyles = new()
  {
    width = 500,
    height = 200
  };
  public Unity2dViewStyles buttonStyles = new()
  {
    anchorMin = Vector2.zero,
    anchorMax = Vector2.one,
    position = Vector2.zero,
    width = 150
  };

  public static void Init()
  {
    // Fork: upstream added this to Game.instance.gameObject. SingletonBehaviour.Awake calls DontDestroyOnLoad on
    // its GameObject, which kept the whole Game object (the world) alive after logging out, and a duplicate
    // would have destroyed the Game object.
    if (Instance) return;
    new GameObject("ValheimVehicles_MechanismSelectorPanel").AddComponent<MechanismSelectorPanelIntegration>();
  }

  private bool _wasPanelShown;

  /// <summary>
  /// Fork: same panel fixes as SwivelUIPanelComponentIntegration.Update (on screen, cursor, Escape, save on close).
  /// </summary>
  private void Update()
  {
    var isShown = panelRoot != null && panelRoot.activeInHierarchy;
    if (isShown && !_wasPanelShown)
    {
      PanelUtil.KeepPanelOnScreen((RectTransform)panelRoot.transform, GuiConfig.SwivelPanelLocation);
    }
    if (!isShown && _wasPanelShown && IsEditing)
    {
      OnPanelSave();
      SetSavedState();
    }
    if (isShown != _wasPanelShown)
    {
      PanelUtil.SetInputBlocked(this, isShown);
      _wasPanelShown = isShown;
    }

    if (isShown && Input.GetKeyDown(KeyCode.Escape))
    {
      Hide();
    }

    // Fork: outline every ticked swivel (a cyan box with an arrow above it and a line from the switch) while this
    // panel is open.
    if (isShown && _currentPanelConfig.SelectedAction is MechanismAction.SwivelActivateMode or MechanismAction.SwivelEditMode)
    {
      var switchComponent = mechanismAction as MechanismSwitch;
      var from = switchComponent ? switchComponent!.transform : null;
      foreach (var swivel in GetCheckedSwivels())
      {
        SwivelGuideLines.RequestHighlight(swivel, from);
      }
    }
  }

  private void OnDisable()
  {
    PanelUtil.SetInputBlocked(this, false);
    _wasPanelShown = false;
  }

  protected override void OnDestroy()
  {
    PanelUtil.SetInputBlocked(this, false);
    base.OnDestroy();
  }

  protected override string[] GetActionOptionNames()
  {
    var values = (MechanismAction[])System.Enum.GetValues(typeof(MechanismAction));
    return values.Select(x => MechanismSwitch.GetLocalizedActionText(x) ?? x.ToString()).ToArray();
  }

  protected override void OnPanelSave()
  {
    var mechanismSwitch = mechanismAction as MechanismSwitch;
    if (!mechanismSwitch || !mechanismSwitch.IsNetViewValid()) return;

    // We do not let local overrides of this readonly value.
    var saveConfig = new MechanismSwitchCustomConfig();
    saveConfig.ApplyFrom(_currentPanelConfig);
    mechanismSwitch.SelectedAction = _currentPanelConfig.SelectedAction;
    mechanismSwitch.TargetSwivelId = _currentPanelConfig.TargetSwivelId;
    mechanismSwitch.TargetSwivelIds = new List<int>(saveConfig.TargetSwivelIds);
    mechanismSwitch.TargetSwivel = _currentPanelConfig.TargetSwivel ?? MechanismSwitchCustomConfig.ResolveSwivel(_currentPanelConfig.TargetSwivelId);

    // Fork: no Load() here. When another peer owns the switch the commit goes there by RPC, and loading right away
    // read the old ZDO values back (an unticked swivel came back). The owner loads, then sends RPC_Load to all.
    mechanismSwitch.prefabConfigSync.Request_CommitConfigChange(saveConfig);
  }

  public void SyncUIFromPartialConfig(MechanismSwitch updated)
  {
    if (mechanismAction == null) return;
    if (IsEditing) return;

    if (_currentPanelConfig.SelectedAction != updated.prefabConfigSync.Config.SelectedAction)
    {
      actionDropdown.value = (int)updated.prefabConfigSync.Config.SelectedAction;
      _currentPanelConfig.SelectedAction = updated.prefabConfigSync.Config.SelectedAction;
    }

    // Fork: the swivel dropdown became checkboxes; rebuild them when the linked swivels changed elsewhere.
    var updatedIds = updated.prefabConfigSync.Config.TargetSwivelIds ?? new List<int>();
    if (_currentPanelConfig.TargetSwivelId != updated.prefabConfigSync.Config.TargetSwivelId ||
        !updatedIds.SequenceEqual(_currentPanelConfig.TargetSwivelIds ?? new List<int>()))
    {
      _currentPanelConfig.TargetSwivelId = updated.prefabConfigSync.Config.TargetSwivelId;
      _currentPanelConfig.TargetSwivelIds = new List<int>(updatedIds);
      AddOrUpdateSwivelDropdown();
      HideShowSwivelFinder();
    }

    IsEditing = false;
  }

  public override GameObject CreateUIRoot()
  {
    return PanelUtil.CreateDraggableHideShowPanel(PanelName, VehicleGui.GetVehicleGui().transform, panelStyles, buttonStyles, ModTranslations.GuiShow, ModTranslations.GuiHide, GuiConfig.SwivelPanelLocation);
  }
}