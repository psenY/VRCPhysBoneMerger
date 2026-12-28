#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace PsenY7.VRCPhysBoneMerger
{
    /// <summary>
    /// Non-blocking, batchmode-safe build progress popup.
    /// Avoids Thread.Sleep on Unity's main thread and uses EditorApplication.update instead of fire-and-forget Task.Delay.
    /// </summary>
    public class PhysBoneBuildProgressWindow : EditorWindow
    {
        public static PhysBoneBuildProgressWindow Instance { get; private set; }

        private string _title = "VRC PhysBone Merger";
        private string _currentInfo = string.Empty;
        private float _progress;
        private bool _isDone;
        private double _autoCloseTime;

        private GUIStyle _titleStyle;
        private GUIStyle _pctStyle;
        private GUIStyle _infoStyle;

        public static void ShowProgress(string title, string info, float progress)
        {
            if (Application.isBatchMode) return;

            if (Instance == null)
            {
                Instance = CreateInstance<PhysBoneBuildProgressWindow>();
                Instance.titleContent = new GUIContent("VRC PhysBone Merger Build");
                Instance.minSize = new Vector2(480, 108);
                Instance.maxSize = new Vector2(480, 108);

                var mainPos = EditorGUIUtility.GetMainWindowPosition();
                float x = mainPos.x + (mainPos.width - 480) * 0.5f;
                float y = mainPos.y + 120;
                Instance.position = new Rect(x, y, 480, 108);
                Instance.ShowPopup();
            }

            Instance._title = title;
            Instance._currentInfo = info;
            Instance._progress = Mathf.Clamp01(progress);
            Instance._isDone = false;
            Instance._autoCloseTime = 0;
            Instance.Repaint();
        }

        public static void Finish(int totalOriginal, int mergedCount)
        {
            if (Application.isBatchMode || Instance == null) return;

            int reduced = Mathf.Max(0, totalOriginal - mergedCount);
            Instance._progress = 1f;
            Instance._isDone = true;
            Instance._currentInfo = PhysBoneLocalization.Tr(
                $"构建完成：{totalOriginal} 个动骨压缩为 {mergedCount} 个组件 (消减 {reduced} 个)",
                $"Done: {totalOriginal} PhysBones merged into {mergedCount} components (reduced {reduced})",
                $"完了: {totalOriginal} 個を {mergedCount} 個に統合 (削減 {reduced})");
            Instance._autoCloseTime = EditorApplication.timeSinceStartup + 4.0;
            EditorApplication.update -= OnAutoCloseTick;
            EditorApplication.update += OnAutoCloseTick;
            Instance.Repaint();
        }

        private static void OnAutoCloseTick()
        {
            if (Instance == null)
            {
                EditorApplication.update -= OnAutoCloseTick;
                return;
            }

            if (Instance._isDone && Instance._autoCloseTime > 0 && EditorApplication.timeSinceStartup >= Instance._autoCloseTime)
            {
                EditorApplication.update -= OnAutoCloseTick;
                Instance.Close();
            }
        }

        private void OnDestroy()
        {
            EditorApplication.update -= OnAutoCloseTick;
            if (Instance == this) Instance = null;
        }

        private void EnsureStyles()
        {
            if (_titleStyle == null)
            {
                _titleStyle = new GUIStyle(EditorStyles.boldLabel)
                {
                    fontSize = 13,
                    normal = { textColor = new Color(0.22f, 0.74f, 0.97f) }
                };
            }

            if (_pctStyle == null)
            {
                _pctStyle = new GUIStyle(EditorStyles.boldLabel)
                {
                    fontSize = 13,
                    alignment = TextAnchor.MiddleRight
                };
            }

            if (_infoStyle == null)
            {
                _infoStyle = new GUIStyle(EditorStyles.label)
                {
                    fontSize = 11,
                    normal = { textColor = new Color(0.85f, 0.9f, 0.95f) },
                    wordWrap = false,
                    clipping = TextClipping.Clip
                };
            }
        }

        private void OnGUI()
        {
            EnsureStyles();

            Rect fullRect = new Rect(0, 0, position.width, position.height);
            EditorGUI.DrawRect(fullRect, new Color(0.08f, 0.12f, 0.18f, 1f));

            Color border = new Color(0.22f, 0.74f, 0.97f, 0.8f);
            EditorGUI.DrawRect(new Rect(0, 0, position.width, 1), border);
            EditorGUI.DrawRect(new Rect(0, position.height - 1, position.width, 1), border);
            EditorGUI.DrawRect(new Rect(0, 0, 1, position.height), border);
            EditorGUI.DrawRect(new Rect(position.width - 1, 0, 1, position.height), border);

            GUILayout.BeginArea(new Rect(16, 12, position.width - 32, position.height - 24));

            GUILayout.BeginHorizontal();
            GUILayout.Label(_title, _titleStyle);
            _pctStyle.normal.textColor = _isDone ? new Color(0.2f, 0.9f, 0.4f) : Color.white;
            GUILayout.Label($"{Mathf.RoundToInt(_progress * 100)}%", _pctStyle);

            if (_isDone)
            {
                GUILayout.Space(6);
                if (GUILayout.Button("x", GUILayout.Width(22), GUILayout.Height(18)))
                {
                    Close();
                    return;
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            Rect barBg = GUILayoutUtility.GetRect(position.width - 32, 12);
            EditorGUI.DrawRect(barBg, new Color(0.15f, 0.22f, 0.32f, 1f));
            if (_progress > 0.001f)
            {
                Color fill = _isDone ? new Color(0.15f, 0.75f, 0.4f) : new Color(0.06f, 0.72f, 0.51f);
                EditorGUI.DrawRect(new Rect(barBg.x, barBg.y, barBg.width * _progress, barBg.height), fill);
            }

            GUILayout.Space(6);
            GUILayout.Label(_currentInfo, _infoStyle);

            GUILayout.EndArea();
        }
    }
}
#endif
