using System;
using Il2CppInterop.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace NobodyOrderAutomation;

internal sealed class ShipAllButtonController
{
    private const float HorizontalGap = 24f;
    private const float FallbackWidth = 262f;
    private const float FallbackHeight = 56f;
    private const float PanelDiscoveryIntervalSeconds = 0.25f;
    private const float LayoutRefreshIntervalSeconds = 0.25f;

    private WarehousePanel? _panel;
    private Button? _sourceButton;
    private RectTransform? _sourceRect;
    private Button? _button;
    private GameObject? _buttonObject;
    private RectTransform? _buttonRect;
    private Text? _legacyLabel;
    private TextMeshProUGUI? _tmpLabel;
    private float _statusTextUntil;
    private float _nextPanelDiscoveryAt;
    private float _nextCreationAttemptAt;
    private float _nextLayoutRefreshAt;
    private int _creationFailureCount;
    private bool _templateDeferredLogged;
    private string _lastCreationFailure = string.Empty;

    internal void Tick()
    {
        float now = Time.unscaledTime;
        WarehousePanel? panel = _panel;
        if (!IsPanelVisible(panel))
        {
            if (_panel != null || _buttonObject != null)
            {
                Reset();
            }

            if (now < _nextPanelDiscoveryAt)
            {
                return;
            }

            _nextPanelDiscoveryAt = now + PanelDiscoveryIntervalSeconds;
            panel = UnityEngine.Object.FindObjectOfType<WarehousePanel>();
            if (!IsPanelVisible(panel))
            {
                return;
            }

            _panel = panel;
            _creationFailureCount = 0;
            _nextCreationAttemptAt = now;
            _templateDeferredLogged = false;
            _lastCreationFailure = string.Empty;
        }

        if (!IsButtonAlive())
        {
            if (now < _nextCreationAttemptAt)
            {
                return;
            }

            ClearButtonState();
            if (!TryCreateNativeButton(panel!))
            {
                _creationFailureCount++;
                _nextCreationAttemptAt = now
                    + ShipAllButtonRetryPolicy.GetDelaySeconds(_creationFailureCount);
                return;
            }

            _creationFailureCount = 0;
            _nextCreationAttemptAt = 0f;
            _nextLayoutRefreshAt = now + LayoutRefreshIntervalSeconds;
            _templateDeferredLogged = false;
            _lastCreationFailure = string.Empty;
        }

        if (IsButtonAlive())
        {
            if (now >= _nextLayoutRefreshAt)
            {
                ApplyNativeButtonLayout();
                _nextLayoutRefreshAt = now + LayoutRefreshIntervalSeconds;
            }

            _button!.interactable = OrderAutomationController.FeatureEnabled
                && !OrderAutomationController.BatchActive
                && HasPendingOrders(panel!);

            if (_statusTextUntil > 0f && now >= _statusTextUntil)
            {
                _statusTextUntil = 0f;
                SetButtonText("Ship All");
            }
        }
    }

    internal void ShowBatchResult(BatchProcessResult? result, int snapshotCount)
    {
        string status = result == null
            ? "Stopped"
            : ShipAllButtonFeedback.Resolve(
                result.ConfirmedCount,
                result.InsufficientCount,
                result.RecoverableFailureCount,
                result.FatalFailureCount,
                snapshotCount);
        SetButtonText(status);
        _statusTextUntil = Time.unscaledTime + 2.5f;
    }

    internal void Reset()
    {
        ClearButtonState();
        _panel = null;
        _creationFailureCount = 0;
        _nextCreationAttemptAt = 0f;
        _nextLayoutRefreshAt = 0f;
        _templateDeferredLogged = false;
        _lastCreationFailure = string.Empty;
    }

    private void ClearButtonState()
    {
        if (_buttonObject != null)
        {
            try
            {
                UnityEngine.Object.Destroy(_buttonObject);
            }
            catch
            {
                // The warehouse hierarchy may already have destroyed the clean UI button.
            }
        }

        _sourceButton = null;
        _sourceRect = null;
        _button = null;
        _buttonObject = null;
        _buttonRect = null;
        _legacyLabel = null;
        _tmpLabel = null;
        _statusTextUntil = 0f;
    }

    private bool TryCreateNativeButton(WarehousePanel panel)
    {
        Button? source = panel.closeBtn;
        if (source == null || source.Pointer == IntPtr.Zero || source.gameObject == null)
        {
            if (!_templateDeferredLogged)
            {
                _templateDeferredLogged = true;
                Plugin.ModLog.LogDebug(
                    "Ship All native button deferred until the warehouse close-button template is available.");
            }

            return false;
        }

        GameObject? cleanButton = null;
        string stage = "resolve close button";
        try
        {
            RectTransform? sourceRect = source.GetComponent<RectTransform>();
            Transform? parent = source.transform.parent;
            if (sourceRect == null || parent == null)
            {
                LogCreationFailureOnce(
                    "close button lacks a usable RectTransform or UI parent");
                return false;
            }

            stage = "create clean root";
            cleanButton = new GameObject(
                "NobodyOrderAutomation_ShipAll",
                new[]
                {
                    Il2CppType.Of<RectTransform>(),
                });
            cleanButton.layer = source.gameObject.layer;
            cleanButton.transform.SetParent(parent, false);

            stage = "bind RectTransform";
            Component rawRect = cleanButton.GetComponent(Il2CppType.Of<RectTransform>());
            RectTransform buttonRect = new(rawRect.Pointer);

            stage = "add visual components";
            cleanButton.AddComponent(Il2CppType.Of<CanvasRenderer>());
            Component rawImage = cleanButton.AddComponent(Il2CppType.Of<Image>());
            Component rawButton = cleanButton.AddComponent(Il2CppType.Of<Button>());
            Component rawLayout = cleanButton.AddComponent(Il2CppType.Of<LayoutElement>());
            Image image = new(rawImage.Pointer);
            Button button = new(rawButton.Pointer);
            LayoutElement layoutElement = new(rawLayout.Pointer);

            layoutElement.ignoreLayout = true;

            stage = "copy visual style";
            CopyImageStyle(source, image);
            CopyButtonStyle(source, button, image);
            stage = "create label";
            CreateLabel(cleanButton.transform, source);

            stage = "bind click";
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener((UnityAction)HandleClick);

            _sourceButton = source;
            _sourceRect = sourceRect;
            _buttonObject = cleanButton;
            _button = button;
            _buttonRect = buttonRect;
            ApplyNativeButtonLayout();
            Plugin.ModLog.LogDebug(
                $"Clean Ship All button created beside template={source.gameObject.name}: " +
                $"size=({buttonRect.rect.width:0.##},{buttonRect.rect.height:0.##}), " +
                $"position=({buttonRect.anchoredPosition.x:0.##},{buttonRect.anchoredPosition.y:0.##}).");
            return true;
        }
        catch (Exception exception)
        {
            if (cleanButton != null)
            {
                try
                {
                    UnityEngine.Object.Destroy(cleanButton);
                }
                catch
                {
                    // Preserve the original creation failure in the diagnostic below.
                }
            }

            ClearButtonReferences();
            LogCreationFailureOnce(
                $"during {stage}: {exception.GetType().Name}: {exception.Message}");
            return false;
        }
    }

    private void ClearButtonReferences()
    {
        _sourceButton = null;
        _sourceRect = null;
        _button = null;
        _buttonObject = null;
        _buttonRect = null;
        _legacyLabel = null;
        _tmpLabel = null;
        _statusTextUntil = 0f;
    }

    private void LogCreationFailureOnce(string failure)
    {
        if (string.Equals(_lastCreationFailure, failure, StringComparison.Ordinal))
        {
            return;
        }

        _lastCreationFailure = failure;
        Plugin.ModLog.LogWarning(
            $"Ship All native button creation failed {failure}; creation will be retried.");
    }

    private void ApplyNativeButtonLayout()
    {
        if (_sourceButton == null
            || _sourceButton.Pointer == IntPtr.Zero
            || _sourceRect == null
            || _sourceRect.Pointer == IntPtr.Zero
            || _buttonObject == null
            || _buttonRect == null
            || _buttonRect.Pointer == IntPtr.Zero)
        {
            return;
        }

        if (!_buttonObject.activeSelf)
        {
            _buttonObject.SetActive(true);
        }

        float width = ShipAllButtonLayout.ResolveDimension(_sourceRect.rect.width, FallbackWidth);
        float height = ShipAllButtonLayout.ResolveDimension(_sourceRect.rect.height, FallbackHeight);

        _buttonRect.anchorMin = _sourceRect.anchorMin;
        _buttonRect.anchorMax = _sourceRect.anchorMax;
        _buttonRect.pivot = _sourceRect.pivot;
        _buttonRect.sizeDelta = new Vector2(width, height);
        _buttonRect.localScale = _sourceRect.localScale;
        _buttonRect.localRotation = _sourceRect.localRotation;
        _buttonRect.anchoredPosition = new Vector2(
            ShipAllButtonLayout.ComputeLeftAnchoredX(
                _sourceRect.anchoredPosition.x,
                width,
                HorizontalGap),
            _sourceRect.anchoredPosition.y);
        _buttonRect.SetAsLastSibling();
    }

    private static void CopyImageStyle(Button source, Image destination)
    {
        Component? rawSourceImage = source.GetComponentInChildren(Il2CppType.Of<Image>(), true);
        if (rawSourceImage == null || rawSourceImage.Pointer == IntPtr.Zero)
        {
            destination.color = new Color(0.08f, 0.08f, 0.08f, 0.9f);
            return;
        }

        Image sourceImage = new(rawSourceImage.Pointer);

        destination.sprite = sourceImage.sprite;
        destination.overrideSprite = sourceImage.overrideSprite;
        destination.material = sourceImage.material;
        destination.color = sourceImage.color;
        destination.type = sourceImage.type;
        destination.preserveAspect = sourceImage.preserveAspect;
        destination.raycastTarget = true;
    }

    private static void CopyButtonStyle(Button source, Button destination, Graphic targetGraphic)
    {
        destination.transition = source.transition;
        destination.colors = source.colors;
        destination.spriteState = source.spriteState;
        destination.navigation = source.navigation;
        destination.targetGraphic = targetGraphic;
        destination.interactable = true;
    }

    private void CreateLabel(Transform parent, Button source)
    {
        Component? rawSourceText = source.GetComponentInChildren(Il2CppType.Of<Text>(), true);
        if (rawSourceText != null && rawSourceText.Pointer != IntPtr.Zero)
        {
            CreateLegacyLabel(parent, new Text(rawSourceText.Pointer));
            return;
        }

        Component? rawSourceTmp = source.GetComponentInChildren(Il2CppType.Of<TextMeshProUGUI>(), true);
        if (rawSourceTmp != null && rawSourceTmp.Pointer != IntPtr.Zero)
        {
            CreateTmpLabel(parent, new TextMeshProUGUI(rawSourceTmp.Pointer));
            return;
        }

        CreateLegacyLabel(parent, null);
    }

    private void CreateLegacyLabel(Transform parent, Text? template)
    {
        GameObject labelObject = new GameObject(
            "Label",
            new[]
            {
                Il2CppType.Of<RectTransform>(),
            });
        labelObject.layer = parent.gameObject.layer;
        labelObject.transform.SetParent(parent, false);

        Component rawRect = labelObject.GetComponent(Il2CppType.Of<RectTransform>());
        labelObject.AddComponent(Il2CppType.Of<CanvasRenderer>());
        Component rawText = labelObject.AddComponent(Il2CppType.Of<Text>());
        RectTransform rect = new(rawRect.Pointer);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.zero;

        Text label = new(rawText.Pointer);
        _legacyLabel = label;
        _tmpLabel = null;
        label.text = "Ship All";
        label.raycastTarget = false;
        label.alignment = TextAnchor.MiddleCenter;
        if (template != null)
        {
            label.font = template.font;
            label.fontSize = template.fontSize;
            label.fontStyle = template.fontStyle;
            label.color = template.color;
            label.lineSpacing = template.lineSpacing;
            label.supportRichText = template.supportRichText;
        }
        else
        {
            label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            label.fontSize = 22;
            label.color = Color.white;
        }
    }

    private void CreateTmpLabel(Transform parent, TMP_Text template)
    {
        GameObject labelObject = new GameObject(
            "Label",
            new[]
            {
                Il2CppType.Of<RectTransform>(),
            });
        labelObject.layer = parent.gameObject.layer;
        labelObject.transform.SetParent(parent, false);

        Component rawRect = labelObject.GetComponent(Il2CppType.Of<RectTransform>());
        labelObject.AddComponent(Il2CppType.Of<CanvasRenderer>());
        Component rawText = labelObject.AddComponent(Il2CppType.Of<TextMeshProUGUI>());
        RectTransform rect = new(rawRect.Pointer);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.zero;

        TextMeshProUGUI label = new(rawText.Pointer);
        _legacyLabel = null;
        _tmpLabel = label;
        label.text = "Ship All";
        label.raycastTarget = false;
        label.font = template.font;
        label.fontSize = template.fontSize;
        label.fontStyle = template.fontStyle;
        label.color = template.color;
        label.alignment = TextAlignmentOptions.Center;
    }

    private static void HandleClick()
    {
        OrderAutomationController.TryBeginShipAll();
    }

    private void SetButtonText(string text)
    {
        try
        {
            if (_legacyLabel != null && _legacyLabel.Pointer != IntPtr.Zero)
            {
                _legacyLabel.text = text;
            }
            else if (_tmpLabel != null && _tmpLabel.Pointer != IntPtr.Zero)
            {
                _tmpLabel.text = text;
            }
        }
        catch
        {
            // A closing warehouse may destroy the label between the click and feedback.
        }
    }

    private static bool IsPanelVisible(WarehousePanel? panel)
    {
        if (panel == null || panel.Pointer == IntPtr.Zero)
        {
            return false;
        }

        try
        {
            return panel.gameObject != null && panel.gameObject.activeInHierarchy;
        }
        catch
        {
            return false;
        }
    }

    private static bool HasPendingOrders(WarehousePanel panel)
    {
        try
        {
            return panel.waitOrderList != null && panel.waitOrderList.Count > 0;
        }
        catch
        {
            return false;
        }
    }

    private bool IsButtonAlive()
    {
        return _button != null
            && _button.Pointer != IntPtr.Zero
            && _buttonObject != null
            && _buttonRect != null
            && _buttonRect.Pointer != IntPtr.Zero
            && _sourceButton != null
            && _sourceButton.Pointer != IntPtr.Zero
            && _sourceRect != null
            && _sourceRect.Pointer != IntPtr.Zero;
    }
}
