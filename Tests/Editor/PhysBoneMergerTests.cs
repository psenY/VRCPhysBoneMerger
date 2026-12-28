using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Animations;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;
using VRC.SDKBase;

namespace PsenY7.VRCPhysBoneMerger.Tests
{
    public class PhysBoneMergerTests
    {
        private readonly List<Object> _cleanupObjects = new List<Object>();
        private readonly List<string> _tempAssetPaths = new List<string>();

        [SetUp]
        public void SetUp()
        {
            PhysBoneBuildGuard.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _cleanupObjects.Count - 1; i >= 0; i--)
            {
                if (_cleanupObjects[i] != null)
                    Object.DestroyImmediate(_cleanupObjects[i]);
            }
            _cleanupObjects.Clear();

            for (int i = 0; i < _tempAssetPaths.Count; i++)
            {
                if (!string.IsNullOrEmpty(_tempAssetPaths[i]))
                    AssetDatabase.DeleteAsset(_tempAssetPaths[i]);
            }
            _tempAssetPaths.Clear();

            string tempDir = "Assets/__TempPBMergerTests";
            if (AssetDatabase.IsValidFolder(tempDir) &&
                (!Directory.Exists(tempDir) || Directory.GetFileSystemEntries(tempDir).Length == 0))
            {
                AssetDatabase.DeleteAsset(tempDir);
            }

            PhysBoneBuildGuard.Reset();
        }

        private GameObject CreateAvatarRoot(string name = "TestAvatar")
        {
            var go = new GameObject(name);
            _cleanupObjects.Add(go);
            return go;
        }

        private Transform CreateChild(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private VRCPhysBone AddDefaultPhysBone(Transform target)
        {
            var pb = target.gameObject.AddComponent<VRCPhysBone>();
            pb.rootTransform = null;
            pb.version = VRCPhysBoneBase.Version.Version_1_0;
            pb.integrationType = VRCPhysBoneBase.IntegrationType.Simplified;
            pb.multiChildType = VRCPhysBoneBase.MultiChildType.Ignore;
            pb.limitType = VRCPhysBoneBase.LimitType.Angle;
            pb.pull = 0.2f;
            pb.spring = 0.2f;
            pb.stiffness = 0.2f;
            pb.gravity = 0f;
            pb.gravityFalloff = 0f;
            pb.immobile = 0f;
            pb.radius = 0.05f;
            pb.maxAngleX = 45f;
            pb.maxAngleZ = 45f;
            pb.limitRotation = Vector3.zero;
            pb.endpointPosition = Vector3.zero;
            pb.allowGrabbing = VRCPhysBoneBase.AdvancedBool.False;
            pb.allowPosing = VRCPhysBoneBase.AdvancedBool.False;
            pb.allowCollision = VRCPhysBoneBase.AdvancedBool.True;
            pb.collisionFilter = new VRCPhysBoneBase.PermissionFilter { allowSelf = true, allowOthers = true };
            pb.grabFilter = new VRCPhysBoneBase.PermissionFilter { allowSelf = false, allowOthers = false };
            pb.poseFilter = new VRCPhysBoneBase.PermissionFilter { allowSelf = false, allowOthers = false };
            pb.isAnimated = false;
            pb.resetWhenDisabled = false;
            pb.parameter = string.Empty;
            pb.colliders = new List<VRCPhysBoneColliderBase>();
            pb.ignoreTransforms = new List<Transform>();
            return pb;
        }

        private PhysBoneAutoMerger AddMerger(GameObject avatar)
        {
            var m = avatar.AddComponent<PhysBoneAutoMerger>();
            m.Strategy = PhysBoneAutoMerger.MergeStrategy.Strict;
            m.EnabledOnUpload = true;
            m.DeduplicateColliders = true;
            m.MaxTransformsPerComponent = 128;
            m.IsolateAnimatedPhysBones = true;
            m.IsolateParameterizedPhysBones = true;
            m.IsolateSidesByName = true;
            m.AllowDisjointColliders = false;
            m.AllowRootPromotionWithCurves = false;
            return m;
        }

        private AnimatorController CreateTempController(string name)
        {
            string dir = "Assets/__TempPBMergerTests";
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string path = $"{dir}/{name}_{System.Guid.NewGuid():N}.controller";
            var ac = AnimatorController.CreateAnimatorControllerAtPath(path);
            _tempAssetPaths.Add(path);
            return ac;
        }

        private AnimationClip CreateTempClip(string name)
        {
            var clip = new AnimationClip { name = name };
            _cleanupObjects.Add(clip);
            return clip;
        }

        private void AssignFxController(GameObject avatar, AnimatorController ac)
        {
            var desc = avatar.GetComponent<VRCAvatarDescriptor>() ?? avatar.AddComponent<VRCAvatarDescriptor>();
            desc.customizeAnimationLayers = true;
            var baseLayers = desc.baseAnimationLayers;
            if (baseLayers == null || baseLayers.Length < 5)
            {
                baseLayers = new VRCAvatarDescriptor.CustomAnimLayer[5];
                for (int i = 0; i < 5; i++)
                {
                    baseLayers[i] = new VRCAvatarDescriptor.CustomAnimLayer
                    {
                        type = (VRCAvatarDescriptor.AnimLayerType)i,
                        isDefault = true
                    };
                }
            }
            baseLayers[4].type = VRCAvatarDescriptor.AnimLayerType.FX;
            baseLayers[4].isDefault = false;
            baseLayers[4].animatorController = ac;
            desc.baseAnimationLayers = baseLayers;
        }

        // 1. Runtime component implements IEditorOnly
        [Test]
        public void RuntimeComponent_ImplementsIEditorOnly()
        {
            Assert.IsTrue(typeof(IEditorOnly).IsAssignableFrom(typeof(PhysBoneAutoMerger)));
        }

        // 2. Compatibility Matrix
        [Test]
        public void Compatibility_BlocksVersionMismatch_V1_0_vs_V1_1()
        {
            var avatar = CreateAvatarRoot();
            var hips = CreateChild(avatar.transform, "Hips");
            var a = AddDefaultPhysBone(CreateChild(hips, "Skirt_1"));
            var b = AddDefaultPhysBone(CreateChild(hips, "Skirt_2"));
            a.version = VRCPhysBoneBase.Version.Version_1_0;
            b.version = VRCPhysBoneBase.Version.Version_1_1;

            var merger = AddMerger(avatar);
            Assert.AreEqual(0, PhysBoneMergeCore.Scan(avatar, merger).Count);
        }

        [Test]
        public void Compatibility_BlocksIntegrationType_MultiChild_LimitType_ResetWhenDisabled()
        {
            var avatar = CreateAvatarRoot();
            var hips = CreateChild(avatar.transform, "Hips");
            var a = AddDefaultPhysBone(CreateChild(hips, "Chain_1"));
            var b = AddDefaultPhysBone(CreateChild(hips, "Chain_2"));
            var merger = AddMerger(avatar);

            b.integrationType = VRCPhysBoneBase.IntegrationType.Advanced;
            Assert.AreEqual(0, PhysBoneMergeCore.Scan(avatar, merger).Count);
            b.integrationType = a.integrationType;

            b.limitType = VRCPhysBoneBase.LimitType.Hinge;
            Assert.AreEqual(0, PhysBoneMergeCore.Scan(avatar, merger).Count);
            b.limitType = a.limitType;

            b.resetWhenDisabled = true;
            Assert.AreEqual(0, PhysBoneMergeCore.Scan(avatar, merger).Count);
            b.resetWhenDisabled = false;

            b.isAnimated = true;
            Assert.AreEqual(0, PhysBoneMergeCore.Scan(avatar, merger).Count);
            b.isAnimated = false;

            b.multiChildType = VRCPhysBoneBase.MultiChildType.Average;
            Assert.AreEqual(0, PhysBoneMergeCore.Scan(avatar, merger).Count);
            b.multiChildType = VRCPhysBoneBase.MultiChildType.Ignore;

            b.allowGrabbing = VRCPhysBoneBase.AdvancedBool.True;
            Assert.AreEqual(0, PhysBoneMergeCore.Scan(avatar, merger).Count);
            b.allowGrabbing = VRCPhysBoneBase.AdvancedBool.False;

            b.allowPosing = VRCPhysBoneBase.AdvancedBool.True;
            Assert.AreEqual(0, PhysBoneMergeCore.Scan(avatar, merger).Count);
            b.allowPosing = VRCPhysBoneBase.AdvancedBool.False;

            // Now identical -> must merge!
            Assert.AreEqual(1, PhysBoneMergeCore.Scan(avatar, merger).Count);
        }

        [Test]
        public void Compatibility_PermissionFilterUsesResolvedValueEqualityNotReference()
        {
            var avatar = CreateAvatarRoot();
            var hips = CreateChild(avatar.transform, "Hips");
            var a = AddDefaultPhysBone(CreateChild(hips, "Hair_1"));
            var b = AddDefaultPhysBone(CreateChild(hips, "Hair_2"));

            // Distinct PermissionFilter instances with identical resolved permissions
            a.allowCollision = VRCPhysBoneBase.AdvancedBool.Other;
            a.collisionFilter = new VRCPhysBoneBase.PermissionFilter { allowSelf = true, allowOthers = false };
            b.allowCollision = VRCPhysBoneBase.AdvancedBool.Other;
            b.collisionFilter = new VRCPhysBoneBase.PermissionFilter { allowSelf = true, allowOthers = false };

            var merger = AddMerger(avatar);
            Assert.AreEqual(1, PhysBoneMergeCore.Scan(avatar, merger).Count);

            // Different resolved permissions must block merge
            b.collisionFilter.allowOthers = true;
            Assert.AreEqual(0, PhysBoneMergeCore.Scan(avatar, merger).Count);
        }

        // 3. Deep AnimationCurve Equality
        [Test]
        public void CurveComparer_DetectsTangentWeightWrapAndSpikeDifferences()
        {
            var baseCurve = new AnimationCurve(
                new Keyframe(0f, 1f, 0f, 0f),
                new Keyframe(1f, 0.5f, 0f, 0f));
            var clone = new AnimationCurve(
                new Keyframe(0f, 1f, 0f, 0f),
                new Keyframe(1f, 0.5f, 0f, 0f));
            Assert.IsTrue(PhysBoneCurveComparer.AreCurvesDeepEqual(baseCurve, clone, 0.001f));

            // Tangent difference
            var diffTangent = new AnimationCurve(
                new Keyframe(0f, 1f, 0f, 2f),
                new Keyframe(1f, 0.5f, 0f, 0f));
            Assert.IsFalse(PhysBoneCurveComparer.AreCurvesDeepEqual(baseCurve, diffTangent, 0.001f));

            // WeightedMode / weight difference
            var w1 = new Keyframe(0f, 1f, 0f, 0f) { weightedMode = WeightedMode.Out, outWeight = 0.2f };
            var w2 = new Keyframe(0f, 1f, 0f, 0f) { weightedMode = WeightedMode.Out, outWeight = 0.9f };
            var c1 = new AnimationCurve(w1, new Keyframe(1f, 0.5f, 0f, 0f));
            var c2 = new AnimationCurve(w2, new Keyframe(1f, 0.5f, 0f, 0f));
            Assert.IsFalse(PhysBoneCurveComparer.AreCurvesDeepEqual(c1, c2, 0.001f));

            // WrapMode difference
            clone.postWrapMode = WrapMode.Loop;
            Assert.IsFalse(PhysBoneCurveComparer.AreCurvesDeepEqual(baseCurve, clone, 0.001f));

            // Scalar == 0 normalizes curve to null (ignored!)
            Assert.IsTrue(PhysBoneCurveComparer.AreNormalizedCurvesEqual(0f, baseCurve, 0f, diffTangent, 0.001f));

            // Constant 1.0 matches null curve
            var flatOne = new AnimationCurve(new Keyframe(0f, 1f, 0f, 0f), new Keyframe(1f, 1f, 0f, 0f));
            Assert.IsTrue(PhysBoneCurveComparer.AreNormalizedCurvesEqual(0.5f, null, 0.5f, flatOne, 0.001f));
        }

        // 4. AnimatorController Scanning & ToggleRoot Asymmetry
        [Test]
        public void AnimationAnalyzer_IsolatesAnimatedPhysBonePropertiesAndEnabled()
        {
            var avatar = CreateAvatarRoot();
            var hips = CreateChild(avatar.transform, "Hips");
            var b1 = CreateChild(hips, "Ribbon_1");
            var b2 = CreateChild(hips, "Ribbon_2");
            var b3 = CreateChild(hips, "Ribbon_3");
            AddDefaultPhysBone(b1);
            AddDefaultPhysBone(b2);
            AddDefaultPhysBone(b3);

            var ac = CreateTempController("FX_AnimPB");
            var clip = CreateTempClip("AnimatePull");
            clip.SetCurve("Hips/Ribbon_1", typeof(VRCPhysBone), "pull", AnimationCurve.Constant(0f, 1f, 0.9f));
            var state = ac.layers[0].stateMachine.AddState("Pull");
            state.motion = clip;
            AssignFxController(avatar, ac);

            var merger = AddMerger(avatar);
            var scan = PhysBoneMergeCore.ScanDetailed(avatar, merger);
            Assert.AreEqual(1, scan.Clusters.Count);
            Assert.AreEqual(2, scan.Clusters[0].BoneCount); // Only Ribbon_2 & Ribbon_3
            Assert.AreEqual(MergeSkipReason.AnimatedProperty, scan.SkippedBones[b1.GetComponent<VRCPhysBone>()]);
        }

        [Test]
        public void AnimationAnalyzer_IsolatesSelfToggledGameObject()
        {
            var avatar = CreateAvatarRoot();
            var hips = CreateChild(avatar.transform, "Hips");
            var b1 = CreateChild(hips, "Tail_1");
            var b2 = CreateChild(hips, "Tail_2");
            var b3 = CreateChild(hips, "Tail_3");
            AddDefaultPhysBone(b1);
            AddDefaultPhysBone(b2);
            AddDefaultPhysBone(b3);

            var ac = CreateTempController("FX_Toggle");
            var clip = CreateTempClip("ToggleTail1");
            clip.SetCurve("Hips/Tail_1", typeof(GameObject), "m_IsActive", AnimationCurve.Constant(0f, 1f, 0f));
            ac.layers[0].stateMachine.AddState("Off").motion = clip;
            AssignFxController(avatar, ac);

            var merger = AddMerger(avatar);
            var scan = PhysBoneMergeCore.ScanDetailed(avatar, merger);
            Assert.AreEqual(1, scan.Clusters.Count);
            Assert.AreEqual(2, scan.Clusters[0].BoneCount);
            Assert.AreEqual(MergeSkipReason.SelfToggledGameObject, scan.SkippedBones[b1.GetComponent<VRCPhysBone>()]);
        }

        [Test]
        public void AnimationAnalyzer_DetectsPhysBoneParameterSuffixes()
        {
            var avatar = CreateAvatarRoot();
            var hips = CreateChild(avatar.transform, "Hips");
            var b1 = AddDefaultPhysBone(CreateChild(hips, "Ear_L"));
            var b2 = AddDefaultPhysBone(CreateChild(hips, "Ear_R"));
            b1.parameter = "EarLeft";
            b2.parameter = "EarLeft";

            var ac = CreateTempController("FX_ParamSuffix");
            ac.AddParameter("EarLeft_IsGrabbed", AnimatorControllerParameterType.Bool);
            AssignFxController(avatar, ac);

            var report = PhysBoneAnimationAnalyzer.Analyze(avatar);
            Assert.IsTrue(report.IsPhysBoneParameterReferenced("EarLeft"));
            Assert.IsFalse(report.IsPhysBoneParameterReferenced("Unrelated"));

            var merger = AddMerger(avatar);
            Assert.AreEqual(0, PhysBoneMergeCore.Scan(avatar, merger).Count);
        }

        // 5. Parameter Isolation
        [Test]
        public void Compatibility_IsolatesNonEmptyParameters()
        {
            var avatar = CreateAvatarRoot();
            var hips = CreateChild(avatar.transform, "Hips");
            var a = AddDefaultPhysBone(CreateChild(hips, "Bow_1"));
            var b = AddDefaultPhysBone(CreateChild(hips, "Bow_2"));
            a.parameter = "BowParamA";
            b.parameter = "BowParamB";

            var merger = AddMerger(avatar);
            Assert.AreEqual(0, PhysBoneMergeCore.Scan(avatar, merger).Count);

            // Even with IsolateParameterizedPhysBones disabled, distinct non-empty parameters never merge
            merger.IsolateParameterizedPhysBones = false;
            Assert.AreEqual(0, PhysBoneMergeCore.Scan(avatar, merger).Count);
        }

        // 6. Negative-Scale Sign Parity
        [Test]
        public void ScaleMath_BlocksMismatchedNegativeScaleParity()
        {
            var avatar = CreateAvatarRoot();
            var hips = CreateChild(avatar.transform, "Hips");
            var left = CreateChild(hips, "Wing_A");
            var right = CreateChild(hips, "Wing_B");
            left.localScale = Vector3.one;
            right.localScale = new Vector3(-1f, 1f, 1f);
            AddDefaultPhysBone(left);
            AddDefaultPhysBone(right);

            Assert.IsTrue(PhysBoneScaleMath.HasNegativeDeterminant(right));
            Assert.IsFalse(PhysBoneScaleMath.HaveCompatibleScaleParity(left, right));

            var merger = AddMerger(avatar);
            Assert.AreEqual(0, PhysBoneMergeCore.Scan(avatar, merger).Count);
        }

        // 7. 256-Transform Hard Limit Auto-Split
        [Test]
        public void Engine_AutoSplitsGroupsExceedingTransformLimit()
        {
            var avatar = CreateAvatarRoot();
            var hips = CreateChild(avatar.transform, "Hips");

            // Create 4 sibling chains of 80 transforms each (total 320 > 256)
            for (int c = 0; c < 4; c++)
            {
                Transform root = CreateChild(hips, $"Chain_{c}");
                AddDefaultPhysBone(root);
                Transform curr = root;
                for (int d = 1; d < 80; d++)
                    curr = CreateChild(curr, $"Seg_{d}");
            }

            var merger = AddMerger(avatar);
            merger.MaxTransformsPerComponent = 256;

            var clusters = PhysBoneMergeCore.Scan(avatar, merger);
            // 256 allows at most 3 chains (1 + 240 = 241 <= 256); 4th would be 321 -> split!
            Assert.AreEqual(1, clusters.Count);
            Assert.AreEqual(3, clusters[0].BoneCount);
            Assert.LessOrEqual(clusters[0].EstimatedTransformCount, 256);
        }

        // 8. Sibling-Bone Non-Sweeping ignoreTransforms + Zero Reparenting
        [Test]
        public void Engine_ZeroReparentingAndSiblingIgnoreTransforms()
        {
            var avatar = CreateAvatarRoot();
            var hips = CreateChild(avatar.transform, "Hips");
            var skirt1 = CreateChild(hips, "Skirt_1");
            var skirt2 = CreateChild(hips, "Skirt_2");
            var upperLeg = CreateChild(hips, "UpperLeg_L"); // Unrelated sibling!
            AddDefaultPhysBone(skirt1);
            AddDefaultPhysBone(skirt2);

            var merger = AddMerger(avatar);
            var clusters = PhysBoneMergeCore.Scan(avatar, merger);
            Assert.AreEqual(1, clusters.Count);

            var report = PhysBoneMergeCore.ExecuteMerge(avatar, clusters, true, useUndo: false, showProgress: false);
            Assert.AreEqual(1, report.MergedGroupCount);
            Assert.AreEqual(2, report.OriginalBoneCount);

            // Original bones MUST remain direct children of Hips (ZERO reparenting!)
            Assert.AreEqual(hips, skirt1.parent);
            Assert.AreEqual(hips, skirt2.parent);
            Assert.AreEqual(hips, upperLeg.parent);

            // Merged PhysBone points at Hips and strictly ignores UpperLeg_L
            var mergedPb = report.CreatedHolders[0].GetComponent<VRCPhysBone>();
            Assert.IsNotNull(mergedPb);
            Assert.AreEqual(hips, mergedPb.rootTransform);
            Assert.IsTrue(mergedPb.ignoreTransforms.Contains(upperLeg), "Unrelated sibling UpperLeg_L must be ignored!");
            Assert.IsFalse(mergedPb.ignoreTransforms.Contains(skirt1));
            Assert.IsFalse(mergedPb.ignoreTransforms.Contains(skirt2));
        }

        // 9. Collider Deduplication & Disjoint Collider Protection
        [Test]
        public void Colliders_DeduplicatesIdenticalAndBlocksDisjointByDefault()
        {
            var avatar = CreateAvatarRoot();
            var hips = CreateChild(avatar.transform, "Hips");
            var col1 = CreateChild(hips, "Col_1").gameObject.AddComponent<VRCPhysBoneCollider>();
            var col2 = CreateChild(hips, "Col_2").gameObject.AddComponent<VRCPhysBoneCollider>();

            var a = AddDefaultPhysBone(CreateChild(hips, "Strand_1"));
            var b = AddDefaultPhysBone(CreateChild(hips, "Strand_2"));
            a.colliders = new List<VRCPhysBoneColliderBase> { col1, col1, null };
            b.colliders = new List<VRCPhysBoneColliderBase> { col1 };

            var merger = AddMerger(avatar);
            var clusters = PhysBoneMergeCore.Scan(avatar, merger);
            Assert.AreEqual(1, clusters.Count);

            var report = PhysBoneMergeCore.ExecuteMerge(avatar, clusters, true, useUndo: false, showProgress: false);
            var mergedPb = report.CreatedHolders[0].GetComponent<VRCPhysBone>();
            Assert.AreEqual(1, mergedPb.colliders.Count);
            Assert.AreSame(col1, mergedPb.colliders[0]);

            // Disjoint collider sets blocked by default
            var c = AddDefaultPhysBone(CreateChild(hips, "Strand_3"));
            var d = AddDefaultPhysBone(CreateChild(hips, "Strand_4"));
            c.colliders = new List<VRCPhysBoneColliderBase> { col1 };
            d.colliders = new List<VRCPhysBoneColliderBase> { col2 };
            Assert.AreEqual(0, PhysBoneMergeCore.Scan(avatar, merger).Count);
        }

        // 10. Double-Execution Guard
        [Test]
        public void BuildGuard_PreventsDoubleExecution()
        {
            var avatar = CreateAvatarRoot();
            var hips = CreateChild(avatar.transform, "Hips");
            AddDefaultPhysBone(CreateChild(hips, "Hair_1"));
            AddDefaultPhysBone(CreateChild(hips, "Hair_2"));
            AddMerger(avatar);

            Assert.IsTrue(PhysBoneBuildHook.ProcessAvatar(avatar, "NDMF BuildPhase.Optimizing"));
            Assert.AreEqual(1, avatar.GetComponentsInChildren<VRCPhysBone>(true).Length);
            Assert.AreEqual(0, avatar.GetComponentsInChildren<PhysBoneAutoMerger>(true).Length);

            // Second call (simulating SDK callback fallback) MUST be skipped cleanly
            Assert.IsTrue(PhysBoneBuildGuard.HasProcessed(avatar));
            Assert.IsTrue(PhysBoneBuildHook.ProcessAvatar(avatar, "VRChat SDK Fallback"));
            Assert.AreEqual(1, avatar.GetComponentsInChildren<VRCPhysBone>(true).Length);
        }

        // 11. Constraint Detection
        [Test]
        public void Compatibility_BlocksConstraintOnBoneOrParent()
        {
            var avatar = CreateAvatarRoot();
            var hips = CreateChild(avatar.transform, "Hips");
            var a = CreateChild(hips, "Acc_1");
            var b = CreateChild(hips, "Acc_2");
            AddDefaultPhysBone(a);
            AddDefaultPhysBone(b);
            a.gameObject.AddComponent<ParentConstraint>();

            var merger = AddMerger(avatar);
            var scan = PhysBoneMergeCore.ScanDetailed(avatar, merger);
            Assert.AreEqual(0, scan.Clusters.Count);
            Assert.AreEqual(MergeSkipReason.HasConstraint, scan.SkippedBones[a.GetComponent<VRCPhysBone>()]);
        }

        // 12. Performance Stats PC & Quest Thresholds
        [Test]
        public void PerformanceCalculator_ComputesAccuratePcAndQuestRanks()
        {
            Assert.AreEqual("Excellent", PhysBonePerformanceCalculator.GetPcRank(4, 16, 4, 32));
            Assert.AreEqual("Good", PhysBonePerformanceCalculator.GetPcRank(8, 64, 8, 128));
            Assert.AreEqual("Medium", PhysBonePerformanceCalculator.GetPcRank(16, 128, 16, 256));
            Assert.AreEqual("Poor", PhysBonePerformanceCalculator.GetPcRank(32, 256, 32, 512));
            Assert.AreEqual("Very Poor", PhysBonePerformanceCalculator.GetPcRank(33, 1, 0, 0));

            Assert.AreEqual("Excellent", PhysBonePerformanceCalculator.GetQuestRank(0, 0, 0, 0));
            Assert.AreEqual("Good", PhysBonePerformanceCalculator.GetQuestRank(4, 16, 4, 16));
            Assert.AreEqual("Medium", PhysBonePerformanceCalculator.GetQuestRank(6, 32, 8, 32));
            Assert.AreEqual("Poor", PhysBonePerformanceCalculator.GetQuestRank(8, 64, 16, 64));
            Assert.AreEqual("Very Poor", PhysBonePerformanceCalculator.GetQuestRank(9, 1, 0, 0));
        }

        // 13. ignoreOtherPhysBones Mirroring
        [Test]
        public void MirrorIgnoreOtherPhysBones_AddsNestedRootBeforeMerge()
        {
            var avatar = CreateAvatarRoot();
            var hips = CreateChild(avatar.transform, "Hips");
            var outer = AddDefaultPhysBone(hips);
            var innerRoot = CreateChild(hips, "InnerChain");
            var inner = AddDefaultPhysBone(innerRoot);

            var field = typeof(VRCPhysBoneBase).GetField("ignoreOtherPhysBones");
            if (field == null)
            {
                Assert.Ignore("ignoreOtherPhysBones field not present in this VRChat SDK version.");
                return;
            }

            field.SetValue(outer, true);
            int mirrored = PhysBoneMergeEngine.MirrorIgnoreOtherPhysBones(avatar, null, false);
            Assert.AreEqual(1, mirrored);
            Assert.IsTrue(outer.ignoreTransforms.Contains(innerRoot));
            Assert.IsNotNull(inner);
        }

        // 14. Scale Magnitude Compatibility vs Parent
        [Test]
        public void ScaleMath_BlocksMagnitudeMismatchWithParentWhenRadiusActive()
        {
            var avatar = CreateAvatarRoot();
            var hips = CreateChild(avatar.transform, "Hips");
            hips.localScale = Vector3.one;
            var a = CreateChild(hips, "Sleeve_1");
            var b = CreateChild(hips, "Sleeve_2");
            a.localScale = new Vector3(2f, 2f, 2f);
            b.localScale = new Vector3(2f, 2f, 2f);
            AddDefaultPhysBone(a).radius = 0.05f;
            AddDefaultPhysBone(b).radius = 0.05f;

            Assert.IsFalse(PhysBoneScaleMath.HaveCompatibleScaleMagnitude(a, hips, 0.001f));
            var merger = AddMerger(avatar);
            var scan = PhysBoneMergeCore.ScanDetailed(avatar, merger);
            Assert.AreEqual(0, scan.Clusters.Count);
            Assert.AreEqual(MergeSkipReason.ScaleMismatchWithParent, scan.SkippedBones[a.GetComponent<VRCPhysBone>()]);
        }

        // 15. AnimatorOverrideController Unwrapping
        [Test]
        public void AnimationAnalyzer_UnwrapsAnimatorOverrideController()
        {
            var avatar = CreateAvatarRoot();
            var hips = CreateChild(avatar.transform, "Hips");
            var a = AddDefaultPhysBone(CreateChild(hips, "Tail_A"));
            var b = AddDefaultPhysBone(CreateChild(hips, "Tail_B"));
            a.parameter = "TailWag";
            b.parameter = "TailWag";

            var baseAc = CreateTempController("FX_BaseForOverride");
            baseAc.AddParameter("TailWag_Angle", AnimatorControllerParameterType.Float);
            var aoc = new AnimatorOverrideController(baseAc);
            _cleanupObjects.Add(aoc);

            var desc = avatar.AddComponent<VRCAvatarDescriptor>();
            desc.customizeAnimationLayers = true;
            desc.baseAnimationLayers = new VRCAvatarDescriptor.CustomAnimLayer[5];
            for (int i = 0; i < 5; i++)
            {
                desc.baseAnimationLayers[i] = new VRCAvatarDescriptor.CustomAnimLayer
                {
                    type = (VRCAvatarDescriptor.AnimLayerType)i,
                    isDefault = true
                };
            }
            desc.baseAnimationLayers[4].type = VRCAvatarDescriptor.AnimLayerType.FX;
            desc.baseAnimationLayers[4].isDefault = false;
            desc.baseAnimationLayers[4].animatorController = aoc;

            var report = PhysBoneAnimationAnalyzer.Analyze(avatar);
            Assert.IsTrue(report.IsPhysBoneParameterReferenced("TailWag"));

            var merger = AddMerger(avatar);
            Assert.AreEqual(0, PhysBoneMergeCore.Scan(avatar, merger).Count);
        }

        // 16. First-Fit Decreasing Bin-Packing Split
        [Test]
        public void Engine_BinPacksOversizedSiblingsInsteadOfDroppingOrphans()
        {
            var avatar = CreateAvatarRoot();
            var hips = CreateChild(avatar.transform, "Hips");

            int[] lengths = { 130, 130, 50, 50 };
            for (int c = 0; c < lengths.Length; c++)
            {
                Transform root = CreateChild(hips, $"Strand_{c}");
                AddDefaultPhysBone(root);
                Transform curr = root;
                for (int d = 1; d < lengths[c]; d++)
                    curr = CreateChild(curr, $"S_{d}");
            }

            var merger = AddMerger(avatar);
            merger.MaxTransformsPerComponent = 200;

            var clusters = PhysBoneMergeCore.Scan(avatar, merger);
            // FFD packs into [130, 50] (181 <= 200) and [130, 50] (181 <= 200)
            Assert.AreEqual(2, clusters.Count);
            Assert.AreEqual(2, clusters[0].BoneCount);
            Assert.AreEqual(2, clusters[1].BoneCount);
            Assert.LessOrEqual(clusters[0].EstimatedTransformCount, 200);
            Assert.LessOrEqual(clusters[1].EstimatedTransformCount, 200);
        }

        // 17. Null/Empty Cluster Resilience
        [Test]
        public void Engine_HandlesNullClustersWithoutThrowing()
        {
            var list = new List<MergeCluster> { null, new MergeCluster { Parent = null } };
            Assert.AreEqual(0, PhysBoneMergeCore.ExecuteMerge(list, true, useUndo: false));
        }
    }
}
