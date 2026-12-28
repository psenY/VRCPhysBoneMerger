#if UNITY_EDITOR
using UnityEngine;

namespace PsenY7.VRCPhysBoneMerger
{
    /// <summary>
    /// Exact normalized AnimationCurve comparison covering keys (time, value, tangents,
    /// weights, weightedMode) and wrap modes, with scalar==0 normalization.
    /// </summary>
    public static class PhysBoneCurveComparer
    {
        public static AnimationCurve NormalizeCurve(AnimationCurve curve, float scalarBase)
        {
            if (Mathf.Abs(scalarBase) <= 1e-6f) return null;
            if (curve == null || curve.length == 0) return null;
            return curve;
        }

        public static bool IsConstantOne(AnimationCurve curve, float tolerance)
        {
            if (curve == null || curve.length == 0) return true;

            var keys = curve.keys;
            for (int i = 0; i < keys.Length; i++)
            {
                if (Mathf.Abs(keys[i].value - 1f) > tolerance) return false;
                if (i < keys.Length - 1)
                {
                    if (!NearlyEqual(keys[i].outTangent, 0f, tolerance) && !float.IsInfinity(keys[i].outTangent))
                        return false;
                    if (!NearlyEqual(keys[i + 1].inTangent, 0f, tolerance) && !float.IsInfinity(keys[i + 1].inTangent))
                        return false;
                }
            }
            return true;
        }

        public static bool AreNormalizedCurvesEqual(
            float scalarLeft,
            AnimationCurve curveLeft,
            float scalarRight,
            AnimationCurve curveRight,
            float tolerance)
        {
            var a = NormalizeCurve(curveLeft, scalarLeft);
            var b = NormalizeCurve(curveRight, scalarRight);

            // Treat null curve as constant 1.0 when the other curve is constant 1.0
            if (a == null && b == null) return true;
            if (a == null) return IsConstantOne(b, tolerance);
            if (b == null) return IsConstantOne(a, tolerance);

            return AreCurvesDeepEqual(a, b, tolerance);
        }

        public static bool AreCurvesDeepEqual(AnimationCurve a, AnimationCurve b, float tolerance)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a == null && b == null) return true;
            if (a == null || b == null) return false;

            if (a.preWrapMode != b.preWrapMode || a.postWrapMode != b.postWrapMode) return false;

            var ka = a.keys;
            var kb = b.keys;
            if (ka.Length != kb.Length) return false;

            for (int i = 0; i < ka.Length; i++)
            {
                Keyframe k1 = ka[i];
                Keyframe k2 = kb[i];

                if (!NearlyEqual(k1.time, k2.time, tolerance)) return false;
                if (!NearlyEqual(k1.value, k2.value, tolerance)) return false;
                if (!TangentsEqual(k1.inTangent, k2.inTangent, tolerance)) return false;
                if (!TangentsEqual(k1.outTangent, k2.outTangent, tolerance)) return false;
                if (k1.weightedMode != k2.weightedMode) return false;

                // Compare weights whenever weightedMode includes the side
                bool compareInWeight = k1.weightedMode == WeightedMode.In || k1.weightedMode == WeightedMode.Both;
                bool compareOutWeight = k1.weightedMode == WeightedMode.Out || k1.weightedMode == WeightedMode.Both;

                if (compareInWeight && !NearlyEqual(k1.inWeight, k2.inWeight, tolerance)) return false;
                if (compareOutWeight && !NearlyEqual(k1.outWeight, k2.outWeight, tolerance)) return false;
            }

            return true;
        }

        private static bool NearlyEqual(float a, float b, float tol)
        {
            if (float.IsNaN(a) || float.IsNaN(b)) return false;
            if (float.IsInfinity(a) || float.IsInfinity(b)) return a == b;
            return Mathf.Abs(a - b) <= tol;
        }

        private static bool TangentsEqual(float a, float b, float tol)
        {
            if (float.IsNaN(a) || float.IsNaN(b)) return false;
            if (float.IsInfinity(a) || float.IsInfinity(b))
            {
                return float.IsPositiveInfinity(a) == float.IsPositiveInfinity(b)
                    && float.IsNegativeInfinity(a) == float.IsNegativeInfinity(b);
            }
            return Mathf.Abs(a - b) <= tol;
        }
    }
}
#endif
