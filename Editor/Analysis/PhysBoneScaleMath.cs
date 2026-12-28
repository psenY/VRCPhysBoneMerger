#if UNITY_EDITOR
using System.Text.RegularExpressions;
using UnityEngine;

namespace PsenY7.VRCPhysBoneMerger
{
    /// <summary>
    /// Mathematical lossyScale sign-parity and handedness helpers to prevent
    /// mirrored/negative-scale physics distortion without relying solely on name heuristics.
    /// </summary>
    public static class PhysBoneScaleMath
    {
        private static readonly Regex LeftPattern =
            new Regex(@"(^|_|\.| |-)(l|left)($|_|\.| |-)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex RightPattern =
            new Regex(@"(^|_|\.| |-)(r|right)($|_|\.| |-)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>
        /// Returns a 3-bit sign mask representing negative X/Y/Z axes of lossyScale.
        /// Negative axes flip local coordinate frames and break directional limits if merged blindly.
        /// </summary>
        public static int GetScaleSignMask(Transform t)
        {
            if (t == null) return 0;
            Vector3 s = t.lossyScale;
            int mask = 0;
            if (s.x < 0f) mask |= 1;
            if (s.y < 0f) mask |= 2;
            if (s.z < 0f) mask |= 4;
            return mask;
        }

        /// <summary>
        /// True if the transform's world-space scale matrix has negative determinant (handedness inversion / mirror).
        /// </summary>
        public static bool HasNegativeDeterminant(Transform t)
        {
            if (t == null) return false;
            Vector3 s = t.lossyScale;
            return (s.x * s.y * s.z) < 0f;
        }

        /// <summary>
        /// Checks exact axis sign parity AND determinant parity between two transforms.
        /// </summary>
        public static bool HaveCompatibleScaleParity(Transform a, Transform b)
        {
            if (a == null || b == null) return false;
            return GetScaleSignMask(a) == GetScaleSignMask(b)
                && HasNegativeDeterminant(a) == HasNegativeDeterminant(b);
        }

        /// <summary>
        /// Effective uniform PhysBone scale factor matching VRChat/AAO max(|lossyScale|).
        /// </summary>
        public static float GetEffectivePhysBoneScale(Transform t)
        {
            if (t == null) return 1f;
            Vector3 s = t.lossyScale;
            return Mathf.Max(Mathf.Abs(s.x), Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z)));
        }

        /// <summary>
        /// Optional name-based side classifier (1 = Left, 2 = Right, 0 = Center/Unknown).
        /// Used only as an extra safety guard when IsolateSidesByName is enabled.
        /// </summary>
        public static int GetBoneSideByName(string name)
        {
            if (string.IsNullOrEmpty(name)) return 0;
            if (LeftPattern.IsMatch(name)) return 1;
            if (RightPattern.IsMatch(name)) return 2;
            return 0;
        }
    }
}
#endif
