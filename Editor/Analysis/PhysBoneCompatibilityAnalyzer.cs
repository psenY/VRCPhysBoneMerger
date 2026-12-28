#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.PhysBone.Components;

namespace PsenY7.VRCPhysBoneMerger
{
    /// <summary>
    /// Implements strict PbMergeKey compatibility evaluation matching VRChat SDK 3.10.4
    /// VRCPhysBone v1.0 / v1.1 physics, curves, permissions, colliders, ToggleRoot, and scale parity.
    /// </summary>
    public static class PhysBoneCompatibilityAnalyzer
    {
        public static MergeSkipReason CheckEligibility(
            VRCPhysBone bone,
            MergeSettings settings,
            PhysBoneAnimationReport animReport,
            HashSet<Transform> physBoneOwnerTransforms)
        {
            if (bone == null || !bone.enabled || !bone.gameObject.activeInHierarchy)
                return MergeSkipReason.DisabledOrInactive;

            // Only self-rooted PhysBones (rootTransform null or pointing to self) can be sibling-merged safely
            if (bone.rootTransform != null && bone.rootTransform != bone.transform)
                return MergeSkipReason.NonSelfRootTransform;

            if (IsExcluded(bone.transform, settings.ExcludeTransforms))
                return MergeSkipReason.ExcludedByUser;

            Transform parent = bone.transform.parent;
            if (parent == null)
                return MergeSkipReason.NoParentTransform;

            if (physBoneOwnerTransforms != null && physBoneOwnerTransforms.Contains(parent))
                return MergeSkipReason.ParentHasPhysBone;

            // Grabbing enabled blocks auto-merge (grabbing a merged root grabs unintended sibling chains)
            if (PhysBoneSdkAccess.IsGrabbingAllowed(bone))
                return MergeSkipReason.GrabbingEnabled;

            // Only MultiChildType.Ignore keeps sibling chains independent under a common parent
            if (bone.multiChildType != VRCPhysBoneBase.MultiChildType.Ignore)
                return MergeSkipReason.MultiChildNotIgnore;

            // Parameter isolation
            if (settings.IsolateParameterizedPhysBones && !string.IsNullOrEmpty(bone.parameter))
                return MergeSkipReason.HasParameter;

            if (animReport != null)
            {
                if (animReport.IsPhysBoneParameterReferenced(bone.parameter))
                    return MergeSkipReason.ParameterReferencedInAnimator;

                if (settings.IsolateAnimatedPhysBones)
                {
                    if (animReport.AnimatedPhysBoneProperties.Contains(bone))
                        return MergeSkipReason.AnimatedProperty;
                    if (animReport.AnimatedPhysBoneEnabled.Contains(bone))
                        return MergeSkipReason.AnimatedEnableState;
                    if (animReport.AnimatedActiveTransforms.Contains(bone.gameObject.transform))
                        return MergeSkipReason.SelfToggledGameObject;
                    if (animReport.AnimatedTransformProperties.Contains(parent))
                        return MergeSkipReason.ParentAnimatedOrConstrained;
                }
            }

            // Constraints on affected transforms or parent alter execution ordering
            if (PhysBoneSdkAccess.HasConstraintComponent(parent.gameObject))
                return MergeSkipReason.ParentAnimatedOrConstrained;

            if (PhysBoneSdkAccess.HasAnyConstraintInChain(bone))
                return MergeSkipReason.HasConstraint;

            // Promoting rootTransform to parent changes effective world radius / endpoint if parent scale differs
            if (!PhysBoneScaleMath.HaveCompatibleScaleParity(bone.transform, parent))
                return MergeSkipReason.ScaleMismatchWithParent;

            bool scaleSensitive = Mathf.Abs(bone.radius) > 1e-6f || bone.endpointPosition != Vector3.zero;
            if (scaleSensitive && !PhysBoneScaleMath.HaveCompatibleScaleMagnitude(bone.transform, parent, settings.NumericTolerance))
                return MergeSkipReason.ScaleMismatchWithParent;

            // Curve depth-shift protection when promoting rootTransform up to common parent
            if (!settings.AllowRootPromotionWithCurves
                && settings.Strategy != PhysBoneAutoMerger.MergeStrategy.Aggressive
                && !settings.IgnoreCurves
                && PhysBoneSdkAccess.HasAnyActiveNonConstantCurve(bone, settings.CurveTolerance))
            {
                return MergeSkipReason.HasNonConstantCurvesUnderPromotion;
            }

            return MergeSkipReason.None;
        }

        public static bool AreCompatible(
            VRCPhysBone left,
            VRCPhysBone right,
            MergeSettings settings,
            PhysBoneAnimationReport animReport,
            HashSet<Transform> allOtherPhysBoneRoots)
        {
            if (left == null || right == null) return false;
            if (ReferenceEquals(left, right)) return true;

            if (left.enabled != right.enabled) return false;
            if (left.transform.parent != right.transform.parent) return false;

            // 1. Identity & Version (never mix v1.0 and v1.1 "Squishy Bones")
            if (left.version != right.version) return false;
            if (left.isAnimated != right.isAnimated) return false;
            if (left.resetWhenDisabled != right.resetWhenDisabled) return false;
            if (PhysBoneSdkAccess.GetIgnoreOtherPhysBones(left) != PhysBoneSdkAccess.GetIgnoreOtherPhysBones(right))
                return false;

            // 2. Parameters (even if IsolateParameterizedPhysBones is false, never merge distinct non-empty params)
            string paramL = left.parameter ?? string.Empty;
            string paramR = right.parameter ?? string.Empty;
            if (!string.Equals(paramL, paramR, System.StringComparison.Ordinal)) return false;

            // 3. Ancestor ToggleRoot equality (turning off one outfit must never freeze another)
            if (animReport != null)
            {
                if (animReport.GetNearestToggleRoot(left.transform) != animReport.GetNearestToggleRoot(right.transform))
                    return false;
            }

            // 4. Mathematical negative-scale sign parity & magnitude compatibility
            if (!PhysBoneScaleMath.HaveCompatibleScale(left.transform, right.transform, settings.NumericTolerance))
                return false;

            float numTol = settings.NumericTolerance;
            float curveTol = settings.CurveTolerance;

            // 5. Enums & Modes
            if (left.integrationType != right.integrationType) return false;
            if (left.immobileType != right.immobileType) return false;
            if (left.limitType != right.limitType) return false;
            if (left.multiChildType != right.multiChildType) return false;

            // 6. Forces & Squish/Stretch (v1.0 & v1.1)
            if (!NearlyEqual(left.pull, right.pull, numTol)) return false;
            if (!NearlyEqual(left.spring, right.spring, numTol)) return false;
            if (!NearlyEqual(left.stiffness, right.stiffness, numTol)) return false;
            if (!NearlyEqual(left.gravity, right.gravity, numTol)) return false;

            // gravityFalloff only matters when gravity != 0
            bool leftHasGravity = Mathf.Abs(left.gravity) > 1e-6f;
            bool rightHasGravity = Mathf.Abs(right.gravity) > 1e-6f;
            if (leftHasGravity || rightHasGravity)
            {
                if (!NearlyEqual(left.gravityFalloff, right.gravityFalloff, numTol)) return false;
            }

            if (!NearlyEqual(left.immobile, right.immobile, numTol)) return false;
            if (!NearlyEqual(left.radius, right.radius, numTol)) return false;
            if (!NearlyEqual(left.stretchMotion, right.stretchMotion, numTol)) return false;
            if (!NearlyEqual(left.maxStretch, right.maxStretch, numTol)) return false;
            if (!NearlyEqual(left.maxSquish, right.maxSquish, numTol)) return false;

            // 7. Limits (local coordinate frame)
            if (!settings.IgnoreLimitsRotation)
            {
                if (!NearlyEqual(left.maxAngleX, right.maxAngleX, numTol)) return false;
                if (!NearlyEqual(left.maxAngleZ, right.maxAngleZ, numTol)) return false;
                if (!Vec3Equal(left.limitRotation, right.limitRotation, numTol)) return false;
            }

            if (!settings.IgnoreEndpointPosition)
            {
                if (!Vec3Equal(left.endpointPosition, right.endpointPosition, numTol)) return false;
            }

            // Optional name-based L/R isolation when directional limits exist
            if (settings.IsolateSidesByName
                && (settings.Strategy == PhysBoneAutoMerger.MergeStrategy.UltraStrict
                    || settings.Strategy == PhysBoneAutoMerger.MergeStrategy.Strict))
            {
                bool hasDirectionalLimits =
                    left.limitRotation != Vector3.zero
                    || right.limitRotation != Vector3.zero
                    || left.limitType == VRCPhysBoneBase.LimitType.Hinge
                    || left.limitType == VRCPhysBoneBase.LimitType.Polar;

                if (hasDirectionalLimits)
                {
                    int sideA = PhysBoneScaleMath.GetBoneSideByName(left.name);
                    int sideB = PhysBoneScaleMath.GetBoneSideByName(right.name);
                    if (sideA != 0 && sideB != 0 && sideA != sideB) return false;
                }
            }

            // 8. Resolved Permissions (fixes v1 PermissionFilter reference-equality bug!)
            if (PhysBoneSdkAccess.ResolveAdvancedPermission(left.allowCollision, left.collisionFilter)
                != PhysBoneSdkAccess.ResolveAdvancedPermission(right.allowCollision, right.collisionFilter))
                return false;
            if (PhysBoneSdkAccess.ResolveAdvancedPermission(left.allowGrabbing, left.grabFilter)
                != PhysBoneSdkAccess.ResolveAdvancedPermission(right.allowGrabbing, right.grabFilter))
                return false;
            if (PhysBoneSdkAccess.ResolveAdvancedPermission(left.allowPosing, left.poseFilter)
                != PhysBoneSdkAccess.ResolveAdvancedPermission(right.allowPosing, right.poseFilter))
                return false;

            if (left.snapToHand != right.snapToHand) return false;
            if (!NearlyEqual(left.grabMovement, right.grabMovement, numTol)) return false;

            // 9. Exact Collider Set equality (prevents collision check-count explosion)
            if (!settings.AllowDisjointColliders)
            {
                if (!AreColliderSetsEqual(left.colliders, right.colliders)) return false;
            }

            // 10. Normalized Deep AnimationCurve equality + Chain Length equality
            if (!settings.IgnoreCurves)
            {
                bool anyCurveActive = PhysBoneSdkAccess.HasAnyActiveCurve(left)
                    || PhysBoneSdkAccess.HasAnyActiveCurve(right);

                if (anyCurveActive)
                {
                    int lenL = PhysBoneSdkAccess.ComputeMaxChainLength(left, allOtherPhysBoneRoots);
                    int lenR = PhysBoneSdkAccess.ComputeMaxChainLength(right, allOtherPhysBoneRoots);
                    if (lenL != lenR) return false;
                }

                if (!PhysBoneCurveComparer.AreNormalizedCurvesEqual(left.pull, left.pullCurve, right.pull, right.pullCurve, curveTol)) return false;
                if (!PhysBoneCurveComparer.AreNormalizedCurvesEqual(left.spring, left.springCurve, right.spring, right.springCurve, curveTol)) return false;
                if (!PhysBoneCurveComparer.AreNormalizedCurvesEqual(left.stiffness, left.stiffnessCurve, right.stiffness, right.stiffnessCurve, curveTol)) return false;
                if (!PhysBoneCurveComparer.AreNormalizedCurvesEqual(left.gravity, left.gravityCurve, right.gravity, right.gravityCurve, curveTol)) return false;

                if (leftHasGravity || rightHasGravity)
                {
                    if (!PhysBoneCurveComparer.AreNormalizedCurvesEqual(left.gravityFalloff, left.gravityFalloffCurve, right.gravityFalloff, right.gravityFalloffCurve, curveTol))
                        return false;
                }

                if (!PhysBoneCurveComparer.AreNormalizedCurvesEqual(left.immobile, left.immobileCurve, right.immobile, right.immobileCurve, curveTol)) return false;
                if (!PhysBoneCurveComparer.AreNormalizedCurvesEqual(left.radius, left.radiusCurve, right.radius, right.radiusCurve, curveTol)) return false;
                if (!PhysBoneCurveComparer.AreNormalizedCurvesEqual(left.stretchMotion, left.stretchMotionCurve, right.stretchMotion, right.stretchMotionCurve, curveTol)) return false;
                if (!PhysBoneCurveComparer.AreNormalizedCurvesEqual(left.maxStretch, left.maxStretchCurve, right.maxStretch, right.maxStretchCurve, curveTol)) return false;
                if (!PhysBoneCurveComparer.AreNormalizedCurvesEqual(left.maxSquish, left.maxSquishCurve, right.maxSquish, right.maxSquishCurve, curveTol)) return false;

                if (!settings.IgnoreLimitsRotation)
                {
                    if (!PhysBoneCurveComparer.AreNormalizedCurvesEqual(left.maxAngleX, left.maxAngleXCurve, right.maxAngleX, right.maxAngleXCurve, curveTol)) return false;
                    if (!PhysBoneCurveComparer.AreNormalizedCurvesEqual(left.maxAngleZ, left.maxAngleZCurve, right.maxAngleZ, right.maxAngleZCurve, curveTol)) return false;
                    if (!PhysBoneCurveComparer.AreNormalizedCurvesEqual(left.limitRotation.x, left.limitRotationXCurve, right.limitRotation.x, right.limitRotationXCurve, curveTol)) return false;
                    if (!PhysBoneCurveComparer.AreNormalizedCurvesEqual(left.limitRotation.y, left.limitRotationYCurve, right.limitRotation.y, right.limitRotationYCurve, curveTol)) return false;
                    if (!PhysBoneCurveComparer.AreNormalizedCurvesEqual(left.limitRotation.z, left.limitRotationZCurve, right.limitRotation.z, right.limitRotationZCurve, curveTol)) return false;
                }
            }

            // 11. Ignore Transforms equality (set-based, order-independent, ignoring nulls)
            if (!AreTransformSetsEqual(left.ignoreTransforms, right.ignoreTransforms)) return false;

            return true;
        }

        private static bool IsExcluded(Transform t, List<Transform> excluded)
        {
            if (t == null || excluded == null || excluded.Count == 0) return false;
            for (int i = 0; i < excluded.Count; i++)
            {
                var ex = excluded[i];
                if (ex != null && (t == ex || t.IsChildOf(ex))) return true;
            }
            return false;
        }

        private static bool NearlyEqual(float a, float b, float tol)
        {
            if (float.IsNaN(a) || float.IsNaN(b)) return false;
            if (float.IsInfinity(a) || float.IsInfinity(b)) return a == b;
            return Mathf.Abs(a - b) <= tol;
        }

        private static bool Vec3Equal(Vector3 a, Vector3 b, float tol)
        {
            return NearlyEqual(a.x, b.x, tol)
                && NearlyEqual(a.y, b.y, tol)
                && NearlyEqual(a.z, b.z, tol);
        }

        public static bool AreColliderSetsEqual(
            List<VRCPhysBoneColliderBase> a,
            List<VRCPhysBoneColliderBase> b)
        {
            var setA = new HashSet<VRCPhysBoneColliderBase>();
            if (a != null)
            {
                for (int i = 0; i < a.Count; i++)
                    if (a[i] != null) setA.Add(a[i]);
            }

            var setB = new HashSet<VRCPhysBoneColliderBase>();
            if (b != null)
            {
                for (int i = 0; i < b.Count; i++)
                    if (b[i] != null) setB.Add(b[i]);
            }

            return setA.SetEquals(setB);
        }

        private static bool AreTransformSetsEqual(List<Transform> a, List<Transform> b)
        {
            var setA = new HashSet<Transform>();
            if (a != null)
            {
                for (int i = 0; i < a.Count; i++)
                    if (a[i] != null) setA.Add(a[i]);
            }

            var setB = new HashSet<Transform>();
            if (b != null)
            {
                for (int i = 0; i < b.Count; i++)
                    if (b[i] != null) setB.Add(b[i]);
            }

            return setA.SetEquals(setB);
        }
    }
}
#endif
