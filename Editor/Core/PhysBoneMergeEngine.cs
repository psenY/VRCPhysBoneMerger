#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.PhysBone.Components;

namespace PsenY7.VRCPhysBoneMerger
{
    /// <summary>
    /// Core non-destructive PhysBone scanning, clustering, 128/256-transform auto-splitting,
    /// ignoreOtherPhysBones mirroring, and zero-reparenting merge execution engine.
    /// </summary>
    public static class PhysBoneMergeEngine
    {
        public const string HolderContainerName = "_VRCPhysBoneMerger_Holders";

        public static ScanResult ScanDetailed(GameObject avatarRoot, MergeSettings settings)
        {
            var result = new ScanResult();
            if (avatarRoot == null || settings == null) return result;

            var allBones = avatarRoot.GetComponentsInChildren<VRCPhysBone>(true);
            result.TotalScannedBones = allBones != null ? allBones.Length : 0;
            if (allBones == null || allBones.Length < 2) return result;

            var animReport = (settings.IsolateAnimatedPhysBones || settings.IsolateParameterizedPhysBones)
                ? PhysBoneAnimationAnalyzer.Analyze(avatarRoot)
                : new PhysBoneAnimationReport();

            var allRoots = new HashSet<Transform>();
            var ownerTransforms = new HashSet<Transform>();
            for (int i = 0; i < allBones.Length; i++)
            {
                var pb = allBones[i];
                if (pb == null) continue;
                ownerTransforms.Add(pb.transform);
                var effRoot = PhysBoneSdkAccess.GetEffectiveRoot(pb);
                if (effRoot != null) allRoots.Add(effRoot);
            }

            var parentMap = new Dictionary<Transform, List<VRCPhysBone>>();
            for (int i = 0; i < allBones.Length; i++)
            {
                var pb = allBones[i];
                if (pb == null) continue;

                var skip = PhysBoneCompatibilityAnalyzer.CheckEligibility(pb, settings, animReport, ownerTransforms);
                if (skip != MergeSkipReason.None)
                {
                    result.SkippedBones[pb] = skip;
                    continue;
                }

                Transform parent = pb.transform.parent;
                if (!parentMap.TryGetValue(parent, out var list))
                {
                    list = new List<VRCPhysBone>();
                    parentMap[parent] = list;
                }
                list.Add(pb);
            }

            int maxTransforms = Mathf.Clamp(settings.MaxTransformsPerComponent, 16, MergeSettings.HardMaxTransforms);

            foreach (var kvp in parentMap)
            {
                var parent = kvp.Key;
                var siblings = kvp.Value;
                if (siblings.Count < 2) continue;

                var rawGroups = ClusterSiblings(siblings, settings, animReport, allRoots);
                for (int g = 0; g < rawGroups.Count; g++)
                {
                    var group = rawGroups[g];
                    if (group.Count < 2) continue;

                    var splitChunks = SplitByTransformLimit(group, allRoots, maxTransforms, result.SkippedBones);
                    string baseName = GenerateSmartName(group);

                    for (int s = 0; s < splitChunks.Count; s++)
                    {
                        var chunk = splitChunks[s];
                        if (chunk.Bones.Count < 2) continue;

                        string name = splitChunks.Count > 1 ? $"{baseName}_Part{s + 1}" : baseName;
                        result.Clusters.Add(new MergeCluster
                        {
                            Parent = parent,
                            SiblingBones = chunk.Bones,
                            AllAffectedTransforms = chunk.AffectedTransforms,
                            SmartName = name,
                            EstimatedTransformCount = chunk.TotalCount,
                            SplitIndex = s,
                            SplitTotal = splitChunks.Count
                        });
                    }
                }
            }

            return result;
        }

        public static List<MergeCluster> Scan(GameObject avatarRoot, PhysBoneAutoMerger config)
        {
            if (avatarRoot == null || config == null) return new List<MergeCluster>();
            return ScanDetailed(avatarRoot, MergeSettings.FromComponent(config)).Clusters;
        }

        private static List<List<VRCPhysBone>> ClusterSiblings(
            List<VRCPhysBone> bones,
            MergeSettings settings,
            PhysBoneAnimationReport animReport,
            HashSet<Transform> allRoots)
        {
            var result = new List<List<VRCPhysBone>>();
            var remaining = new List<VRCPhysBone>(bones);
            remaining.Sort((a, b) => a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex()));

            while (remaining.Count > 0)
            {
                var primary = remaining[0];
                remaining.RemoveAt(0);

                var group = new List<VRCPhysBone> { primary };
                for (int i = remaining.Count - 1; i >= 0; i--)
                {
                    var candidate = remaining[i];
                    // Check against ALL existing members to prevent 2 * NumericTolerance transitive drift
                    bool compatibleWithAll = true;
                    for (int g = 0; g < group.Count; g++)
                    {
                        if (!PhysBoneCompatibilityAnalyzer.AreCompatible(group[g], candidate, settings, animReport, allRoots))
                        {
                            compatibleWithAll = false;
                            break;
                        }
                    }

                    if (compatibleWithAll)
                    {
                        group.Add(candidate);
                        remaining.RemoveAt(i);
                    }
                }

                // Keep sibling-index order inside group for deterministic output
                group.Sort((a, b) => a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex()));
                result.Add(group);
            }

            return result;
        }

        private sealed class SplitChunk
        {
            public List<VRCPhysBone> Bones = new List<VRCPhysBone>();
            public List<Transform> AffectedTransforms = new List<Transform>();
            public int TotalCount = 1; // Starts at 1 for the shared commonParent rootTransform
        }

        private static List<SplitChunk> SplitByTransformLimit(
            List<VRCPhysBone> group,
            HashSet<Transform> allRoots,
            int maxTransforms,
            Dictionary<VRCPhysBone, MergeSkipReason> skippedOut)
        {
            // First-Fit Decreasing bin packing avoids dropping large items (e.g. [130, 130, 50, 50] -> [130+50], [130+50])
            var sizedItems = new List<(VRCPhysBone Bone, List<Transform> Affected, int Cost)>(group.Count);
            for (int i = 0; i < group.Count; i++)
            {
                var pb = group[i];
                if (pb == null) continue;
                var affected = PhysBoneSdkAccess.CollectAffectedTransforms(pb, allRoots);
                int cost = PhysBoneSdkAccess.CountAffectedTransforms(pb, allRoots);
                if (cost + 1 > maxTransforms)
                {
                    if (skippedOut != null) skippedOut[pb] = MergeSkipReason.ExceedsTransformLimit;
                    continue;
                }
                sizedItems.Add((pb, affected, cost));
            }

            sizedItems.Sort((a, b) =>
            {
                int cmp = b.Cost.CompareTo(a.Cost);
                if (cmp != 0) return cmp;
                return a.Bone.transform.GetSiblingIndex().CompareTo(b.Bone.transform.GetSiblingIndex());
            });

            var openChunks = new List<SplitChunk>();
            for (int i = 0; i < sizedItems.Count; i++)
            {
                var item = sizedItems[i];
                SplitChunk target = null;
                for (int c = 0; c < openChunks.Count; c++)
                {
                    if (openChunks[c].TotalCount + item.Cost <= maxTransforms)
                    {
                        target = openChunks[c];
                        break;
                    }
                }

                if (target == null)
                {
                    target = new SplitChunk();
                    openChunks.Add(target);
                }

                target.Bones.Add(item.Bone);
                target.AffectedTransforms.AddRange(item.Affected);
                target.TotalCount += item.Cost;
            }

            var finalChunks = new List<SplitChunk>();
            for (int c = 0; c < openChunks.Count; c++)
            {
                if (openChunks[c].Bones.Count >= 2)
                {
                    openChunks[c].Bones.Sort((a, b) => a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex()));
                    finalChunks.Add(openChunks[c]);
                }
            }

            return finalChunks;
        }

        public static MergeExecutionReport ExecuteMergeDetailed(
            GameObject avatarRoot,
            List<MergeCluster> clusters,
            bool deduplicateColliders,
            bool useUndo = false,
            bool showProgress = true)
        {
            var report = new MergeExecutionReport();
            if (clusters == null || clusters.Count == 0) return report;

            // Step 1: Find first valid parent before resolving holder container (prevents NRE on null entries)
            Transform firstParent = null;
            for (int i = 0; i < clusters.Count; i++)
            {
                if (clusters[i] != null && clusters[i].Parent != null && clusters[i].SiblingBones != null && clusters[i].SiblingBones.Count >= 2)
                {
                    firstParent = clusters[i].Parent;
                    break;
                }
            }
            if (firstParent == null) return report;

            Transform holderContainer = ResolveHolderContainer(avatarRoot, firstParent, useUndo);

            // Step 2: Mirror ignoreOtherPhysBones into explicit ignoreTransforms across ALL avatar PhysBones
            // BEFORE destroying any source VRCPhysBone components.
            if (avatarRoot != null)
            {
                report.MirroredIgnoreReferences = MirrorIgnoreOtherPhysBones(avatarRoot, holderContainer, useUndo);
            }

            var logBuilder = new StringBuilder();
            logBuilder.AppendLine("[VRC PhysBone Merger] ========== Non-Destructive Merge Report ==========");

            bool canShowUi = showProgress && !Application.isBatchMode;

            try
            {
                for (int c = 0; c < clusters.Count; c++)
                {
                    var cluster = clusters[c];
                    if (cluster == null || cluster.SiblingBones == null || cluster.SiblingBones.Count < 2) continue;
                    if (cluster.Parent == null) continue;

                    var bones = cluster.SiblingBones;
                    var prime = bones[0];
                    if (prime == null) continue;

                    if (canShowUi)
                    {
                        float progress = (float)(c + 1) / clusters.Count;
                        string stepInfo = $"[{c + 1}/{clusters.Count}] {cluster.SmartName} ({bones.Count} PhysBones)";
                        PhysBoneBuildProgressWindow.ShowProgress("VRC PhysBone Merger", stepInfo, progress);
                    }

                    // Collect the exact set of sibling root transforms included in this merged cluster
                    var includedRoots = new HashSet<Transform>();
                    for (int i = 0; i < bones.Count; i++)
                    {
                        if (bones[i] != null && bones[i].transform != null)
                            includedRoots.Add(bones[i].transform);
                    }

                    // Create lightweight holder GameObject (NO reparenting of existing bones!)
                    var holder = new GameObject(cluster.SmartName ?? "Merged_PhysBone");
                    if (useUndo) Undo.RegisterCreatedObjectUndo(holder, "Merge PhysBones");
                    holder.transform.SetParent(holderContainer, false);
                    holder.transform.localPosition = Vector3.zero;
                    holder.transform.localRotation = Quaternion.identity;
                    holder.transform.localScale = Vector3.one;

                    // Create and configure merged VRCPhysBone pointing at cluster.Parent
                    VRCPhysBone merged = useUndo
                        ? Undo.AddComponent<VRCPhysBone>(holder)
                        : holder.AddComponent<VRCPhysBone>();
                    EditorUtility.CopySerialized(prime, merged);
                    merged.rootTransform = cluster.Parent;

                    // Build airtight ignoreTransforms list so NO unintended sibling bone is ever swept!
                    var mergedIgnoreSet = new HashSet<Transform>();
                    var mergedIgnoreList = new List<Transform>();

                    void AddIgnore(Transform t)
                    {
                        if (t != null && t != cluster.Parent && mergedIgnoreSet.Add(t))
                            mergedIgnoreList.Add(t);
                    }

                    // (a) Ignore EVERY direct child of cluster.Parent not in includedRoots
                    for (int i = 0; i < cluster.Parent.childCount; i++)
                    {
                        var child = cluster.Parent.GetChild(i);
                        if (child != null && !includedRoots.Contains(child))
                            AddIgnore(child);
                    }

                    // (b) Belt-and-suspenders: ignore holder itself if ever placed under cluster.Parent
                    if (holder.transform.IsChildOf(cluster.Parent))
                        AddIgnore(holder.transform);

                    // (c) Preserve all existing ignoreTransforms from every source PhysBone in the cluster
                    for (int i = 0; i < bones.Count; i++)
                    {
                        var src = bones[i];
                        if (src == null || src.ignoreTransforms == null) continue;
                        for (int j = 0; j < src.ignoreTransforms.Count; j++)
                            AddIgnore(src.ignoreTransforms[j]);
                    }

                    merged.ignoreTransforms = mergedIgnoreList;

                    // Step 3: Deduplicate colliders cleanly (typed, no reflection!)
                    if (deduplicateColliders)
                    {
                        DeduplicateCollidersList(merged, bones);
                    }

                    // Step 4: Destroy original source PhysBone components (after mirroring & copying)
                    var mergedNames = new List<string>(bones.Count);
                    for (int i = 0; i < bones.Count; i++)
                    {
                        var b = bones[i];
                        if (b == null) continue;
                        mergedNames.Add(b.gameObject.name);
                        if (useUndo) Undo.DestroyObjectImmediate(b);
                        else UnityEngine.Object.DestroyImmediate(b);
                    }

                    report.OriginalBoneCount += bones.Count;
                    report.MergedGroupCount++;
                    report.CreatedHolders.Add(holder);

                    logBuilder.AppendLine(
                        $"[Group {c + 1}/{clusters.Count}] Parent=\"{cluster.Parent.name}\" " +
                        $"Merged {bones.Count} bones: [{string.Join(", ", mergedNames)}] -> Holder=\"{holder.name}\" " +
                        $"(ignored siblings/refs: {mergedIgnoreList.Count}, est transforms: {cluster.EstimatedTransformCount})");
                }
            }
            finally
            {
                if (canShowUi)
                {
                    PhysBoneBuildProgressWindow.Finish(report.OriginalBoneCount, report.MergedGroupCount);
                }
            }

            logBuilder.AppendLine(
                $"[VRC PhysBone Merger] Done: {report.OriginalBoneCount} -> {report.MergedGroupCount} components " +
                $"(reduced {report.ReducedBoneCount}, mirrored ignore refs: {report.MirroredIgnoreReferences}).");
            Debug.Log(logBuilder.ToString());

            return report;
        }

        private static Transform ResolveHolderContainer(GameObject avatarRoot, Transform fallbackParent, bool useUndo)
        {
            Transform parentForContainer = avatarRoot != null ? avatarRoot.transform : fallbackParent.root;
            var existing = parentForContainer.Find(HolderContainerName);
            if (existing != null) return existing;

            var container = new GameObject(HolderContainerName);
            if (useUndo) Undo.RegisterCreatedObjectUndo(container, "Merge PhysBones");
            container.transform.SetParent(parentForContainer, false);
            container.transform.localPosition = Vector3.zero;
            container.transform.localRotation = Quaternion.identity;
            container.transform.localScale = Vector3.one;
            return container.transform;
        }

        /// <summary>
        /// Mirrors SDK 3.10+ ignoreOtherPhysBones into explicit ignoreTransforms entries
        /// for any other PhysBone root inside a bone's subtree BEFORE destroying source PhysBones.
        /// Also prevents ancestor PhysBones from sweeping the holder container.
        /// </summary>
        public static int MirrorIgnoreOtherPhysBones(
            GameObject avatarRoot,
            Transform holderContainer,
            bool useUndo)
        {
            if (avatarRoot == null) return 0;

            var allBones = avatarRoot.GetComponentsInChildren<VRCPhysBone>(true);
            if (allBones == null || allBones.Length == 0) return 0;

            int mirroredCount = 0;

            var rootsByBone = new Dictionary<VRCPhysBone, Transform>(allBones.Length);
            var allRoots = new HashSet<Transform>();
            for (int i = 0; i < allBones.Length; i++)
            {
                var pb = allBones[i];
                if (pb == null) continue;
                var effRoot = PhysBoneSdkAccess.GetEffectiveRoot(pb);
                rootsByBone[pb] = effRoot;
                if (effRoot != null) allRoots.Add(effRoot);
            }

            for (int i = 0; i < allBones.Length; i++)
            {
                var pb = allBones[i];
                if (pb == null) continue;
                if (!rootsByBone.TryGetValue(pb, out var myRoot) || myRoot == null) continue;

                bool modified = false;
                var list = pb.ignoreTransforms != null ? new List<Transform>(pb.ignoreTransforms) : new List<Transform>();
                var set = new HashSet<Transform>(list);

                // Ensure any PhysBone rooted on avatarRoot never sweeps the holder container
                if (holderContainer != null && holderContainer.IsChildOf(myRoot) && holderContainer != myRoot)
                {
                    if (set.Add(holderContainer))
                    {
                        list.Add(holderContainer);
                        modified = true;
                    }
                }

                if (PhysBoneSdkAccess.GetIgnoreOtherPhysBones(pb))
                {
                    foreach (var otherRoot in allRoots)
                    {
                        if (otherRoot == null || otherRoot == myRoot) continue;
                        if (otherRoot.IsChildOf(myRoot) && set.Add(otherRoot))
                        {
                            list.Add(otherRoot);
                            modified = true;
                            mirroredCount++;
                        }
                    }
                }

                if (modified)
                {
                    if (useUndo) Undo.RecordObject(pb, "Mirror ignoreOtherPhysBones");
                    pb.ignoreTransforms = list;
                    if (useUndo) EditorUtility.SetDirty(pb);
                }
            }

            return mirroredCount;
        }

        private static void DeduplicateCollidersList(VRCPhysBone target, List<VRCPhysBone> sources)
        {
            if (target == null || sources == null) return;

            var seen = new HashSet<VRCPhysBoneColliderBase>();
            var deduped = new List<VRCPhysBoneColliderBase>();

            for (int i = 0; i < sources.Count; i++)
            {
                var src = sources[i];
                if (src == null || src.colliders == null) continue;

                for (int c = 0; c < src.colliders.Count; c++)
                {
                    var col = src.colliders[c];
                    if (col != null && seen.Add(col))
                    {
                        deduped.Add(col);
                    }
                }
            }

            target.colliders = deduped;
        }

        private static string GenerateSmartName(List<VRCPhysBone> bones)
        {
            if (bones == null || bones.Count == 0) return "Merged_PhysBone";
            string name0 = bones[0].gameObject.name;
            if (bones.Count == 1) return name0 + "_Merged";

            string prefix = name0;
            for (int i = 1; i < bones.Count; i++)
            {
                string curr = bones[i].gameObject.name;
                int j = 0;
                while (j < prefix.Length && j < curr.Length && prefix[j] == curr[j]) j++;
                prefix = prefix.Substring(0, j);
            }

            prefix = prefix.TrimEnd('_', ' ', '-', '.');
            if (string.IsNullOrWhiteSpace(prefix) || prefix.Length < 2)
                return $"{name0}_Group_Merged";

            return $"{prefix}_Merged";
        }
    }
}
#endif
