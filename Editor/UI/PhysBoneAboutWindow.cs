#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace PsenY7.VRCPhysBoneMerger
{
    public class PhysBoneAboutWindow : EditorWindow
    {
        [MenuItem("Tools/VRC PhysBone Merger", false, 100)]
        public static void Open()
        {
            var win = GetWindow<PhysBoneAboutWindow>(true, "VRC PhysBone Merger", true);
            win.minSize = new Vector2(460, 380);
            win.maxSize = new Vector2(460, 380);
            win.Show();
        }

        public static void AddComponentToSelected()
        {
            var go = Selection.activeGameObject;
            if (go == null)
            {
                EditorUtility.DisplayDialog(
                    PhysBoneLocalization.Tr("提示", "Notice", "通知"),
                    PhysBoneLocalization.Tr("请先在 Hierarchy 中选中 Avatar 根对象！", "Please select your Avatar root GameObject in the Hierarchy first!", "Hierarchy で Avatar ルートを選択してください。"),
                    "OK");
                return;
            }

            var existing = go.GetComponent<PhysBoneAutoMerger>();
            if (existing != null)
            {
                Selection.activeObject = existing;
                EditorGUIUtility.PingObject(existing);
                return;
            }

            if (go.GetComponent<VRCAvatarDescriptor>() == null)
            {
                bool proceed = EditorUtility.DisplayDialog(
                    PhysBoneLocalization.Tr("提示", "Notice", "確認"),
                    PhysBoneLocalization.Tr(
                        $"对象 [{go.name}] 上未检测到 VRCAvatarDescriptor，确定仍要添加组件吗？",
                        $"[{go.name}] does not have a VRCAvatarDescriptor. Add PhysBoneAutoMerger anyway?",
                        $"[{go.name}] に VRCAvatarDescriptor が見つかりません。追加しますか？"),
                    PhysBoneLocalization.Tr("继续添加", "Add Anyway", "追加"),
                    PhysBoneLocalization.Tr("取消", "Cancel", "キャンセル"));
                if (!proceed) return;
            }

            var added = Undo.AddComponent<PhysBoneAutoMerger>(go);
            EditorUtility.SetDirty(go);
            Selection.activeObject = added;
            EditorGUIUtility.PingObject(added);
        }

        private void OnGUI()
        {
            PhysBoneLocalization.DrawLanguageSelector();
            EditorGUILayout.Space(8);

            EditorGUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("VRC PhysBone Merger", EditorStyles.boldLabel);
            GUILayout.Label(
                PhysBoneLocalization.Tr(
                    "非破坏性 VRChat 动骨合并与性能优化工具",
                    "Non-destructive VRChat PhysBone merging & optimization tool",
                    "非破壊 VRChat PhysBone 統合・最適化ツール"),
                EditorStyles.miniLabel);
            GUILayout.Label(
                PhysBoneLocalization.Tr(
                    $"版本: {PhysBonePackageInfo.Version}  |  作者: psenY7  |  协议: GPL-3.0",
                    $"Version: {PhysBonePackageInfo.Version}  |  Author: psenY7  |  License: GPL-3.0",
                    $"バージョン: {PhysBonePackageInfo.Version}  |  作者: psenY7  |  ライセンス: GPL-3.0"),
                EditorStyles.miniLabel);
            EditorGUILayout.LabelField(
                PhysBoneLocalization.Tr(
                    $"NDMF 状态: {(PhysBoneBuildHook.IsNdmfAvailable ? "已检测到 (BuildPhase.Optimizing)" : "未安装 (使用 SDK 回调)")}",
                    $"NDMF Status: {(PhysBoneBuildHook.IsNdmfAvailable ? "Detected (BuildPhase.Optimizing)" : "Not installed (SDK Callback Fallback)")}",
                    $"NDMF 状態: {(PhysBoneBuildHook.IsNdmfAvailable ? "検出済 (BuildPhase.Optimizing)" : "未導入 (SDK コールバック)")}"),
                EditorStyles.miniLabel);
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(8);

            EditorGUILayout.HelpBox(
                PhysBoneLocalization.Tr(
                    "非破坏性工作流:\n\n" +
                    "1. 选中 Avatar 根节点并添加 PhysBone Auto Merger 组件。\n" +
                    "2. 选择预设策略 (推荐 Strict)。\n" +
                    "3. 构建上传 VRChat 时将自动在构建副本上执行零重排合并，自动隔离动画/参数/抓握/约束动骨并遵守 128/256 骨骼限额。",
                    "Non-Destructive Workflow:\n\n" +
                    "1. Select your Avatar root and add [PhysBone Auto Merger].\n" +
                    "2. Pick a strategy preset (Strict recommended).\n" +
                    "3. Build/upload to VRChat. Compatible PhysBones merge automatically with zero reparenting, Animator/parameter/grab/constraint isolation, and 128/256 transform auto-splitting.",
                    "非破壊ワークフロー:\n\n" +
                    "1. Avatar ルートを選択し [PhysBone Auto Merger] を追加します。\n" +
                    "2. 戦略プリセットを選択します (Strict 推奨)。\n" +
                    "3. VRChat ビルド時にアニメ・パラメータ・掴み・制約を安全分離しつつ自動統合します。"),
                MessageType.Info);

            EditorGUILayout.Space(8);

            if (GUILayout.Button(
                PhysBoneLocalization.Tr("为当前选中对象添加合并组件", "Add Auto Merger to Selected Avatar", "選択中のオブジェクトに追加"),
                GUILayout.Height(30)))
            {
                AddComponentToSelected();
            }

            EditorGUILayout.Space(6);

            bool showBadges = PhysBoneHierarchyOverlay.IsEnabled;
            bool newShowBadges = EditorGUILayout.ToggleLeft(
                PhysBoneLocalization.Tr("在 Hierarchy 窗口显示动骨数量徽章", "Show PhysBone Badges in Hierarchy", "Hierarchy に PB バッジを表示"),
                showBadges);
            if (newShowBadges != showBadges)
            {
                PhysBoneHierarchyOverlay.IsEnabled = newShowBadges;
            }

            EditorGUILayout.Space(6);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(PhysBoneLocalization.Tr("GitHub 仓库", "GitHub Repository", "GitHub"), GUILayout.Height(26)))
            {
                Application.OpenURL("https://github.com/psenY/VRCPhysBoneMerger");
            }
            if (GUILayout.Button(PhysBoneLocalization.Tr("VPM / VCC 订阅源", "VPM / VCC Repository", "VPM / VCC"), GUILayout.Height(26)))
            {
                Application.OpenURL("https://psenY.github.io/vpm-repository/");
            }
            GUILayout.EndHorizontal();
        }
    }
}
#endif
