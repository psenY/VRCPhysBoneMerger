#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDKBase.Editor;

namespace PsenY7.VRCPhysBoneMerger
{
    /// <summary>
    /// Null-safe, throttled VRChat SDK Control Panel alert banner.
    /// Never throws or leaks exceptions across SDK 3.4..3.10.4 UI changes,
    /// and cleanly disposes its generated Texture2D on assembly reload.
    /// </summary>
    [InitializeOnLoad]
    public static class PhysBoneSdkAlertsHook
    {
        private static VisualElement _alertRowElement;
        private static Label _alertTextLabel;
        private static Texture2D _infoBadgeTexture;
        private static double _lastCheckTime;
        private static double _checkInterval = 1.0;
        private static double _lastScanTime;
        private static bool _scanDirty = true;
        private static string _cachedMessage = string.Empty;
        private static bool _hasActiveMerger;
        private static bool _hookFailed;

        static PhysBoneSdkAlertsHook()
        {
            if (Application.isBatchMode) return;

            try
            {
                VRCSdkControlPanel.OnSdkPanelEnable += OnSdkPanelEnabled;
                EditorApplication.update += OnEditorUpdate;
                EditorApplication.hierarchyChanged += MarkScanDirty;
                AssemblyReloadEvents.beforeAssemblyReload += Cleanup;
            }
            catch (Exception ex)
            {
                _hookFailed = true;
                Debug.LogWarning($"[VRC PhysBone Merger] SDK panel alert hook disabled: {ex.Message}");
            }
        }

        private static void Cleanup()
        {
            try
            {
                VRCSdkControlPanel.OnSdkPanelEnable -= OnSdkPanelEnabled;
                EditorApplication.update -= OnEditorUpdate;
                EditorApplication.hierarchyChanged -= MarkScanDirty;
                AssemblyReloadEvents.beforeAssemblyReload -= Cleanup;
            }
            catch
            {
                // Ignore teardown errors
            }

            if (_alertRowElement != null)
            {
                try { _alertRowElement.RemoveFromHierarchy(); } catch { }
                _alertRowElement = null;
            }
            _alertTextLabel = null;

            if (_infoBadgeTexture != null)
            {
                UnityEngine.Object.DestroyImmediate(_infoBadgeTexture);
                _infoBadgeTexture = null;
            }
        }

        private static void MarkScanDirty()
        {
            _scanDirty = true;
        }

        private static void OnSdkPanelEnabled(object sender, EventArgs e)
        {
            _scanDirty = true;
            _checkInterval = 1.0;
            EditorApplication.delayCall += SafeTryAttachBanner;
        }

        private static void OnEditorUpdate()
        {
            if (_hookFailed) return;
            double now = EditorApplication.timeSinceStartup;
            if (now - _lastCheckTime < _checkInterval) return;
            _lastCheckTime = now;

            SafeTryAttachBanner();
            if (_alertRowElement != null && (_scanDirty || now - _lastScanTime >= 5.0))
            {
                SafeRefreshAlertText(now);
            }
        }

        private static void SafeTryAttachBanner()
        {
            try
            {
                var windows = Resources.FindObjectsOfTypeAll<VRCSdkControlPanel>();
                if (windows == null || windows.Length == 0)
                {
                    _alertRowElement = null;
                    _alertTextLabel = null;
                    _checkInterval = 1.0;
                    return;
                }

                var panel = windows[0];
                if (panel == null || panel.rootVisualElement == null) return;

                VisualElement targetContainer = FindReviewAlertsContainer(panel.rootVisualElement);
                if (targetContainer == null)
                {
                    // Exponential backoff while user is on non-Builder tabs (Auth/Settings)
                    _checkInterval = Math.Min(5.0, _checkInterval * 1.5);
                    return;
                }

                _checkInterval = 1.0;

                if (_alertRowElement != null && _alertRowElement.parent != targetContainer)
                {
                    _alertRowElement.RemoveFromHierarchy();
                    _alertRowElement = null;
                    _alertTextLabel = null;
                }

                if (_alertRowElement == null)
                {
                    _alertRowElement = CreateUnifiedAlertBanner();
                    if (targetContainer.childCount > 0)
                        targetContainer.Insert(0, _alertRowElement);
                    else
                        targetContainer.Add(_alertRowElement);
                    _scanDirty = true;
                }
            }
            catch (Exception ex)
            {
                // Disable gracefully if VRChat SDK panel internals change
                _hookFailed = true;
                Debug.LogWarning($"[VRC PhysBone Merger] Disabled SDK Control Panel banner: {ex.Message}");
            }
        }

        private static VisualElement FindReviewAlertsContainer(VisualElement root)
        {
            if (root == null) return null;

            var allElements = root.Query<VisualElement>().ToList();
            VisualElement alertsHeader = null;

            for (int i = 0; i < allElements.Count; i++)
            {
                var el = allElements[i];
                if (el == null) continue;

                if (el is Foldout fo && !string.IsNullOrEmpty(fo.text) && fo.text.Contains("Review Any Alerts"))
                {
                    return fo.contentContainer ?? fo;
                }

                if (el is TextElement te && !string.IsNullOrEmpty(te.text) && te.text.Contains("Review Any Alerts"))
                {
                    alertsHeader = el;
                    break;
                }
            }

            if (alertsHeader != null)
            {
                var parent = alertsHeader.parent;
                while (parent != null)
                {
                    var container = parent.Q<ScrollView>() ?? parent.Q(className: "unity-foldout__content");
                    if (container != null) return container;

                    if (parent.childCount > 1 && parent != root) return parent;
                    parent = parent.parent;
                }
            }

            return null;
        }

        private static VisualElement CreateUnifiedAlertBanner()
        {
            var banner = new VisualElement();
            banner.style.flexDirection = FlexDirection.Row;
            banner.style.minHeight = 40;
            banner.style.marginTop = 2;
            banner.style.marginBottom = 4;
            banner.style.alignItems = Align.Center;
            banner.style.backgroundColor = new Color(0.18f, 0.18f, 0.18f, 1f);
            banner.style.borderTopWidth = 1;
            banner.style.borderBottomWidth = 1;
            banner.style.borderLeftWidth = 1;
            banner.style.borderRightWidth = 1;
            var borderColor = new Color(0.12f, 0.12f, 0.12f, 1f);
            banner.style.borderTopColor = borderColor;
            banner.style.borderBottomColor = borderColor;
            banner.style.borderLeftColor = borderColor;
            banner.style.borderRightColor = borderColor;
            banner.style.borderTopLeftRadius = 3;
            banner.style.borderTopRightRadius = 3;
            banner.style.borderBottomLeftRadius = 3;
            banner.style.borderBottomRightRadius = 3;
            banner.style.paddingLeft = 10;
            banner.style.paddingRight = 10;
            banner.style.paddingTop = 6;
            banner.style.paddingBottom = 6;
            banner.RegisterCallback<ClickEvent>(evt => OnSelectButtonClicked());

            if (_infoBadgeTexture == null)
            {
                _infoBadgeTexture = CreateBlueInfoBadge();
            }

            var iconImage = new Image
            {
                image = _infoBadgeTexture
            };
            iconImage.style.width = 24;
            iconImage.style.height = 24;
            iconImage.style.minWidth = 24;
            iconImage.style.minHeight = 24;
            iconImage.style.marginRight = 10;
            iconImage.style.flexShrink = 0;
            banner.Add(iconImage);

            _alertTextLabel = new Label("PhysBone Auto Merger: Ready");
            _alertTextLabel.style.flexGrow = 1;
            _alertTextLabel.style.flexShrink = 1;
            _alertTextLabel.style.whiteSpace = WhiteSpace.Normal;
            _alertTextLabel.style.fontSize = 11;
            _alertTextLabel.style.color = new Color(0.88f, 0.88f, 0.88f, 1f);
            _alertTextLabel.style.unityTextAlign = TextAnchor.MiddleLeft;
            banner.Add(_alertTextLabel);

            return banner;
        }

        private static Texture2D CreateBlueInfoBadge()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave
            };

            Color transparent = new Color(0, 0, 0, 0);
            Color blue = new Color(0.08f, 0.58f, 0.92f, 1f);
            Color white = Color.white;
            float center = size / 2f;
            float radius = size * 0.44f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(center, center));
                    tex.SetPixel(x, y, dist <= radius
                        ? new Color(blue.r, blue.g, blue.b, Mathf.Clamp01(radius - dist + 0.5f))
                        : transparent);
                }
            }

            int centerX = size / 2;
            for (int y = (int)(size * 0.69f) - 2; y <= (int)(size * 0.69f) + 2; y++)
                for (int x = centerX - 2; x <= centerX + 2; x++)
                    tex.SetPixel(x, y, white);

            for (int y = (int)(size * 0.27f); y <= (int)(size * 0.53f); y++)
                for (int x = centerX - 2; x < centerX + 2; x++)
                    tex.SetPixel(x, y, white);

            tex.Apply();
            return tex;
        }

        private static void SafeRefreshAlertText(double now)
        {
            _scanDirty = false;
            _lastScanTime = now;

            if (_alertTextLabel == null || _alertRowElement == null) return;

            try
            {
                var autoMergers = UnityEngine.Object.FindObjectsOfType<PhysBoneAutoMerger>();
                PhysBoneAutoMerger activeMerger = null;
                if (autoMergers != null)
                {
                    for (int i = 0; i < autoMergers.Length; i++)
                    {
                        if (autoMergers[i] != null && autoMergers[i].gameObject.activeInHierarchy && autoMergers[i].EnabledOnUpload)
                        {
                            activeMerger = autoMergers[i];
                            break;
                        }
                    }
                }

                _hasActiveMerger = activeMerger != null;
                _alertRowElement.style.display = _hasActiveMerger ? DisplayStyle.Flex : DisplayStyle.None;
                if (!_hasActiveMerger) return;

                GameObject avatarRoot = activeMerger.transform.root != null
                    ? activeMerger.transform.root.gameObject
                    : activeMerger.gameObject;
                var scan = PhysBoneMergeEngine.ScanDetailed(avatarRoot, MergeSettings.FromComponent(activeMerger));
                var stats = PhysBonePerformanceCalculator.Evaluate(avatarRoot, scan.Clusters);

                _cachedMessage = PhysBoneLocalization.Tr(
                    $"PhysBone 动骨自动合并: {stats.Pc.CurrentComponents} -> 预计 {stats.Pc.PredictedComponents} 个组件 (消减 {stats.ReducedBoneCount}，策略: {activeMerger.Strategy}, PC: {stats.Pc.PredictedRank}, Quest: {stats.Quest.PredictedRank})",
                    $"PhysBone Auto Merger: {stats.Pc.CurrentComponents} -> ~{stats.Pc.PredictedComponents} components (reduced {stats.ReducedBoneCount}, Strategy: {activeMerger.Strategy}, PC: {stats.Pc.PredictedRank}, Quest: {stats.Quest.PredictedRank})",
                    $"PhysBone 自動統合: {stats.Pc.CurrentComponents} -> 約 {stats.Pc.PredictedComponents} 個 (削減 {stats.ReducedBoneCount}, 戦略: {activeMerger.Strategy}, PC: {stats.Pc.PredictedRank}, Quest: {stats.Quest.PredictedRank})");

                _alertTextLabel.text = _cachedMessage;
            }
            catch (Exception ex)
            {
                _alertTextLabel.text = $"PhysBone Auto Merger: Preview unavailable ({ex.Message})";
            }
        }

        private static void OnSelectButtonClicked()
        {
            try
            {
                var autoMergers = UnityEngine.Object.FindObjectsOfType<PhysBoneAutoMerger>();
                if (autoMergers == null) return;
                for (int i = 0; i < autoMergers.Length; i++)
                {
                    if (autoMergers[i] != null && autoMergers[i].gameObject.activeInHierarchy)
                    {
                        Selection.activeGameObject = autoMergers[i].gameObject;
                        EditorGUIUtility.PingObject(autoMergers[i]);
                        return;
                    }
                }
            }
            catch
            {
                // Ignore selection failure
            }
        }
    }
}
#endif
