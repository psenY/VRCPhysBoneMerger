#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace PsenY7.VRCPhysBoneMerger
{
    internal enum Language
    {
        Chinese = 0,
        English = 1,
        Japanese = 2
    }

    internal static class PhysBoneLocalization
    {
        private const string PREF_KEY = "PsenY7.VRCPhysBoneMerger.Language";

        public static Language CurrentLanguage
        {
            get => (Language)Mathf.Clamp(EditorPrefs.GetInt(PREF_KEY, (int)Language.Chinese), 0, 2);
            set => EditorPrefs.SetInt(PREF_KEY, (int)value);
        }

        public static bool IsChinese => CurrentLanguage == Language.Chinese;
        public static bool IsJapanese => CurrentLanguage == Language.Japanese;

        public static string Tr(string zh, string en, string ja = null)
        {
            switch (CurrentLanguage)
            {
                case Language.Japanese:
                    return !string.IsNullOrEmpty(ja) ? ja : en;
                case Language.English:
                    return en;
                case Language.Chinese:
                default:
                    return zh;
            }
        }

        public static bool DrawLanguageSelector()
        {
            Language cur = CurrentLanguage;
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                GUILayout.Label(Tr("语言", "Language", "言語"), EditorStyles.miniLabel, GUILayout.Width(60));
                Language next = (Language)GUILayout.Toolbar((int)cur, new[] { "中文", "EN", "日本語" }, GUILayout.Width(150));
                if (next != cur)
                {
                    CurrentLanguage = next;
                    GUI.FocusControl(null);
                    UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
                    return true;
                }
            }
            return false;
        }
    }

    internal static class PhysBonePackageInfo
    {
        private static string _cachedVersion;

        public static string Version
        {
            get
            {
                if (!string.IsNullOrEmpty(_cachedVersion)) return _cachedVersion;

                try
                {
                    var info = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(PhysBoneAutoMerger).Assembly);
                    if (info != null && !string.IsNullOrEmpty(info.version))
                    {
                        _cachedVersion = "v" + info.version;
                        return _cachedVersion;
                    }
                }
                catch
                {
                    // Fall through to package.json file lookup
                }

                try
                {
                    string[] candidates =
                    {
                        "Packages/pseny7.vrc.physbone-merger/package.json",
                        "Assets/pseny7.vrc.physbone-merger/package.json"
                    };

                    foreach (var path in candidates)
                    {
                        if (System.IO.File.Exists(path))
                        {
                            string json = System.IO.File.ReadAllText(path);
                            var match = System.Text.RegularExpressions.Regex.Match(json, "\"version\"\\s*:\\s*\"([^\"]+)\"");
                            if (match.Success)
                            {
                                _cachedVersion = "v" + match.Groups[1].Value;
                                return _cachedVersion;
                            }
                        }
                    }
                }
                catch
                {
                    // Fall through to default version
                }

                _cachedVersion = "v2.0.0";
                return _cachedVersion;
            }
        }
    }
}
#endif
