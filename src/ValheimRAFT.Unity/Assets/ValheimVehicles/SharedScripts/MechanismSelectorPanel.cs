// ReSharper disable ArrangeNamespaceBody
// ReSharper disable NamespaceStyle


using Zolantris.Shared;
#if VALHEIM
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ValheimVehicles.SharedScripts.Interfaces;
#endif
namespace ValheimVehicles.SharedScripts.UI
{
  public class MechanismSelectorPanel : SingletonBehaviour<MechanismSelectorPanel>
  {
#if VALHEIM
    [Header("UI Settings")]
    [SerializeField] public float MaxUIWidth = 400f;

    public GameObject panelRoot;
    public GameObject panelContent;
    public bool IsEditing;

    public List<SwivelComponent> nearestSwivels = new();

    internal MechanismSwitchCustomConfig _currentPanelConfig = new();
    private TextMeshProUGUI _saveStatus;
    internal TMP_Dropdown actionDropdown;
    public IMechanismActionSetter? mechanismAction;

    public Action<MechanismAction>? OnSelectedActionChanged;
    public Action<SwivelComponent?>? OnSwivelSelectedChanged;
    internal TMP_Dropdown swivelSelectorDropdown;
    // Fork: one checkbox row per nearby swivel (multi-select) instead of the single swivel dropdown.
    internal readonly List<GameObject> swivelRows = new();
    internal readonly Dictionary<int, Toggle> swivelToggles = new();

    [SerializeField] public SwivelUISharedStyles viewStyles = new();

    public SwivelComponent? SelectedSwivel { get; set; }

    public virtual void BindTo(IMechanismActionSetter mechanismActionSetter, bool isToggle = false)
    {
      // fork: this reloads the config from the switch, so save pending edits of the open panel first.
      if (IsEditing && panelRoot != null && panelRoot.activeSelf)
      {
        OnPanelSave();
      }
      SetSavedState();

      mechanismAction = mechanismActionSetter;
      _currentPanelConfig = new MechanismSwitchCustomConfig();
      _currentPanelConfig.ApplyFrom(mechanismAction);


      var isFirstCreate = !panelRoot;
      if (isFirstCreate)
        CreateUI();

      HideShowSwivelFinder();
      AddOrUpdateSwivelDropdown();

      actionDropdown.SetValueWithoutNotify((int)_currentPanelConfig.SelectedAction);

      if (!isToggle || isFirstCreate) Show();
      else Toggle();
    }

    public void Toggle()
    {
      if (panelRoot == null) return;
      if (!panelRoot.activeSelf) Show();
      else Hide();
    }

    public void Show()
    {
      if (panelRoot == null) CreateUI();
      if (panelRoot == null) return;
      panelRoot.SetActive(true);
    }

    public void Hide()
    {
      if (panelRoot != null) panelRoot.SetActive(false);
    }

    public virtual GameObject CreateUIRoot()
    {
      LoggerProvider.LogWarning("Not implemented");
      return null;
    }

    public void HideShowSwivelFinder()
    {
      if (!panelRoot)
      {
        return;
      }
      var show = _currentPanelConfig.SelectedAction == MechanismAction.SwivelActivateMode || _currentPanelConfig.SelectedAction == MechanismAction.SwivelEditMode;
      if (swivelSelectorDropdown) swivelSelectorDropdown.gameObject.SetActive(show);
      foreach (var row in swivelRows)
      {
        if (row) row.SetActive(show);
      }
    }

    /// <summary>
    /// Fork: a swivel checkbox changed. The first checked swivel (in list order) is the main one.
    /// </summary>
    public void OnSwivelToggled(SwivelComponent swivel, bool isOn)
    {
      if (!swivel) return;
      var id = swivel.SwivelPersistentId;
      if (id == 0) return;
      var ids = _currentPanelConfig.TargetSwivelIds ?? new List<int>();
      if (isOn)
      {
        if (!ids.Contains(id)) ids.Add(id);
      }
      else
      {
        ids.Remove(id);
      }
      _currentPanelConfig.TargetSwivelIds = ids;
      _currentPanelConfig.TargetSwivelId = ids.Count > 0 ? ids[0] : 0;
      _currentPanelConfig.TargetSwivel = ids.Count > 0 ? MechanismSwitchCustomConfig.ResolveSwivel(ids[0]) : null;
      SelectedSwivel = _currentPanelConfig.TargetSwivel;

      UnsetSavedState();
      OnSwivelSelectedChanged?.Invoke(SelectedSwivel);
    }

    /// <summary>
    /// Fork: the swivels currently checked in the panel (loaded ones only).
    /// </summary>
    public List<SwivelComponent> GetCheckedSwivels()
    {
      var result = new List<SwivelComponent>();
      if (_currentPanelConfig.TargetSwivelIds == null) return result;
      foreach (var id in _currentPanelConfig.TargetSwivelIds)
      {
        var swivel = nearestSwivels.FirstOrDefault(x => x && x.SwivelPersistentId == id) ?? MechanismSwitchCustomConfig.ResolveSwivel(id);
        if (swivel) result.Add(swivel!);
      }
      return result;
    }

    public void OnMechanismSwivelSelected(int index)
    {
      // Index has a unset option so it can be +1 nearestSwivels.Count
      if (index < 0 || index > nearestSwivels.Count) return;

      // This is the unset option.
      if (index == 0)
      {
        SelectedSwivel = null;
        _currentPanelConfig.TargetSwivelId = 0;

        UnsetSavedState();
        OnSwivelSelectedChanged?.Invoke(SelectedSwivel);
        return;
      }

      // always 1 less than index.
      SelectedSwivel = nearestSwivels[index - 1];
      if (SelectedSwivel == null)
      {
        return;
      }
      _currentPanelConfig.TargetSwivelId = SelectedSwivel.SwivelPersistentId;

      UnsetSavedState();
      OnSwivelSelectedChanged?.Invoke(SelectedSwivel);
    }

    public string PersistentIdToString(int persistentId)
    {
      return persistentId.ToString();
    }

    public const string unsetSwivelId = "N/A";

    public void AddOrUpdateSwivelDropdown()
    {
      // Fork: replaced by checkboxes (several swivels per switch). The old dropdown is not created any more.
      foreach (var row in swivelRows)
      {
        if (row) Destroy(row);
      }
      swivelRows.Clear();
      swivelToggles.Clear();
      if (mechanismAction == null || !panelContent) return;

      var selfPos = mechanismAction.transform.position;
      nearestSwivels = mechanismAction.GetNearestSwivels().Where(x => x != null).ToList();

      // Linked swivels that are loaded but out of the search range are still listed, so they can be unticked.
      var linkedIds = _currentPanelConfig.TargetSwivelIds ?? new List<int>();
      foreach (var id in linkedIds)
      {
        if (nearestSwivels.Any(x => x && x.SwivelPersistentId == id)) continue;
        var linked = MechanismSwitchCustomConfig.ResolveSwivel(id);
        if (linked) nearestSwivels.Add(linked!);
      }
      nearestSwivels = nearestSwivels.OrderBy(x => Vector3.Distance(selfPos, x.transform.position)).ToList();

      var insertIndex = GetRowSiblingIndex(actionDropdown ? actionDropdown.transform : null) + 1;

      var header = SwivelUIHelpers.AddSectionLabel(panelContent.transform, viewStyles,
        nearestSwivels.Count > 0 ? "Swivels this switch moves (tick one or more):" : "No swivels nearby");
      AddSwivelRow(header, ref insertIndex);

      foreach (var swivel in nearestSwivels)
      {
        var id = swivel.SwivelPersistentId;
        var dist = Vector3.Distance(selfPos, swivel.transform.position);
        var isLinked = linkedIds.Contains(id);
        var label = $"({dist:F1}m) Swivel {PersistentIdToString(id)}, {swivel.Mode}";
        var captured = swivel;
        var row = SwivelUIHelpers.AddToggleRow(panelContent.transform, viewStyles, label, isLinked, on => OnSwivelToggled(captured, on), out var toggle);
        swivelToggles[id] = toggle;
        AddSwivelRow(row, ref insertIndex);
      }

      SelectedSwivel = mechanismAction.TargetSwivel;
    }

    private void AddSwivelRow(GameObject row, ref int insertIndex)
    {
      if (!row) return;
      swivelRows.Add(row);
      if (insertIndex > 0)
      {
        row.transform.SetSiblingIndex(insertIndex);
        insertIndex++;
      }
    }

    /// <summary>
    /// Index of the panelContent child that contains t (so new rows can be placed right after it).
    /// </summary>
    private int GetRowSiblingIndex(Transform? t)
    {
      if (!panelContent || t == null) return -1;
      var content = panelContent.transform;
      while (t != null && t.parent != content)
      {
        t = t.parent;
      }
      return t != null ? t.GetSiblingIndex() : -1;
    }

    /// <summary>
    /// Dropdown names for MechanismAction, in enum order.
    /// </summary>
    protected virtual string[] GetActionOptionNames()
    {
      return Enum.GetNames(typeof(MechanismAction));
    }

    protected virtual void OnPanelSave()
    {
      LoggerProvider.LogInfo("Saving panel. This should not be seen in-game.");
    }

    public virtual void UnsetSavedState()
    {
      IsEditing = true;
      if (_saveStatus) _saveStatus.text = SwivelUIPanelStrings.Save;
    }
    public virtual void SetSavedState()
    {
      IsEditing = false;
      if (_saveStatus) _saveStatus.text = SwivelUIPanelStrings.Saved;
    }

    public void OnActionChanged(int index)
    {
      _currentPanelConfig.SelectedAction = (MechanismAction)index;
      UnsetSavedState();
      CreateUI();
      HideShowSwivelFinder();
    }


    public virtual void CreateUI()
    {
      if (mechanismAction == null)
      {
        LoggerProvider.LogWarning("Failure to bind MechanismPanel correctly. IMechanismAction is null.");
        return;
      }
      if (panelRoot) Destroy(panelRoot);
      if (panelContent) Destroy(panelContent);
      if (actionDropdown) Destroy(actionDropdown);
      if (swivelSelectorDropdown) Destroy(swivelSelectorDropdown);
      swivelRows.Clear();
      swivelToggles.Clear();

      panelRoot = null;
      panelContent = null;
      actionDropdown = null;
      swivelSelectorDropdown = null;

      panelRoot = CreateUIRoot();
      var scrollContainer = SwivelUIHelpers.CreateScrollView(panelRoot.transform, viewStyles, out var scrollRect);
      var viewport = SwivelUIHelpers.CreateViewport(scrollContainer.transform, viewStyles);
      // anchors new Vector2(0, 0), new Vector2(1, 1)
      panelContent = SwivelUIHelpers.CreateContent("Content", viewport.transform, viewStyles, null, null);
      scrollRect.content = panelContent.GetComponent<RectTransform>();

      // fork: the close button was 24x24 and easy to miss.
      SwivelUIHelpers.AddRowWithButton(panelContent.transform, viewStyles, ModTranslations.SharedKey_Mode, "X", 48f, 48f, out _, Hide);

      // fork: option index == enum value; names may be localized by the integration.
      var options = GetActionOptionNames();
      var selectedOptionIndex = Mathf.Clamp((int)_currentPanelConfig.SelectedAction, 0, options.Length - 1);

      actionDropdown = SwivelUIHelpers.AddDropdownRow(panelContent.transform, viewStyles, Localization.instance.Localize("$valheim_vehicles_mechanism_mode_configure"),
        options,
        options[selectedOptionIndex],
        OnActionChanged
      );

      // must always set this value as actionDropdown does not do this.
      actionDropdown.SetValueWithoutNotify(selectedOptionIndex);

      AddOrUpdateSwivelDropdown();

      SwivelUIHelpers.AddRowWithButton(panelContent.transform, viewStyles, null, SwivelUIPanelStrings.Save, 96f, 48f, out _saveStatus, () =>
      {
        OnPanelSave();
        SetSavedState();
      });

      HideShowSwivelFinder();
    }
#endif
  }
}