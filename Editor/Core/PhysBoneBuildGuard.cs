#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace PsenY7.VRCPhysBoneMerger
{
    /// <summary>
    /// Guards against double execution when both NDMF BuildPhase.Optimizing
    /// and VRChat SDK IVRCSDKPreprocessAvatarCallback run on the same avatar build.
    /// </summary>
    public static class PhysBoneBuildGuard
    {
        private static readonly HashSet<int> ProcessedAvatarIds = new HashSet<int>();

        static PhysBoneBuildGuard()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode || state == PlayModeStateChange.ExitingPlayMode)
            {
                Reset();
            }
        }

        public static bool HasProcessed(GameObject avatarRoot)
        {
            if (avatarRoot == null) return false;
            return ProcessedAvatarIds.Contains(avatarRoot.GetInstanceID());
        }

        /// <summary>
        /// Atomically marks the avatar instance as processed.
        /// Returns true if this caller won the right to process it; false if already processed.
        /// </summary>
        public static bool TryMarkProcessed(GameObject avatarRoot)
        {
            if (avatarRoot == null) return false;
            return ProcessedAvatarIds.Add(avatarRoot.GetInstanceID());
        }

        public static void ClearAvatar(GameObject avatarRoot)
        {
            if (avatarRoot == null) return;
            ProcessedAvatarIds.Remove(avatarRoot.GetInstanceID());
        }

        public static void Reset()
        {
            ProcessedAvatarIds.Clear();
        }
    }
}
#endif
