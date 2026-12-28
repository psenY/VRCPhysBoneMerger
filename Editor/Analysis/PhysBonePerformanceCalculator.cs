#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.PhysBone.Components;

namespace PsenY7.VRCPhysBoneMerger
{
    /// <summary>
    /// Computes VRChat AvatarPerformanceStats PhysBone metrics and ranks for both PC and Quest/Mobile:
    /// Components, Affected Transforms, Colliders, and Collision Check Count.
    /// </summary>
    public static class PhysBonePerformanceCalculator
    {
        public static PerformanceStats Evaluate(GameObject avatarRoot, List<MergeCluster> clusters)
        {
            var stats = new PerformanceStats();
            if (avatarRoot == null) return stats;

            var allBones = avatarRoot.GetComponentsInChildren<VRCPhysBone>(true);
            var allColliders = avatarRoot.GetComponentsInChildren<VRCPhysBoneColliderBase>(true);
            var allRoots = new HashSet<Transform>();

            for (int i = 0; i < allBones.Length; i++)
            {
                if (allBones[i] != null)
                {
                    var root = PhysBoneSdkAccess.GetEffectiveRoot(allBones[i]);
                    if (root != null) allRoots.Add(root);
                }
            }

            int currentComponents = allBones.Length;
            int currentColliders = allColliders.Length;
            int currentAffected = 0;
            int currentChecks = 0;

            var clusteredBones = new HashSet<VRCPhysBone>();
            if (clusters != null)
            {
                for (int c = 0; c < clusters.Count; c++)
                {
                    var cl = clusters[c];
                    if (cl == null || cl.SiblingBones == null) continue;
                    for (int b = 0; b < cl.SiblingBones.Count; b++)
                    {
                        if (cl.SiblingBones[b] != null) clusteredBones.Add(cl.SiblingBones[b]);
                    }
                }
            }

            int predictedAffected = 0;
            int predictedChecks = 0;

            for (int i = 0; i < allBones.Length; i++)
            {
                var pb = allBones[i];
                if (pb == null) continue;

                int affected = PhysBoneSdkAccess.CountAffectedTransforms(pb, allRoots);
                int colCount = CountUniqueNonNullColliders(pb.colliders);
                int nonZeroRadiusCount = HasNonZeroRadius(pb) ? affected : 0;

                currentAffected += affected;
                currentChecks += nonZeroRadiusCount * colCount;

                if (!clusteredBones.Contains(pb))
                {
                    predictedAffected += affected;
                    predictedChecks += nonZeroRadiusCount * colCount;
                }
            }

            int mergedGroupCount = clusters != null ? clusters.Count : 0;
            int reducedComponents = Mathf.Max(0, clusteredBones.Count - mergedGroupCount);
            int predictedComponents = Mathf.Max(0, currentComponents - reducedComponents);

            // Add merged cluster estimates (note: each promoted cluster shares 1 commonParent root transform)
            if (clusters != null)
            {
                for (int c = 0; c < clusters.Count; c++)
                {
                    var cl = clusters[c];
                    if (cl == null || cl.SiblingBones == null || cl.SiblingBones.Count == 0) continue;

                    int clusterAffected = cl.EstimatedTransformCount;
                    if (clusterAffected <= 0)
                    {
                        clusterAffected = 1; // commonParent
                        for (int b = 0; b < cl.SiblingBones.Count; b++)
                            clusterAffected += PhysBoneSdkAccess.CountAffectedTransforms(cl.SiblingBones[b], allRoots);
                    }

                    var uniqueCols = new HashSet<VRCPhysBoneColliderBase>();
                    bool anyRadius = false;
                    for (int b = 0; b < cl.SiblingBones.Count; b++)
                    {
                        var sb = cl.SiblingBones[b];
                        if (sb == null) continue;
                        if (HasNonZeroRadius(sb)) anyRadius = true;
                        if (sb.colliders != null)
                        {
                            for (int k = 0; k < sb.colliders.Count; k++)
                                if (sb.colliders[k] != null) uniqueCols.Add(sb.colliders[k]);
                        }
                    }

                    predictedAffected += clusterAffected;
                    if (anyRadius)
                        predictedChecks += clusterAffected * uniqueCols.Count;
                }
            }

            stats.Pc = new PerformanceMetricDelta
            {
                CurrentComponents = currentComponents,
                PredictedComponents = predictedComponents,
                CurrentAffectedTransforms = currentAffected,
                PredictedAffectedTransforms = predictedAffected,
                CurrentColliders = currentColliders,
                PredictedColliders = currentColliders,
                CurrentCollisionChecks = currentChecks,
                PredictedCollisionChecks = predictedChecks,
                CurrentRank = GetPcRank(currentComponents, currentAffected, currentColliders, currentChecks),
                PredictedRank = GetPcRank(predictedComponents, predictedAffected, currentColliders, predictedChecks)
            };

            stats.Quest = new PerformanceMetricDelta
            {
                CurrentComponents = currentComponents,
                PredictedComponents = predictedComponents,
                CurrentAffectedTransforms = currentAffected,
                PredictedAffectedTransforms = predictedAffected,
                CurrentColliders = currentColliders,
                PredictedColliders = currentColliders,
                CurrentCollisionChecks = currentChecks,
                PredictedCollisionChecks = predictedChecks,
                CurrentRank = GetQuestRank(currentComponents, currentAffected, currentColliders, currentChecks),
                PredictedRank = GetQuestRank(predictedComponents, predictedAffected, currentColliders, predictedChecks)
            };

            stats.CurrentBoneCount = currentComponents;
            stats.PredictedBoneCount = predictedComponents;
            stats.MergedGroupCount = mergedGroupCount;
            stats.ReducedBoneCount = reducedComponents;
            stats.CurrentRank = stats.Pc.CurrentRank;
            stats.PredictedRank = stats.Pc.PredictedRank;

            return stats;
        }

        public static string GetPcRank(int components, int affectedTransforms, int colliders, int collisionChecks)
        {
            int worst = 0; // 0=Excellent, 1=Good, 2=Medium, 3=Poor, 4=Very Poor
            worst = Mathf.Max(worst, ScoreThreshold(components, 4, 8, 16, 32));
            worst = Mathf.Max(worst, ScoreThreshold(affectedTransforms, 16, 64, 128, 256));
            worst = Mathf.Max(worst, ScoreThreshold(colliders, 4, 8, 16, 32));
            worst = Mathf.Max(worst, ScoreThreshold(collisionChecks, 32, 128, 256, 512));
            return RankName(worst);
        }

        public static string GetQuestRank(int components, int affectedTransforms, int colliders, int collisionChecks)
        {
            int worst = 0;
            worst = Mathf.Max(worst, ScoreThreshold(components, 0, 4, 6, 8));
            worst = Mathf.Max(worst, ScoreThreshold(affectedTransforms, 0, 16, 32, 64));
            worst = Mathf.Max(worst, ScoreThreshold(colliders, 0, 4, 8, 16));
            worst = Mathf.Max(worst, ScoreThreshold(collisionChecks, 0, 16, 32, 64));
            return RankName(worst);
        }

        private static int ScoreThreshold(int value, int excellent, int good, int medium, int poor)
        {
            if (value <= excellent) return 0;
            if (value <= good) return 1;
            if (value <= medium) return 2;
            if (value <= poor) return 3;
            return 4;
        }

        private static string RankName(int level)
        {
            switch (level)
            {
                case 0: return "Excellent";
                case 1: return "Good";
                case 2: return "Medium";
                case 3: return "Poor";
                default: return "Very Poor";
            }
        }

        private static bool HasNonZeroRadius(VRCPhysBone pb)
        {
            if (pb == null || !PhysBoneSdkAccess.IsCollisionAllowed(pb)) return false;
            return Mathf.Abs(pb.radius) > 1e-6f;
        }

        private static int CountUniqueNonNullColliders(List<VRCPhysBoneColliderBase> list)
        {
            if (list == null || list.Count == 0) return 0;
            var set = new HashSet<VRCPhysBoneColliderBase>();
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null) set.Add(list[i]);
            }
            return set.Count;
        }
    }
}
#endif
