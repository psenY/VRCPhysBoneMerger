#if UNITY_EDITOR && PSENY7_NDMF_AVAILABLE
using nadena.dev.ndmf;
using PsenY7.VRCPhysBoneMerger.NDMF;

[assembly: ExportsPlugin(typeof(PhysBoneMergeNdmfPlugin))]

namespace PsenY7.VRCPhysBoneMerger.NDMF
{
    /// <summary>
    /// NDMF plugin executing compatible PhysBone merging during BuildPhase.Optimizing
    /// (after Modular Avatar, VRCFury, and NDMF outfit builders have finished).
    /// Marks the processed avatar in PhysBoneBuildGuard so the fallback SDK hook never double-executes.
    /// </summary>
    public class PhysBoneMergeNdmfPlugin : Plugin<PhysBoneMergeNdmfPlugin>
    {
        public override string QualifiedName => "pseny7.vrc.physbone-merger";
        public override string DisplayName => "VRC PhysBone Merger";

        protected override void Configure()
        {
            InPhase(BuildPhase.Optimizing)
                .Run("Merge compatible PhysBones", ctx =>
                {
                    if (ctx == null || ctx.AvatarRootObject == null) return;
                    bool ok = PhysBoneBuildHook.ProcessAvatar(ctx.AvatarRootObject, "NDMF BuildPhase.Optimizing");
                    if (!ok)
                    {
                        throw new System.InvalidOperationException(
                            $"[VRC PhysBone Merger] Failed while merging PhysBones on \"{ctx.AvatarRootObject.name}\". See Console for details.");
                    }
                });
        }
    }
}
#endif
