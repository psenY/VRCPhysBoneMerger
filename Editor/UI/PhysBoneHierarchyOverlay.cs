#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Dynamics.PhysBone.Components;

namespace PsenY7.VRCPhysBoneMerger
{
    [InitializeOnLoad]
    public static class PhysBoneHierarchyOverlay
    {
        private const string PREF_KEY = "PsenY7.VRCPhysBoneMerger.HierarchyBadges";
        private static bool _isEnabled = true;

        private struct NodeBoneStats
        {
            public int DirectCount;
            public int SubtreeCount;
        }

        private static readonly Dictionary<int, NodeBoneStats> StatsCache = new Dictionary<int, NodeBoneStats>();
        private static bool _isCacheDirty = true;
        private static double _lastRebuildTime;

        private static GUIStyle _directBadgeStyle;
        private static GUIStyle _containerBadgeStyle;

        static PhysBoneHierarchyOverlay()
        {
            _isEnabled = EditorPrefs.GetBool(PREF_KEY, true);
            EditorApplication.hierarchyWindowItemOnGUI += OnHierarchyItemGUI;
            EditorApplication.hierarchyChanged += MarkCacheDirty;
            AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;
        }

        private static void OnBeforeAssemblyReload()
        {
            EditorApplication.hierarchyWindowItemOnGUI -= OnHierarchyItemGUI;
            EditorApplication.hierarchyChanged -= MarkCacheDirty;
            AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;
            StatsCache.Clear();
        }

        public static bool IsEnabled
        {
            get => _isEnabled;
            set
            {
                if (_isEnabled != value)
                {
                    _isEnabled = value;
                    EditorPrefs.SetBool(PREF_KEY, value);
                    MarkCacheDirty();
                    EditorApplication.RepaintHierarchyWindow();
                }
            }
        }

        public static void ToggleHierarchyBadges()
        {
            IsEnabled = !IsEnabled;
        }

        public static void MarkCacheDirty()
        {
            _isCacheDirty = true;
        }

        private static void InitStyles()
        {
            if (_directBadgeStyle == null)
            {
                _directBadgeStyle = new GUIStyle(EditorStyles.miniLabel)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 9,
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = new Color(0.2f, 0.95f, 1f, 1f) }
                };
            }

            if (_containerBadgeStyle == null)
            {
                _containerBadgeStyle = new GUIStyle(EditorStyles.miniLabel)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 9,
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = new Color(0.35f, 1f, 0.7f, 1f) }
                };
            }
        }

        private static void RebuildCacheIfNeeded()
        {
            if (!_isEnabled) return;
            if (!_isCacheDirty && EditorApplication.timeSinceStartup - _lastRebuildTime < 2.5) return;

            StatsCache.Clear();
            _isCacheDirty = false;
            _lastRebuildTime = EditorApplication.timeSinceStartup;

            VRCPhysBone[] allBones;
#if UNITY_2021_2_OR_NEWER
            allBones = Object.FindObjectsByType<VRCPhysBone>(FindObjectsInactive.Include, FindObjectsSortMode.None);
#else
            allBones = Object.FindObjectsOfType<VRCPhysBone>(true);
#endif
            if (allBones == null || allBones.Length == 0) return;

            for (int i = 0; i < allBones.Length; i++)
            {
                var pb = allBones[i];
                if (pb == null) continue;

                var go = pb.gameObject;
                int id = go.GetInstanceID();

                StatsCache.TryGetValue(id, out NodeBoneStats selfStats);
                selfStats.DirectCount++;
                selfStats.SubtreeCount++;
                StatsCache[id] = selfStats;

                Transform parent = go.transform.parent;
                while (parent != null)
                {
                    int pId = parent.gameObject.GetInstanceID();
                    StatsCache.TryGetValue(pId, out NodeBoneStats pStats);
                    pStats.SubtreeCount++;
                    StatsCache[pId] = pStats;
                    parent = parent.parent;
                }
            }
        }

        private static void OnHierarchyItemGUI(int instanceID, Rect selectionRect)
        {
            if (!_isEnabled || Event.current == null || Event.current.type != EventType.Repaint) return;

            RebuildCacheIfNeeded();

            if (!StatsCache.TryGetValue(instanceID, out NodeBoneStats stats)) return;
            if (stats.SubtreeCount <= 0) return;

            InitStyles();

            bool isDirectLeaf = stats.DirectCount > 0 && stats.SubtreeCount == stats.DirectCount;
            string badgeText;
            string tooltip;
            Color bgColor;
            Color borderColor;
            GUIStyle style;

            if (isDirectLeaf)
            {
                badgeText = stats.DirectCount > 1 ? $"PB x{stats.DirectCount}" : "PB";
                tooltip = PhysBoneLocalization.Tr(
                    $"此对象直接挂载了 {stats.DirectCount} 个 PhysBone 组件",
                    $"This GameObject directly has {stats.DirectCount} PhysBone component(s)",
                    $"このオブジェクトには {stats.DirectCount} 個の PhysBone が付いています");
                bgColor = new Color(0.06f, 0.22f, 0.32f, 0.85f);
                borderColor = new Color(0f, 0.85f, 1f, 0.55f);
                style = _directBadgeStyle;
            }
            else
            {
                badgeText = $"PB: {stats.SubtreeCount}";
                tooltip = stats.DirectCount > 0
                    ? PhysBoneLocalization.Tr(
                        $"子层级包含动骨总数: {stats.SubtreeCount} (本对象: {stats.DirectCount})",
                        $"Total subtree PhysBones: {stats.SubtreeCount} (Direct: {stats.DirectCount})",
                        $"配下の PhysBone 合計: {stats.SubtreeCount} (直下: {stats.DirectCount})")
                    : PhysBoneLocalization.Tr(
                        $"子层级包含动骨总数: {stats.SubtreeCount}",
                        $"Total subtree PhysBones: {stats.SubtreeCount}",
                        $"配下の PhysBone 合計: {stats.SubtreeCount}");
                bgColor = new Color(0.08f, 0.22f, 0.16f, 0.85f);
                borderColor = new Color(0.2f, 0.9f, 0.5f, 0.55f);
                style = _containerBadgeStyle;
            }

            float textWidth = style.CalcSize(new GUIContent(badgeText)).x;
            float badgeWidth = textWidth + 8f;
            float badgeHeight = 15f;
            Rect badgeRect = new Rect(
                selectionRect.xMax - badgeWidth - 4f,
                selectionRect.y + (selectionRect.height - badgeHeight) * 0.5f,
                badgeWidth,
                badgeHeight);

            EditorGUI.DrawRect(badgeRect, borderColor);
            EditorGUI.DrawRect(new Rect(badgeRect.x + 1, badgeRect.y + 1, badgeRect.width - 2, badgeRect.height - 2), bgColor);
            GUI.Label(badgeRect, new GUIContent(badgeText, tooltip), style);
        }
    }
}
#endif
