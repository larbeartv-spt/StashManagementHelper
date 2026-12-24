using System;
using System.Collections.Generic;
using System.Reflection;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StashManagementHelper;

public class SortPanelShowPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
        => AccessTools.DeclaredMethod(typeof(GridSortPanel), nameof(GridSortPanel.Show));

    [PatchPostfix]
    private static void Postfix(GridSortPanel __instance)
    {
        try { StashMenu.AddPanel(__instance); }
        catch (Exception ex) { Plugin.LogErrorOnce("noting a sort button", ex); }
    }
}

/// <summary>Lets Unity drive the menu. Nothing may throw out of this: native code calls it.</summary>
public class StashMenuBehaviour(IntPtr pointer) : MonoBehaviour(pointer)
{
    public void Update()
    {
        try { StashMenu.Update(); }
        catch (Exception ex) { Plugin.LogErrorOnce("the right-click menu", ex); }
    }
}

/// <summary>Right-click the sort button to sort once by value or weight.</summary>
internal static class StashMenu
{
    private const float LoadTimeout = 10f;
    private static readonly List<GridSortPanel> Panels = new();
    private static GameObject _menu;
    private static GridSortPanel _waiting;
    private static float _waitUntil;

    private const int MaxClicksLogged = 20;
    private static int _clicksLogged;

    internal static void AddPanel(GridSortPanel panel)
    {
        Panels.RemoveAll(p => p == null || p.Pointer == panel.Pointer);
        Panels.Add(panel);
    }

    internal static void Update()
    {
        if (_waiting != null)
        {
            var ready = Time.realtimeSinceStartup > _waitUntil;
            try { ready |= TraderPrices.FinishedLoading(); }
            catch (Exception ex)
            {
                ready = true;
                Plugin.LogErrorOnce("loading trader prices", ex);
            }

            if (ready)
            {
                var panel = _waiting;
                _waiting = null;
                Sort(panel, "Value");
            }
        }

        if (_menu != null)
        {
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1)) Close();
            return;
        }

        if (_waiting != null || !Input.GetMouseButtonDown(1)) return;

        Panels.RemoveAll(p => p == null);
        var log = _clicksLogged++ < MaxClicksLogged;
        if (log) Plugin.Logger.LogInfo($"[diag] Right-click: {Panels.Count} sort button(s) known");
        foreach (var panel in Panels)
        {
            if (!panel.isActiveAndEnabled || panel._inProgress || panel._button == null || !panel._button.IsInteractable()) continue;

            var canvas = RootCanvas(panel);
            var camera = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var mouse = Input.mousePosition;
            var at = new Vector2 { x = mouse.x, y = mouse.y };
            var hit = RectTransformUtility.RectangleContainsScreenPoint(panel._button.GetComponent<RectTransform>(), at, camera);
            var applies = SortSession.Applies(panel._item);
            if (log) Plugin.Logger.LogInfo($"[diag]   visible button: under the mouse {hit}, in the stash {applies}");
            if (!hit || !applies) continue;

            Open(panel, canvas, at);
            return;
        }
    }

    private static Canvas RootCanvas(Component component)
    {
        var canvas = component.GetComponentInParent<Canvas>();
        return canvas == null ? null : canvas.rootCanvas;
    }

    private static void Open(GridSortPanel panel, Canvas gameCanvas, Vector2 at)
    {
        var scale = Math.Max(1f, Screen.height / 1080f);
        float width = 200 * scale, row = 30 * scale, pad = 4 * scale;
        var height = row * 2 + pad * 3;

        _menu = new GameObject("SMH_Menu");
        var canvas = _menu.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5000;
        _menu.AddComponent<GraphicRaycaster>();

        // An invisible sheet over the whole screen: clicking away closes the menu.
        var sheet = Box("Sheet", _menu.transform, new Color { a = 0f });
        Fill(sheet);
        OnClick(sheet, Close);

        var box = Box("Menu", _menu.transform, new Color { r = 0.05f, g = 0.05f, b = 0.05f, a = 0.95f });
        Place(box, Math.Min(at.x, Screen.width - width), Math.Max(at.y, height), width, height);

        var gameText = gameCanvas == null ? null : gameCanvas.GetComponentInChildren<TextMeshProUGUI>(true);
        var font = gameText == null ? null : gameText.font;
        AddRow(box, "Sort by trader value", font, pad, -pad, width - pad * 2, row, () =>
        {
            TraderPrices.StartLoading();
            _waitUntil = Time.realtimeSinceStartup + LoadTimeout;
            _waiting = panel;
        });
        AddRow(box, "Sort by item weight", font, pad, -pad * 2 - row, width - pad * 2, row, () => Sort(panel, "Weight"));
        Plugin.Logger.LogInfo("[diag] Opened the sort menu");
    }

    private static void Sort(GridSortPanel panel, string by)
    {
        if (panel == null || !panel.isActiveAndEnabled || panel._inProgress) return;
        SortSession.OneOff = by;
        panel.Sort();
        if (!SortSession.Active) SortSession.OneOff = null;
    }

    private static void Close()
    {
        if (_menu != null) UnityEngine.Object.Destroy(_menu);
        _menu = null;
    }

    private static void AddRow(RectTransform parent, string caption, TMP_FontAsset font, float x, float y, float w, float h, Action action)
    {
        var row = Box(caption, parent, new Color { r = 0.2f, g = 0.2f, b = 0.2f, a = 1f });
        row.anchorMin = new Vector2 { x = 0, y = 1 };
        row.anchorMax = new Vector2 { x = 0, y = 1 };
        Place(row, x, y, w, h);
        OnClick(row, () => { Close(); action(); });

        var label = new GameObject("Label");
        label.AddComponent<RectTransform>();
        label.transform.SetParent(row, false);
        var text = label.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.text = caption;
        text.fontSize = h * 0.5f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color { r = 1, g = 1, b = 1, a = 1 };
        text.raycastTarget = false;
        Fill(text.rectTransform);
    }

    private static RectTransform Box(string name, Transform parent, Color color)
    {
        var box = new GameObject(name);
        var rect = box.AddComponent<RectTransform>();
        box.transform.SetParent(parent, false);
        box.AddComponent<Image>().color = color;
        rect.anchorMin = new Vector2();
        rect.anchorMax = new Vector2();
        return rect;
    }

    private static void Place(RectTransform rect, float x, float y, float w, float h)
    {
        rect.pivot = new Vector2 { x = 0, y = 1 };
        rect.sizeDelta = new Vector2 { x = w, y = h };
        rect.anchoredPosition = new Vector2 { x = x, y = y };
    }

    private static void Fill(RectTransform rect)
    {
        rect.anchorMin = new Vector2();
        rect.anchorMax = new Vector2 { x = 1, y = 1 };
        rect.offsetMin = new Vector2();
        rect.offsetMax = new Vector2();
    }

    private static void OnClick(RectTransform rect, Action action)
    {
        rect.gameObject.AddComponent<Button>().onClick.AddListener((Action)(() =>
        {
            try { action(); }
            catch (Exception ex) { Plugin.Logger.LogError($"[diag] ERROR in the sort menu: {ex}"); }
        }));
    }
}
