#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

namespace PsenY7.VRCPhysBoneMerger
{
    [CustomEditor(typeof(PhysBoneAutoMerger))]
    [CanEditMultipleObjects]
    public class PhysBoneAutoMergerEditor : Editor
    {
        private SerializedProperty _enabledProp;
        private SerializedProperty _strategyProp;
        private SerializedProperty _numTolProp;
        private SerializedProperty _curveTolProp;
        private SerializedProperty _ignoreLimitsProp;
        private SerializedProperty _ignoreEndpointProp;
        private SerializedProperty _ignoreCurvesProp;
        private SerializedProperty _dedupCollidersProp;
        private SerializedProperty _excludeTransformsProp;
        private SerializedProperty _maxTransformsProp;
        private SerializedProperty _isolateAnimatedProp;
        private SerializedProperty _isolateParameterizedProp;
        private SerializedProperty _isolateSidesProp;
        private SerializedProperty _allowDisjointCollidersProp;
        private SerializedProperty _allowRootPromotionWithCurvesProp;
        private SerializedProperty _mergeInPlayModeProp;

        private bool _showAdvanced;
        private ScanResult _cachedScan;
        private PerformanceStats _cachedStats;
        private string _lastPreviewError;
        private double _lastScanTime = -100;
        private bool _previewDirty = true;

        private void OnEnable()
        {
            _enabledProp = serializedObject.FindProperty("EnabledOnUpload");
            _strategyProp = serializedObject.FindProperty("Strategy");
            _numTolProp = serializedObject.FindProperty("NumericTolerance");
            _curveTolProp = serializedObject.FindProperty("CurveTolerance");
            _ignoreLimitsProp = serializedObject.FindProperty("IgnoreLimitsRotation");
            _ignoreEndpointProp = serializedObject.FindProperty("IgnoreEndpointPosition");
            _ignoreCurvesProp = serializedObject.FindProperty("IgnoreCurves");
            _dedupCollidersProp = serializedObject.FindProperty("DeduplicateColliders");
            _excludeTransformsProp = serializedObject.FindProperty("ExcludeTransforms");
            _maxTransformsProp = serializedObject.FindProperty("MaxTransformsPerComponent");
            _isolateAnimatedProp = serializedObject.FindProperty("IsolateAnimatedPhysBones");
            _isolateParameterizedProp = serializedObject.FindProperty("IsolateParameterizedPhysBones");
            _isolateSidesProp = serializedObject.FindProperty("IsolateSidesByName");
            _allowDisjointCollidersProp = serializedObject.FindProperty("AllowDisjointColliders");
            _allowRootPromotionWithCurvesProp = serializedObject.FindProperty("AllowRootPromotionWithCurves");
            _mergeInPlayModeProp = serializedObject.FindProperty("MergeInPlayMode");

            _previewDirty = true;
            EditorApplication.hierarchyChanged += MarkPreviewDirty;
        }

        private void OnDisable()
        {
            EditorApplication.hierarchyChanged -= MarkPreviewDirty;
        }

        private void MarkPreviewDirty()
        {
            _previewDirty = true;
        }

        public override void OnInspectorGUI()
        {
            if (PhysBoneLocalization.DrawLanguageSelector())
            {
                Repaint();
            }

            string pipelineLabel = PhysBoneBuildHook.IsNdmfAvailable
                ? PhysBoneLocalization.Tr("NDMF Optimizing 阶段 (已检测)", "NDMF BuildPhase.Optimizing (Detected)", "NDMF Optimizing フェーズ (検出済)")
                : PhysBoneLocalization.Tr("VRChat SDK 回调 (Order 999999)", "VRChat SDK Callback Fallback (Order 999999)", "VRChat SDK コールバック (Order 999999)");

            EditorGUILayout.Space(4);
            EditorGUILayout.HelpBox(
                PhysBoneLocalization.Tr(
                    $"非破坏性动骨合并 ({PhysBonePackageInfo.Version})\n执行管线: {pipelineLabel}\n\n不会修改源 Prefab 或骨骼层级路径，仅在构建副本上安全合并兼容动骨。",
                    $"Non-Destructive PhysBone Merger ({PhysBonePackageInfo.Version})\nPipeline: {pipelineLabel}\n\nSource prefabs and bone hierarchy paths remain untouched. Merging runs safely on the build copy with zero reparenting.",
                    $"非破壊 PhysBone 統合 ({PhysBonePackageInfo.Version})\nパイプライン: {pipelineLabel}\n\n元のプレハブやボーンパスを変更せず、ビルドコピー上で安全に統合します。"),
                MessageType.Info);

            EditorGUILayout.Space(6);
            serializedObject.Update();

            EditorGUI.BeginChangeCheck();

            if (_enabledProp != null)
            {
                EditorGUILayout.PropertyField(
                    _enabledProp,
                    new GUIContent(PhysBoneLocalization.Tr("上传时自动合并动骨", "Auto Merge on Build/Upload", "ビルド/アップロード時に自動統合")));
            }

            EditorGUILayout.Space(4);

            if (_strategyProp != null)
            {
                GUIContent[] labels =
                {
                    new GUIContent(PhysBoneLocalization.Tr("UltraStrict 极限无损", "UltraStrict (Lossless)", "UltraStrict (完全無損失)")),
                    new GUIContent(PhysBoneLocalization.Tr("Strict 严格零风险 (推荐)", "Strict (Recommended)", "Strict (推奨)")),
                    new GUIContent(PhysBoneLocalization.Tr("Balanced 平衡优化", "Balanced", "Balanced (バランス)")),
                    new GUIContent(PhysBoneLocalization.Tr("Aggressive 激进压缩", "Aggressive", "Aggressive (積極的)")),
                    new GUIContent(PhysBoneLocalization.Tr("Custom 自定义", "Custom", "Custom (カスタム)"))
                };

                EditorGUI.showMixedValue = _strategyProp.hasMultipleDifferentValues;
                EditorGUI.BeginChangeCheck();
                int nextStrategy = EditorGUILayout.Popup(
                    new GUIContent(PhysBoneLocalization.Tr("合并策略", "Merge Strategy", "統合戦略")),
                    _strategyProp.enumValueIndex,
                    labels);
                if (EditorGUI.EndChangeCheck())
                {
                    _strategyProp.enumValueIndex = nextStrategy;
                }
                EditorGUI.showMixedValue = false;

                if (!_strategyProp.hasMultipleDifferentValues &&
                    _strategyProp.enumValueIndex == (int)PhysBoneAutoMerger.MergeStrategy.Custom)
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.PropertyField(_numTolProp, new GUIContent(PhysBoneLocalization.Tr("数值容差", "Numeric Tolerance", "数値許容誤差")));
                    EditorGUILayout.PropertyField(_curveTolProp, new GUIContent(PhysBoneLocalization.Tr("曲线容差", "Curve Tolerance", "カーブ許容誤差")));
                    EditorGUILayout.PropertyField(_ignoreLimitsProp, new GUIContent(PhysBoneLocalization.Tr("忽略限位旋转", "Ignore Limits Rotation", "回転制限を無視")));
                    EditorGUILayout.PropertyField(_ignoreEndpointProp, new GUIContent(PhysBoneLocalization.Tr("忽略终点偏移", "Ignore Endpoint Position", "Endpoint Position を無視")));
                    EditorGUILayout.PropertyField(_ignoreCurvesProp, new GUIContent(PhysBoneLocalization.Tr("忽略曲线差异", "Ignore Curves", "カーブ差異を無視")));
                    EditorGUI.indentLevel--;
                }
            }

            EditorGUILayout.PropertyField(
                _dedupCollidersProp,
                new GUIContent(PhysBoneLocalization.Tr("自动去重碰撞体", "Deduplicate Colliders", "コライダー重複排除")));

            EditorGUILayout.PropertyField(
                _excludeTransformsProp,
                new GUIContent(PhysBoneLocalization.Tr("排除列表 (不合并的骨骼/衣物)", "Exclude Transforms", "除外 Transform リスト")),
                true);

            EditorGUILayout.Space(4);
            _showAdvanced = EditorGUILayout.Foldout(
                _showAdvanced,
                PhysBoneLocalization.Tr("高级安全与拆分选项", "Advanced Safety & Split Settings", "高度な安全性と分割設定"),
                true);
            if (_showAdvanced)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(_maxTransformsProp, new GUIContent(PhysBoneLocalization.Tr("单组件最大骨骼数 (16-256)", "Max Transforms / Component", "最大 Transform 数")));
                EditorGUILayout.PropertyField(_isolateAnimatedProp, new GUIContent(PhysBoneLocalization.Tr("隔离动画驱动的动骨", "Isolate Animated PhysBones", "アニメ駆動 PB を分離")));
                EditorGUILayout.PropertyField(_isolateParameterizedProp, new GUIContent(PhysBoneLocalization.Tr("隔离含参数动骨", "Isolate Parameterized PhysBones", "パラメータ付き PB を分離")));
                EditorGUILayout.PropertyField(_isolateSidesProp, new GUIContent(PhysBoneLocalization.Tr("方向限位时按 L/R 名称隔离", "Isolate L/R Names (Directional Limits)", "方向制限時の L/R 分離")));
                EditorGUILayout.PropertyField(_allowDisjointCollidersProp, new GUIContent(PhysBoneLocalization.Tr("允许合并不同碰撞体集合", "Allow Disjoint Colliders", "異なるコライダー集合の統合を許可")));
                EditorGUILayout.PropertyField(_allowRootPromotionWithCurvesProp, new GUIContent(PhysBoneLocalization.Tr("允许含非常量曲线动骨合并", "Allow Non-Constant Curves", "非定数カーブ付き統合を許可")));
                EditorGUILayout.PropertyField(_mergeInPlayModeProp, new GUIContent(PhysBoneLocalization.Tr("无 NDMF 时在 Play 模式合并", "Merge in Play Mode (No NDMF)", "Play モードで統合 (NDMF 無し)")));
                EditorGUI.indentLevel--;
            }

            if (EditorGUI.EndChangeCheck())
            {
                _previewDirty = true;
            }

            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.Space(4);
            bool showBadges = PhysBoneHierarchyOverlay.IsEnabled;
            bool newShowBadges = EditorGUILayout.ToggleLeft(
                PhysBoneLocalization.Tr("在 Hierarchy 窗口显示动骨数量徽章", "Show PhysBone Badges in Hierarchy", "Hierarchy に PB バッジを表示"),
                showBadges);
            if (newShowBadges != showBadges)
            {
                PhysBoneHierarchyOverlay.IsEnabled = newShowBadges;
            }

            // Cached Real-time Preview (single selection only)
            if (targets.Length == 1 && target is PhysBoneAutoMerger merger && merger != null && merger.gameObject != null)
            {
                DrawPreviewDashboard(merger);
            }
            else if (targets.Length > 1)
            {
                EditorGUILayout.Space(6);
                EditorGUILayout.HelpBox(
                    PhysBoneLocalization.Tr("多选编辑模式下已隐藏单模型性能预览。", "Preview hidden during multi-object editing.", "複数選択時はプレビューを非表示にします。"),
                    MessageType.None);
            }
        }

        private void DrawPreviewDashboard(PhysBoneAutoMerger merger)
        {
            EditorGUILayout.Space(8);
            bool shouldRefresh = _previewDirty || (EditorApplication.timeSinceStartup - _lastScanTime > 3.0);
            if (shouldRefresh && Event.current.type == EventType.Layout)
            {
                RefreshPreview(merger);
            }

            EditorGUILayout.BeginVertical(GUI.skin.box);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(
                    PhysBoneLocalization.Tr("实时性能与评级预览 (PC / Quest)", "Performance Rank Preview (PC / Quest)", "パフォーマンス予測 (PC / Quest)"),
                    EditorStyles.boldLabel);
                if (GUILayout.Button(PhysBoneLocalization.Tr("刷新", "Refresh", "更新"), GUILayout.Width(54)))
                {
                    RefreshPreview(merger);
                }
            }

            if (!string.IsNullOrEmpty(_lastPreviewError))
            {
                EditorGUILayout.HelpBox(_lastPreviewError, MessageType.Warning);
            }
            else if (_cachedStats != null && _cachedScan != null)
            {
                var pc = _cachedStats.Pc;
                var quest = _cachedStats.Quest;

                EditorGUILayout.LabelField(
                    PhysBoneLocalization.Tr(
                        $"组件数量: {pc.CurrentComponents} -> {pc.PredictedComponents} (减少 {_cachedStats.ReducedBoneCount}，合并组: {_cachedStats.MergedGroupCount})",
                        $"Components: {pc.CurrentComponents} -> {pc.PredictedComponents} (Reduced {_cachedStats.ReducedBoneCount}, Groups: {_cachedStats.MergedGroupCount})",
                        $"コンポーネント数: {pc.CurrentComponents} -> {pc.PredictedComponents} (削減 {_cachedStats.ReducedBoneCount}, グループ: {_cachedStats.MergedGroupCount})"));

                EditorGUILayout.LabelField(
                    PhysBoneLocalization.Tr(
                        $"受影响骨骼: {pc.CurrentAffectedTransforms} -> {pc.PredictedAffectedTransforms} | 碰撞体: {pc.CurrentColliders} | 碰撞检测: {pc.CurrentCollisionChecks} -> {pc.PredictedCollisionChecks}",
                        $"Transforms: {pc.CurrentAffectedTransforms} -> {pc.PredictedAffectedTransforms} | Colliders: {pc.CurrentColliders} | Checks: {pc.CurrentCollisionChecks} -> {pc.PredictedCollisionChecks}",
                        $"Transform数: {pc.CurrentAffectedTransforms} -> {pc.PredictedAffectedTransforms} | コライダー: {pc.CurrentColliders} | 判定数: {pc.CurrentCollisionChecks} -> {pc.PredictedCollisionChecks}"));

                EditorGUILayout.LabelField(
                    $"PC Rank: {pc.CurrentRank} -> {pc.PredictedRank}    |    Quest Rank: {quest.CurrentRank} -> {quest.PredictedRank}",
                    EditorStyles.boldLabel);

                if (pc.CollisionChecksIncreased)
                {
                    EditorGUILayout.HelpBox(
                        PhysBoneLocalization.Tr(
                            "警告：合并后碰撞检测次数上升！建议关闭“允许合并不同碰撞体集合”。",
                            "Warning: Predicted Collision Check Count increased! Consider disabling Allow Disjoint Colliders.",
                            "警告: 衝突判定回数が増加します。異なるコライダー集合の統合を無効にしてください。"),
                        MessageType.Warning);
                }

                if (_cachedScan.SkippedCount > 0)
                {
                    EditorGUILayout.LabelField(
                        PhysBoneLocalization.Tr(
                            $"安全隔离跳过: {_cachedScan.SkippedCount} 个动骨 (动画/参数/抓握/约束/限额)",
                            $"Safely isolated (skipped): {_cachedScan.SkippedCount} PhysBone(s)",
                            $"安全分離スキップ: {_cachedScan.SkippedCount} 個"),
                        EditorStyles.miniLabel);
                }
            }

            EditorGUILayout.EndVertical();
        }

        private void RefreshPreview(PhysBoneAutoMerger merger)
        {
            _previewDirty = false;
            _lastScanTime = EditorApplication.timeSinceStartup;
            _lastPreviewError = null;
            try
            {
                GameObject root = merger.transform.root != null ? merger.transform.root.gameObject : merger.gameObject;
                _cachedScan = PhysBoneMergeEngine.ScanDetailed(root, MergeSettings.FromComponent(merger));
                _cachedStats = PhysBonePerformanceCalculator.Evaluate(root, _cachedScan.Clusters);
            }
            catch (Exception ex)
            {
                _lastPreviewError = ex.Message;
                Debug.LogWarning($"[VRC PhysBone Merger] Preview scan error: {ex.Message}");
            }
        }
    }
}
#endif
