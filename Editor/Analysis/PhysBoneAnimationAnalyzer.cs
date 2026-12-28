#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;

namespace PsenY7.VRCPhysBoneMerger
{
    /// <summary>
    /// Scans ALL avatar AnimatorControllers (Base, Additive, Gesture, Action, FX, Sitting, TPose, IKPose,
    /// and any Animator components under the avatar) to detect:
    ///   - Animated VRCPhysBone properties (forces, limits, radius, etc.)
    ///   - Animated VRCPhysBone.m_Enabled
    ///   - Animated ancestor GameObject.m_IsActive (ToggleRoot asymmetry!)
    ///   - Referenced VRChat PhysBone parameter suffixes (_IsGrabbed, _IsPosed, _Angle, _Stretch, _Squish)
    ///   - Animated transform paths (prevents unsafe reparenting or parent mutation)
    /// </summary>
    public sealed class PhysBoneAnimationReport
    {
        public readonly HashSet<Transform> AnimatedActiveTransforms = new HashSet<Transform>();
        public readonly HashSet<Transform> AnimatedTransformProperties = new HashSet<Transform>();
        public readonly HashSet<VRCPhysBone> AnimatedPhysBoneProperties = new HashSet<VRCPhysBone>();
        public readonly HashSet<VRCPhysBone> AnimatedPhysBoneEnabled = new HashSet<VRCPhysBone>();
        public readonly HashSet<string> ReferencedParameterNames = new HashSet<string>(StringComparer.Ordinal);
        public readonly HashSet<Transform> AnimatedPathRoots = new HashSet<Transform>();

        public Transform GetNearestToggleRoot(Transform t)
        {
            Transform curr = t;
            while (curr != null)
            {
                if (AnimatedActiveTransforms.Contains(curr)) return curr;
                curr = curr.parent;
            }
            return null;
        }

        public bool IsPhysBoneParameterReferenced(string parameterName)
        {
            if (string.IsNullOrEmpty(parameterName)) return false;
            if (ReferencedParameterNames.Contains(parameterName)) return true;

            for (int i = 0; i < PhysBoneSdkAccess.PhysBoneParamSuffixes.Length; i++)
            {
                if (ReferencedParameterNames.Contains(parameterName + PhysBoneSdkAccess.PhysBoneParamSuffixes[i]))
                    return true;
            }
            return false;
        }
    }

    public static class PhysBoneAnimationAnalyzer
    {
        public static PhysBoneAnimationReport Analyze(GameObject avatarRoot)
        {
            var report = new PhysBoneAnimationReport();
            if (avatarRoot == null) return report;

            var controllers = new HashSet<RuntimeAnimatorController>();
            CollectControllers(avatarRoot, controllers);

            var visitedClips = new HashSet<AnimationClip>();
            foreach (var controller in controllers)
            {
                if (controller == null) continue;

                // Collect referenced parameter names from AnimatorController layers/transitions/blendtrees/drivers
                // Unwrap AnimatorOverrideController chains safely
                var unwrapped = UnwrapController(controller);
                if (unwrapped != null)
                {
                    CollectControllerParameters(unwrapped, report.ReferencedParameterNames);
                }

                // Collect all clips
                var clips = controller.animationClips;
                if (clips == null) continue;

                for (int i = 0; i < clips.Length; i++)
                {
                    var clip = clips[i];
                    if (clip == null || !visitedClips.Add(clip)) continue;
                    AnalyzeClip(avatarRoot.transform, clip, report);
                }
            }

            return report;
        }

        private static void CollectControllers(GameObject avatarRoot, HashSet<RuntimeAnimatorController> controllers)
        {
            var descriptor = avatarRoot.GetComponent<VRCAvatarDescriptor>();
            if (descriptor != null)
            {
                AddLayers(descriptor.baseAnimationLayers, controllers);
                AddLayers(descriptor.specialAnimationLayers, controllers);
            }

            var animators = avatarRoot.GetComponentsInChildren<Animator>(true);
            for (int i = 0; i < animators.Length; i++)
            {
                if (animators[i] != null && animators[i].runtimeAnimatorController != null)
                {
                    controllers.Add(animators[i].runtimeAnimatorController);
                }
            }
        }

        private static void AddLayers(
            VRCAvatarDescriptor.CustomAnimLayer[] layers,
            HashSet<RuntimeAnimatorController> controllers)
        {
            if (layers == null) return;
            for (int i = 0; i < layers.Length; i++)
            {
                if (!layers[i].isDefault && layers[i].animatorController != null)
                {
                    controllers.Add(layers[i].animatorController);
                }
            }
        }

        private static void CollectControllerParameters(AnimatorController controller, HashSet<string> target)
        {
            var parameters = controller.parameters;
            if (parameters != null)
            {
                for (int i = 0; i < parameters.Length; i++)
                {
                    if (!string.IsNullOrEmpty(parameters[i].name))
                        target.Add(parameters[i].name);
                }
            }

            var layers = controller.layers;
            if (layers == null) return;
            for (int i = 0; i < layers.Length; i++)
            {
                if (layers[i]?.stateMachine != null)
                {
                    TraverseStateMachine(layers[i].stateMachine, target, new HashSet<AnimatorStateMachine>());
                }
            }
        }

        private static AnimatorController UnwrapController(RuntimeAnimatorController controller)
        {
            var seen = new HashSet<RuntimeAnimatorController>();
            var curr = controller;
            while (curr != null && seen.Add(curr))
            {
                if (curr is AnimatorController ac) return ac;
                if (curr is AnimatorOverrideController aoc)
                    curr = aoc.runtimeAnimatorController;
                else
                    break;
            }
            return null;
        }

        private static void TraverseStateMachine(
            AnimatorStateMachine sm,
            HashSet<string> target,
            HashSet<AnimatorStateMachine> visited)
        {
            if (sm == null || !visited.Add(sm)) return;

            CollectBehaviourParameters(sm.behaviours, target);

            var entryTransitions = sm.entryTransitions;
            if (entryTransitions != null)
            {
                for (int i = 0; i < entryTransitions.Length; i++)
                    CollectTransitionBaseConditions(entryTransitions[i], target);
            }

            var anyTransitions = sm.anyStateTransitions;
            if (anyTransitions != null)
            {
                for (int i = 0; i < anyTransitions.Length; i++)
                    CollectTransitionBaseConditions(anyTransitions[i], target);
            }

            var states = sm.states;
            if (states != null)
            {
                for (int i = 0; i < states.Length; i++)
                {
                    var state = states[i].state;
                    if (state == null) continue;

                    CollectBehaviourParameters(state.behaviours, target);

                    var transitions = state.transitions;
                    if (transitions != null)
                    {
                        for (int t = 0; t < transitions.Length; t++)
                            CollectTransitionBaseConditions(transitions[t], target);
                    }

                    if (!string.IsNullOrEmpty(state.speedParameter)) target.Add(state.speedParameter);
                    if (!string.IsNullOrEmpty(state.cycleOffsetParameter)) target.Add(state.cycleOffsetParameter);
                    if (!string.IsNullOrEmpty(state.mirrorParameter)) target.Add(state.mirrorParameter);
                    if (!string.IsNullOrEmpty(state.timeParameter)) target.Add(state.timeParameter);

                    if (state.motion is BlendTree bt)
                        CollectBlendTreeParams(bt, target, new HashSet<BlendTree>());
                }
            }

            var subMachines = sm.stateMachines;
            if (subMachines != null)
            {
                for (int i = 0; i < subMachines.Length; i++)
                    TraverseStateMachine(subMachines[i].stateMachine, target, visited);
            }
        }

        private static void CollectTransitionBaseConditions(AnimatorTransitionBase transition, HashSet<string> target)
        {
            if (transition == null || transition.conditions == null) return;
            for (int i = 0; i < transition.conditions.Length; i++)
            {
                string param = transition.conditions[i].parameter;
                if (!string.IsNullOrEmpty(param)) target.Add(param);
            }
        }

        private static void CollectBehaviourParameters(StateMachineBehaviour[] behaviours, HashSet<string> target)
        {
            if (behaviours == null) return;
            for (int i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] is VRCAvatarParameterDriver driver && driver.parameters != null)
                {
                    for (int p = 0; p < driver.parameters.Count; p++)
                    {
                        var prm = driver.parameters[p];
                        if (prm == null) continue;
                        if (!string.IsNullOrEmpty(prm.name)) target.Add(prm.name);
                        if (!string.IsNullOrEmpty(prm.source)) target.Add(prm.source);
                    }
                }
            }
        }

        private static void CollectBlendTreeParams(
            BlendTree bt,
            HashSet<string> target,
            HashSet<BlendTree> visited)
        {
            if (bt == null || !visited.Add(bt)) return;
            if (!string.IsNullOrEmpty(bt.blendParameter)) target.Add(bt.blendParameter);
            if (!string.IsNullOrEmpty(bt.blendParameterY)) target.Add(bt.blendParameterY);

            var children = bt.children;
            if (children == null) return;
            for (int i = 0; i < children.Length; i++)
            {
                if (!string.IsNullOrEmpty(children[i].directBlendParameter))
                    target.Add(children[i].directBlendParameter);
                if (children[i].motion is BlendTree childTree)
                    CollectBlendTreeParams(childTree, target, visited);
            }
        }

        private static void AnalyzeClip(Transform root, AnimationClip clip, PhysBoneAnimationReport report)
        {
            var bindings = AnimationUtility.GetCurveBindings(clip);
            if (bindings != null)
            {
                for (int i = 0; i < bindings.Length; i++)
                {
                    ProcessBinding(root, bindings[i], report);
                }
            }

            var objBindings = AnimationUtility.GetObjectReferenceCurveBindings(clip);
            if (objBindings != null)
            {
                for (int i = 0; i < objBindings.Length; i++)
                {
                    ProcessBinding(root, objBindings[i], report);
                }
            }
        }

        private static void ProcessBinding(Transform root, EditorCurveBinding binding, PhysBoneAnimationReport report)
        {
            Transform target = string.IsNullOrEmpty(binding.path) ? root : root.Find(binding.path);
            if (target == null) return;

            report.AnimatedPathRoots.Add(target);

            if (binding.type == typeof(GameObject) && binding.propertyName == "m_IsActive")
            {
                report.AnimatedActiveTransforms.Add(target);
                return;
            }

            if (binding.type == typeof(Transform))
            {
                report.AnimatedTransformProperties.Add(target);
                return;
            }

            if (binding.type != null && typeof(VRCPhysBone).IsAssignableFrom(binding.type))
            {
                var pbs = target.GetComponents<VRCPhysBone>();
                if (pbs != null)
                {
                    for (int i = 0; i < pbs.Length; i++)
                    {
                        var pb = pbs[i];
                        if (pb == null) continue;
                        if (binding.propertyName == "m_Enabled")
                            report.AnimatedPhysBoneEnabled.Add(pb);
                        else
                            report.AnimatedPhysBoneProperties.Add(pb);
                    }
                }
            }
        }
    }
}
#endif
