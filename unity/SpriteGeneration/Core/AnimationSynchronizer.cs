using UnityEngine;
using System.Collections.Generic;

namespace SpriteGeneration.Core
{
    /// <summary>
    /// Ensures animation synchronization between main and mask characters.
    /// Supports both single-pair (legacy) and multi-pair (parallel capture) modes.
    /// </summary>
    public class AnimationSynchronizer : MonoBehaviour
    {
        [Header("Characters")]
        [SerializeField] private GameObject mainCharacter;
        [SerializeField] private GameObject maskCharacter;

        [Header("Settings")]
        [SerializeField] private float syncTolerance = 0.001f;

        [Header("Foot IK")]
        [SerializeField] private bool useFootIK = true;

        private RuntimeAnimatorController samplerController;

        private Animator mainAnimator;
        private Animator maskAnimator;
        private AnimatorOverrideController mainOverride;
        private AnimatorOverrideController maskOverride;
        private GameObject ikGroundPlane;
        private FootIKPinner mainFootIK;
        private FootIKPinner maskFootIK;
        private AnimationClip currentClip;
        private float lastSampleTime;

        // Cached skeleton root bones for locking position during sampling
        private Transform mainSkeletonRoot;
        private Transform maskSkeletonRoot;
        private Transform mainHips;
        private Transform maskHips;

        // ExplosiveLLC-specific root motion nodes
        private Transform mainPositionLocator;
        private Transform maskPositionLocator;
        private Transform mainMotion;
        private Transform maskMotion;

        // Store ORIGINAL positions once during initialization to prevent drift
        private Vector3 initialMainSkeletonRootPos;
        private Vector3 initialMaskSkeletonRootPos;
        private Vector3 initialMainHipsPos;
        private Vector3 initialMaskHipsPos;
        private Vector3 initialMainPositionLocatorPos;
        private Vector3 initialMaskPositionLocatorPos;
        private Vector3 initialMainMotionPos;
        private Vector3 initialMaskMotionPos;

        public bool IsInitialized { get; private set; }

        #region Multi-Pair Support (Parallel Capture)

        /// <summary>
        /// Encapsulates all per-pair state for parallel character capture.
        /// </summary>
        public class CharacterPairState
        {
            public GameObject main;
            public GameObject mask;
            public Animator mainAnimator;
            public Animator maskAnimator;
            public AnimatorOverrideController mainOverride;
            public AnimatorOverrideController maskOverride;
            public FootIKPinner mainFootIK;
            public FootIKPinner maskFootIK;
            public GameObject ikGroundPlane;

            public Transform mainSkeletonRoot, maskSkeletonRoot;
            public Transform mainHips, maskHips;
            public Transform mainPositionLocator, maskPositionLocator;
            public Transform mainMotion, maskMotion;

            public Vector3 initialSkeletonRootPos;
            public Vector3 initialHipsPos;
            public Vector3 initialPositionLocatorPos;
            public Vector3 initialMotionPos;
        }

        private List<CharacterPairState> parallelPairs = new List<CharacterPairState>();

        /// <summary>
        /// Initialize a new character pair for parallel capture.
        /// Returns the pair state for external reference.
        /// </summary>
        public CharacterPairState InitializePair(GameObject main, GameObject mask)
        {
            var pair = new CharacterPairState { main = main, mask = mask };

            pair.mainAnimator = main.GetComponent<Animator>();
            pair.maskAnimator = mask.GetComponent<Animator>();

            if (pair.mainAnimator == null || pair.maskAnimator == null)
            {
                Debug.LogError($"AnimationSynchronizer: Character pair missing Animator! Main={pair.mainAnimator != null}, Mask={pair.maskAnimator != null}");
                return null;
            }

            // Sync controllers
            if (pair.maskAnimator.runtimeAnimatorController != pair.mainAnimator.runtimeAnimatorController)
                pair.maskAnimator.runtimeAnimatorController = pair.mainAnimator.runtimeAnimatorController;

            pair.mainAnimator.enabled = false;
            pair.maskAnimator.enabled = false;

            // Cache bone references
            pair.mainSkeletonRoot = FindBoneByName(main.transform, "root");
            pair.maskSkeletonRoot = FindBoneByName(mask.transform, "root");
            pair.mainHips = FindBoneByName(main.transform, "pelvis") ?? FindBoneByName(main.transform, "hips");
            pair.maskHips = FindBoneByName(mask.transform, "pelvis") ?? FindBoneByName(mask.transform, "hips");
            pair.mainPositionLocator = FindBoneByNameExact(main.transform, "PositionLocator");
            pair.maskPositionLocator = FindBoneByNameExact(mask.transform, "PositionLocator");
            pair.mainMotion = FindBoneByNameExact(main.transform, "Motion");
            pair.maskMotion = FindBoneByNameExact(mask.transform, "Motion");

            // Store initial positions (use main for both to keep in sync)
            pair.initialSkeletonRootPos = pair.mainSkeletonRoot != null ? pair.mainSkeletonRoot.localPosition : Vector3.zero;
            pair.initialHipsPos = pair.mainHips != null ? pair.mainHips.localPosition : Vector3.zero;
            pair.initialPositionLocatorPos = pair.mainPositionLocator != null ? pair.mainPositionLocator.localPosition : Vector3.zero;
            pair.initialMotionPos = pair.mainMotion != null ? pair.mainMotion.localPosition : Vector3.zero;

            // IK ground plane per pair (positioned at the pair's location)
            if (useFootIK)
            {
                pair.ikGroundPlane = new GameObject($"IK_GroundPlane_{parallelPairs.Count}");
                pair.ikGroundPlane.transform.position = main.transform.position;
                var col = pair.ikGroundPlane.AddComponent<BoxCollider>();
                col.size = new Vector3(10f, 0.01f, 10f);
                pair.ikGroundPlane.layer = main.layer;

                float groundY = pair.ikGroundPlane.transform.position.y;
                pair.mainFootIK = main.GetComponent<FootIKPinner>() ?? main.AddComponent<FootIKPinner>();
                pair.mainFootIK.groundY = groundY;
                pair.maskFootIK = mask.GetComponent<FootIKPinner>() ?? mask.AddComponent<FootIKPinner>();
                pair.maskFootIK.groundY = groundY;
            }

            // Set up AnimatorOverrideControllers for Foot IK
            LoadSamplerControllerIfNeeded();
            if (useFootIK && samplerController != null)
            {
                pair.mainOverride = new AnimatorOverrideController(samplerController);
                pair.maskOverride = new AnimatorOverrideController(samplerController);
                pair.mainAnimator.runtimeAnimatorController = pair.mainOverride;
                pair.maskAnimator.runtimeAnimatorController = pair.maskOverride;
            }

            parallelPairs.Add(pair);
            return pair;
        }

        /// <summary>
        /// Sample animation on ALL parallel pairs simultaneously.
        /// </summary>
        public void SampleAllPairs(AnimationClip clip, float normalizedTime, string category = "Locomotion")
        {
            SamplePairsInRange(0, parallelPairs.Count, clip, normalizedTime, category);
        }

        /// <summary>
        /// Sample animation on a contiguous range of parallel pairs.
        /// Used by multi-animation-slot rendering to sample each slot's pairs independently.
        /// </summary>
        /// <param name="startIndex">First pair index (inclusive)</param>
        /// <param name="count">Number of pairs to sample</param>
        /// <param name="clip">Animation clip to sample</param>
        /// <param name="normalizedTime">Normalized time (0-1) within the clip</param>
        /// <param name="category">Animation category for hip-locking behavior</param>
        public void SamplePairsInRange(int startIndex, int count, AnimationClip clip,
                                        float normalizedTime, string category = "Locomotion")
        {
            if (clip == null) return;

            currentClip = clip;
            lastSampleTime = normalizedTime * clip.length;

            int endIndex = Mathf.Min(startIndex + count, parallelPairs.Count);
            for (int i = startIndex; i < endIndex; i++)
            {
                SamplePair(parallelPairs[i], clip, normalizedTime, category);
            }
        }

        /// <summary>
        /// Sample animation on a single pair.
        /// </summary>
        private void SamplePair(CharacterPairState pair, AnimationClip clip, float normalizedTime, string category)
        {
            Vector3 mainOriginalPos = pair.main.transform.position;
            Quaternion mainOriginalRot = pair.main.transform.rotation;
            Vector3 maskOriginalPos = pair.mask.transform.position;
            Quaternion maskOriginalRot = pair.mask.transform.rotation;

            if (useFootIK && pair.mainOverride != null)
            {
                pair.mainOverride["DefaultClip"] = clip;
                pair.maskOverride["DefaultClip"] = clip;

                pair.mainAnimator.fireEvents = false;
                pair.mainAnimator.enabled = true;
                pair.mainAnimator.Play("Sample", 0, normalizedTime);
                pair.mainAnimator.Update(0);
                pair.mainAnimator.enabled = false;

                pair.maskAnimator.fireEvents = false;
                pair.maskAnimator.enabled = true;
                pair.maskAnimator.Play("Sample", 0, normalizedTime);
                pair.maskAnimator.Update(0);
                pair.maskAnimator.enabled = false;
            }
            else
            {
                float sampleTime = normalizedTime * clip.length;
                clip.SampleAnimation(pair.main, sampleTime);
                clip.SampleAnimation(pair.mask, sampleTime);
            }

            // Restore root positions
            pair.main.transform.position = mainOriginalPos;
            pair.main.transform.rotation = mainOriginalRot;
            pair.mask.transform.position = maskOriginalPos;
            pair.mask.transform.rotation = maskOriginalRot;

            // Category-based hip locking
            bool lockHips = category == "Locomotion" || category == "Idle" || category == "Emote";

            if (lockHips)
            {
                if (pair.mainSkeletonRoot != null)
                    pair.mainSkeletonRoot.localPosition = pair.initialSkeletonRootPos;
                if (pair.maskSkeletonRoot != null)
                    pair.maskSkeletonRoot.localPosition = pair.initialSkeletonRootPos;
                if (pair.mainHips != null)
                    pair.mainHips.localPosition = pair.initialHipsPos;
                if (pair.maskHips != null)
                    pair.maskHips.localPosition = pair.initialHipsPos;
            }

            // Always lock ExplosiveLLC root motion nodes
            if (pair.mainPositionLocator != null)
                pair.mainPositionLocator.localPosition = pair.initialPositionLocatorPos;
            if (pair.maskPositionLocator != null)
                pair.maskPositionLocator.localPosition = pair.initialPositionLocatorPos;
            if (pair.mainMotion != null)
                pair.mainMotion.localPosition = pair.initialMotionPos;
            if (pair.maskMotion != null)
                pair.maskMotion.localPosition = pair.initialMotionPos;

            ForceTransformUpdate(pair.main);
            ForceTransformUpdate(pair.mask);
        }

        /// <summary>
        /// Get the list of parallel pairs.
        /// </summary>
        public List<CharacterPairState> GetParallelPairs() => parallelPairs;

        /// <summary>
        /// Clean up all parallel pair resources.
        /// </summary>
        public void CleanupParallelPairs()
        {
            foreach (var pair in parallelPairs)
            {
                if (pair.mainFootIK != null) DestroyImmediate(pair.mainFootIK);
                if (pair.maskFootIK != null) DestroyImmediate(pair.maskFootIK);
                if (pair.ikGroundPlane != null) DestroyImmediate(pair.ikGroundPlane);
            }
            parallelPairs.Clear();
        }

        /// <summary>
        /// Load the sampler controller asset if not already loaded.
        /// </summary>
        private void LoadSamplerControllerIfNeeded()
        {
#if UNITY_EDITOR
            if (useFootIK && samplerController == null)
            {
                samplerController = UnityEditor.AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
                    "Assets/SpriteGeneration/SpriteGenSampler.controller");
                if (samplerController == null)
                    Debug.LogWarning("Could not load SpriteGenSampler.controller — Foot IK disabled.");
            }
#endif
        }

        #endregion

        /// <summary>
        /// Initialize the animation synchronizer
        /// </summary>
        public void Initialize(GameObject main, GameObject mask)
        {
            mainCharacter = main;
            maskCharacter = mask;

            mainAnimator = mainCharacter.GetComponent<Animator>();
            maskAnimator = maskCharacter.GetComponent<Animator>();

            if (mainAnimator == null)
            {
                Debug.LogError("Main character missing Animator component!");
                return;
            }

            if (maskAnimator == null)
            {
                Debug.LogError("Mask character missing Animator component!");
                return;
            }

            // Ensure both animators use the same controller
            if (maskAnimator.runtimeAnimatorController != mainAnimator.runtimeAnimatorController)
            {
                maskAnimator.runtimeAnimatorController = mainAnimator.runtimeAnimatorController;
            }

            // Disable automatic animation updates
            mainAnimator.enabled = false;
            maskAnimator.enabled = false;

            // Cache skeleton root bones for position locking
            // These are the bones that typically have root motion translation
            mainSkeletonRoot = FindBoneByName(mainCharacter.transform, "root");
            maskSkeletonRoot = FindBoneByName(maskCharacter.transform, "root");
            mainHips = FindBoneByName(mainCharacter.transform, "pelvis") ?? FindBoneByName(mainCharacter.transform, "hips");
            maskHips = FindBoneByName(maskCharacter.transform, "pelvis") ?? FindBoneByName(maskCharacter.transform, "hips");

            // ExplosiveLLC animations use PositionLocator and Motion nodes for root motion
            // These MUST be locked to prevent character sliding during animation sampling
            mainPositionLocator = FindBoneByNameExact(mainCharacter.transform, "PositionLocator");
            maskPositionLocator = FindBoneByNameExact(maskCharacter.transform, "PositionLocator");
            mainMotion = FindBoneByNameExact(mainCharacter.transform, "Motion");
            maskMotion = FindBoneByNameExact(maskCharacter.transform, "Motion");


            // Store initial positions ONCE to prevent drift during animation sampling
            // IMPORTANT: Use MAIN character positions for BOTH characters to ensure they stay in sync
            // This prevents the mask from being at a different Y position than the main character
            initialMainSkeletonRootPos = mainSkeletonRoot != null ? mainSkeletonRoot.localPosition : Vector3.zero;
            initialMainHipsPos = mainHips != null ? mainHips.localPosition : Vector3.zero;
            initialMainPositionLocatorPos = mainPositionLocator != null ? mainPositionLocator.localPosition : Vector3.zero;
            initialMainMotionPos = mainMotion != null ? mainMotion.localPosition : Vector3.zero;

            // Force mask to use same positions as main character for consistency
            initialMaskSkeletonRootPos = initialMainSkeletonRootPos;
            initialMaskHipsPos = initialMainHipsPos;
            initialMaskPositionLocatorPos = initialMainPositionLocatorPos;
            initialMaskMotionPos = initialMainMotionPos;


            // Create invisible ground plane for Foot IK raycasting
            if (useFootIK)
            {
                if (ikGroundPlane != null)
                    DestroyImmediate(ikGroundPlane);

                ikGroundPlane = new GameObject("IK_GroundPlane");
                ikGroundPlane.transform.position = mainCharacter.transform.position;
                // Large flat box collider acting as ground surface
                var col = ikGroundPlane.AddComponent<BoxCollider>();
                col.size = new Vector3(10f, 0.01f, 10f);
                // No renderer — invisible
                ikGroundPlane.layer = mainCharacter.layer;

                // Add explicit foot IK pinners to both characters
                float groundY = ikGroundPlane.transform.position.y;
                mainFootIK = mainCharacter.GetComponent<FootIKPinner>() ?? mainCharacter.AddComponent<FootIKPinner>();
                mainFootIK.groundY = groundY;
                maskFootIK = maskCharacter.GetComponent<FootIKPinner>() ?? maskCharacter.AddComponent<FootIKPinner>();
                maskFootIK.groundY = groundY;
            }

            // Load sampler controller for Foot IK
            LoadSamplerControllerIfNeeded();

            // Set up AnimatorOverrideControllers for Foot IK sampling
            if (useFootIK && samplerController != null)
            {
                mainOverride = new AnimatorOverrideController(samplerController);
                maskOverride = new AnimatorOverrideController(samplerController);
                mainAnimator.runtimeAnimatorController = mainOverride;
                maskAnimator.runtimeAnimatorController = maskOverride;
            }

            IsInitialized = true;
        }

        public Animator GetMainAnimator() => mainAnimator;

        /// <summary>
        /// Sample animation on both characters at a specific normalized time
        /// </summary>
        public void SampleAnimation(AnimationClip clip, float normalizedTime, string category = "Locomotion")
        {
            if (!IsInitialized)
            {
                Debug.LogError("AnimationSynchronizer not initialized!");
                return;
            }

            if (clip == null)
            {
                Debug.LogError("Animation clip is null!");
                return;
            }

            currentClip = clip;
            float sampleTime = normalizedTime * clip.length;
            lastSampleTime = sampleTime;

            // Store original GameObject positions before sampling (to counteract root motion)
            Vector3 mainOriginalPos = mainCharacter.transform.position;
            Quaternion mainOriginalRot = mainCharacter.transform.rotation;
            Vector3 maskOriginalPos = maskCharacter.transform.position;
            Quaternion maskOriginalRot = maskCharacter.transform.rotation;

            // Sample both characters at exactly the same time
            if (useFootIK && mainOverride != null)
            {
                // Swap the clip into the override controller's placeholder state
                mainOverride["DefaultClip"] = clip;
                maskOverride["DefaultClip"] = clip;

                // Play at exact normalized time with Foot IK post-processing
                // Disable animation events to suppress "no receiver" warnings from
                // baked events in third-party clips (e.g. ExplosiveLLC "Shoot" events)
                mainAnimator.fireEvents = false;
                mainAnimator.enabled = true;
                mainAnimator.Play("Sample", 0, normalizedTime);
                mainAnimator.Update(0);
                mainAnimator.enabled = false;

                maskAnimator.fireEvents = false;
                maskAnimator.enabled = true;
                maskAnimator.Play("Sample", 0, normalizedTime);
                maskAnimator.Update(0);
                maskAnimator.enabled = false;
            }
            else
            {
                // Fallback: direct sampling without Foot IK
                clip.SampleAnimation(mainCharacter, sampleTime);
                clip.SampleAnimation(maskCharacter, sampleTime);
            }

            // Restore original root positions to cancel out any root motion translation
            // This keeps the character centered in frame regardless of animation movement curves
            mainCharacter.transform.position = mainOriginalPos;
            mainCharacter.transform.rotation = mainOriginalRot;
            maskCharacter.transform.position = maskOriginalPos;
            maskCharacter.transform.rotation = maskOriginalRot;

            // Determine whether to lock hips/skeleton root based on animation category.
            // Locomotion/Idle/Emote: lock everything (prevents character walking out of frame).
            // Combat/DeathReaction/Magic/etc: allow hips and skeleton root to move naturally
            // so attack animations have proper hip/torso motion and feet don't slide.
            bool lockHips = category == "Locomotion" || category == "Idle" || category == "Emote";

            if (lockHips)
            {
                // Lock skeleton root and hips to initial positions (full axis lock)
                if (mainSkeletonRoot != null)
                    mainSkeletonRoot.localPosition = initialMainSkeletonRootPos;
                if (maskSkeletonRoot != null)
                    maskSkeletonRoot.localPosition = initialMaskSkeletonRootPos;
                if (mainHips != null)
                    mainHips.localPosition = initialMainHipsPos;
                if (maskHips != null)
                    maskHips.localPosition = initialMaskHipsPos;
            }

            // Always lock ExplosiveLLC root motion nodes (PositionLocator / Motion).
            // These carry horizontal translation (character stepping forward during attacks).
            // Leaving them unlocked causes the character to orbit when rotated for different
            // directions, because the offset rotates with the root transform.
            if (mainPositionLocator != null)
                mainPositionLocator.localPosition = initialMainPositionLocatorPos;
            if (maskPositionLocator != null)
                maskPositionLocator.localPosition = initialMaskPositionLocatorPos;
            if (mainMotion != null)
                mainMotion.localPosition = initialMainMotionPos;
            if (maskMotion != null)
                maskMotion.localPosition = initialMaskMotionPos;

            // Force transform updates
            ForceTransformUpdate(mainCharacter);
            ForceTransformUpdate(maskCharacter);
        }

        /// <summary>
        /// Sample animation at a specific frame
        /// </summary>
        public void SampleFrame(AnimationClip clip, int frame, int totalFrames, string category = "Locomotion")
        {
            if (!IsInitialized || clip == null)
                return;

            float normalizedTime = (float)frame / (float)(totalFrames - 1);
            SampleAnimation(clip, normalizedTime, category);
        }

        /// <summary>
        /// Verify that both characters are synchronized
        /// </summary>
        public bool VerifySync()
        {
            if (!IsInitialized || mainAnimator == null || maskAnimator == null)
                return false;

            // Check if animator states match
            AnimatorStateInfo mainState = mainAnimator.GetCurrentAnimatorStateInfo(0);
            AnimatorStateInfo maskState = maskAnimator.GetCurrentAnimatorStateInfo(0);

            float timeDiff = Mathf.Abs(mainState.normalizedTime - maskState.normalizedTime);
            bool synced = timeDiff < syncTolerance;

            if (!synced)
            {
                Debug.LogWarning($"Animation sync verification failed! Time difference: {timeDiff}");
            }

            return synced;
        }

        /// <summary>
        /// Force synchronization by re-sampling current position
        /// </summary>
        public void ForceSync()
        {
            if (currentClip != null && IsInitialized)
            {
                float normalizedTime = lastSampleTime / currentClip.length;
                SampleAnimation(currentClip, normalizedTime);
            }
        }

        /// <summary>
        /// Force transform hierarchy update
        /// </summary>
        private void ForceTransformUpdate(GameObject character)
        {
            // Force all transforms in hierarchy to update
            Transform[] transforms = character.GetComponentsInChildren<Transform>();
            foreach (Transform t in transforms)
            {
                t.hasChanged = false;
            }
        }

        /// <summary>
        /// Find a bone by name (case-insensitive) in the character hierarchy
        /// </summary>
        private Transform FindBoneByName(Transform parent, string boneName)
        {
            string lowerName = boneName.ToLower();
            Transform[] allTransforms = parent.GetComponentsInChildren<Transform>();

            foreach (Transform t in allTransforms)
            {
                if (t.name.ToLower() == lowerName || t.name.ToLower().EndsWith("_" + lowerName))
                {
                    return t;
                }
            }

            // Also try partial match for bones like "SK_HUMN_BASE_01_17HIPS"
            foreach (Transform t in allTransforms)
            {
                if (t.name.ToLower().Contains(lowerName))
                {
                    return t;
                }
            }

            return null;
        }

        /// <summary>
        /// Find a bone by exact name match (case-sensitive) in the character hierarchy.
        /// Used for specific nodes like PositionLocator and Motion that need precise matching.
        /// </summary>
        private Transform FindBoneByNameExact(Transform parent, string boneName)
        {
            Transform[] allTransforms = parent.GetComponentsInChildren<Transform>();

            foreach (Transform t in allTransforms)
            {
                if (t.name == boneName)
                {
                    return t;
                }
            }

            return null;
        }

        /// <summary>
        /// Get frame timings for an animation clip
        /// </summary>
        public List<float> GetFrameTimings(AnimationClip clip, int numFrames)
        {
            List<float> timings = new List<float>();

            if (clip == null || numFrames <= 0)
                return timings;

            float duration = clip.length;

            for (int i = 0; i < numFrames; i++)
            {
                float normalizedTime = (float)i / (float)(numFrames - 1);
                float time = normalizedTime * duration;
                timings.Add(time);
            }

            return timings;
        }

        /// <summary>
        /// Reset both characters to T-pose (bind pose) by rebinding animators.
        /// This clears any sampled animation state left from a previous generation run.
        /// </summary>
        public void ResetToTPose()
        {
            if (mainAnimator != null)
            {
                mainAnimator.enabled = true;
                mainAnimator.Rebind();
                mainAnimator.Update(0);
                mainAnimator.enabled = false;
            }

            if (maskAnimator != null)
            {
                maskAnimator.enabled = true;
                maskAnimator.Rebind();
                maskAnimator.Update(0);
                maskAnimator.enabled = false;
            }

            if (mainFootIK != null)
            {
                DestroyImmediate(mainFootIK);
                mainFootIK = null;
            }
            if (maskFootIK != null)
            {
                DestroyImmediate(maskFootIK);
                maskFootIK = null;
            }
            if (ikGroundPlane != null)
            {
                DestroyImmediate(ikGroundPlane);
                ikGroundPlane = null;
            }

            IsInitialized = false;
        }

        /// <summary>
        /// Reset animation to start position
        /// </summary>
        public void ResetAnimation()
        {
            if (currentClip != null)
            {
                SampleAnimation(currentClip, 0);
            }
        }

        /// <summary>
        /// Set animation speed for preview purposes
        /// </summary>
        public void SetAnimationSpeed(float speed)
        {
            if (mainAnimator != null)
                mainAnimator.speed = speed;

            if (maskAnimator != null)
                maskAnimator.speed = speed;
        }

        /// <summary>
        /// Enable or disable animation events
        /// </summary>
        public void SetAnimationEventsEnabled(bool enabled)
        {
            // Disable animation events on mask character to prevent double triggers
            if (maskAnimator != null)
            {
                maskAnimator.fireEvents = enabled;
            }

            if (mainAnimator != null)
            {
                mainAnimator.fireEvents = enabled;
            }
        }

        /// <summary>
        /// Get the current sample time
        /// </summary>
        public float GetCurrentSampleTime()
        {
            return lastSampleTime;
        }

        /// <summary>
        /// Get the current normalized time (0-1)
        /// </summary>
        public float GetCurrentNormalizedTime()
        {
            if (currentClip != null && currentClip.length > 0)
            {
                return lastSampleTime / currentClip.length;
            }
            return 0;
        }
    }
}