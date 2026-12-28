#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace PsenY7.VRCPhysBoneMerger
{
    /// <summary>
    /// Backward-compatible public facade delegating to the v2.0.0 modular engine,
    /// compatibility analyzer, and PC/Quest performance calculator.
    /// </summary>
    public static class PhysBoneMergeCore
    {
        public static List<MergeCluster> Scan(GameObject avatarRoot, PhysBoneAutoMerger config)
        {
            return PhysBoneMergeEngine.Scan(avatarRoot, config);
        }

        public static ScanResult ScanDetailed(GameObject avatarRoot, PhysBoneAutoMerger config)
        {
            if (avatarRoot == null || config == null) return new ScanResult();
            return PhysBoneMergeEngine.ScanDetailed(avatarRoot, MergeSettings.FromComponent(config));
        }

        public static int ExecuteMerge(
            List<MergeCluster> clusters,
            bool deduplicateColliders,
            bool useUndo = false)
        {
            GameObject avatarRoot = null;
            if (clusters != null)
            {
                for (int i = 0; i < clusters.Count; i++)
                {
                    if (clusters[i]?.Parent != null)
                    {
                        avatarRoot = clusters[i].Parent.root.gameObject;
                        break;
                    }
                }
            }
            return PhysBoneMergeEngine.ExecuteMergeDetailed(
                avatarRoot,
                clusters,
                deduplicateColliders,
                useUndo).MergedGroupCount;
        }

        public static MergeExecutionReport ExecuteMerge(
            GameObject avatarRoot,
            List<MergeCluster> clusters,
            bool deduplicateColliders,
            bool useUndo = false,
            bool showProgress = true)
        {
            return PhysBoneMergeEngine.ExecuteMergeDetailed(
                avatarRoot,
                clusters,
                deduplicateColliders,
                useUndo,
                showProgress);
        }

        public static PerformanceStats Evaluate(GameObject avatarRoot, List<MergeCluster> clusters)
        {
            return PhysBonePerformanceCalculator.Evaluate(avatarRoot, clusters);
        }
    }
}
#endif
