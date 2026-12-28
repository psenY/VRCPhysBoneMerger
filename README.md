# VRCPhysBoneMerger (v2.0.0)

**Non-destructive VRChat PhysBone merging and optimization tool (非破坏性动骨自动合并与性能优化工具)**

[![Unity](https://img.shields.io/badge/Unity-2022.3+-black.svg?style=flat&logo=unity)](https://unity.com/)
[![VRChat](https://img.shields.io/badge/VRChat-SDK%203.4%2B%20(3.10.4%20tested)-blue.svg?style=flat&logo=vrchat)](https://vrchat.com)
[![License: GPL v3](https://img.shields.io/badge/License-GPLv3-blue.svg)](LICENSE)
[![VPM Listing](https://img.shields.io/badge/VPM-Repository-2ea44f?style=flat&logo=github)](https://pseny.github.io/vpm-repository/)

---

## What's New in v2.0.0

VRCPhysBoneMerger v2.0.0 is a full modular clean-room rewrite focused on **zero broken physics**, **zero reparenting**, and **NDMF-native safety**:

- **NDMF `BuildPhase.Optimizing` + Guarded Fallback**: Runs automatically inside NDMF `BuildPhase.Optimizing` (after Modular Avatar, VRCFury, and outfit builders) via a conditional `.asmdef` (`PSENY7_NDMF_AVAILABLE`). When NDMF is not installed, falls back cleanly to `IVRCSDKPreprocessAvatarCallback` (`callbackOrder = 999999`). `PhysBoneBuildGuard` guarantees **zero double execution**.
- **Zero-Reparenting Merge Engine**: Creates lightweight holder GameObjects under `_VRCPhysBoneMerger_Holders` pointing `rootTransform` at the shared parent and explicitly populating `ignoreTransforms` for every non-merged sibling. Original bone hierarchy paths, Animator bindings, and constraints remain 100% intact.
- **Full VRChat SDK 3.10.4 Compatibility (`PbMergeKey`)**: Checks `version` (v1.0 vs v1.1 "Squishy Bones"), `integrationType`, `multiChildType` (`Ignore` only), `limitType`/`limitRotation`/`endpointPosition`, `stretchMotion`/`maxStretch`/`maxSquish`, resolved `AdvancedBool` + `PermissionFilter` tuples, `snapToHand`/`grabMovement`, `isAnimated`, `resetWhenDisabled`, `ignoreOtherPhysBones`, and exact collider set equality (prevents Collision Check Count explosion).
- **Animator & ToggleRoot Isolation**: Scans all `VRCAvatarDescriptor` layers (`Base`, `Additive`, `Gesture`, `Action`, `FX`, `Sitting`, `TPose`, `IKPose`) and child `Animator`s to isolate animated PhysBone properties, `m_Enabled`, self-toggled GameObjects, asymmetric ancestor `ToggleRoot`s, and VRChat parameter suffixes (`_IsGrabbed`, `_IsPosed`, `_Angle`, `_Stretch`, `_Squish`).
- **Deep Normalized `AnimationCurve` Equality**: Compares keys (`time`, `value`, `inTangent`, `outTangent`, `inWeight`, `outWeight`, `weightedMode`), wrap modes, scalar==0 normalization, and chain depth.
- **Mathematical Negative-Scale Parity**: Blocks merging transforms with mismatched `lossyScale` sign masks / determinant parity (with optional L/R name-based isolation for directional limits).
- **128 Soft / 256 Hard Transform Auto-Splitting**: Respects VRChat's per-component transform limit by automatically splitting oversized clusters.
- **`ignoreOtherPhysBones` Mirroring**: Mirrors SDK 3.10+ `ignoreOtherPhysBones` into explicit `ignoreTransforms` before removing merged source PhysBones.
- **PC & Quest `AvatarPerformanceStats` Preview**: Shows live Before/After deltas for Components, Affected Transforms, Colliders, and Collision Check Count (with warnings if checks ever increase).
- **Editor Hygiene & Localization**: Multi-object safe Inspector, cached preview scans, non-blocking batchmode-safe progress window, null-safe throttled VRChat SDK panel banner (zero `Texture2D` leaks), Hierarchy badges, and **中文 / English / 日本語** UI.
- **Automated EditMode Test Suite**: NUnit tests under `Tests/Editor/` covering real `VRCPhysBone`, `VRCPhysBoneCollider`, `VRCAvatarDescriptor`, `AnimatorController`, and `AnimationClip` assets.

---

## Architecture

```text
Runtime/
  PhysBoneAutoMerger.cs            # IEditorOnly authoring component (preserves v1 GUID & fields)
Editor/
  Models/                          # Data models, skip reasons, settings, PC/Quest metrics
  Analysis/                        # SDK accessor, Curve comparer, Scale math, Animator analyzer,
                                   # Compatibility analyzer, PC/Quest performance calculator
  Core/                            # Merge engine, Build guard, public facade, guarded SDK callback
  NDMF/                            # Conditional NDMF plugin (BuildPhase.Optimizing)
  UI/                              # Localization (ZH/EN/JA), Inspector, Hierarchy overlay,
                                   # SDK alert banner, Progress popup, About window
Tests/Editor/                      # NUnit EditMode tests
```

---

## Installation

1. **VCC / ALCOM (Recommended)**: Add `https://pseny.github.io/vpm-repository/index.json` and install **VRC PhysBone Merger**.
2. **UPM Git URL**: `https://github.com/psenY/VRCPhysBoneMerger.git`
3. **Manual**: Add `package.json` via Package Manager (`Add package from disk...`).

> NDMF (`nadena.dev.ndmf >= 1.4.0`) is **optional**: when present, merging runs in `BuildPhase.Optimizing`; when absent, the guarded VRChat SDK callback runs automatically.

---

## License

Licensed under [GNU General Public License v3.0 (GPL-3.0)](LICENSE).
