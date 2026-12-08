using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.UI;
using ValheimVehicles.Components;
using ValheimVehicles.BepInExConfig;
using ValheimVehicles.SharedScripts;
using ValheimVehicles.SharedScripts.UI;
using Zolantris.Shared;
using Logger = Jotunn.Logger;

namespace ValheimVehicles.UI;

public class PanelUtil
{
  public static GameObject CreateBasicPanel(string panelName, bool hasImage)
  {
    // Create root panel object
    var uiElementRoot = new GameObject(panelName, typeof(RectTransform), typeof(Image));

    uiElementRoot.name = panelName;

    // Optionally disable background image
    if (!hasImage)
    {
      var image = uiElementRoot.GetComponent<Image>();
      image.enabled = false;
    }

    // Set transform
    var rect = uiElementRoot.GetComponent<RectTransform>();
    rect.anchorMin = new Vector2(0.5f, 0.5f);
    rect.anchorMax = new Vector2(0.5f, 0.5f);
    rect.pivot = new Vector2(0.5f, 0.5f);
    rect.anchoredPosition = Vector2.zero;
    rect.sizeDelta = new Vector2(600f, 0f); // width fixed, height driven by children

    // Add layout group
    var layout = uiElementRoot.AddComponent<VerticalLayoutGroup>();
    layout.childControlHeight = true;
    layout.childForceExpandHeight = false;
    layout.childControlWidth = true;
    layout.childForceExpandWidth = true;
    layout.spacing = 10f;
    layout.padding = new RectOffset(20, 20, 20, 20);

    // Let the panel grow with its content
    var fitter = uiElementRoot.AddComponent<ContentSizeFitter>();
    fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

    // Clamp panel height to screen height
    var layoutElement = uiElementRoot.AddComponent<LayoutElement>();
    layoutElement.preferredHeight = Mathf.Clamp(Screen.height - 100f, 500, 800f);
    layoutElement.flexibleWidth = 1;
    layoutElement.minWidth = 300;
    layoutElement.preferredWidth = 500;
    layoutElement.flexibleHeight = 0;

    return uiElementRoot;
  }


  private static readonly HashSet<object> InputBlockers = new();

  /// <summary>
  /// Fork: frees the mouse cursor and blocks player input while any owner wants it (like the sail editor).
  /// Counted per owner so two open panels don't unblock each other.
  /// </summary>
  public static void SetInputBlocked(object owner, bool blocked)
  {
    var changed = blocked ? InputBlockers.Add(owner) : InputBlockers.Remove(owner);
    if (changed) GUIManager.BlockInput(InputBlockers.Count > 0);
  }

  /// <summary>
  /// Fork: moves a panel fully onto the screen. Panels are anchored to the bottom-left corner with a centered
  /// pivot, so the default stored position (0.5, 0.5) put most of the panel off screen. A panel that was never
  /// dragged is centered. Works in screen pixels (overlay canvas), so the CanvasScaler doesn't matter.
  /// </summary>
  public static void KeepPanelOnScreen(RectTransform panel, ConfigEntry<Vector2>? windowPosition)
  {
    Canvas.ForceUpdateCanvases();
    LayoutRebuilder.ForceRebuildLayoutImmediate(panel);

    var corners = new Vector3[4];
    panel.GetWorldCorners(corners);
    var min = corners[0];
    var max = corners[2];

    var isUnset = windowPosition == null || Vector2.Distance(windowPosition.Value, new Vector2(0.5f, 0.5f)) < 0.01f;
    var offset = Vector3.zero;
    if (isUnset)
    {
      offset = new Vector3(Screen.width / 2f, Screen.height / 2f) - (min + max) / 2f;
      min += offset;
      max += offset;
    }

    // horizontal: keep the left edge visible if the panel is wider than the screen.
    if (min.x < 0f || max.x - min.x >= Screen.width) offset.x -= min.x;
    else if (max.x > Screen.width) offset.x += Screen.width - max.x;

    // vertical: keep the top edge (close button) visible if the panel is taller than the screen.
    if (max.y > Screen.height || max.y - min.y >= Screen.height) offset.y += Screen.height - max.y;
    else if (min.y < 0f) offset.y -= min.y;

    panel.position += offset;
  }

  public static void OnPanelPositionChange(RectTransform panelTransform, ConfigEntry<Vector2> WindowPosition)
  {
    var anchoredPosition = panelTransform.anchoredPosition;
    WindowPosition.Value = anchoredPosition;
  }

  public static GameObject CreateDraggableHideShowPanel(string panelName, Transform panelParent, Unity2dViewStyles panelStyles, Unity2dViewStyles buttonStyles, string hideText, string showText, ConfigEntry<Vector2> WindowPosition, Action<Text>? onToggle = null, bool isActive = false)
  {
    var panel = CreateBasicPanel(panelName, false);
    var dragWindowExtension = panel.AddComponent<DragWindowControllerExtension>();
    panel.transform.SetParent(panelParent, false);
    panel.GetComponent<Image>().pixelsPerUnitMultiplier = 1f;

    var panelTransform = (RectTransform)panel.transform;
    panelTransform.anchoredPosition = WindowPosition.Value;
    panelTransform.anchorMin = panelStyles.anchorMin;
    panelTransform.anchorMax = panelStyles.anchorMax;

    if (panelStyles.width != null)
    {
      panelTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, panelStyles.width ?? 0);
    }
    if (panelStyles.height != null)
    {
      panelTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, panelStyles.height ?? 0);
    }

    dragWindowExtension.OnDragCalled += (_panelTransform) =>
    {
      OnPanelPositionChange(_panelTransform, WindowPosition);
    };

    ScreenSizeWatcher.OnScreenSizeChanged += (_) =>
    {
      GuiConfig.EnsurePanelInScreenBounds(panelTransform.anchoredPosition, WindowPosition);
      panelTransform.anchoredPosition = WindowPosition.Value;
    };

    // Create the button object above the gui manager. So it can hide itself.
    var buttonObject = GUIManager.Instance.CreateButton(
      isActive ? hideText : showText,
      panel.transform,
      buttonStyles.anchorMin,
      buttonStyles.anchorMax,
      buttonStyles.position,
      buttonStyles.width ?? 150,
      buttonStyles.height ?? 150);
    var buttonLayout = buttonObject.AddComponent<LayoutElement>();
    buttonLayout.flexibleWidth = 150f;
    buttonLayout.flexibleHeight = 0; // Don't stretch vertically
    buttonLayout.preferredHeight = buttonStyles.height ?? 40f; // Set fixed height
    buttonLayout.minHeight = 32f; // Prevent collapsing
    var text = buttonObject.GetComponentInChildren<Text>();
    // Add a listener to the button to close the panel again
    var button = buttonObject.GetComponent<Button>();


    var hasToggle = onToggle != null;


    button.onClick.AddListener(() =>
    {
      if (text == null) return;
      if (hasToggle)
      {
        onToggle?.Invoke(text);
        return;
      }
      // logic for providing a null toggle.
      var nextState = !panel.activeSelf;
      text.text = nextState ? hideText : showText;
      panel.SetActive(nextState);
    });


    return panel;
  }

  public static void ApplyPanelStyle(GameObject editPanel)
  {
    Array.ForEach(editPanel.GetComponentsInChildren<Button>(true),
      delegate(Button b)
      {
        if (b.name.EndsWith("Button")) GUIManager.Instance.ApplyButtonStyle(b);
      });
    Array.ForEach(editPanel.GetComponentsInChildren<InputField>(true),
      delegate(InputField b)
      {
        GUIManager.Instance.ApplyInputFieldStyle(b, 16);
      });
    Array.ForEach(editPanel.GetComponentsInChildren<Text>(true),
      delegate(Text b)
      {
        b.text = Localization.instance.Localize(b.text);
        if (b.name.EndsWith("Label")) GUIManager.Instance.ApplyTextStyle(b);
      });
    Array.ForEach(editPanel.GetComponentsInChildren<Toggle>(true),
      delegate(Toggle b)
      {
        LoggerProvider.LogDev($"PANEL_UTIL CHILD {b.name}");
        if (b.name.EndsWith("Toggle")) GUIManager.Instance.ApplyToogleStyle(b);
      });
    var image = editPanel.GetComponent<Image>();
    image.sprite = GUIManager.Instance.GetSprite("woodpanel_trophys");
    image.type = Image.Type.Sliced;
    image.material = PrefabManager.Cache.GetPrefab<Material>("litpanel");
    image.color = Color.white;
  }
}