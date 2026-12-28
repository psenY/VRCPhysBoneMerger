using System.Collections.Generic;
using UnityEngine;
using VRC.SDKBase;

namespace PsenY7.VRCPhysBoneMerger
{
    /// <summary>
    /// Non-destructive VRChat PhysBone merging component.
    /// Merges compatible sibling PhysBones during NDMF BuildPhase.Optimizing (when installed)
    /// or guarded VRChat SDK preprocess fallback. Implements IEditorOnly so it never ships
    /// in the uploaded avatar bundle.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("VRC PhysBone Merger/PhysBone Auto Merger (动骨自动合并组件)")]
    public class PhysBoneAutoMerger : MonoBehaviour, IEditorOnly
    {
        public enum MergeStrategy
        {
            UltraStrict = 0, // Lossless exact equality (0.0001 tolerance, zero approximations)
            Strict = 1,      // Safe default (0.001 tolerance, full safety guards)
            Balanced = 2,    // Balanced optimization (0.02 tolerance, relaxes limit/endpoint checks)
            Aggressive = 3,  // Aggressive compression (0.1 tolerance, relaxes curves/limits/endpoint)
            Custom = 4       // User-configured tolerances and flags
        }

        [Tooltip("Automatically merge compatible PhysBones on VRChat avatar build/upload.")]
        public bool EnabledOnUpload = true;

        [Tooltip("Merge preset controlling numeric/curve tolerances and safety relaxations.")]
        public MergeStrategy Strategy = MergeStrategy.Strict;

        [Range(0.0001f, 0.5f)]
        public float NumericTolerance = 0.001f;

        [Range(0.0001f, 0.5f)]
        public float CurveTolerance = 0.001f;

        [Tooltip("Ignore differences in maxAngleX, maxAngleZ, and limitRotation (Custom strategy).")]
        public bool IgnoreLimitsRotation = false;

        [Tooltip("Ignore differences in endpointPosition (Custom strategy).")]
        public bool IgnoreEndpointPosition = false;

        [Tooltip("Ignore AnimationCurve differences (Custom strategy).")]
        public bool IgnoreCurves = false;

        [Tooltip("Deduplicate identical collider references on merged PhysBones.")]
        public bool DeduplicateColliders = true;

        [Tooltip("Transforms (and their descendants) excluded from merging.")]
        public List<Transform> ExcludeTransforms = new List<Transform>();

        // --- v2.0.0 safety & partitioning options (safe backward-compatible defaults) ---

        [Tooltip("Maximum affected transforms per merged PhysBone (VRChat recommended: 128, hard limit: 256).")]
        [Range(16, 256)]
        public int MaxTransformsPerComponent = 128;

        [Tooltip("Scan all AnimatorControllers and exclude PhysBones whose properties, enable state, or parameter suffixes are animated.")]
        public bool IsolateAnimatedPhysBones = true;

        [Tooltip("Exclude PhysBones that have a non-empty parameter name to prevent cross-triggering FX animations.")]
        public bool IsolateParameterizedPhysBones = true;

        [Tooltip("Optional name-based Left/Right isolation when directional limits are used (lossyScale sign parity is always enforced).")]
        public bool IsolateSidesByName = true;

        [Tooltip("Allow merging PhysBones with different collider sets (WARNING: may increase Collision Check Count).")]
        public bool AllowDisjointColliders = false;

        [Tooltip("Allow promoting rootTransform to common parent even when active non-constant AnimationCurves exist.")]
        public bool AllowRootPromotionWithCurves = false;

        [Tooltip("Also run non-destructive merge when entering Play Mode without NDMF.")]
        public bool MergeInPlayMode = false;
    }
}
