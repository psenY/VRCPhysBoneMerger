#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace PsenY7.VRCPhysBoneMerger
{
    /// <summary>
    /// Guards against double execution when both NDMF BuildPhase.Optimizing
    /// and VRChat SDK IVRCSDKPreprocessAvatarCallback run on the same avatar build.
    /// Automatically schedules per-avatar cleanup on the next Editor tick so subsequent
    /// EditMode builds of the same avatar are never permanently blocked.
    /// </summary>
    public static class PhysBoneBuildGuard
    {
        private static readonly HashSet<int> ProcessedAvatarIds = new HashSet<int>();
        private static bool _clearScheduled;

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
        /// Atomically marks the avatar instance as processed for the current build pass.
        /// Returns true if this caller won the right to process it; false if already processed.
        /// </summary>
        public static bool TryMarkProcessed(GameObject avatarRoot, bool autoClearNextTick = true)
        {
            if (avatarRoot == null) return false;
            bool added = ProcessedAvatarIds.Add(avatarRoot.GetInstanceID());
            if (added && autoClearNextTick)
            {
                ScheduleClear();
            }
            return added;
        }

        private static void ScheduleClear()
        {
            if (_clearScheduled) return;
            _clearScheduled = true;
            EditorApplication.delayCall += () =>
            {
                _clearScheduled = false;
                if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                {
                    ScheduleClear();
                    return;
                }
                ProcessedAvatarIds.Clear();
            };
        }

        public static void ClearAvatar(GameObject avatarRoot)
        {
            if (avatarRoot == null) return;
            ProcessedAvatarIds.Remove(avatarRoot.GetInstanceID());
        }

        public static void Reset()
        {
            ProcessedAvatarIds.Clear();
            _clearScheduled = false;
        }
    }
}
#endif
