using System;
using UnityEngine;
using UnityEngine.UI;
using ValheimVehicles.BepInExConfig;
using ValheimVehicles.Constants;
using ValheimVehicles.Helpers;
using ValheimVehicles.Integrations;
using ValheimVehicles.SharedScripts;
using ValheimVehicles.SharedScripts.UI;
using Zolantris.Shared;
namespace ValheimVehicles.UI;

public class SwivelUIPanelComponentIntegration : SwivelUIPanelComponent
{
  public Action<Text>? OnPanelToggleAction;

  public Unity2dViewStyles buttonStyles = new()
  {
    anchorMin = Vector2.zero,
    anchorMax = Vector2.one,
    position = Vector2.zero,
    width = 150
  };
  public Unity2dViewStyles panelStyles = new()
  {
    width = 500
  };

  public override void OnAwake()
  {
    if (ZNetView.m_forceDisableInit) return;
  }

  public void OnEnable()
  {
    // OnPanelToggleAction += OnPanelToggle;
  }

  public void OnDisable()
  {
    // OnPanelToggleAction -= OnPanelToggle;
    PanelUtil.SetInputBlocked(this, false);
    _wasPanelShown = false;
  }

  protected override void OnDestroy()
  {
    PanelUtil.SetInputBlocked(this, false);
    base.OnDestroy();
  }

  private bool _wasPanelShown;

  /// <summary>
  /// Fork: the panel opened partly off screen, never freed the cursor and could only be closed with its small X.
  /// Now it is moved on screen when it opens, the cursor is freed while it is open, Escape closes it, and
  /// unsaved edits are saved when it closes.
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

    // Fork: guide lines (axes, move path/end, rotation arcs/end) only while this panel is open, using the
    // panel's current (possibly unsaved) values so slider changes show right away.
    if (isShown && _currentSwivel)
    {
      SwivelGuideLines.RequestGuides(_currentSwivel!, _currentPanelConfig);
    }
  }

  public static void Init()
  {
    // Fork: upstream added this to Game.instance.gameObject. SingletonBehaviour.Awake calls DontDestroyOnLoad on
    // its GameObject (and destroys it on duplicates), which must never be the Game object.
    if (!Instance && Game.instance)
    {
      new GameObject("ValheimVehicles_SwivelUIPanel").AddComponent<SwivelUIPanelComponentIntegration>();
    }
  }

  public void TryGetCurrentSwivelIntegration()
  {
    if (!_currentSwivel && Player.m_localPlayer)
    {
      SwivelHelpers.FindAllSwivelsWithinRange(Player.m_localPlayer.transform.position, out _, out _currentSwivel);
    }
  }

  public override void BindTo(SwivelComponent target, bool isToggle = false)
  {
    // fork: base.BindTo reloads the config from the swivel, so save pending edits of the open panel first.
    if (IsEditing && panelRoot != null && panelRoot.activeSelf)
    {
      OnPanelSave();
      SetSavedState();
    }

    if (!target)
    {
      LoggerProvider.LogDebug("No swivel to open this panel");
      Destroy(panelRoot);
      return;
    }

    if (_currentSwivel)
    {
      var swivelComponentIntegration = _currentSwivel as SwivelComponentBridge;
      if (swivelComponentIntegration != null)
      {
        swivelComponentIntegration.prefabConfigSync.Load();
      }
    }

    base.BindTo(target, isToggle);
  }

  public void SyncUIFromPartialConfig(SwivelCustomConfig updated)
  {
    if (_currentSwivel == null) return;
    if (IsEditing) return;

    // Ignore MotionState (readonly)
    var old = _currentPanelConfig;

    if (updated.Mode != old.Mode)
    {
      modeDropdown.value = (int)updated.Mode;
      _currentPanelConfig.Mode = updated.Mode;
      RefreshUI();
    }

    if (!Mathf.Approximately(updated.InterpolationSpeed, old.InterpolationSpeed))
    {
      movementLerpRow.GetComponentInChildren<Slider>().SetValueWithoutNotify(updated.InterpolationSpeed);
      _currentPanelConfig.InterpolationSpeed = updated.InterpolationSpeed;
    }

    if (updated.HingeAxes != old.HingeAxes)
    {
      var toggles = hingeAxisRow.GetComponentsInChildren<Toggle>();
      if (toggles.Length == 3)
      {
        toggles[0].isOn = updated.HingeAxes.HasFlag(HingeAxis.X);
        toggles[1].isOn = updated.HingeAxes.HasFlag(HingeAxis.Y);
        toggles[2].isOn = updated.HingeAxes.HasFlag(HingeAxis.Z);
      }
      _currentPanelConfig.HingeAxes = updated.HingeAxes;
    }

    if (updated.MaxEuler != old.MaxEuler)
    {
      maxXRow.GetComponentInChildren<Slider>().value = updated.MaxEuler.x;
      maxYRow.GetComponentInChildren<Slider>().value = updated.MaxEuler.y;
      maxZRow.GetComponentInChildren<Slider>().value = updated.MaxEuler.z;
      _currentPanelConfig.MaxEuler = updated.MaxEuler;
    }

    if (updated.MovementOffset != old.MovementOffset)
    {
      targetDistanceXRow.GetComponentInChildren<Slider>().value = updated.MovementOffset.x;
      targetDistanceYRow.GetComponentInChildren<Slider>().value = updated.MovementOffset.y;
      targetDistanceZRow.GetComponentInChildren<Slider>().value = updated.MovementOffset.z;
      _currentPanelConfig.MovementOffset = updated.MovementOffset;
    }

    // Optional: update MotionState label visually if needed
    motionStateDropdown.value = (int)updated.MotionState;
    IsEditing = false;
  }


  protected override void OnPanelSave()
  {
    TryGetCurrentSwivelIntegration();
    var swivelComponentIntegration = _currentSwivel as SwivelComponentBridge;
    if (!swivelComponentIntegration || !swivelComponentIntegration.IsNetViewValid()) return;

    // We do not let local overrides of this readonly value.
    var saveConfig = new SwivelCustomConfig();
    saveConfig.ApplyFrom(_currentPanelConfig);

    // overrides/guards for config
    saveConfig.MotionState = swivelComponentIntegration.MotionState;

    if (saveConfig.Mode == SwivelMode.None && modeDropdown.value != (int)SwivelMode.None)
    {
      LoggerProvider.LogWarning("Swivel is in None mode, but the UI does not match. Not saving. This is a bug.");
      return;
    }

    swivelComponentIntegration.prefabConfigSync.Request_CommitConfigChange(saveConfig);
  }

  private const string PanelName = "ValheimVehicles_SwivelPanel";

  public override GameObject CreateUIRoot()
  {
    return PanelUtil.CreateDraggableHideShowPanel(PanelName, VehicleGui.GetVehicleGui().transform, panelStyles, buttonStyles, ModTranslations.GuiShow, ModTranslations.GuiHide, GuiConfig.SwivelPanelLocation);
  }
}