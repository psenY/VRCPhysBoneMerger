#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using VRC.SDK3.Dynamics.PhysBone.Components;

namespace PsenY7.VRCPhysBoneMerger
{
    public enum MergeSkipReason
    {
        None = 0,
        DisabledOrInactive,
        NonSelfRootTransform,
        ExcludedByUser,
        NoParentTransform,
        ParentHasPhysBone,
        AnimatedProperty,
        AnimatedEnableState,
        SelfToggledGameObject,
        HasParameter,
        ParameterReferencedInAnimator,
        GrabbingEnabled,
        MultiChildNotIgnore,
        HasConstraint,
        ParentAnimatedOrConstrained,
        ExceedsTransformLimit,
        HasNonConstantCurvesUnderPromotion,
        ScaleMismatchWithParent
    }

    public sealed class MergeSettings
    {
        public PhysBoneAutoMerger.MergeStrategy Strategy = PhysBoneAutoMerger.MergeStrategy.Strict;
        public float NumericTolerance = 0.001f;
        public float CurveTolerance = 0.001f;
        public bool IgnoreLimitsRotation;
        public bool IgnoreEndpointPosition;
        public bool IgnoreCurves;
        public bool DeduplicateColliders = true;
        public int MaxTransformsPerComponent = 128;
        public bool IsolateAnimatedPhysBones = true;
        public bool IsolateParameterizedPhysBones = true;
        public bool IsolateSidesByName = true;
        public bool AllowDisjointColliders;
        public bool AllowRootPromotionWithCurves;
        public List<Transform> ExcludeTransforms = new List<Transform>();

        public const int RecommendedMaxTransforms = 128;
        public const int HardMaxTransforms = 256;

        public static MergeSettings FromComponent(PhysBoneAutoMerger config)
        {
            if (config == null) return new MergeSettings();

            var settings = new MergeSettings
            {
                Strategy = config.Strategy,
                NumericTolerance = Mathf.Clamp(config.NumericTolerance, 0.0001f, 0.5f),
                CurveTolerance = Mathf.Clamp(config.CurveTolerance, 0.0001f, 0.5f),
                IgnoreLimitsRotation = config.IgnoreLimitsRotation,
                IgnoreEndpointPosition = config.IgnoreEndpointPosition,
                IgnoreCurves = config.IgnoreCurves,
                DeduplicateColliders = config.DeduplicateColliders,
                MaxTransformsPerComponent = Mathf.Clamp(config.MaxTransformsPerComponent, 16, HardMaxTransforms),
                IsolateAnimatedPhysBones = config.IsolateAnimatedPhysBones,
                IsolateParameterizedPhysBones = config.IsolateParameterizedPhysBones,
                IsolateSidesByName = config.IsolateSidesByName,
                AllowDisjointColliders = config.AllowDisjointColliders,
                AllowRootPromotionWithCurves = config.AllowRootPromotionWithCurves,
                ExcludeTransforms = config.ExcludeTransforms != null
                    ? new List<Transform>(config.ExcludeTransforms)
                    : new List<Transform>()
            };

            switch (config.Strategy)
            {
                case PhysBoneAutoMerger.MergeStrategy.UltraStrict:
                    settings.NumericTolerance = 0.0001f;
                    settings.CurveTolerance = 0.0001f;
                    settings.IgnoreCurves = false;
                    settings.IgnoreLimitsRotation = false;
                    settings.IgnoreEndpointPosition = false;
                    settings.AllowDisjointColliders = false;
                    settings.AllowRootPromotionWithCurves = false;
                    break;
                case PhysBoneAutoMerger.MergeStrategy.Strict:
                    settings.NumericTolerance = 0.001f;
                    settings.CurveTolerance = 0.001f;
                    settings.IgnoreCurves = false;
                    settings.IgnoreLimitsRotation = false;
                    settings.IgnoreEndpointPosition = false;
                    break;
                case PhysBoneAutoMerger.MergeStrategy.Balanced:
                    settings.NumericTolerance = 0.02f;
                    settings.CurveTolerance = 0.01f;
                    settings.IgnoreCurves = false;
                    settings.IgnoreLimitsRotation = true;
                    settings.IgnoreEndpointPosition = true;
                    break;
                case PhysBoneAutoMerger.MergeStrategy.Aggressive:
                    settings.NumericTolerance = 0.1f;
                    settings.CurveTolerance = 0.05f;
                    settings.IgnoreCurves = true;
                    settings.IgnoreLimitsRotation = true;
                    settings.IgnoreEndpointPosition = true;
                    break;
                case PhysBoneAutoMerger.MergeStrategy.Custom:
                default:
                    break;
            }

            return settings;
        }
    }

    public sealed class MergeCluster
    {
        public Transform Parent;
        public List<VRCPhysBone> SiblingBones = new List<VRCPhysBone>();
        public List<Transform> AllAffectedTransforms = new List<Transform>();
        public string SmartName;
        public int EstimatedTransformCount;
        public int SplitIndex;
        public int SplitTotal = 1;
        public int BoneCount => SiblingBones != null ? SiblingBones.Count : 0;
        public VRCPhysBone Representative => SiblingBones != null && SiblingBones.Count > 0 ? SiblingBones[0] : null;
    }

    public sealed class ScanResult
    {
        public List<MergeCluster> Clusters = new List<MergeCluster>();
        public Dictionary<VRCPhysBone, MergeSkipReason> SkippedBones = new Dictionary<VRCPhysBone, MergeSkipReason>();
        public int TotalScannedBones;
        public int SkippedCount => SkippedBones.Count;
        public List<string> Warnings = new List<string>();
    }

    public sealed class MergeExecutionReport
    {
        public int MergedGroupCount;
        public int OriginalBoneCount;
        public int ReducedBoneCount => Mathf.Max(0, OriginalBoneCount - MergedGroupCount);
        public int MirroredIgnoreReferences;
        public List<GameObject> CreatedHolders = new List<GameObject>();
        public List<string> Warnings = new List<string>();
    }

    public sealed class PerformanceMetricDelta
    {
        public int CurrentComponents;
        public int PredictedComponents;
        public int CurrentAffectedTransforms;
        public int PredictedAffectedTransforms;
        public int CurrentColliders;
        public int PredictedColliders;
        public int CurrentCollisionChecks;
        public int PredictedCollisionChecks;
        public string CurrentRank = "Unknown";
        public string PredictedRank = "Unknown";
        public bool CollisionChecksIncreased => PredictedCollisionChecks > CurrentCollisionChecks;
    }

    public sealed class PerformanceStats
    {
        // Legacy-compatible summary fields
        public int CurrentBoneCount;
        public int PredictedBoneCount;
        public int MergedGroupCount;
        public int ReducedBoneCount;
        public string CurrentRank = "Unknown";
        public string PredictedRank = "Unknown";

        // Full PC & Quest breakdowns (v2.0.0)
        public PerformanceMetricDelta Pc = new PerformanceMetricDelta();
        public PerformanceMetricDelta Quest = new PerformanceMetricDelta();
    }
}
#endif
