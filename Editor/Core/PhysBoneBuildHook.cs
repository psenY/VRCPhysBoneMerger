#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;
using VRC.SDKBase.Editor.BuildPipeline;

namespace PsenY7.VRCPhysBoneMerger
{
    /// <summary>
    /// Guarded fallback VRChat SDK preprocess callback.
    /// Runs at callbackOrder 999999 ONLY if NDMF did not already process this avatar instance.
    /// Works cleanly both WITH and WITHOUT NDMF installed, and NEVER double-executes.
    /// </summary>
    public class PhysBoneBuilderApiCallback : IVRCSDKPreprocessAvatarCallback
    {
        public int callbackOrder => 999999;

        public bool OnPreprocessAvatar(GameObject avatarGameObject)
        {
            return PhysBoneBuildHook.ProcessAvatar(avatarGameObject, "VRChat SDK Fallback");
        }
    }

    [InitializeOnLoad]
    public static class PhysBoneBuildHook
    {
        static PhysBoneBuildHook()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        public static bool IsNdmfAvailable
        {
            get
            {
#if PSENY7_NDMF_AVAILABLE
                return true;
#else
                return false;
#endif
            }
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;

            // When NDMF is installed, NDMF ApplyOnPlay runs BuildPhase.Optimizing on a clone.
            // Never mutate live scene avatars unless the user explicitly opted in via MergeInPlayMode.
            var autoMergers = UnityEngine.Object.FindObjectsOfType<PhysBoneAutoMerger>(true);
            if (autoMergers == null || autoMergers.Length == 0) return;

            for (int i = 0; i < autoMergers.Length; i++)
            {
                var merger = autoMergers[i];
                if (merger == null || !merger.EnabledOnUpload || !merger.MergeInPlayMode) continue;
                if (IsNdmfAvailable) continue;

                GameObject root = merger.transform.root != null ? merger.transform.root.gameObject : merger.gameObject;
                ProcessAvatar(root, "PlayMode Fallback");
            }
        }

        /// <summary>
        /// Processes an avatar instance exactly once. Safe to call from both NDMF BuildPhase.Optimizing
        /// and IVRCSDKPreprocessAvatarCallback fallback without any risk of double execution.
        /// </summary>
        public static bool ProcessAvatar(GameObject avatarRoot, string sourceLabel = "Build")
        {
            if (avatarRoot == null) return true;

            if (!PhysBoneBuildGuard.TryMarkProcessed(avatarRoot))
            {
                Debug.Log($"[VRC PhysBone Merger] Skipped duplicate execution for \"{avatarRoot.name}\" (caller: {sourceLabel}).");
                return true;
            }

            try
            {
                var autoMergers = avatarRoot.GetComponentsInChildren<PhysBoneAutoMerger>(true);
                if (autoMergers == null || autoMergers.Length == 0) return true;

                // Use the first enabled component found; strip all authoring components afterward
                PhysBoneAutoMerger activeMerger = null;
                for (int i = 0; i < autoMergers.Length; i++)
                {
                    if (autoMergers[i] != null && autoMergers[i].EnabledOnUpload)
                    {
                        activeMerger = autoMergers[i];
                        break;
                    }
                }

                if (activeMerger != null)
                {
                    var settings = MergeSettings.FromComponent(activeMerger);
                    var scan = PhysBoneMergeEngine.ScanDetailed(avatarRoot, settings);
                    if (scan.Clusters.Count > 0)
                    {
                        var report = PhysBoneMergeEngine.ExecuteMergeDetailed(
                            avatarRoot,
                            scan.Clusters,
                            activeMerger.DeduplicateColliders,
                            useUndo: false,
                            showProgress: !Application.isBatchMode);

                        Debug.Log(
                            $"[VRC PhysBone Merger] ({sourceLabel}) Merged {report.OriginalBoneCount} PhysBones into " +
                            $"{report.MergedGroupCount} components (reduced {report.ReducedBoneCount}).");
                    }
                }

                // Strip all PhysBoneAutoMerger components from the build clone so the bundle stays pure
                for (int i = 0; i < autoMergers.Length; i++)
                {
                    if (autoMergers[i] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(autoMergers[i]);
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[VRC PhysBone Merger] ({sourceLabel}) Error while merging \"{avatarRoot.name}\": {ex}");
                return false;
            }
        }
    }
}
#endif
