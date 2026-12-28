#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Animations;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.PhysBone.Components;

namespace PsenY7.VRCPhysBoneMerger
{
    /// <summary>
    /// Centralized, SDK-version-safe accessor for VRChat PhysBone 3.4..3.10.4 fields and constraints.
    /// Avoids hard compile dependencies on newer SDK members (such as ignoreOtherPhysBones or VRCConstraintBase).
    /// </summary>
    internal static class PhysBoneSdkAccess
    {
        private static readonly FieldInfo IgnoreOtherPhysBonesField =
            typeof(VRCPhysBoneBase).GetField("ignoreOtherPhysBones", BindingFlags.Public | BindingFlags.Instance)
            ?? typeof(VRCPhysBone).GetField("ignoreOtherPhysBones", BindingFlags.Public | BindingFlags.Instance);

        private static readonly Type VrcConstraintBaseType = FindType("VRC.Dynamics.VRCConstraintBase");

        public static readonly string[] PhysBoneParamSuffixes =
        {
            "_IsGrabbed",
            "_IsPosed",
            "_Angle",
            "_Stretch",
            "_Squish"
        };

        private static Type FindType(string fullName)
        {
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                var type = assemblies[i].GetType(fullName, false);
                if (type != null) return type;
            }
            return null;
        }

        public static Transform GetEffectiveRoot(VRCPhysBone bone)
        {
            if (bone == null) return null;
            return bone.rootTransform != null ? bone.rootTransform : bone.transform;
        }

        public static bool GetIgnoreOtherPhysBones(VRCPhysBone bone)
        {
            if (bone == null || IgnoreOtherPhysBonesField == null) return false;
            try
            {
                object val = IgnoreOtherPhysBonesField.GetValue(bone);
                return val is bool b && b;
            }
            catch
            {
                return false;
            }
        }

        public static void SetIgnoreOtherPhysBones(VRCPhysBone bone, bool value)
        {
            if (bone == null || IgnoreOtherPhysBonesField == null) return;
            try
            {
                IgnoreOtherPhysBonesField.SetValue(bone, value);
            }
            catch
            {
                // Ignore if SDK field is unavailable or read-only
            }
        }

        public static (bool allowSelf, bool allowOthers) ResolveAdvancedPermission(
            VRCPhysBoneBase.AdvancedBool mode,
            VRCPhysBoneBase.PermissionFilter filter)
        {
            switch (mode)
            {
                case VRCPhysBoneBase.AdvancedBool.False:
                    return (false, false);
                case VRCPhysBoneBase.AdvancedBool.True:
                    return (true, true);
                case VRCPhysBoneBase.AdvancedBool.Other:
                default:
                    if (filter == null) return (false, false);
                    return (filter.allowSelf, filter.allowOthers);
            }
        }

        public static bool IsGrabbingAllowed(VRCPhysBone bone)
        {
            if (bone == null) return false;
            var resolved = ResolveAdvancedPermission(bone.allowGrabbing, bone.grabFilter);
            return resolved.allowSelf || resolved.allowOthers;
        }

        public static bool IsCollisionAllowed(VRCPhysBone bone)
        {
            if (bone == null) return false;
            var resolved = ResolveAdvancedPermission(bone.allowCollision, bone.collisionFilter);
            return resolved.allowSelf || resolved.allowOthers;
        }

        public static bool HasConstraintComponent(GameObject go)
        {
            if (go == null) return false;

            // Unity built-in constraints (Position, Rotation, Scale, Parent, Aim, LookAt)
            if (go.GetComponent<IConstraint>() != null) return true;

            // VRChat Constraints (SDK 3.7+)
            if (VrcConstraintBaseType != null && go.GetComponent(VrcConstraintBaseType) != null)
            {
                return true;
            }

            return false;
        }

        public static bool HasAnyConstraintInChain(VRCPhysBone bone)
        {
            var transforms = CollectAffectedTransforms(bone, null);
            for (int i = 0; i < transforms.Count; i++)
            {
                if (transforms[i] != null && HasConstraintComponent(transforms[i].gameObject))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Collects all transforms affected by this PhysBone (root + non-ignored descendants).
        /// Stops recursion when encountering an ignored transform or another PhysBone root when ignoreOtherPhysBones is true.
        /// </summary>
        public static List<Transform> CollectAffectedTransforms(
            VRCPhysBone bone,
            HashSet<Transform> allOtherPhysBoneRoots)
        {
            var result = new List<Transform>();
            if (bone == null) return result;

            Transform root = GetEffectiveRoot(bone);
            if (root == null) return result;

            var ignored = new HashSet<Transform>();
            if (bone.ignoreTransforms != null)
            {
                for (int i = 0; i < bone.ignoreTransforms.Count; i++)
                {
                    if (bone.ignoreTransforms[i] != null)
                        ignored.Add(bone.ignoreTransforms[i]);
                }
            }

            bool ignoreOthers = GetIgnoreOtherPhysBones(bone);
            var visited = new HashSet<Transform>();

            void Traverse(Transform current)
            {
                if (current == null || !visited.Add(current)) return;

                if (current != root)
                {
                    if (ignored.Contains(current)) return;
                    if (ignoreOthers && allOtherPhysBoneRoots != null && allOtherPhysBoneRoots.Contains(current))
                        return;
                }

                result.Add(current);

                if (bone.multiChildType == VRCPhysBoneBase.MultiChildType.First && current.childCount > 0)
                {
                    // MultiChildType.First follows only the first non-ignored child
                    for (int i = 0; i < current.childCount; i++)
                    {
                        var child = current.GetChild(i);
                        if (child == null) continue;
                        if (ignored.Contains(child)) continue;
                        if (ignoreOthers && allOtherPhysBoneRoots != null && allOtherPhysBoneRoots.Contains(child))
                            continue;
                        Traverse(child);
                        break;
                    }
                    return;
                }

                for (int i = 0; i < current.childCount; i++)
                {
                    Traverse(current.GetChild(i));
                }
            }

            Traverse(root);
            return result;
        }

        /// <summary>
        /// Computes affected transform count including the optional virtual endpoint bone.
        /// </summary>
        public static int CountAffectedTransforms(VRCPhysBone bone, HashSet<Transform> allOtherPhysBoneRoots)
        {
            if (bone == null) return 0;
            var list = CollectAffectedTransforms(bone, allOtherPhysBoneRoots);
            int count = list.Count;
            if (bone.endpointPosition != Vector3.zero)
            {
                // Each leaf transform gains a virtual endpoint
                var set = new HashSet<Transform>(list);
                for (int i = 0; i < list.Count; i++)
                {
                    var t = list[i];
                    bool hasIncludedChild = false;
                    for (int c = 0; c < t.childCount; c++)
                    {
                        if (set.Contains(t.GetChild(c)))
                        {
                            hasIncludedChild = true;
                            break;
                        }
                    }
                    if (!hasIncludedChild) count++;
                }
            }
            return count;
        }

        /// <summary>
        /// Computes maximum chain depth (plus 1 when endpointPosition is non-zero).
        /// Matches VRChat's normalized [0..1] curve evaluation range.
        /// </summary>
        public static int ComputeMaxChainLength(VRCPhysBone bone, HashSet<Transform> allOtherPhysBoneRoots = null)
        {
            if (bone == null) return 0;
            Transform root = GetEffectiveRoot(bone);
            if (root == null) return 0;

            var ignored = new HashSet<Transform>();
            if (bone.ignoreTransforms != null)
            {
                for (int i = 0; i < bone.ignoreTransforms.Count; i++)
                {
                    if (bone.ignoreTransforms[i] != null) ignored.Add(bone.ignoreTransforms[i]);
                }
            }
            bool ignoreOthers = GetIgnoreOtherPhysBones(bone);

            int Dfs(Transform current)
            {
                int maxChild = 0;
                for (int i = 0; i < current.childCount; i++)
                {
                    var child = current.GetChild(i);
                    if (child == null) continue;
                    if (ignored.Contains(child)) continue;
                    if (ignoreOthers && allOtherPhysBoneRoots != null && allOtherPhysBoneRoots.Contains(child))
                        continue;

                    int d = Dfs(child);
                    if (d > maxChild) maxChild = d;

                    if (bone.multiChildType == VRCPhysBoneBase.MultiChildType.First)
                        break;
                }
                return 1 + maxChild;
            }

            int depth = Dfs(root);
            if (bone.endpointPosition != Vector3.zero) depth += 1;
            return depth;
        }

        public static bool HasAnyActiveNonConstantCurve(VRCPhysBone bone, float curveTol)
        {
            if (bone == null) return false;
            return IsActiveNonConstant(bone.pull, bone.pullCurve, curveTol)
                || IsActiveNonConstant(bone.spring, bone.springCurve, curveTol)
                || IsActiveNonConstant(bone.stiffness, bone.stiffnessCurve, curveTol)
                || IsActiveNonConstant(bone.gravity, bone.gravityCurve, curveTol)
                || (Mathf.Abs(bone.gravity) > 1e-6f && IsActiveNonConstant(bone.gravityFalloff, bone.gravityFalloffCurve, curveTol))
                || IsActiveNonConstant(bone.immobile, bone.immobileCurve, curveTol)
                || IsActiveNonConstant(bone.radius, bone.radiusCurve, curveTol)
                || IsActiveNonConstant(bone.maxAngleX, bone.maxAngleXCurve, curveTol)
                || IsActiveNonConstant(bone.maxAngleZ, bone.maxAngleZCurve, curveTol)
                || IsActiveNonConstant(bone.limitRotation.x, bone.limitRotationXCurve, curveTol)
                || IsActiveNonConstant(bone.limitRotation.y, bone.limitRotationYCurve, curveTol)
                || IsActiveNonConstant(bone.limitRotation.z, bone.limitRotationZCurve, curveTol)
                || IsActiveNonConstant(bone.stretchMotion, bone.stretchMotionCurve, curveTol)
                || IsActiveNonConstant(bone.maxStretch, bone.maxStretchCurve, curveTol)
                || IsActiveNonConstant(bone.maxSquish, bone.maxSquishCurve, curveTol);
        }

        public static bool HasAnyActiveCurve(VRCPhysBone bone)
        {
            if (bone == null) return false;
            return PhysBoneCurveComparer.NormalizeCurve(bone.pullCurve, bone.pull) != null
                || PhysBoneCurveComparer.NormalizeCurve(bone.springCurve, bone.spring) != null
                || PhysBoneCurveComparer.NormalizeCurve(bone.stiffnessCurve, bone.stiffness) != null
                || PhysBoneCurveComparer.NormalizeCurve(bone.gravityCurve, bone.gravity) != null
                || (Mathf.Abs(bone.gravity) > 1e-6f && PhysBoneCurveComparer.NormalizeCurve(bone.gravityFalloffCurve, bone.gravityFalloff) != null)
                || PhysBoneCurveComparer.NormalizeCurve(bone.immobileCurve, bone.immobile) != null
                || PhysBoneCurveComparer.NormalizeCurve(bone.radiusCurve, bone.radius) != null
                || PhysBoneCurveComparer.NormalizeCurve(bone.maxAngleXCurve, bone.maxAngleX) != null
                || PhysBoneCurveComparer.NormalizeCurve(bone.maxAngleZCurve, bone.maxAngleZ) != null
                || PhysBoneCurveComparer.NormalizeCurve(bone.limitRotationXCurve, bone.limitRotation.x) != null
                || PhysBoneCurveComparer.NormalizeCurve(bone.limitRotationYCurve, bone.limitRotation.y) != null
                || PhysBoneCurveComparer.NormalizeCurve(bone.limitRotationZCurve, bone.limitRotation.z) != null
                || PhysBoneCurveComparer.NormalizeCurve(bone.stretchMotionCurve, bone.stretchMotion) != null
                || PhysBoneCurveComparer.NormalizeCurve(bone.maxStretchCurve, bone.maxStretch) != null
                || PhysBoneCurveComparer.NormalizeCurve(bone.maxSquishCurve, bone.maxSquish) != null;
        }

        private static bool IsActiveNonConstant(float scalar, AnimationCurve curve, float tol)
        {
            var normalized = PhysBoneCurveComparer.NormalizeCurve(curve, scalar);
            if (normalized == null) return false;
            return !PhysBoneCurveComparer.IsConstantOne(normalized, tol);
        }
    }
}
#endif
