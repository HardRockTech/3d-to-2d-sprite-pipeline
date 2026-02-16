using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System;
using SpriteGeneration.Configuration;
using SpriteGeneration.Rendering;
using SpriteGeneration.Processing;
using SpriteGeneration.Utilities;

namespace SpriteGeneration.Core
{
    /// <summary>
    /// Main pipeline controller that orchestrates the entire sprite generation process
    /// </summary>
    public class SpriteGenerationPipeline : MonoBehaviour
    {
        [Header("Core Components")]
        [SerializeField] private MaskRenderController maskRenderer;
        [SerializeField] private AnimationSynchronizer animationSync;
        [SerializeField] private CameraController cameraController;
        [SerializeField] private LightingController lightingController;
        [SerializeField] private RenderCapture renderCapture;

        [Header("Processing Components")]
        [SerializeField] private ImageProcessor imageProcessor;
        [SerializeField] private UOTiffConverter tiffConverter;
        [SerializeField] private MetadataGenerator metadataGenerator;
        [SerializeField] private ItemMetadataGenerator itemMetadataGenerator;

        [Header("Utilities")]
        [SerializeField] private MemoryManager memoryManager;
        [SerializeField] private ErrorRecovery errorRecovery;
        [SerializeField] private SetupValidator setupValidator;

        [Header("VFX Components (Mode = VFX)")]
        [SerializeField] private VFXPlaybackController vfxController;

        [Header("Normal Map Capture")]
        [SerializeField] private NormalCaptureController normalCaptureController;

        [Header("Height Map Capture")]
        [SerializeField] private HeightCaptureController heightCaptureController;

        [Header("Configuration")]
        [SerializeField] private SpriteGenConfig config;
        [SerializeField] private bool generatePNG = true;
        [SerializeField] private bool generateGIF = false;

        [Header("Runtime Status")]
        [SerializeField] private bool isProcessing = false;
        [SerializeField] private string currentStatus = "Idle";
        [SerializeField] private float progressPercentage = 0f;

        // Reference bounds for consistent cropping across all body parts
        // Captured once from the complete character, then used for all part renders
        // This ensures all body parts have the same dimensions and position correctly when layered
        private Rect globalReferenceBounds;
        private bool hasGlobalReferenceBounds;
        private int bodyWideFeetOffset; // Pixels of padding below feet in the body-wide crop
        private bool useReferenceBounds = true; // Enabled for consistent sizing across body parts

        // Events
        public event Action<string> OnStatusChanged;
        public event Action<float> OnProgressChanged;
        public event Action OnProcessingComplete;
        public event Action<string> OnError;

        // Direction mappings
        private readonly Dictionary<Direction, string> directionNames = new Dictionary<Direction, string>
        {
            { Direction.South, "S" },
            { Direction.SouthWest, "SW" },
            { Direction.West, "W" },
            { Direction.NorthWest, "NW" },
            { Direction.North, "N" },
            { Direction.NorthEast, "NE" },
            { Direction.East, "E" },
            { Direction.SouthEast, "SE" }
        };

        private readonly Dictionary<Direction, int> directionIndices = new Dictionary<Direction, int>
        {
            { Direction.South, 0 },
            { Direction.SouthWest, 1 },
            { Direction.West, 2 },
            { Direction.NorthWest, 3 },
            { Direction.North, 4 },
            { Direction.NorthEast, 5 },
            { Direction.East, 6 },
            { Direction.SouthEast, 7 }
        };

        #region Phased Animation Support

        /// <summary>
        /// For phased animations, determines which clip and normalized time to use for a given frame index.
        /// </summary>
        /// <param name="animConfig">Animation configuration</param>
        /// <param name="frameIndex">Frame index within the total frame sequence</param>
        /// <returns>Tuple of (clip to sample, normalized time within that clip)</returns>
        private (AnimationClip clip, float normalizedTime) GetClipAndTimeForFrame(AnimationConfig animConfig, int frameIndex)
        {
            if (!animConfig.HasPhases)
            {
                // Non-phased: single clip, evenly distributed frames
                int numFrames = animConfig.NumFrames > 0 ? animConfig.NumFrames : config.Rendering.NumFrames;
                float normalizedTime = numFrames > 1
                    ? (float)frameIndex / (numFrames - 1)
                    : 0f;
                return (animConfig.SourceClip, normalizedTime);
            }

            int startFrameCount = animConfig.StartFrameCount > 0
                ? animConfig.StartFrameCount
                : (animConfig.StartClip != null ? Mathf.RoundToInt(animConfig.StartClip.length * animConfig.FramesPerSecond) : 0);
            int loopFrameCount = animConfig.LoopFrameCount > 0
                ? animConfig.LoopFrameCount
                : (animConfig.LoopClip != null ? Mathf.RoundToInt(animConfig.LoopClip.length * animConfig.FramesPerSecond) : 0);
            int endFrameCount = animConfig.EndFrameCount > 0
                ? animConfig.EndFrameCount
                : (animConfig.EndClip != null ? Mathf.RoundToInt(animConfig.EndClip.length * animConfig.FramesPerSecond) : 0);

            int loopStartFrame = startFrameCount;
            int endStartFrame = startFrameCount + loopFrameCount;

            if (frameIndex < loopStartFrame && animConfig.StartClip != null)
            {
                // Start phase
                float normalizedTime = startFrameCount > 1
                    ? (float)frameIndex / (startFrameCount - 1)
                    : 0f;
                return (animConfig.StartClip, normalizedTime);
            }
            else if (frameIndex < endStartFrame && animConfig.LoopClip != null)
            {
                // Loop phase
                int loopFrameIndex = frameIndex - loopStartFrame;
                float normalizedTime = loopFrameCount > 1
                    ? (float)loopFrameIndex / (loopFrameCount - 1)
                    : 0f;
                return (animConfig.LoopClip, normalizedTime);
            }
            else if (animConfig.EndClip != null)
            {
                // End phase
                int endFrameIndex = frameIndex - endStartFrame;
                float normalizedTime = endFrameCount > 1
                    ? (float)endFrameIndex / (endFrameCount - 1)
                    : 0f;
                return (animConfig.EndClip, normalizedTime);
            }

            // Fallback: use source clip if phases not properly configured
            Debug.LogWarning($"Phased animation '{animConfig.ActionName}' has misconfigured clips, falling back to SourceClip");
            float fallbackTime = animConfig.NumFrames > 1
                ? (float)frameIndex / (animConfig.NumFrames - 1)
                : 0f;
            return (animConfig.SourceClip ?? animConfig.StartClip ?? animConfig.EndClip, fallbackTime);
        }

        /// <summary>
        /// Gets the total frame count for an animation, accounting for phased animations.
        /// </summary>
        private int GetTotalFrameCount(AnimationConfig animConfig)
        {
            if (!animConfig.HasPhases)
            {
                return animConfig.NumFrames > 0 ? animConfig.NumFrames : config.Rendering.NumFrames;
            }

            int startFrameCount = animConfig.StartFrameCount > 0
                ? animConfig.StartFrameCount
                : (animConfig.StartClip != null ? Mathf.RoundToInt(animConfig.StartClip.length * animConfig.FramesPerSecond) : 0);
            int loopFrameCount = animConfig.LoopFrameCount > 0
                ? animConfig.LoopFrameCount
                : (animConfig.LoopClip != null ? Mathf.RoundToInt(animConfig.LoopClip.length * animConfig.FramesPerSecond) : 0);
            int endFrameCount = animConfig.EndFrameCount > 0
                ? animConfig.EndFrameCount
                : (animConfig.EndClip != null ? Mathf.RoundToInt(animConfig.EndClip.length * animConfig.FramesPerSecond) : 0);

            return startFrameCount + loopFrameCount + endFrameCount;
        }

        /// <summary>
        /// Gets the phase frame boundaries for a phased animation.
        /// </summary>
        private (int startFrameCount, int loopStartFrame, int endStartFrame, int totalFrames) GetPhaseBoundaries(AnimationConfig animConfig)
        {
            int startFrameCount = animConfig.StartFrameCount > 0
                ? animConfig.StartFrameCount
                : (animConfig.StartClip != null ? Mathf.RoundToInt(animConfig.StartClip.length * animConfig.FramesPerSecond) : 0);
            int loopFrameCount = animConfig.LoopFrameCount > 0
                ? animConfig.LoopFrameCount
                : (animConfig.LoopClip != null ? Mathf.RoundToInt(animConfig.LoopClip.length * animConfig.FramesPerSecond) : 0);
            int endFrameCount = animConfig.EndFrameCount > 0
                ? animConfig.EndFrameCount
                : (animConfig.EndClip != null ? Mathf.RoundToInt(animConfig.EndClip.length * animConfig.FramesPerSecond) : 0);

            int loopStartFrame = startFrameCount;
            int endStartFrame = startFrameCount + loopFrameCount;
            int totalFrames = startFrameCount + loopFrameCount + endFrameCount;

            return (startFrameCount, loopStartFrame, endStartFrame, totalFrames);
        }

        /// <summary>
        /// Generates a phase metadata JSON sidecar file for phased animations.
        /// This file is read by CAATools when packing animations to write the PHAS section.
        /// </summary>
        private void GeneratePhaseMetadataFile(AnimationConfig animConfig, int bodyId, string outputBasePath)
        {
            if (!animConfig.HasPhases)
                return;

            var (startFrameCount, loopStartFrame, endStartFrame, totalFrames) = GetPhaseBoundaries(animConfig);

            var phaseData = new PhaseMetadataJson
            {
                bodyId = bodyId,
                actionId = animConfig.ActionIndex,
                loopMode = (int)animConfig.LoopMode,
                loopStartFrame = loopStartFrame,
                endStartFrame = endStartFrame,
                totalFrames = totalFrames
            };

            string json = JsonUtility.ToJson(phaseData, true);
            string phasePath = Path.Combine(outputBasePath, $"action_{animConfig.ActionIndex}_phases.json");
            File.WriteAllText(phasePath, json);
        }

        /// <summary>
        /// JSON structure for phase metadata sidecar files.
        /// </summary>
        [System.Serializable]
        private class PhaseMetadataJson
        {
            public int bodyId;
            public int actionId;
            public int loopMode;
            public int loopStartFrame;
            public int endStartFrame;
            public int totalFrames;
        }

        #endregion

        private void Awake()
        {
            InitializeComponents();
        }

        /// <summary>
        /// Initialize all pipeline components
        /// </summary>
        public void InitializeComponents()
        {
            // Auto-find components if not assigned
            if (maskRenderer == null)
                maskRenderer = GetComponent<MaskRenderController>();

            if (animationSync == null)
                animationSync = GetComponent<AnimationSynchronizer>();

            if (cameraController == null)
                cameraController = GetComponent<CameraController>();

            if (lightingController == null)
                lightingController = GetComponent<LightingController>();

            if (renderCapture == null)
                renderCapture = GetComponent<RenderCapture>();

            if (imageProcessor == null)
                imageProcessor = GetComponent<ImageProcessor>();

            if (tiffConverter == null)
                tiffConverter = GetComponent<UOTiffConverter>();

            if (metadataGenerator == null)
                metadataGenerator = GetComponent<MetadataGenerator>();

            if (itemMetadataGenerator == null)
                itemMetadataGenerator = GetComponent<ItemMetadataGenerator>();

            if (memoryManager == null)
                memoryManager = GetComponent<MemoryManager>();

            if (errorRecovery == null)
                errorRecovery = GetComponent<ErrorRecovery>();

            if (setupValidator == null)
                setupValidator = GetComponent<SetupValidator>();

            if (vfxController == null)
                vfxController = GetComponent<VFXPlaybackController>();

            if (normalCaptureController == null)
                normalCaptureController = GetComponent<NormalCaptureController>();
            if (normalCaptureController == null)
                normalCaptureController = gameObject.AddComponent<NormalCaptureController>();

            if (heightCaptureController == null)
                heightCaptureController = GetComponent<HeightCaptureController>();
            if (heightCaptureController == null)
                heightCaptureController = gameObject.AddComponent<HeightCaptureController>();
        }

        /// <summary>
        /// Start the sprite generation process
        /// </summary>
        public void StartGeneration()
        {
            if (isProcessing)
            {
                Debug.LogWarning("Generation already in progress!");
                return;
            }

            // Reset path cache to ensure we use current project location
            Configuration.PortablePaths.ResetCache();

            StartCoroutine(GenerateAllSprites());
        }

        /// <summary>
        /// Main generation coroutine
        /// </summary>
        private IEnumerator GenerateAllSprites()
        {
            isProcessing = true;
            progressPercentage = 0;
            hasGlobalReferenceBounds = false;
            bodyWideFeetOffset = 0;
            _fileSaver?.Dispose();
            _fileSaver = new BackgroundFileSaver(2);
            UpdateStatus("Initializing pipeline...");

            // Check for config
            if (config == null)
            {
                Debug.LogError("SpriteGenConfig is null! Make sure you've assigned a configuration asset.");
                OnError?.Invoke("Configuration asset is missing!");
                isProcessing = false;
                yield break;
            }

            // Read output format settings from config
            generatePNG = config.Output.GeneratePNG;
            generateGIF = config.Output.GenerateGIF;

            // Branch based on generation mode
            if (config.Mode == GenerationMode.VFX)
            {
                // VFX Mode - generate spell effects
                yield return GenerateVFXSprites();
                yield break;
            }

            // Character Mode - original behavior follows
            // Check for null components before proceeding
            if (setupValidator == null)
            {
                Debug.LogError("SetupValidator is null! Make sure all required components are attached to the pipeline GameObject.");
                OnError?.Invoke("SetupValidator component is missing!");
                isProcessing = false;
                yield break;
            }

            if (maskRenderer == null)
            {
                Debug.LogError("MaskRenderController is null! Make sure all required components are attached to the pipeline GameObject.");
                OnError?.Invoke("MaskRenderController component is missing!");
                isProcessing = false;
                yield break;
            }

            if (animationSync == null)
            {
                Debug.LogError("AnimationSynchronizer is null! Make sure all required components are attached to the pipeline GameObject.");
                OnError?.Invoke("AnimationSynchronizer component is missing!");
                isProcessing = false;
                yield break;
            }

            // Validate setup
            var validationResult = setupValidator.ValidateSetup(maskRenderer, animationSync, config);
            if (!validationResult.IsValid)
            {
                Debug.LogError($"Setup validation failed: {validationResult.GetErrorSummary()}");
                OnError?.Invoke(validationResult.GetErrorSummary());
                isProcessing = false;
                yield break;
            }

            // Initialize components
            maskRenderer.Initialize();
            animationSync.Initialize(maskRenderer.MainCharacter, maskRenderer.MaskCharacter);
            cameraController.Initialize(config.Rendering);
            cameraController.ApplyPreset(CameraPreset.Isometric, config.Rendering); // Ensure orthographic mode after any paperdoll runs
            cameraController.SetTarget(maskRenderer.MainCharacter.transform, maskRenderer.MaskCharacter?.transform); // Set camera target and mask
            lightingController.Initialize(config.Lighting);
            // Use calculated resolution if in orthographic mode, otherwise use configured resolution
            int initialResolution = config.Rendering.UseOrthographic ?
                config.Rendering.GetCalculatedResolution() : config.Rendering.Resolution;
            renderCapture.Initialize(initialResolution);
            renderCapture.SetRenderCamera(cameraController.GetRenderCamera());
            imageProcessor.Initialize(config.Rendering);
            tiffConverter.Initialize();
            metadataGenerator.Initialize(config);

            // Initialize normal capture controller (always-on)
            if (normalCaptureController != null)
            {
                normalCaptureController.Initialize(cameraController.GetRenderCamera());
                if (!normalCaptureController.IsInitialized)
                {
                    Debug.LogWarning("NormalCaptureController failed to initialize. Normal maps will be skipped.");
                }
            }

            // Initialize height capture controller (always-on)
            if (heightCaptureController != null)
            {
                heightCaptureController.Initialize(cameraController.GetRenderCamera());
                if (!heightCaptureController.IsInitialized)
                {
                    Debug.LogWarning("HeightCaptureController failed to initialize. Height maps will be skipped.");
                }
            }

            UpdateStatus("Starting sprite generation...");

            // Get animations to render (prefers AnimationLibrary if available)
            var animations = config.GetAnimationsToRender();

            // Calculate total tasks for progress tracking
            int totalAnimations = animations.Count;
            int totalPartGroups = maskRenderer.GetPartGroupNames().Count + 1; // +1 for complete character
            int totalDirections = 8;
            int totalTasks = totalAnimations * totalPartGroups * totalDirections * config.Rendering.NumFrames;
            int currentTask = 0;

            // Generate animation manifest
            UpdateStatus("Generating animation manifest...");
            Utilities.AnimationManifestGenerator.GenerateAndSave(config, config.Output.GetResolvedPath());

            // Capture body-wide reference bounds across ALL animations before rendering
            // This ensures every action and direction uses identical crop dimensions
            if (useReferenceBounds && !config.GenerateCompleteBody)
            {
                UpdateStatus("Capturing body-wide reference bounds...");
                yield return CaptureBodyWideBounds(animations);
            }

            // For part-group mode, set up parallel instances
            bool useParallelCapture = !config.GenerateCompleteBody;
            if (useParallelCapture)
            {
                UpdateStatus("Setting up parallel capture instances...");
                int animSlotCount = Mathf.Clamp(config.Rendering.ParallelAnimationSlots, 1, 4);
                SetupParallelInstances(animSlotCount);
                parallelTaskCounter = 0;

                // Hide original scene characters so they don't interfere with parallel capture
                // (FindObjectsOfType<Renderer> in normal/height capture would find them otherwise)
                SetAllRenderersOnGameObject(maskRenderer.MainCharacter, false);
                SetAllRenderersOnGameObject(maskRenderer.MaskCharacter, false);
                if (maskRenderer.NakedCharacter != null && maskRenderer.NakedCharacter != maskRenderer.MaskCharacter)
                    SetAllRenderersOnGameObject(maskRenderer.NakedCharacter, false);
            }

            // Build list of enabled animations with resolved clips
            var enabledAnims = new List<(AnimationConfig config, AnimationClip clip)>();
            foreach (var animationConfig in animations)
            {
                if (!animationConfig.Enabled)
                    continue;

                // Try to use SourceClip if available, otherwise search by name
                // For phased animations, the main SourceClip may be null — use StartClip as fallback
                AnimationClip clip = animationConfig.SourceClip;
                if (clip == null && animationConfig.HasPhases)
                    clip = animationConfig.StartClip ?? animationConfig.LoopClip ?? animationConfig.EndClip;
                if (clip == null)
                {
                    string searchName = !string.IsNullOrEmpty(animationConfig.SourceClipName)
                        ? animationConfig.SourceClipName
                        : animationConfig.AnimationName; // Fallback to legacy name

                    if (!string.IsNullOrEmpty(searchName))
                        clip = LoadAnimationClip(searchName);
                }

                if (clip == null)
                {
                    Debug.LogError($"Animation clip for '{animationConfig.ActionName}' not found! " +
                                 $"Searched for: {animationConfig.SourceClipName ?? animationConfig.AnimationName}");
                    continue;
                }

                enabledAnims.Add((animationConfig, clip));
            }

            // Process animations — batched by slot count for parallel mode, sequential for complete body
            if (config.GenerateCompleteBody)
            {
                // Complete body mode: process one animation at a time (no multi-slot parallelism)
                foreach (var (animConfig, clip) in enabledAnims)
                {
                    UpdateStatus($"Rendering complete character for {animConfig.ActionName}");
                    yield return RenderCompleteCharacter(clip, animConfig, currentTask, totalTasks);
                    currentTask += 8 * config.Rendering.NumFrames;

                    memoryManager.Cleanup();
                    yield return null;
                }
            }
            else if (_animSlotCount <= 1)
            {
                // Single-slot fallback: existing path, zero regression risk
                foreach (var (animConfig, clip) in enabledAnims)
                {
                    UpdateStatus($"Rendering all parts (parallel) for {animConfig.ActionName}");
                    yield return RenderAnimationParallel(animConfig, clip, totalTasks);

                    // Update animation manifest for each body ID
                    foreach (var partMapping in config.PartGroupMappings)
                    {
                        foreach (var bodyIDConfig in partMapping.BodyIDs)
                        {
                            UpdateAnimationManifest(animConfig, bodyIDConfig.ID);
                        }
                    }

                    memoryManager.Cleanup();
                    yield return null;
                }
            }
            else
            {
                // Multi-slot batched: process _animSlotCount animations simultaneously
                for (int batchStart = 0; batchStart < enabledAnims.Count; batchStart += _animSlotCount)
                {
                    int batchSize = Mathf.Min(_animSlotCount, enabledAnims.Count - batchStart);
                    var batch = enabledAnims.GetRange(batchStart, batchSize);

                    string batchNames = string.Join(", ", batch.ConvertAll(b => b.config.ActionName));
                    UpdateStatus($"Rendering batch [{batchStart / _animSlotCount + 1}]: {batchNames}");

                    yield return RenderAnimationBatchParallel(batch, totalTasks);

                    // Update animation manifest for each animation in the batch
                    foreach (var (animConfig, clip) in batch)
                    {
                        foreach (var partMapping in config.PartGroupMappings)
                        {
                            foreach (var bodyIDConfig in partMapping.BodyIDs)
                            {
                                UpdateAnimationManifest(animConfig, bodyIDConfig.ID);
                            }
                        }
                    }

                    memoryManager.Cleanup();
                    yield return null;
                }
            }

            // Clean up parallel instances and restore original scene characters
            if (useParallelCapture)
            {
                CleanupParallelInstances();
                SetAllRenderersOnGameObject(maskRenderer.MainCharacter, true);
                SetAllRenderersOnGameObject(maskRenderer.MaskCharacter, true);
                if (maskRenderer.NakedCharacter != null && maskRenderer.NakedCharacter != maskRenderer.MaskCharacter)
                    SetAllRenderersOnGameObject(maskRenderer.NakedCharacter, true);
            }

            // ============================================================
            // ITEM GENERATION PHASE
            // Generate equipment item sprites after animation generation
            // ============================================================
            if (config.ItemGeneration != null && config.ItemGeneration.GenerateItems)
            {
                UpdateStatus("Starting equipment item generation...");
                yield return GenerateEquipmentItems();
            }

            // Flush and dispose background file writer to ensure all writes complete
            if (_fileSaver != null)
            {
                UpdateStatus("Flushing background file writes...");
                _fileSaver.Flush();
                _fileSaver.Dispose();
                _fileSaver = null;
            }

            UpdateStatus("Generation complete!");
            progressPercentage = 100;
            OnProgressChanged?.Invoke(progressPercentage);
            OnProcessingComplete?.Invoke();
            isProcessing = false;
        }

        /// <summary>
        /// Render complete character without masking
        /// </summary>
        private IEnumerator RenderCompleteCharacter(AnimationClip clip, AnimationConfig animConfig,
            int currentTask, int totalTasks)
        {
            maskRenderer.PrepareForCompleteRender();

            // Apply lighting based on config (0 intensity = unlit/fullbright)
            if (config.Lighting.MainLightIntensity == 0f)
                lightingController.ApplyUnlitRendering();
            else
                lightingController.ApplyStandardLighting();

            string bodyID = config.BodyID.ToString(); // Use configured body ID

            // Render all directions
            foreach (Direction direction in Enum.GetValues(typeof(Direction)))
            {
                UpdateStatus($"Rendering {direction} for complete character");

                yield return RenderDirection(
                    direction,
                    bodyID,
                    "Complete",
                    clip,
                    animConfig,
                    false, // Not a naked part
                    currentTask,
                    totalTasks
                );
            }

            // Update animation manifest after rendering complete character
            UpdateAnimationManifest(animConfig, bodyID);
        }

        /// <summary>
        /// Render a specific part group with masking
        /// </summary>
        private IEnumerator RenderPartGroup(PartGroupMapping partMapping, AnimationClip clip,
            AnimationConfig animConfig, int currentTask, int totalTasks)
        {
            // Apply weapon render mode filtering
            WeaponRenderMode weaponMode = animConfig.WeaponMode;
            bool isHandWeapon = MaskRenderController.IsHandWeaponGroup(partMapping.GroupName);
            bool isSheathed = MaskRenderController.IsSheathedGroup(partMapping.GroupName);

            if (isHandWeapon || isSheathed)
            {
                // Hand weapons only render when Drawn
                if (isHandWeapon && weaponMode != WeaponRenderMode.Drawn)
                {
                    yield break;
                }

                // Sheath groups only render when Sheathed
                if (isSheathed && weaponMode != WeaponRenderMode.Sheathed)
                {
                    yield break;
                }
            }

            // Prepare mask rendering - skip if part group is empty
            bool hasPartsToRender = maskRenderer.PrepareForPartRender(partMapping.GroupName);
            if (!hasPartsToRender)
            {
                yield break; // Exit coroutine early
            }

            // Apply lighting based on config (0 intensity = unlit/fullbright)
            if (config.Lighting.MainLightIntensity == 0f)
                lightingController.ApplyUnlitRendering();
            else
                lightingController.ApplyStandardLighting();

            // Process each body ID variation for this part
            foreach (var bodyIDConfig in partMapping.BodyIDs)
            {
                // Render all directions
                foreach (Direction direction in Enum.GetValues(typeof(Direction)))
                {
                    UpdateStatus($"Rendering {direction} for {partMapping.GroupName} (ID: {bodyIDConfig.ID})");

                    yield return RenderDirection(
                        direction,
                        bodyIDConfig.ID,
                        partMapping.GroupName,
                        clip,
                        animConfig,
                        bodyIDConfig.IsNaked,
                        currentTask,
                        totalTasks
                    );
                }
            }
        }

        /// <summary>
        /// Render a specific direction for a body part
        /// </summary>
        private IEnumerator RenderDirection(Direction direction, string bodyID, string groupName,
            AnimationClip clip, AnimationConfig animConfig, bool isNaked,
            int currentTask, int totalTasks)
        {
            // Set camera/character rotation for this direction
            cameraController.SetDirection(direction);

            // Determine total frame count (accounts for phased animations)
            int totalFrames = GetTotalFrameCount(animConfig);

            // Create output directory
            int bodyIDInt = int.Parse(bodyID); // Convert string bodyID to int
            string outputPath = GetOutputPath(bodyIDInt, animConfig.ActionIndex, direction);
            Directory.CreateDirectory(outputPath);

            // Generate phase metadata sidecar for the first direction only (once per action)
            if (direction == Direction.South && animConfig.HasPhases)
            {
                string bodyOutputPath = Path.Combine(config.Output.GetResolvedPath(), $"body_{bodyIDInt}");
                GeneratePhaseMetadataFile(animConfig, bodyIDInt, bodyOutputPath);
            }

            // List to collect frames for GIF generation
            List<Texture2D> gifFrames = generateGIF ? new List<Texture2D>() : null;

            // For static idle animations (single frame), sample once and let it settle
            bool isStaticIdle = animConfig.IsStaticPose || totalFrames == 1;
            if (isStaticIdle && !animConfig.HasPhases)
            {
                // Sample the pose and wait for it to settle before any capture
                float staticNormalizedTime = animConfig.StaticPoseTime;
                animationSync.SampleAnimation(clip, staticNormalizedTime, animConfig.Category);

                // Wait multiple frames for bones to fully settle from T-pose
                yield return null;
                yield return null;
                yield return null;
            }

            // Process each frame
            for (int frameIndex = 0; frameIndex < totalFrames; frameIndex++)
            {
                // Update progress
                int frameTask = currentTask + frameIndex;
                progressPercentage = (float)frameTask / totalTasks * 100f;
                OnProgressChanged?.Invoke(progressPercentage);

                // Sample animation on both characters (skip for static poses after first sample)
                if (!isStaticIdle || animConfig.HasPhases)
                {
                    // Get the appropriate clip and normalized time for this frame
                    var (frameClip, normalizedTime) = GetClipAndTimeForFrame(animConfig, frameIndex);

                    if (frameClip != null)
                    {
                        animationSync.SampleAnimation(frameClip, normalizedTime, animConfig.Category);
                    }
                    else
                    {
                        Debug.LogError($"No clip available for frame {frameIndex} in {animConfig.ActionName}");
                        continue;
                    }
                }

                // Wait for animation to settle - more frames on first capture to avoid T-pose
                if (frameIndex == 0 && (!isStaticIdle || animConfig.HasPhases))
                {
                    // First frame needs extra settle time to transition from T-pose
                    yield return null;
                    yield return null;
                    yield return null;
                }
                else
                {
                    yield return null;
                }

                // Capture frame
                Texture2D rawFrame = renderCapture.CaptureFrame();

                if (rawFrame == null)
                {
                    Debug.LogError($"Failed to capture frame {frameIndex} for {direction}");
                    continue;
                }

                // Process frame (pass direction for reference bounds lookup)
                Texture2D processedFrame = ProcessFrame(rawFrame, bodyID, isNaked, direction);

                // Normal map capture — same pose, same crop bounds
                if (IsNormalCaptureReady)
                {
                    Rect cropBounds = GetCropBounds(rawFrame, direction);

                    normalCaptureController.PrepareForCapture(renderCapture);
                    Texture2D rawNormal = normalCaptureController.CaptureNormalFrame(renderCapture);
                    normalCaptureController.RestoreAfterCapture(renderCapture);

                    if (rawNormal != null)
                    {
                        Texture2D processedNormal = normalCaptureController.ProcessNormalFrame(
                            rawNormal, cropBounds, processedFrame, imageProcessor);

                        if (processedNormal != null)
                        {
                            SaveNormalFrame(processedNormal, outputPath, bodyIDInt,
                                animConfig.ActionIndex, direction, frameIndex);
                            Destroy(processedNormal);
                        }

                        Destroy(rawNormal);
                    }
                }

                // Height map capture — same pose, same crop bounds
                if (IsHeightCaptureReady)
                {
                    Rect cropBounds = GetCropBounds(rawFrame, direction);

                    heightCaptureController.PrepareForCapture(renderCapture);
                    Texture2D rawHeight = heightCaptureController.CaptureHeightFrame(renderCapture);
                    heightCaptureController.RestoreAfterCapture(renderCapture);

                    if (rawHeight != null)
                    {
                        Texture2D processedHeight = heightCaptureController.ProcessHeightFrame(
                            rawHeight, cropBounds, processedFrame, imageProcessor);

                        if (processedHeight != null)
                        {
                            SaveHeightFrame(processedHeight, outputPath, bodyIDInt,
                                animConfig.ActionIndex, direction, frameIndex);
                            Destroy(processedHeight);
                        }

                        Destroy(rawHeight);
                    }
                }

                // Save frame
                SaveFrame(processedFrame, outputPath, bodyIDInt, animConfig.ActionIndex,
                    direction, frameIndex);

                // Generate metadata (pass body-wide feet offset so centerY compensates for bottom padding)
                var metadata = metadataGenerator.GenerateFrameMetadata(
                    processedFrame, bodyID, groupName, direction, frameIndex, animConfig, bodyWideFeetOffset);
                SaveMetadata(metadata, outputPath, bodyIDInt, animConfig.ActionIndex, direction, frameIndex);

                // Collect frame for GIF if enabled (duplicate the texture before destroying)
                if (generateGIF && gifFrames != null)
                {
                    Texture2D gifFrame = new Texture2D(processedFrame.width, processedFrame.height, TextureFormat.RGBA32, false);
                    Graphics.CopyTexture(processedFrame, gifFrame);
                    gifFrames.Add(gifFrame);
                }

                // Clean up textures
                Destroy(rawFrame);
                Destroy(processedFrame);

                // Periodic memory cleanup
                if (frameIndex % 10 == 0)
                {
                    memoryManager.Cleanup();
                    yield return null;
                }
            }

            // Generate GIF file if enabled
            if (generateGIF && gifFrames != null && gifFrames.Count > 0)
            {
                string gifFileName = $"body_{bodyIDInt}_action_{animConfig.ActionIndex}_dir_{directionIndices[direction]}.gif";
                string gifPath = Path.Combine(outputPath, gifFileName);
                GenerateGIF(gifFrames, gifPath, animConfig.GIFFrameDuration);

                // Clean up GIF frames
                foreach (var frame in gifFrames)
                {
                    Destroy(frame);
                }
                gifFrames.Clear();
            }
        }

        // DIAGNOSTIC: Track frame count for logging
        private static int _processFrameCounter = 0;

        /// <summary>
        /// Process captured frame with all post-processing steps
        /// </summary>
        private Texture2D ProcessFrame(Texture2D rawFrame, string bodyID, bool isNaked, Direction direction = Direction.South)
        {
            _processFrameCounter++;

            // Step 1: Crop to reference bounds or auto-crop
            Texture2D croppedFrame;
            bool hasBounds = useReferenceBounds && hasGlobalReferenceBounds && globalReferenceBounds.width > 0;

            if (hasBounds)
            {
                croppedFrame = imageProcessor.CropToContent(rawFrame, globalReferenceBounds);
            }
            else
            {
                croppedFrame = imageProcessor.AutoCrop(rawFrame, padding: 0);
            }

            // Steps 2-4 combined: mask transparency + pixelation + color correction in minimal passes
            Texture2D result = imageProcessor.ProcessCroppedFrame(croppedFrame, 0.01f,
                tiffConverter.OrangeReductionFactor, tiffConverter.GrayscaleBlend,
                tiffConverter.ApplyGrayscaleToNaked, isNaked);

            Destroy(croppedFrame);
            return result;
        }

        /// <summary>
        /// Capture body-wide reference bounds across ALL enabled animations, ALL directions,
        /// and ALL frames. This produces a single bounding box for the entire body so that
        /// every sprite has identical dimensions — no shifting between actions or directions.
        /// </summary>
        private IEnumerator CaptureBodyWideBounds(List<AnimationConfig> animations)
        {
            hasGlobalReferenceBounds = false;

            // Prepare complete character render (all parts visible, no masking)
            maskRenderer.PrepareForCompleteRender();

            // Apply lighting
            if (config.Lighting.MainLightIntensity == 0f)
                lightingController.ApplyUnlitRendering();
            else
                lightingController.ApplyStandardLighting();

            // Track union bounds across ALL animations, ALL directions, ALL frames
            float minX = float.MaxValue, minY = float.MaxValue;
            float maxX = float.MinValue, maxY = float.MinValue;

            // Save the first animation's clip/config for foot bone measurement
            AnimationClip idleClip = null;
            AnimationConfig idleConfig = null;

            int totalAnimsSampled = 0;

            foreach (var animConfig in animations)
            {
                if (!animConfig.Enabled)
                    continue;

                // Load clip for this animation
                // For phased animations, the main SourceClip may be null — use StartClip as fallback
                AnimationClip clip = animConfig.SourceClip;
                if (clip == null && animConfig.HasPhases)
                    clip = animConfig.StartClip ?? animConfig.LoopClip ?? animConfig.EndClip;
                if (clip == null)
                {
                    string searchName = !string.IsNullOrEmpty(animConfig.SourceClipName)
                        ? animConfig.SourceClipName
                        : animConfig.AnimationName;
                    if (!string.IsNullOrEmpty(searchName))
                        clip = LoadAnimationClip(searchName);
                }

                if (clip == null)
                {
                    Debug.LogWarning($"[BODY BOUNDS] Skipping '{animConfig.ActionName}' - clip not found");
                    continue;
                }

                if (idleClip == null) { idleClip = clip; idleConfig = animConfig; }

                // Determine total frame count (accounts for phased animations)
                int totalFrames = GetTotalFrameCount(animConfig);

                // For static poses, just sample the single pose time
                bool isStaticPose = animConfig.IsStaticPose && !animConfig.HasPhases;
                if (isStaticPose)
                    totalFrames = 1;

                // Capture bounds for each direction
                foreach (Direction direction in Enum.GetValues(typeof(Direction)))
                {
                    cameraController.SetDirection(direction);
                    yield return null;

                    // Sample frames to find maximum bounds extent
                    for (int frameIndex = 0; frameIndex < totalFrames; frameIndex++)
                    {
                        AnimationClip frameClip;
                        float normalizedTime;

                        if (isStaticPose)
                        {
                            frameClip = clip;
                            normalizedTime = animConfig.StaticPoseTime;
                        }
                        else
                        {
                            (frameClip, normalizedTime) = GetClipAndTimeForFrame(animConfig, frameIndex);
                        }

                        if (frameClip == null)
                        {
                            Debug.LogWarning($"[BODY BOUNDS] No clip for frame {frameIndex} in {animConfig.ActionName}");
                            continue;
                        }

                        animationSync.SampleAnimation(frameClip, normalizedTime, animConfig.Category);
                        // Wait two frames for animation to fully settle
                        yield return null;
                        yield return null;

                        // Capture frame
                        Texture2D rawFrame = renderCapture.CaptureFrame();
                        if (rawFrame != null)
                        {
                            Rect bounds = imageProcessor.GetContentBoundsIncludingMask(rawFrame);

                            if (bounds.width > 0 && bounds.height > 0)
                            {
                                minX = Mathf.Min(minX, bounds.x);
                                minY = Mathf.Min(minY, bounds.y);
                                maxX = Mathf.Max(maxX, bounds.x + bounds.width);
                                maxY = Mathf.Max(maxY, bounds.y + bounds.height);
                            }

                            Destroy(rawFrame);
                        }
                    }
                }

                totalAnimsSampled++;
            }

            // Store the single body-wide bounding box
            if (minX < float.MaxValue)
            {
                globalReferenceBounds = new Rect(minX, minY, maxX - minX, maxY - minY);
                hasGlobalReferenceBounds = true;

                // Measure foot offset by rendering the idle frame and finding the bottom-most
                // opaque pixel. This is robust regardless of bone mapping or equipped items —
                // the bottom of the idle sprite IS the foot contact point.
                bodyWideFeetOffset = 0;
                if (idleClip != null)
                {
                    cameraController.SetDirection(Direction.South);
                    yield return null;

                    float idleTime = idleConfig.IsStaticPose ? idleConfig.StaticPoseTime : 0f;
                    animationSync.SampleAnimation(idleClip, idleTime, idleConfig.Category);
                    yield return null;
                    yield return null;

                    Texture2D idleFrame = renderCapture.CaptureFrame();
                    if (idleFrame != null)
                    {
                        Rect idleBounds = imageProcessor.GetContentBoundsIncludingMask(idleFrame);
                        if (idleBounds.width > 0 && idleBounds.height > 0)
                        {
                            // idleBounds.y = bottom of visible pixels in idle frame
                            // minY = bottom of union box across ALL animations
                            // The difference is how much padding sits below the idle feet.
                            bodyWideFeetOffset = Mathf.RoundToInt(idleBounds.y - minY);

                        }
                        Destroy(idleFrame);
                    }
                }

            }
            else
            {
                bodyWideFeetOffset = 0;
                Debug.LogError($"[BODY-WIDE BOUNDS] Failed to capture bounds for body {config.BodyID}");
            }
        }

        #region Parallel Capture System

        // Parallel capture state
        private struct ParallelGroupInfo
        {
            public int groupIndex;           // Index into activeGroups list
            public string groupName;
            public PartGroupMapping partMapping;
            public GameObject mainInstance;
            public GameObject maskInstance;
            public AnimationSynchronizer.CharacterPairState pairState;
        }

        private List<ParallelGroupInfo> activeParallelGroups;

        // Multi-animation-slot tracking
        private int _groupsPerSlot;  // Number of groups in one animation slot
        private int _animSlotCount;  // How many animation slots are active

        /// <summary>
        /// Set up parallel character instances for all active part groups.
        /// Each group gets its own main+mask pair, positioned 100 units apart on X.
        /// Mask visibility is baked per-instance at setup time.
        ///
        /// When slotCount > 1, the group set is duplicated N times — each "slot" gets
        /// its own independent copy of all groups so that different animations can be
        /// sampled simultaneously. Slot 0's groups are indices [0.._groupsPerSlot-1],
        /// slot 1's are [_groupsPerSlot..2*_groupsPerSlot-1], etc.
        /// </summary>
        private void SetupParallelInstances(int slotCount = 1)
        {
            CleanupParallelInstances();
            activeParallelGroups = new List<ParallelGroupInfo>();
            _animSlotCount = slotCount;

            Material blackMat = maskRenderer.GetBlackMaskMaterial();
            var groupOrigins = new List<Vector3>();

            // Build the list of part mappings that will be instantiated
            var activeMappings = new List<PartGroupMapping>();
            foreach (var partMapping in config.PartGroupMappings)
            {
                if (partMapping.BodyIDs == null || partMapping.BodyIDs.Count == 0)
                    continue;
                if (config.WeaponsOnly && config.CurrentWeapon != null)
                {
                    string targetGroup = config.CurrentWeapon.Slot.ToString();
                    if (partMapping.GroupName != targetGroup)
                        continue;
                }
                activeMappings.Add(partMapping);
            }

            int idx = 0;
            int slot0GroupCount = 0;
            for (int slot = 0; slot < slotCount; slot++)
            {
                int groupsThisSlot = 0;
                foreach (var partMapping in activeMappings)
                {
                    Vector3 origin = new Vector3(idx * 100f, 0f, 0f);

                    // Instantiate main character clone
                    GameObject mainInst = Instantiate(maskRenderer.MainCharacter);
                    mainInst.name = $"Parallel_S{slot}_Main_{partMapping.GroupName}";
                    mainInst.transform.position = origin;
                    mainInst.transform.rotation = maskRenderer.MainCharacter.transform.rotation;

                    // Instantiate mask character clone (from naked character for proper occlusion)
                    GameObject maskSource = maskRenderer.NakedCharacter != null
                        ? maskRenderer.NakedCharacter
                        : maskRenderer.MaskCharacter;
                    GameObject maskInst = Instantiate(maskSource);
                    maskInst.name = $"Parallel_S{slot}_Mask_{partMapping.GroupName}";
                    maskInst.transform.position = origin;
                    maskInst.transform.rotation = maskSource.transform.rotation;

                    // Get renderer names for this group from the original MaskRenderController
                    var rendererNames = maskRenderer.GetRendererNamesForGroup(partMapping.GroupName);

                    // Set up mask visibility for this group (baked, one-time)
                    bool hasContent = MaskRenderController.SetupInstanceForGroup(
                        mainInst, maskInst, partMapping.GroupName, rendererNames, blackMat);

                    if (!hasContent)
                    {
                        DestroyImmediate(mainInst);
                        DestroyImmediate(maskInst);
                        continue;
                    }

                    // Initialize animation sync for this pair
                    var pairState = animationSync.InitializePair(mainInst, maskInst);
                    if (pairState == null)
                    {
                        Debug.LogError($"[PARALLEL] Failed to initialize animation pair for slot {slot} '{partMapping.GroupName}'");
                        DestroyImmediate(mainInst);
                        DestroyImmediate(maskInst);
                        continue;
                    }

                    activeParallelGroups.Add(new ParallelGroupInfo
                    {
                        groupIndex = idx,
                        groupName = partMapping.GroupName,
                        partMapping = partMapping,
                        mainInstance = mainInst,
                        maskInstance = maskInst,
                        pairState = pairState
                    });

                    groupOrigins.Add(origin);
                    idx++;
                    groupsThisSlot++;
                }

                if (slot == 0)
                    slot0GroupCount = groupsThisSlot;
            }

            // Use actual groups created per slot (not activeMappings.Count which includes
            // groups that failed hasContent). All slots are clones of the same character,
            // so the same groups pass/fail in every slot.
            _groupsPerSlot = slot0GroupCount;

            // Create parallel cameras (8 per group across all slots)
            cameraController.CreateParallelCameras(groupOrigins);

            Debug.Log($"[PARALLEL] Setup complete: {slotCount} slot(s), {_groupsPerSlot} groups/slot, {activeParallelGroups.Count} total groups, {groupOrigins.Count * 8} cameras");
        }

        /// <summary>
        /// Enable/disable all renderers on a game object.
        /// </summary>
        private static void SetAllRenderersOnGameObject(GameObject go, bool enabled)
        {
            if (go == null) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                r.enabled = enabled;
        }

        /// <summary>
        /// Clean up all parallel instances.
        /// </summary>
        private void CleanupParallelInstances()
        {
            if (activeParallelGroups != null)
            {
                foreach (var group in activeParallelGroups)
                {
                    if (group.mainInstance != null) DestroyImmediate(group.mainInstance);
                    if (group.maskInstance != null) DestroyImmediate(group.maskInstance);
                }
                activeParallelGroups = null;
            }

            animationSync.CleanupParallelPairs();
            cameraController.CleanupParallelCameras();
        }

        /// <summary>
        /// Capture body-wide reference bounds using parallel cameras.
        /// Same logic as CaptureBodyWideBounds but uses all 8 cameras simultaneously per group.
        /// Since all groups are clones with the same mesh, we only need bounds from the first group
        /// (or the "complete" render setup).
        /// </summary>
        private IEnumerator CaptureBodyWideBoundsParallel(List<AnimationConfig> animations)
        {
            // For body-wide bounds, we use the ORIGINAL scene characters (complete render)
            // because we need ALL parts visible to find the maximum extent.
            // The parallel instances have per-group visibility which is too narrow for bounds.
            yield return CaptureBodyWideBounds(animations);
        }

        // Shared progress counter for parallel rendering (avoids ref parameter in coroutine)
        private int parallelTaskCounter;

        // Background file writer — moves I/O off the main thread
        private BackgroundFileSaver _fileSaver;

        /// <summary>
        /// Render all part groups × all directions × all frames for a single animation
        /// using the parallel capture system.
        /// </summary>
        private IEnumerator RenderAnimationParallel(AnimationConfig animConfig, AnimationClip clip,
            int totalTasks)
        {
            if (activeParallelGroups == null || activeParallelGroups.Count == 0)
            {
                Debug.LogWarning("[PARALLEL] No active parallel groups!");
                yield break;
            }

            // Apply weapon render mode filtering per group
            // Build list of groups that should render for this animation
            var groupsToRender = new List<ParallelGroupInfo>();
            foreach (var group in activeParallelGroups)
            {
                WeaponRenderMode weaponMode = animConfig.WeaponMode;
                bool isHandWeapon = MaskRenderController.IsHandWeaponGroup(group.groupName);
                bool isSheathed = MaskRenderController.IsSheathedGroup(group.groupName);

                if (isHandWeapon && weaponMode != WeaponRenderMode.Drawn)
                {
                    continue;
                }
                if (isSheathed && weaponMode != WeaponRenderMode.Sheathed)
                {
                    continue;
                }
                groupsToRender.Add(group);
            }

            if (groupsToRender.Count == 0)
            {
                yield break;
            }

            // Determine total frame count
            int totalFrames = GetTotalFrameCount(animConfig);
            bool isStaticIdle = animConfig.IsStaticPose || totalFrames == 1;

            // Apply lighting
            if (config.Lighting.MainLightIntensity == 0f)
                lightingController.ApplyUnlitRendering();
            else
                lightingController.ApplyStandardLighting();

            // For static idle, sample once
            if (isStaticIdle && !animConfig.HasPhases)
            {
                float staticTime = animConfig.StaticPoseTime;
                animationSync.SampleAllPairs(clip, staticTime, animConfig.Category);
                yield return null;
                yield return null;
                yield return null;
            }

            // Create output directories for all groups × directions
            var directionValues = (Direction[])System.Enum.GetValues(typeof(Direction));

            foreach (var group in groupsToRender)
            {
                foreach (var bodyIDConfig in group.partMapping.BodyIDs)
                {
                    int bodyIDInt = int.Parse(bodyIDConfig.ID);
                    foreach (Direction dir in directionValues)
                    {
                        string outputPath = GetOutputPath(bodyIDInt, animConfig.ActionIndex, dir);
                        Directory.CreateDirectory(outputPath);
                    }

                    // Phase metadata (once per body ID, first direction)
                    if (animConfig.HasPhases)
                    {
                        string bodyOutputPath = Path.Combine(config.Output.GetResolvedPath(), $"body_{bodyIDInt}");
                        GeneratePhaseMetadataFile(animConfig, bodyIDInt, bodyOutputPath);
                    }
                }
            }

            // Process each frame
            for (int frameIndex = 0; frameIndex < totalFrames; frameIndex++)
            {
                // Sample animation on ALL pairs simultaneously
                if (!isStaticIdle || animConfig.HasPhases)
                {
                    var (frameClip, normalizedTime) = GetClipAndTimeForFrame(animConfig, frameIndex);
                    if (frameClip == null)
                    {
                        Debug.LogError($"[PARALLEL] No clip for frame {frameIndex}");
                        continue;
                    }
                    animationSync.SampleAllPairs(frameClip, normalizedTime, animConfig.Category);
                }

                // Single bone settling yield for ALL instances
                if (frameIndex == 0 && (!isStaticIdle || animConfig.HasPhases))
                {
                    yield return null;
                    yield return null;
                    yield return null;
                }
                else
                {
                    yield return null;
                }

                // ==========================================
                // DIFFUSE BATCH: Issue async readback requests for ALL cameras, then yield
                // ==========================================
                var diffusePending = new RenderCapture.PendingReadback[groupsToRender.Count][];
                for (int g = 0; g < groupsToRender.Count; g++)
                {
                    diffusePending[g] = new RenderCapture.PendingReadback[8];
                    int camGroupIdx = activeParallelGroups.IndexOf(groupsToRender[g]);
                    for (int dir = 0; dir < 8; dir++)
                    {
                        Camera cam = cameraController.GetParallelCamera(camGroupIdx, dir);
                        if (cam != null)
                        {
                            diffusePending[g][dir] = renderCapture.RenderAndRequestReadback(cam);
                        }
                    }
                }

                yield return null; // ONE yield — GPU finishes all diffuse renders

                // Complete all diffuse readbacks (near-instant, data already in RAM)
                var diffuseResults = new Texture2D[groupsToRender.Count][];
                for (int g = 0; g < groupsToRender.Count; g++)
                {
                    diffuseResults[g] = new Texture2D[8];
                    for (int dir = 0; dir < 8; dir++)
                    {
                        if (diffusePending[g][dir].IsValid)
                        {
                            diffuseResults[g][dir] = renderCapture.CompletePendingReadback(ref diffusePending[g][dir]);
                        }
                    }
                }

                // ==========================================
                // NORMAL BATCH: Swap materials ONCE, issue all async readbacks, yield, complete, restore
                // ==========================================
                Texture2D[][] normalResults = null;
                if (IsNormalCaptureReady)
                {
                    normalCaptureController.PrepareForCapture(renderCapture);

                    var normalPending = new RenderCapture.PendingReadback[groupsToRender.Count][];
                    for (int g = 0; g < groupsToRender.Count; g++)
                    {
                        normalPending[g] = new RenderCapture.PendingReadback[8];
                        int camGroupIdx = activeParallelGroups.IndexOf(groupsToRender[g]);
                        for (int dir = 0; dir < 8; dir++)
                        {
                            Camera cam = cameraController.GetParallelCamera(camGroupIdx, dir);
                            if (cam != null)
                            {
                                normalPending[g][dir] = renderCapture.RenderAndRequestReadback(cam);
                            }
                        }
                    }

                    yield return null; // ONE yield — GPU finishes all normal renders

                    normalResults = new Texture2D[groupsToRender.Count][];
                    for (int g = 0; g < groupsToRender.Count; g++)
                    {
                        normalResults[g] = new Texture2D[8];
                        for (int dir = 0; dir < 8; dir++)
                        {
                            if (normalPending[g][dir].IsValid)
                            {
                                normalResults[g][dir] = renderCapture.CompletePendingReadback(ref normalPending[g][dir]);
                            }
                        }
                    }

                    normalCaptureController.RestoreAfterCapture(renderCapture);
                }

                // ==========================================
                // HEIGHT BATCH: Grayscale surface height capture
                // ==========================================
                Texture2D[][] heightResults = null;
                if (IsHeightCaptureReady)
                {
                    heightCaptureController.PrepareForCapture(renderCapture);

                    var heightPending = new RenderCapture.PendingReadback[groupsToRender.Count][];
                    for (int g = 0; g < groupsToRender.Count; g++)
                    {
                        heightPending[g] = new RenderCapture.PendingReadback[8];
                        int camGroupIdx = activeParallelGroups.IndexOf(groupsToRender[g]);
                        for (int dir = 0; dir < 8; dir++)
                        {
                            Camera cam = cameraController.GetParallelCamera(camGroupIdx, dir);
                            if (cam != null)
                            {
                                heightPending[g][dir] = renderCapture.RenderAndRequestReadback(cam);
                            }
                        }
                    }

                    yield return null; // GPU finishes all height renders

                    heightResults = new Texture2D[groupsToRender.Count][];
                    for (int g = 0; g < groupsToRender.Count; g++)
                    {
                        heightResults[g] = new Texture2D[8];
                        for (int dir = 0; dir < 8; dir++)
                        {
                            if (heightPending[g][dir].IsValid)
                            {
                                heightResults[g][dir] = renderCapture.CompletePendingReadback(ref heightPending[g][dir]);
                            }
                        }
                    }

                    heightCaptureController.RestoreAfterCapture(renderCapture);
                }

                // ==========================================
                // PROCESS + SAVE all results (yield per group to stay responsive)
                // ==========================================
                for (int g = 0; g < groupsToRender.Count; g++)
                {
                    var group = groupsToRender[g];

                    foreach (var bodyIDConfig in group.partMapping.BodyIDs)
                    {
                        int bodyIDInt = int.Parse(bodyIDConfig.ID);

                        for (int dir = 0; dir < 8; dir++)
                        {
                            Direction direction = directionValues[dir];
                            Texture2D rawFrame = diffuseResults[g][dir];
                            if (rawFrame == null) continue;

                            // Process frame (crop, mask transparency, pixelate, color correct)
                            Texture2D processedFrame = ProcessFrame(rawFrame, bodyIDConfig.ID,
                                bodyIDConfig.IsNaked, direction);

                            // Process normal map
                            if (normalResults != null && normalResults[g][dir] != null)
                            {
                                Rect cropBounds = GetCropBounds(rawFrame, direction);
                                Texture2D processedNormal = normalCaptureController.ProcessNormalFrame(
                                    normalResults[g][dir], cropBounds, processedFrame, imageProcessor);

                                if (processedNormal != null)
                                {
                                    string outputPath = GetOutputPath(bodyIDInt, animConfig.ActionIndex, direction);
                                    SaveNormalFrame(processedNormal, outputPath, bodyIDInt,
                                        animConfig.ActionIndex, direction, frameIndex);
                                    Destroy(processedNormal);
                                }
                            }

                            // Process height map
                            if (heightResults != null && heightResults[g][dir] != null)
                            {
                                Rect cropBounds = GetCropBounds(rawFrame, direction);
                                Texture2D processedHeight = heightCaptureController.ProcessHeightFrame(
                                    heightResults[g][dir], cropBounds, processedFrame, imageProcessor);

                                if (processedHeight != null)
                                {
                                    string outputPath = GetOutputPath(bodyIDInt, animConfig.ActionIndex, direction);
                                    SaveHeightFrame(processedHeight, outputPath, bodyIDInt,
                                        animConfig.ActionIndex, direction, frameIndex);
                                    Destroy(processedHeight);
                                }
                            }

                            // Save diffuse frame
                            string diffOutputPath = GetOutputPath(bodyIDInt, animConfig.ActionIndex, direction);
                            SaveFrame(processedFrame, diffOutputPath, bodyIDInt, animConfig.ActionIndex,
                                direction, frameIndex);

                            // Generate metadata
                            var metadata = metadataGenerator.GenerateFrameMetadata(
                                processedFrame, bodyIDConfig.ID, group.groupName, direction,
                                frameIndex, animConfig, bodyWideFeetOffset);
                            SaveMetadata(metadata, diffOutputPath, bodyIDInt, animConfig.ActionIndex,
                                direction, frameIndex);

                            // Update progress
                            parallelTaskCounter++;
                            progressPercentage = (float)parallelTaskCounter / totalTasks * 100f;
                            OnProgressChanged?.Invoke(progressPercentage);

                            Destroy(processedFrame);
                        }
                    }

                    // Destroy raw captures after ALL body IDs for this group have been processed
                    for (int dir = 0; dir < 8; dir++)
                    {
                        if (diffuseResults[g][dir] != null)
                            Destroy(diffuseResults[g][dir]);
                        if (normalResults != null && normalResults[g][dir] != null)
                            Destroy(normalResults[g][dir]);
                        if (heightResults != null && heightResults[g][dir] != null)
                            Destroy(heightResults[g][dir]);
                    }

                    yield return null; // yield after each group's processing
                }

                // Periodic memory cleanup
                if (frameIndex % 5 == 0)
                {
                    memoryManager.Cleanup();
                    yield return null;
                }
            }
        }

        /// <summary>
        /// Render a batch of animations simultaneously using multi-slot parallel capture.
        /// Each animation in the batch is assigned to a slot; each slot has its own copy of
        /// all part groups with independent character instances.
        /// </summary>
        /// <param name="batch">List of (animConfig, clip) tuples — one per slot</param>
        /// <param name="totalTasks">Total tasks for progress calculation</param>
        private IEnumerator RenderAnimationBatchParallel(
            List<(AnimationConfig config, AnimationClip clip)> batch, int totalTasks)
        {
            if (activeParallelGroups == null || activeParallelGroups.Count == 0)
            {
                Debug.LogWarning("[BATCH] No active parallel groups!");
                yield break;
            }

            int slotCount = batch.Count;
            var directionValues = (Direction[])System.Enum.GetValues(typeof(Direction));

            // --- PER-SLOT SETUP ---
            // Build filtered group lists per slot (weapon mode filtering)
            var slotGroupsToRender = new List<ParallelGroupInfo>[slotCount];
            var slotTotalFrames = new int[slotCount];
            var slotIsStatic = new bool[slotCount];

            for (int s = 0; s < slotCount; s++)
            {
                var animConfig = batch[s].config;
                slotTotalFrames[s] = GetTotalFrameCount(animConfig);
                slotIsStatic[s] = animConfig.IsStaticPose || slotTotalFrames[s] == 1;

                // Groups for this slot start at index s * _groupsPerSlot
                int slotStart = s * _groupsPerSlot;
                int slotEnd = Mathf.Min(slotStart + _groupsPerSlot, activeParallelGroups.Count);
                slotGroupsToRender[s] = new List<ParallelGroupInfo>();

                for (int gi = slotStart; gi < slotEnd; gi++)
                {
                    var group = activeParallelGroups[gi];
                    WeaponRenderMode weaponMode = animConfig.WeaponMode;
                    bool isHandWeapon = MaskRenderController.IsHandWeaponGroup(group.groupName);
                    bool isSheathed = MaskRenderController.IsSheathedGroup(group.groupName);

                    if (isHandWeapon && weaponMode != WeaponRenderMode.Drawn) continue;
                    if (isSheathed && weaponMode != WeaponRenderMode.Sheathed) continue;
                    slotGroupsToRender[s].Add(group);
                }

                // Phase metadata per slot
                foreach (var group in slotGroupsToRender[s])
                {
                    foreach (var bodyIDConfig in group.partMapping.BodyIDs)
                    {
                        int bodyIDInt = int.Parse(bodyIDConfig.ID);
                        foreach (Direction dir in directionValues)
                        {
                            string outputPath = GetOutputPath(bodyIDInt, animConfig.ActionIndex, dir);
                            Directory.CreateDirectory(outputPath);
                        }
                        if (animConfig.HasPhases)
                        {
                            string bodyOutputPath = Path.Combine(config.Output.GetResolvedPath(), $"body_{bodyIDInt}");
                            GeneratePhaseMetadataFile(animConfig, bodyIDInt, bodyOutputPath);
                        }
                    }
                }
            }

            // Apply lighting (shared — one call covers all slots)
            if (config.Lighting.MainLightIntensity == 0f)
                lightingController.ApplyUnlitRendering();
            else
                lightingController.ApplyStandardLighting();

            // Pre-sample static idles (slots that are IsStaticPose)
            for (int s = 0; s < slotCount; s++)
            {
                if (slotIsStatic[s] && !batch[s].config.HasPhases)
                {
                    float staticTime = batch[s].config.StaticPoseTime;
                    int pairStart = s * _groupsPerSlot;
                    animationSync.SamplePairsInRange(pairStart, _groupsPerSlot,
                        batch[s].clip, staticTime, batch[s].config.Category);
                }
            }
            // Use max settling time (3 yields)
            yield return null;
            yield return null;
            yield return null;

            // --- FRAME LOOP ---
            int maxFrames = 0;
            for (int s = 0; s < slotCount; s++)
                maxFrames = Mathf.Max(maxFrames, slotTotalFrames[s]);

            for (int frameIndex = 0; frameIndex < maxFrames; frameIndex++)
            {
                // Sample non-static slots that have frames remaining
                for (int s = 0; s < slotCount; s++)
                {
                    if (slotIsStatic[s] && !batch[s].config.HasPhases) continue; // Already sampled
                    if (frameIndex >= slotTotalFrames[s]) continue; // Slot finished

                    var (frameClip, normalizedTime) = GetClipAndTimeForFrame(batch[s].config, frameIndex);
                    if (frameClip != null)
                    {
                        int pairStart = s * _groupsPerSlot;
                        animationSync.SamplePairsInRange(pairStart, _groupsPerSlot,
                            frameClip, normalizedTime, batch[s].config.Category);
                    }
                }

                // Settle
                if (frameIndex == 0)
                {
                    // Extra settle for first non-static frame (static slots already settled above)
                    yield return null;
                    yield return null;
                    yield return null;
                }
                else
                {
                    yield return null;
                }

                // ==========================================
                // DIFFUSE BATCH: Issue async readbacks for ALL slots × groups × directions
                // ==========================================
                // We use a flat list approach: for each slot, iterate its groups
                var allDiffusePending = new List<(int slot, int groupLocalIdx, RenderCapture.PendingReadback[] pending)>();

                for (int s = 0; s < slotCount; s++)
                {
                    if (frameIndex >= slotTotalFrames[s]) continue;

                    for (int g = 0; g < slotGroupsToRender[s].Count; g++)
                    {
                        var pending = new RenderCapture.PendingReadback[8];
                        int camGroupIdx = activeParallelGroups.IndexOf(slotGroupsToRender[s][g]);
                        for (int dir = 0; dir < 8; dir++)
                        {
                            Camera cam = cameraController.GetParallelCamera(camGroupIdx, dir);
                            if (cam != null)
                                pending[dir] = renderCapture.RenderAndRequestReadback(cam);
                        }
                        allDiffusePending.Add((s, g, pending));
                    }
                }

                yield return null; // ONE yield — GPU finishes all diffuse renders

                // Complete all diffuse readbacks
                var allDiffuseResults = new List<(int slot, int groupLocalIdx, Texture2D[] results)>();
                foreach (var (slot, groupLocalIdx, pending) in allDiffusePending)
                {
                    var results = new Texture2D[8];
                    for (int dir = 0; dir < 8; dir++)
                    {
                        if (pending[dir].IsValid)
                            results[dir] = renderCapture.CompletePendingReadback(ref pending[dir]);
                    }
                    allDiffuseResults.Add((slot, groupLocalIdx, results));
                }

                // ==========================================
                // NORMAL BATCH
                // ==========================================
                List<(int slot, int groupLocalIdx, Texture2D[] results)> allNormalResults = null;
                if (IsNormalCaptureReady)
                {
                    normalCaptureController.PrepareForCapture(renderCapture);

                    var allNormalPending = new List<(int slot, int groupLocalIdx, RenderCapture.PendingReadback[] pending)>();
                    for (int s = 0; s < slotCount; s++)
                    {
                        if (frameIndex >= slotTotalFrames[s]) continue;
                        for (int g = 0; g < slotGroupsToRender[s].Count; g++)
                        {
                            var pending = new RenderCapture.PendingReadback[8];
                            int camGroupIdx = activeParallelGroups.IndexOf(slotGroupsToRender[s][g]);
                            for (int dir = 0; dir < 8; dir++)
                            {
                                Camera cam = cameraController.GetParallelCamera(camGroupIdx, dir);
                                if (cam != null)
                                    pending[dir] = renderCapture.RenderAndRequestReadback(cam);
                            }
                            allNormalPending.Add((s, g, pending));
                        }
                    }

                    yield return null;

                    allNormalResults = new List<(int slot, int groupLocalIdx, Texture2D[] results)>();
                    foreach (var (slot, groupLocalIdx, pending) in allNormalPending)
                    {
                        var results = new Texture2D[8];
                        for (int dir = 0; dir < 8; dir++)
                        {
                            if (pending[dir].IsValid)
                                results[dir] = renderCapture.CompletePendingReadback(ref pending[dir]);
                        }
                        allNormalResults.Add((slot, groupLocalIdx, results));
                    }

                    normalCaptureController.RestoreAfterCapture(renderCapture);
                }

                // ==========================================
                // HEIGHT BATCH: Grayscale surface height capture
                // ==========================================
                List<(int slot, int groupLocalIdx, Texture2D[] results)> allHeightResults = null;
                if (IsHeightCaptureReady)
                {
                    heightCaptureController.PrepareForCapture(renderCapture);

                    var allHeightPending = new List<(int slot, int groupLocalIdx, RenderCapture.PendingReadback[] pending)>();
                    for (int s = 0; s < slotCount; s++)
                    {
                        if (frameIndex >= slotTotalFrames[s]) continue;
                        for (int g = 0; g < slotGroupsToRender[s].Count; g++)
                        {
                            var pending = new RenderCapture.PendingReadback[8];
                            int camGroupIdx = activeParallelGroups.IndexOf(slotGroupsToRender[s][g]);
                            for (int dir = 0; dir < 8; dir++)
                            {
                                Camera cam = cameraController.GetParallelCamera(camGroupIdx, dir);
                                if (cam != null)
                                    pending[dir] = renderCapture.RenderAndRequestReadback(cam);
                            }
                            allHeightPending.Add((s, g, pending));
                        }
                    }

                    yield return null;

                    allHeightResults = new List<(int slot, int groupLocalIdx, Texture2D[] results)>();
                    foreach (var (slot, groupLocalIdx, pending) in allHeightPending)
                    {
                        var results = new Texture2D[8];
                        for (int dir = 0; dir < 8; dir++)
                        {
                            if (pending[dir].IsValid)
                                results[dir] = renderCapture.CompletePendingReadback(ref pending[dir]);
                        }
                        allHeightResults.Add((slot, groupLocalIdx, results));
                    }

                    heightCaptureController.RestoreAfterCapture(renderCapture);
                }

                // ==========================================
                // PROCESS + SAVE (per slot × group)
                // ==========================================
                // Build lookup dictionaries for normal/height results by (slot, groupLocalIdx)
                var normalLookup = new Dictionary<(int, int), Texture2D[]>();
                var heightLookup = new Dictionary<(int, int), Texture2D[]>();
                if (allNormalResults != null)
                    foreach (var r in allNormalResults)
                        normalLookup[(r.slot, r.groupLocalIdx)] = r.results;
                if (allHeightResults != null)
                    foreach (var r in allHeightResults)
                        heightLookup[(r.slot, r.groupLocalIdx)] = r.results;

                foreach (var (slot, groupLocalIdx, diffuseTextures) in allDiffuseResults)
                {
                    var animConfig = batch[slot].config;
                    var group = slotGroupsToRender[slot][groupLocalIdx];

                    Texture2D[] normalTextures = null;
                    normalLookup.TryGetValue((slot, groupLocalIdx), out normalTextures);
                    Texture2D[] heightTextures = null;
                    heightLookup.TryGetValue((slot, groupLocalIdx), out heightTextures);

                    foreach (var bodyIDConfig in group.partMapping.BodyIDs)
                    {
                        int bodyIDInt = int.Parse(bodyIDConfig.ID);

                        for (int dir = 0; dir < 8; dir++)
                        {
                            Direction direction = directionValues[dir];
                            Texture2D rawFrame = diffuseTextures[dir];
                            if (rawFrame == null) continue;

                            Texture2D processedFrame = ProcessFrame(rawFrame, bodyIDConfig.ID,
                                bodyIDConfig.IsNaked, direction);

                            // Normal
                            if (normalTextures != null && normalTextures[dir] != null)
                            {
                                Rect cropBounds = GetCropBounds(rawFrame, direction);
                                Texture2D processedNormal = normalCaptureController.ProcessNormalFrame(
                                    normalTextures[dir], cropBounds, processedFrame, imageProcessor);
                                if (processedNormal != null)
                                {
                                    string outPath = GetOutputPath(bodyIDInt, animConfig.ActionIndex, direction);
                                    SaveNormalFrame(processedNormal, outPath, bodyIDInt,
                                        animConfig.ActionIndex, direction, frameIndex);
                                    Destroy(processedNormal);
                                }
                            }

                            // Height
                            if (heightTextures != null && heightTextures[dir] != null)
                            {
                                Rect cropBounds = GetCropBounds(rawFrame, direction);
                                Texture2D processedHeight = heightCaptureController.ProcessHeightFrame(
                                    heightTextures[dir], cropBounds, processedFrame, imageProcessor);
                                if (processedHeight != null)
                                {
                                    string outPath = GetOutputPath(bodyIDInt, animConfig.ActionIndex, direction);
                                    SaveHeightFrame(processedHeight, outPath, bodyIDInt,
                                        animConfig.ActionIndex, direction, frameIndex);
                                    Destroy(processedHeight);
                                }
                            }

                            // Diffuse
                            string diffOutPath = GetOutputPath(bodyIDInt, animConfig.ActionIndex, direction);
                            SaveFrame(processedFrame, diffOutPath, bodyIDInt, animConfig.ActionIndex,
                                direction, frameIndex);

                            // Metadata
                            var metadata = metadataGenerator.GenerateFrameMetadata(
                                processedFrame, bodyIDConfig.ID, group.groupName, direction,
                                frameIndex, animConfig, bodyWideFeetOffset);
                            SaveMetadata(metadata, diffOutPath, bodyIDInt, animConfig.ActionIndex,
                                direction, frameIndex);

                            parallelTaskCounter++;
                            progressPercentage = (float)parallelTaskCounter / totalTasks * 100f;
                            OnProgressChanged?.Invoke(progressPercentage);

                            Destroy(processedFrame);
                        }
                    }

                    // Destroy raw captures
                    for (int dir = 0; dir < 8; dir++)
                    {
                        if (diffuseTextures[dir] != null) Destroy(diffuseTextures[dir]);
                        if (normalTextures != null && normalTextures[dir] != null) Destroy(normalTextures[dir]);
                        if (heightTextures != null && heightTextures[dir] != null) Destroy(heightTextures[dir]);
                    }

                    yield return null; // responsive after each group
                }

                // Periodic memory cleanup
                if (frameIndex % 5 == 0)
                {
                    memoryManager.Cleanup();
                    yield return null;
                }
            }
        }

        #endregion

        /// <summary>
        /// Save processed frame to disk
        /// </summary>
        /// <summary>
        /// Save frame to disk
        /// Filename format (v5.0): body_{BodyID}_action_{ActionIndex}_dir_{Direction}_frame_{FrameXXX}.png
        /// Example: body_1500_action_0_dir_2_frame_005.png (Body 1500, Action 0, Dir 2, Frame 5)
        /// </summary>
        private void SaveFrame(Texture2D frame, string outputPath, int bodyID, int actionIndex,
            Direction direction, int frameIndex)
        {
            string baseFileName = $"body_{bodyID}_action_{actionIndex}_dir_{directionIndices[direction]}_frame_{frameIndex:D3}";

            // Save as PNG (encode on main thread, write on background thread)
            string pngPath = Path.Combine(outputPath, $"{baseFileName}.png");
            byte[] pngData = frame.EncodeToPNG();
            if (_fileSaver != null)
                _fileSaver.Enqueue(pngData, pngPath);
            else
                WriteFileWithRetry(pngPath, pngData);
        }

        /// <summary>
        /// Save a normal map frame as PNG.
        /// </summary>
        private void SaveNormalFrame(Texture2D frame, string outputPath, int bodyID,
            int actionIndex, Direction direction, int frameIndex)
        {
            string baseFileName = $"body_{bodyID}_action_{actionIndex}_dir_{directionIndices[direction]}_frame_{frameIndex:D3}_normal";
            string pngPath = Path.Combine(outputPath, $"{baseFileName}.png");
            byte[] pngData = frame.EncodeToPNG();
            if (_fileSaver != null)
                _fileSaver.Enqueue(pngData, pngPath);
            else
                WriteFileWithRetry(pngPath, pngData);
        }

        /// <summary>
        /// Save a height map frame as PNG.
        /// </summary>
        private void SaveHeightFrame(Texture2D frame, string outputPath, int bodyID,
            int actionIndex, Direction direction, int frameIndex)
        {
            string baseFileName = $"body_{bodyID}_action_{actionIndex}_dir_{directionIndices[direction]}_frame_{frameIndex:D3}_height";
            string pngPath = Path.Combine(outputPath, $"{baseFileName}.png");
            byte[] pngData = frame.EncodeToPNG();
            if (_fileSaver != null)
                _fileSaver.Enqueue(pngData, pngPath);
            else
                WriteFileWithRetry(pngPath, pngData);
        }

        /// <summary>
        /// Get crop bounds for a raw frame, using global reference bounds if available.
        /// </summary>
        private Rect GetCropBounds(Texture2D rawFrame, Direction direction)
        {
            bool hasRefBoundsFlag = useReferenceBounds;
            bool hasBounds = hasGlobalReferenceBounds && globalReferenceBounds.width > 0;

            if (hasRefBoundsFlag && hasBounds)
            {
                return globalReferenceBounds;
            }
            else
            {
                // Fallback: compute content bounds with no padding
                Rect bounds = imageProcessor.GetContentBounds(rawFrame);
                if (bounds.width == 0 || bounds.height == 0)
                    return new Rect(0, 0, rawFrame.width, rawFrame.height);
                return bounds;
            }
        }

        /// <summary>
        /// Expand bounds by padding pixels, clamped to texture dimensions.
        /// Used to match AutoCrop's padding when computing normal map crop bounds.
        /// </summary>
        private Rect PadBounds(Rect bounds, int padding, int maxWidth, int maxHeight)
        {
            float x = Mathf.Max(0, bounds.x - padding);
            float y = Mathf.Max(0, bounds.y - padding);
            float xMax = Mathf.Min(maxWidth, bounds.x + bounds.width + padding);
            float yMax = Mathf.Min(maxHeight, bounds.y + bounds.height + padding);
            return new Rect(x, y, xMax - x, yMax - y);
        }

        /// <summary>
        /// Initialize normal capture controller with the current render camera.
        /// Call this in any standalone generation method that sets up its own camera.
        /// </summary>
        private void InitializeNormalCapture()
        {
            if (normalCaptureController != null)
            {
                normalCaptureController.Initialize(cameraController.GetRenderCamera());
                if (!normalCaptureController.IsInitialized)
                    Debug.LogWarning("NormalCaptureController failed to initialize. Normal maps will be skipped.");
            }
        }

        /// <summary>
        /// Initialize height capture controller with the current render camera.
        /// </summary>
        private void InitializeHeightCapture()
        {
            if (heightCaptureController != null)
            {
                heightCaptureController.Initialize(cameraController.GetRenderCamera());
                if (!heightCaptureController.IsInitialized)
                    Debug.LogWarning("HeightCaptureController failed to initialize. Height maps will be skipped.");
            }
        }

        /// <summary>
        /// Check if normal map generation is ready.
        /// </summary>
        private bool IsNormalCaptureReady =>
            normalCaptureController != null
            && normalCaptureController.IsInitialized;

        /// <summary>
        /// Check if height map generation is ready.
        /// </summary>
        private bool IsHeightCaptureReady =>
            heightCaptureController != null
            && heightCaptureController.IsInitialized;

        /// <summary>
        /// Write file with retry logic to handle file locking issues
        /// </summary>
        /// <summary>
        /// Write text file with retry logic to handle file locking issues.
        /// </summary>
        public static void WriteTextWithRetry(string path, string text, int maxRetries = 5)
        {
            WriteFileWithRetry(path, System.Text.Encoding.UTF8.GetBytes(text), maxRetries);
        }

        public static void WriteFileWithRetry(string path, byte[] data, int maxRetries = 5)
        {
            for (int i = 0; i < maxRetries; i++)
            {
                try
                {
                    // Write to a temp file then rename — avoids conflicts with git/Defender
                    // holding locks on the target file from a previous write
                    string tempPath = path + ".tmp";
                    File.WriteAllBytes(tempPath, data);

                    // Delete target if it exists (it may be locked, but Move will also fail
                    // in that case and we'll retry)
                    if (File.Exists(path))
                        File.Delete(path);

                    File.Move(tempPath, path);
                    return; // Success
                }
                catch (System.IO.IOException ex) when (i < maxRetries - 1)
                {
                    // Clean up temp file if it exists
                    try { File.Delete(path + ".tmp"); } catch { }

                    int delay = 200 * (i + 1); // 200ms, 400ms, 600ms, 800ms progressive backoff
                    Debug.LogWarning($"File write failed (attempt {i + 1}/{maxRetries}): {path}. Retrying in {delay}ms... Error: {ex.Message}");
                    System.Threading.Thread.Sleep(delay);
                }
                catch (System.IO.IOException ex)
                {
                    try { File.Delete(path + ".tmp"); } catch { }
                    Debug.LogError($"Failed to write file after {maxRetries} attempts: {path}. Error: {ex.Message}");
                    throw; // Re-throw on final failure
                }
            }
        }

        /// <summary>
        /// Save frame metadata
        /// Filename format (v5.0): body_{BodyID}_action_{ActionIndex}_dir_{Direction}_frame_{FrameXXX}.json
        /// </summary>
        private void SaveMetadata(FrameMetadata metadata, string outputPath, int bodyID, int actionIndex,
            Direction direction, int frameIndex)
        {
            string jsonFileName = $"body_{bodyID}_action_{actionIndex}_dir_{directionIndices[direction]}_frame_{frameIndex:D3}.json";
            string jsonPath = Path.Combine(outputPath, jsonFileName);

            string json = JsonUtility.ToJson(metadata, true);
            byte[] jsonData = System.Text.Encoding.UTF8.GetBytes(json);
            if (_fileSaver != null)
                _fileSaver.Enqueue(jsonData, jsonPath);
            else
                WriteFileWithRetry(jsonPath, jsonData);
        }

        /// <summary>
        /// Generate animated GIF from frame sequence using Python/PIL
        /// </summary>
        private void GenerateGIF(List<Texture2D> frames, string gifPath, int frameDuration)
        {
            if (frames == null || frames.Count == 0)
            {
                Debug.LogWarning("Cannot generate GIF with no frames");
                return;
            }

            try
            {
                // Create temp directory for frame PNGs
                string tempDir = Path.Combine(Path.GetTempPath(), $"gif_frames_{System.Guid.NewGuid()}");
                Directory.CreateDirectory(tempDir);

                // Save all frames as temporary PNGs
                List<string> framePaths = new List<string>();
                for (int i = 0; i < frames.Count; i++)
                {
                    string framePath = Path.Combine(tempDir, $"frame_{i:D4}.png");
                    byte[] pngData = frames[i].EncodeToPNG();
                    File.WriteAllBytes(framePath, pngData);
                    framePaths.Add(framePath);
                }

                // Python script to create GIF
                string pythonScript = @"
import sys
from PIL import Image

frame_dir = sys.argv[1]
gif_path = sys.argv[2]
frame_duration = int(sys.argv[3])

try:
    # Load all frames
    import os
    frame_files = sorted([f for f in os.listdir(frame_dir) if f.endswith('.png')])
    frames = []

    for frame_file in frame_files:
        frame_path = os.path.join(frame_dir, frame_file)
        img = Image.open(frame_path)

        # Convert RGBA to RGB with transparency handling
        if img.mode == 'RGBA':
            # Create RGB image with transparent areas as black
            rgb_img = Image.new('RGB', img.size, (0, 0, 0))
            rgb_img.paste(img, mask=img.split()[3])  # Use alpha channel as mask
            frames.append(rgb_img)
        else:
            frames.append(img.convert('RGB'))

    if len(frames) > 0:
        # Save as GIF with looping (no transparency - GIFs handle it poorly)
        frames[0].save(
            gif_path,
            format='GIF',
            append_images=frames[1:],
            save_all=True,
            duration=frame_duration,
            loop=0,
            disposal=2,
            optimize=False
        )
        print(f'Created GIF: {gif_path} ({len(frames)} frames)')
    else:
        print('No frames found')
        sys.exit(1)

except Exception as e:
    print(f'Error: {e}')
    import traceback
    traceback.print_exc()
    sys.exit(1)
";

                // Write temporary Python script
                string scriptPath = Path.Combine(Path.GetTempPath(), "create_gif.py");
                File.WriteAllText(scriptPath, pythonScript);

                // Execute Python script
                var startInfo = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "python",
                    Arguments = $"\"{scriptPath}\" \"{tempDir}\" \"{gifPath}\" \"{frameDuration}\"",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                using (var process = System.Diagnostics.Process.Start(startInfo))
                {
                    process.WaitForExit(30000); // 30 second timeout for GIF generation

                    if (process.ExitCode == 0)
                    {
                        string output = process.StandardOutput.ReadToEnd();
                    }
                    else
                    {
                        string error = process.StandardError.ReadToEnd();
                        Debug.LogWarning($"GIF generation failed: {error}");
                    }
                }

                // Cleanup temp files
                Directory.Delete(tempDir, true);
                if (File.Exists(scriptPath))
                    File.Delete(scriptPath);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"Could not generate GIF (Python/PIL not available): {e.Message}");
            }
        }

        /// <summary>
        /// Get output path for specific body ID and direction
        /// </summary>
        /// <summary>
        /// Get output path for animation frames (v5.0 structure)
        /// Format: {BasePath}/body_{BodyID}/action_{ActionIndex}/dir_{Direction}/
        /// Example: E:/Output/body_1500/action_0/dir_2/ (Body 1500, Walk action 0, West direction 2)
        /// </summary>
        private string GetOutputPath(int bodyID, int actionIndex, Direction direction)
        {
            string path = Path.Combine(
                config.Output.GetResolvedPath(),
                $"body_{bodyID}",
                $"action_{actionIndex}",
                $"dir_{directionIndices[direction]}"
            );
            return path;
        }

        /// <summary>
        /// Load animation clip by name
        /// </summary>
        private AnimationClip LoadAnimationClip(string animationName)
        {
            // Try to load from Resources
            AnimationClip clip = Resources.Load<AnimationClip>($"Animations/{animationName}");

            if (clip == null)
            {

                // Try to find in scene
                AnimationClip[] clips = Resources.FindObjectsOfTypeAll<AnimationClip>();

                // List first 10 clips for debugging
                int debugCount = Mathf.Min(10, clips.Length);
                for (int i = 0; i < debugCount; i++)
                {
                }

                foreach (var c in clips)
                {
                    if (c.name == animationName)
                    {
                        clip = c;
                        break;
                    }
                }

                // If still not found, try case-insensitive and partial match
                if (clip == null)
                {
                    foreach (var c in clips)
                    {
                        if (c.name.Equals(animationName, System.StringComparison.OrdinalIgnoreCase))
                        {
                            clip = c;
                            Debug.LogWarning($"Found clip with different casing: '{c.name}' (looking for '{animationName}')");
                            break;
                        }
                    }
                }
            }

            if (clip == null)
            {
                Debug.LogError($"Animation clip '{animationName}' not found! Please check the animation name in your config matches an actual animation clip.");
            }

            return clip;
        }

        /// <summary>
        /// Update current status
        /// </summary>
        private void UpdateStatus(string status)
        {
            currentStatus = status;
            OnStatusChanged?.Invoke(status);
        }

        /// <summary>
        /// Update animation manifest with new animation entry
        /// </summary>
        private void UpdateAnimationManifest(AnimationConfig animConfig, string bodyID)
        {
            string manifestPath = Path.Combine(config.Output.GetResolvedPath(), "animation_manifest.json");

            if (!File.Exists(manifestPath))
            {
                Debug.LogWarning($"Animation manifest not found at: {manifestPath}");
                return;
            }

            try
            {
                // Read existing manifest
                string manifestJson = File.ReadAllText(manifestPath);

                // Check if this animation already exists for this body
                string animKey = $"\"body_{bodyID}_action_{animConfig.ActionIndex}\":";
                if (manifestJson.Contains(animKey))
                {
                    return;
                }

                // Find where to insert (before closing brace)
                int lastClosingBrace = manifestJson.LastIndexOf('}');

                // Check if manifest has existing entries
                bool hasExistingEntries = manifestJson.Contains("body_");

                // Build new entry
                string newEntry = $"    \"body_{bodyID}_action_{animConfig.ActionIndex}\": {{\n" +
                                $"        \"bodyId\": {bodyID},\n" +
                                $"        \"actionIndex\": {animConfig.ActionIndex},\n" +
                                $"        \"actionName\": \"{animConfig.ActionName}\",\n" +
                                $"        \"category\": \"{animConfig.Category}\",\n" +
                                $"        \"sourceClipName\": \"{animConfig.SourceClipName}\",\n" +
                                $"        \"numFrames\": {animConfig.NumFrames},\n" +
                                $"        \"fps\": {animConfig.FramesPerSecond},\n" +
                                $"        \"looping\": {(animConfig.Looping ? "true" : "false")},\n" +
                                $"        \"directions\": {animConfig.Directions},\n" +
                                $"        \"outputPath\": \"Art/Source/Mobiles/Character/body_{bodyID}/action_{animConfig.ActionIndex}\"\n" +
                                $"    }}";

                // Insert with proper comma handling
                string insertion;
                if (hasExistingEntries)
                {
                    insertion = ",\n" + newEntry + "\n";
                }
                else
                {
                    insertion = "\n" + newEntry + "\n";
                }

                // Insert before the closing brace
                string updatedManifest = manifestJson.Insert(lastClosingBrace, insertion);

                // Write back to file
                File.WriteAllText(manifestPath, updatedManifest);
            }
            catch (System.Exception e)
            {
                Debug.LogError($"Failed to update animation manifest: {e.Message}");
            }
        }

        #region Equipment Item Generation

        /// <summary>
        /// Generate static item sprites for each part group.
        /// Items are rendered in isolation (T-Pose) for use as inventory icons.
        /// </summary>
        private IEnumerator GenerateEquipmentItems()
        {

            // Get T-Pose or item pose clip
            AnimationClip itemPoseClip = config.ItemGeneration.ItemPoseClip;
            if (itemPoseClip == null && !string.IsNullOrEmpty(config.ItemGeneration.ItemPoseClipName))
            {
                itemPoseClip = LoadAnimationClip(config.ItemGeneration.ItemPoseClipName);
            }

            // Fallback to first available animation if no pose clip specified
            var animations = config.GetAnimationsToRender();
            if (itemPoseClip == null && animations.Count > 0)
            {
                var firstAnim = animations[0];
                itemPoseClip = firstAnim.SourceClip ?? LoadAnimationClip(firstAnim.SourceClipName);
                Debug.LogWarning($"No item pose clip specified, using first animation: {firstAnim.ActionName}");
            }

            if (itemPoseClip == null)
            {
                Debug.LogError("No animation clip available for item generation! Cannot render items.");
                yield break;
            }

            // Sample the pose once and let it settle
            float poseTime = config.ItemGeneration.ItemPoseTime;
            animationSync.SampleAnimation(itemPoseClip, poseTime);
            yield return null;
            yield return null;
            yield return null; // Extra frames for pose to settle

            // Set camera to item render direction (typically South for inventory icons)
            Direction itemDirection = (Direction)config.ItemGeneration.ItemRenderDirection;
            cameraController.SetDirection(itemDirection);

            // Apply lighting
            if (config.Lighting.MainLightIntensity == 0f)
                lightingController.ApplyUnlitRendering();
            else
                lightingController.ApplyStandardLighting();

            // Track progress
            int totalItems = config.PartGroupMappings.Count;
            int currentItem = 0;

            // Process each part group
            foreach (var partMapping in config.PartGroupMappings)
            {
                // Skip non-matching part groups when in weapons-only mode
                if (config.WeaponsOnly && config.CurrentWeapon != null)
                {
                    string targetGroup = config.CurrentWeapon.Slot.ToString();
                    if (partMapping.GroupName != targetGroup)
                        continue;
                }

                currentItem++;
                UpdateStatus($"Generating item {currentItem}/{totalItems}: {partMapping.GroupName}");

                // Find the item config for this part
                var partConfig = config.ItemGeneration.GetConfigForGroup(partMapping.GroupName);
                if (partConfig == null)
                {
                    partConfig = new PartGroupItemConfig
                    {
                        GroupName = partMapping.GroupName,
                        Layer = 0,
                        IsArmor = false,
                        IsWeapon = false,
                        DefaultWeight = 1,
                        Enabled = true
                    };
                }

                // Skip if disabled
                if (!partConfig.Enabled)
                {
                    continue;
                }

                // Process each body ID variation for this part
                foreach (var bodyIdConfig in partMapping.BodyIDs)
                {
                    int bodyId = int.Parse(bodyIdConfig.ID);
                    long itemId = ItemIdAllocator.BodyIdToEquipmentId(bodyId);


                    yield return RenderEquipmentItem(
                        partMapping.GroupName,
                        itemId,
                        bodyId,
                        partConfig
                    );
                }

                // Memory cleanup between parts
                memoryManager.Cleanup();
                yield return null;
            }

        }

        /// <summary>
        /// Render a single equipment item in isolation.
        /// </summary>
        private IEnumerator RenderEquipmentItem(
            string groupName,
            long itemId,
            int bodyId,
            PartGroupItemConfig partConfig)
        {
            // Prepare rendering - only target part visible, everything else hidden
            bool hasContent = maskRenderer.PrepareForItemRender(groupName);
            if (!hasContent)
            {
                yield break;
            }

            yield return null; // Let rendering settle

            // Capture frame
            Texture2D rawFrame = renderCapture.CaptureFrame();
            if (rawFrame == null)
            {
                Debug.LogError($"Failed to capture item frame for {groupName}");
                yield break;
            }

            // Process frame (similar to animation frames but no mask removal needed)
            Texture2D processedFrame = ProcessItemFrame(rawFrame);

            if (processedFrame == null)
            {
                Debug.LogError($"Failed to process item frame for {groupName}");
                Destroy(rawFrame);
                yield break;
            }

            // Normal map capture (same pose as diffuse)
            Texture2D processedNormal = null;
            if (IsNormalCaptureReady)
            {
                Rect cropBounds = imageProcessor.GetContentBounds(rawFrame);
                if (cropBounds.width > 0 && cropBounds.height > 0)
                {
                    cropBounds = PadBounds(cropBounds, 2, rawFrame.width, rawFrame.height);

                    normalCaptureController.PrepareForCapture(renderCapture);
                    Texture2D rawNormal = normalCaptureController.CaptureNormalFrame(renderCapture);
                    normalCaptureController.RestoreAfterCapture(renderCapture);

                    if (rawNormal != null)
                    {
                        processedNormal = normalCaptureController.ProcessNormalFrame(
                            rawNormal, cropBounds, processedFrame, imageProcessor);
                        Destroy(rawNormal);
                    }
                }
            }

            // Height map capture (same pose as diffuse)
            Texture2D processedHeight = null;
            if (IsHeightCaptureReady)
            {
                Rect cropBounds = imageProcessor.GetContentBounds(rawFrame);
                if (cropBounds.width > 0 && cropBounds.height > 0)
                {
                    cropBounds = PadBounds(cropBounds, 2, rawFrame.width, rawFrame.height);

                    heightCaptureController.PrepareForCapture(renderCapture);
                    Texture2D rawHeight = heightCaptureController.CaptureHeightFrame(renderCapture);
                    heightCaptureController.RestoreAfterCapture(renderCapture);

                    if (rawHeight != null)
                    {
                        processedHeight = heightCaptureController.ProcessHeightFrame(
                            rawHeight, cropBounds, processedFrame, imageProcessor);
                        Destroy(rawHeight);
                    }
                }
            }

            // Create output directory
            string outputDir = Path.Combine(
                config.ItemGeneration.GetResolvedItemOutputPath(),
                $"item_{itemId}"
            );
            Directory.CreateDirectory(outputDir);

            // Generate item name
            string itemName = GenerateItemFileName(groupName, bodyId);

            // Save PNG
            string pngPath = Path.Combine(outputDir, $"{itemName}.png");
            byte[] pngData = processedFrame.EncodeToPNG();
            WriteFileWithRetry(pngPath, pngData);

            // Generate and save JSON metadata (always for items)
            string jsonPath = Path.Combine(outputDir, $"{itemName}.json");
            SaveItemMetadataJson(
                jsonPath,
                groupName,
                itemId,
                bodyId,
                partConfig,
                processedFrame.width,
                processedFrame.height
            );


            // Save normal map PNG
            if (processedNormal != null)
            {
                string normalPath = Path.Combine(outputDir, $"{itemName}_normal.png");
                byte[] normalPngData = processedNormal.EncodeToPNG();
                WriteFileWithRetry(normalPath, normalPngData);
                Destroy(processedNormal);
            }

            // Save height map PNG
            if (processedHeight != null)
            {
                string heightPath = Path.Combine(outputDir, $"{itemName}_height.png");
                byte[] heightPngData = processedHeight.EncodeToPNG();
                WriteFileWithRetry(heightPath, heightPngData);
                Destroy(processedHeight);
            }

            // Cleanup
            Destroy(rawFrame);
            Destroy(processedFrame);

            yield return null;
        }

        /// <summary>
        /// Save item metadata JSON directly without requiring ItemMetadataGenerator component.
        /// </summary>
        private void SaveItemMetadataJson(
            string jsonPath,
            string groupName,
            long itemId,
            int bodyId,
            PartGroupItemConfig partConfig,
            int width,
            int height)
        {
            // Determine if this item is actually armor based on both part config AND armor class
            // Naked body parts should never be flagged as armor
            bool isActuallyArmor = partConfig.IsArmor && config.SelectedArmorClass != ArmorClass.Naked;
            bool isActuallyWeapon = partConfig.IsWeapon && config.SelectedArmorClass != ArmorClass.Naked;

            // Build flags list
            var flagsList = new List<string> { "ArtUsed", "Wearable" };
            if (isActuallyArmor) flagsList.Add("Armor");
            if (isActuallyWeapon) flagsList.Add("Weapon");

            // Generate item name
            string itemName = GenerateItemDisplayName(groupName, config.SelectedArmorClass);

            // Generate description - use weapon name in weapons-only mode
            string description;
            if (config.WeaponsOnly && config.CurrentWeapon != null &&
                (groupName == "Mainhand" || groupName == "Offhand" || groupName == "TwoHanded"))
            {
                description = $"{config.CurrentWeapon.WeaponName} ({config.CurrentWeapon.Slot}) for {config.SelectedRace} {config.SelectedBodyType}";
            }
            else
            {
                description = $"{config.SelectedArmorClass} {groupName} for {config.SelectedRace} {config.SelectedBodyType}";
            }

            // Create metadata object
            var metadata = new ItemMetadataJson
            {
                flags = flagsList,
                name = itemName,
                itemId = $"0x{itemId:X}",
                offsetX = 0,
                offsetY = 0,
                weight = partConfig.DefaultWeight,
                height = partConfig.DefaultHeight,
                lightIndex = 0,
                animID = bodyId,
                hue = 0,
                layer = partConfig.Layer,
                count = 1,
                type = "EquipmentItem",
                description = description
            };

            // Create properties with defaults
            // Naked body parts should not have armor/weapon flags
            metadata.properties = new ItemPropertiesJson
            {
                artUsed = true,
                armor = isActuallyArmor,
                weapon = isActuallyWeapon,
                wearable = true
            };

            // Serialize and save
            string json = JsonUtility.ToJson(metadata, true);
            File.WriteAllText(jsonPath, json);
        }

        /// <summary>
        /// Generate a display name for the item based on part and armor class.
        /// </summary>
        private string GenerateItemDisplayName(string groupName, ArmorClass armorClass)
        {
            // Use weapon name override when in weapons-only mode
            if (config.WeaponsOnly && config.CurrentWeapon != null &&
                (groupName == "Mainhand" || groupName == "Offhand" || groupName == "TwoHanded"))
            {
                return config.CurrentWeapon.WeaponName;
            }

            string partName = groupName switch
            {
                "Head" => "Helm",
                "Chest" => "Chestplate",
                "Gloves" => "Gauntlets",
                "Legs" => "Leggings",
                "Boots" => "Boots",
                "Shoulders" => "Pauldrons",
                "Belt" => "Belt",
                "Back" => "Cloak",
                "BackUpper" => "Cape",
                "BackLower" => "Pack",
                "Mainhand" => "Weapon",
                "Offhand" => "Shield",
                "TwoHanded" => "Two-Handed Weapon",
                _ => groupName
            };

            string armorPrefix = armorClass switch
            {
                ArmorClass.Naked => "Base",
                ArmorClass.Peasant => "Cloth",
                ArmorClass.Light => "Leather",
                ArmorClass.Medium => "Chain",
                ArmorClass.Heavy => "Plate",
                ArmorClass.Caster => "Mystic",
                _ => armorClass.ToString()
            };

            return $"{armorPrefix} {partName}";
        }

        /// <summary>
        /// Process item frame - auto-crop and apply standard processing.
        /// Unlike animation frames, items don't need mask removal since they're rendered in isolation.
        /// </summary>
        private Texture2D ProcessItemFrame(Texture2D rawFrame)
        {
            // Step 1: Auto-crop to content bounds (with small padding)
            Texture2D croppedFrame = imageProcessor.AutoCrop(rawFrame, padding: 2);

            if (croppedFrame == null)
            {
                Debug.LogWarning("Auto-crop returned null, using original frame");
                croppedFrame = rawFrame;
            }

            // Step 2: Pixelate if chunk size > 1
            Texture2D pixelatedFrame = imageProcessor.Pixelate(croppedFrame);

            // Step 3: Apply color correction
            Texture2D correctedFrame = tiffConverter.ApplyColorCorrection(pixelatedFrame, false);

            // Cleanup intermediate textures (if they're different objects)
            if (croppedFrame != rawFrame)
                Destroy(croppedFrame);
            if (pixelatedFrame != croppedFrame)
                Destroy(pixelatedFrame);

            return correctedFrame;
        }

        /// <summary>
        /// Apply paperdoll-specific post-processing based on config settings.
        /// </summary>
        private Texture2D ApplyPaperdollPostProcessing(Texture2D source, PaperdollConfig paperdollConfig)
        {
            if (source == null || paperdollConfig == null || !paperdollConfig.EnablePostProcessing)
                return source;

            int width = source.width;
            int height = source.height;
            Color[] pixels = source.GetPixels();

            // Apply brightness, contrast, saturation, black crush
            for (int i = 0; i < pixels.Length; i++)
            {
                Color pixel = pixels[i];
                if (pixel.a < 0.01f) continue; // Skip transparent pixels

                // Brightness
                pixel.r *= paperdollConfig.Brightness;
                pixel.g *= paperdollConfig.Brightness;
                pixel.b *= paperdollConfig.Brightness;

                // Contrast (around 0.5 midpoint)
                pixel.r = ((pixel.r - 0.5f) * paperdollConfig.Contrast) + 0.5f;
                pixel.g = ((pixel.g - 0.5f) * paperdollConfig.Contrast) + 0.5f;
                pixel.b = ((pixel.b - 0.5f) * paperdollConfig.Contrast) + 0.5f;

                // Saturation
                float gray = pixel.r * 0.299f + pixel.g * 0.587f + pixel.b * 0.114f;
                pixel.r = Mathf.Lerp(gray, pixel.r, paperdollConfig.Saturation);
                pixel.g = Mathf.Lerp(gray, pixel.g, paperdollConfig.Saturation);
                pixel.b = Mathf.Lerp(gray, pixel.b, paperdollConfig.Saturation);

                // Black crush - subtract threshold and renormalize (pushes darks darker)
                if (paperdollConfig.BlackCrush > 0)
                {
                    float threshold = paperdollConfig.BlackCrush;
                    float scale = 1f / (1f - threshold);
                    pixel.r = Mathf.Max(0f, pixel.r - threshold) * scale;
                    pixel.g = Mathf.Max(0f, pixel.g - threshold) * scale;
                    pixel.b = Mathf.Max(0f, pixel.b - threshold) * scale;
                }

                // Clamp
                pixel.r = Mathf.Clamp01(pixel.r);
                pixel.g = Mathf.Clamp01(pixel.g);
                pixel.b = Mathf.Clamp01(pixel.b);

                pixels[i] = pixel;
            }

            // Color quantization / posterization
            if (paperdollConfig.ColorLevels > 0)
            {
                int levels = paperdollConfig.ColorLevels;
                for (int i = 0; i < pixels.Length; i++)
                {
                    Color pixel = pixels[i];
                    if (pixel.a < 0.01f) continue;

                    if (paperdollConfig.EnableDithering)
                    {
                        // Ordered dithering
                        int x = i % width;
                        int y = i / width;
                        float threshold = GetBayerThreshold(x, y) - 0.5f;
                        float spread = paperdollConfig.DitherIntensity / levels;

                        pixel.r = Mathf.Floor((pixel.r + threshold * spread) * levels + 0.5f) / levels;
                        pixel.g = Mathf.Floor((pixel.g + threshold * spread) * levels + 0.5f) / levels;
                        pixel.b = Mathf.Floor((pixel.b + threshold * spread) * levels + 0.5f) / levels;
                    }
                    else
                    {
                        pixel.r = Mathf.Floor(pixel.r * levels + 0.5f) / levels;
                        pixel.g = Mathf.Floor(pixel.g * levels + 0.5f) / levels;
                        pixel.b = Mathf.Floor(pixel.b * levels + 0.5f) / levels;
                    }

                    pixel.r = Mathf.Clamp01(pixel.r);
                    pixel.g = Mathf.Clamp01(pixel.g);
                    pixel.b = Mathf.Clamp01(pixel.b);
                    pixels[i] = pixel;
                }
            }

            // Apply processed pixels
            Texture2D result = new Texture2D(width, height, TextureFormat.RGBA32, false);
            result.filterMode = FilterMode.Point;
            result.SetPixels(pixels);

            // Outline
            if (paperdollConfig.EnableOutline && paperdollConfig.OutlineThickness > 0)
            {
                result = ApplyOutline(result, paperdollConfig.OutlineColor, paperdollConfig.OutlineThickness);
            }
            else
            {
                result.Apply();
            }

            return result;
        }

        /// <summary>
        /// Get Bayer matrix threshold for ordered dithering (4x4 matrix).
        /// </summary>
        private float GetBayerThreshold(int x, int y)
        {
            int[,] bayer4x4 = {
                { 0, 8, 2, 10 },
                { 12, 4, 14, 6 },
                { 3, 11, 1, 9 },
                { 15, 7, 13, 5 }
            };
            return bayer4x4[y % 4, x % 4] / 16f;
        }

        /// <summary>
        /// Apply outline to a texture.
        /// </summary>
        private Texture2D ApplyOutline(Texture2D source, Color outlineColor, int thickness)
        {
            int width = source.width;
            int height = source.height;
            Color[] pixels = source.GetPixels();
            Color[] result = new Color[pixels.Length];
            System.Array.Copy(pixels, result, pixels.Length);

            // For each transparent pixel, check if any neighboring opaque pixel exists
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int idx = y * width + x;
                    if (pixels[idx].a > 0.5f) continue; // Skip opaque pixels

                    bool hasOpaqueNeighbor = false;
                    for (int dy = -thickness; dy <= thickness && !hasOpaqueNeighbor; dy++)
                    {
                        for (int dx = -thickness; dx <= thickness && !hasOpaqueNeighbor; dx++)
                        {
                            if (dx == 0 && dy == 0) continue;
                            int nx = x + dx;
                            int ny = y + dy;
                            if (nx < 0 || nx >= width || ny < 0 || ny >= height) continue;

                            int nidx = ny * width + nx;
                            if (pixels[nidx].a > 0.5f)
                            {
                                hasOpaqueNeighbor = true;
                            }
                        }
                    }

                    if (hasOpaqueNeighbor)
                    {
                        result[idx] = outlineColor;
                    }
                }
            }

            Texture2D outlinedTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            outlinedTexture.filterMode = FilterMode.Point;
            outlinedTexture.SetPixels(result);
            outlinedTexture.Apply();

            return outlinedTexture;
        }

        /// <summary>
        /// Generate a safe filename for an item.
        /// </summary>
        private string GenerateItemFileName(string groupName, int bodyId)
        {
            // Use weapon name for filename when in weapons-only mode
            string baseName = groupName;
            if (config.WeaponsOnly && config.CurrentWeapon != null &&
                (groupName == "Mainhand" || groupName == "Offhand" || groupName == "TwoHanded"))
            {
                baseName = config.CurrentWeapon.WeaponName;
            }

            // Remove spaces and special characters
            string safeName = baseName.Replace(" ", "_").Replace("-", "_");
            return $"{safeName}_{bodyId}";
        }

        #endregion

        #region VFX Generation

        /// <summary>
        /// Generate VFX sprites (spell effects mode)
        /// </summary>
        private IEnumerator GenerateVFXSprites()
        {
            // Get enabled effects
            var enabledEffects = config.GetEnabledVFXEffects();

            if (enabledEffects.Count == 0)
            {
                Debug.LogError("No VFX effects are enabled!");
                OnError?.Invoke("No VFX effects are enabled");
                isProcessing = false;
                yield break;
            }

            // Ensure VFX controller exists
            if (vfxController == null)
            {
                vfxController = gameObject.AddComponent<VFXPlaybackController>();
            }

            // Initialize shared components using the same settings as character mode
            cameraController.Initialize(config.Rendering);
            cameraController.ApplyPreset(CameraPreset.Isometric, config.Rendering); // Ensure orthographic mode
            lightingController.Initialize(config.Lighting);

            // Use calculated resolution from config.Rendering (same as character mode)
            int resolution = config.Rendering.UseOrthographic ?
                config.Rendering.GetCalculatedResolution() : config.Rendering.Resolution;
            renderCapture.Initialize(resolution);

            // IMPORTANT: Explicitly set the render camera from cameraController
            // RenderCapture.Initialize() uses GetComponent which may not find the camera
            // if CameraController is on a different GameObject
            renderCapture.SetRenderCamera(cameraController.GetRenderCamera());

            // Configure VFX pixelation settings
            if (config.VFXRendering != null)
            {
                renderCapture.ConfigurePixelation(config.VFXRendering);
            }

            imageProcessor.Initialize(config.Rendering);
            tiffConverter.Initialize();

            // Apply lighting using shared config.Lighting settings
            if (config.Lighting.MainLightIntensity == 0f)
                lightingController.ApplyUnlitRendering();
            else
                lightingController.ApplyStandardLighting();

            // Calculate total frames across all enabled effects for progress
            int totalFrames = 0;
            foreach (var effect in enabledEffects)
            {
                totalFrames += effect.GetTotalFrameCount();
            }
            int framesRendered = 0;

            // Process each enabled effect
            foreach (var vfxConfig in enabledEffects)
            {
                UpdateStatus($"Rendering VFX: {vfxConfig.EffectName}");

                // Validate this effect
                if (!vfxConfig.Validate(out string vfxError))
                {
                    Debug.LogWarning($"Skipping invalid VFX effect '{vfxConfig.EffectName}': {vfxError}");
                    continue;
                }

                // Create output directory for this effect (use VFX-specific path)
                string outputDir = vfxConfig.GetOutputDirectory(config.Output.VFXBasePath);
                Directory.CreateDirectory(outputDir);

                // Spawn the VFX prefab
                vfxController.SpawnEffect(vfxConfig.VFXPrefab, Vector3.zero, Quaternion.identity);

                if (!vfxController.HasEffect)
                {
                    Debug.LogWarning($"Failed to spawn VFX prefab for '{vfxConfig.EffectName}', skipping...");
                    continue;
                }

                // Debug: Log VFX spawn info
                var cam = cameraController.GetRenderCamera();

                // Ensure VFX is on a layer the camera can see
                SetLayerRecursively(vfxController.CurrentEffect, 0); // Default layer

                // Configure camera for VFX capture
                if (cam != null)
                {
                    // CRITICAL: Ensure camera is enabled and active
                    cam.enabled = true;
                    cam.gameObject.SetActive(true);

                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = new Color(0, 0, 0, 0); // Transparent black
                    cam.cullingMask = -1; // Everything
                    cam.depth = 100; // High depth to ensure it renders

                    // Position camera to look at origin (where VFX spawns)
                    // Use isometric-style view: camera above and angled down
                    cam.transform.position = new Vector3(0, 5, -10);
                    cam.transform.LookAt(Vector3.zero);

                    // Ensure orthographic settings are reasonable for VFX
                    if (cam.orthographic && cam.orthographicSize < 1f)
                    {
                        cam.orthographicSize = 5f; // Default reasonable size
                    }

                    // Verify targetTexture is set
                    var rt = renderCapture.GetRenderTexture();
                    if (cam.targetTexture != rt)
                    {
                        Debug.LogWarning($"Camera targetTexture mismatch! Expected: {rt}, Actual: {cam.targetTexture}");
                        cam.targetTexture = rt;
                    }

                }

                // Log particle system info
                var particleSystems = vfxController.CurrentEffect.GetComponentsInChildren<ParticleSystem>();
                foreach (var ps in particleSystems)
                {
                }

                yield return null; // Let Unity process the instantiation

                // Process each action for this effect
                foreach (var action in vfxConfig.Actions)
            {
                if (!action.Enabled) continue;

                UpdateStatus($"Rendering action: {action.ActionName}");

                // Create action directory
                string actionDir = Path.Combine(outputDir, $"action_{action.ActionId}");
                Directory.CreateDirectory(actionDir);

                // Determine directions to render
                int directions = vfxConfig.RenderDirections ? vfxConfig.DirectionCount : 1;

                for (int dir = 0; dir < directions; dir++)
                {
                    // Create direction directory
                    string dirDir = Path.Combine(actionDir, $"dir_{dir}");
                    Directory.CreateDirectory(dirDir);

                    // Set rotation for this direction
                    if (vfxConfig.RenderDirections)
                    {
                        float rotation = dir * (360f / vfxConfig.DirectionCount);
                        vfxController.SetRotation(rotation);
                    }
                    else
                    {
                        vfxController.SetRotation(0);
                    }

                    yield return null;

                    // List to collect frames for GIF
                    List<Texture2D> gifFrames = generateGIF ? new List<Texture2D>() : null;

                    // Reset VFX position at start of each direction
                    Vector3 effectStartPosition = action.IsMovingEffect ? action.StartPosition : Vector3.zero;
                    vfxController.SetPosition(effectStartPosition);

                    // Track previous frame position for incremental motion
                    Vector3 previousFramePosition = effectStartPosition;

                    // Render all frames for this action/direction
                    for (int frame = 0; frame < action.FrameCount; frame++)
                    {
                        // Calculate simulation time
                        float frameTime = action.GetFrameTime(frame);
                        float frameInterval = action.GetFrameInterval();

                        // Handle simulation based on whether this is a moving effect
                        if (action.IsMovingEffect)
                        {
                            Vector3 framePosition = action.GetFramePosition(frame);

                            // For moving/trail-based effects, simulate WHILE moving to generate trails
                            if (action.RestartVFX || frame == 0)
                            {
                                // CRITICAL FIX: For frame 0, frameTime is 0 and framePosition equals startPosition.
                                // This means no motion/time, so no particles are generated for rateOverDistance effects.
                                // We need to simulate at least one frame interval so particles can emit.
                                float simTime = frameTime;
                                Vector3 simEndPos = framePosition;

                                if (frame == 0 && frameTime < frameInterval)
                                {
                                    // For frame 0, use at least one frame interval of time
                                    // and travel to at least the frame 1 position
                                    simTime = frameInterval;
                                    simEndPos = action.GetFramePosition(1);
                                }

                                // First frame or restart: simulate from start position to current frame position
                                vfxController.SimulateWithMotion(effectStartPosition, simEndPos, simTime);
                            }
                            else
                            {
                                // Subsequent frames: continue simulation with incremental motion
                                vfxController.SimulateStepWithMotion(framePosition, frameInterval);
                            }

                            previousFramePosition = framePosition;

                            // Camera follows the moving effect
                            if (action.CameraFollowsEffect)
                            {
                                cameraController.FollowPosition(framePosition);
                            }
                        }
                        else
                        {
                            // Stationary effects: use original time-based simulation
                            if (action.RestartVFX || frame == 0)
                            {
                                // For frame 0 with stationary effects, ensure we simulate at least one interval
                                float simTime = (frame == 0 && frameTime < frameInterval) ? frameInterval : frameTime;
                                vfxController.SimulateToTime(simTime);
                            }
                            else
                            {
                                vfxController.SimulateStep(frameInterval);
                            }
                        }

                        // Debug: Log frame capture info
                        var captureCamera = cameraController.GetRenderCamera();
                        var renderTexture = renderCapture.GetRenderTexture();

                        if (frame == 0)
                        {

                            // Check particle renderer layers
                            if (vfxController.CurrentEffect != null)
                            {
                                var renderers = vfxController.CurrentEffect.GetComponentsInChildren<ParticleSystemRenderer>();
                                foreach (var psr in renderers)
                                {
                                }
                            }
                        }

                        // CRITICAL: Ensure camera is rendering to our RenderTexture and is enabled
                        if (captureCamera != null && renderTexture != null)
                        {
                            captureCamera.targetTexture = renderTexture;
                            captureCamera.enabled = true;
                        }

                        // IMPORTANT: Particles must be PLAYING (not paused) for Camera.Render() to capture them
                        // The Play/Pause pattern leaves particles in paused state which doesn't render in Edit mode
                        if (vfxController.CurrentEffect != null)
                        {
                            var psArray = vfxController.CurrentEffect.GetComponentsInChildren<ParticleSystem>();
                            foreach (var ps in psArray)
                            {
                                if (ps != null && ps.isPaused)
                                {
                                    ps.Play(true); // Resume playing so renderer is active
                                }
                            }
                        }

                        // Small yield to let Unity process the play state change
                        yield return null;

                        // Use Camera.Render() directly - WaitForEndOfFrame doesn't work in Edit mode
                        Texture2D rawFrame = renderCapture.CaptureFrame();

                        // Normal map capture — must happen immediately while particles are in same position
                        Texture2D rawNormal = null;
                        if (IsNormalCaptureReady)
                        {
                            normalCaptureController.PrepareForCapture(renderCapture);
                            rawNormal = normalCaptureController.CaptureNormalFrame(renderCapture);
                            normalCaptureController.RestoreAfterCapture(renderCapture);
                        }

                        // Height map capture — same position
                        Texture2D rawHeight = null;
                        if (IsHeightCaptureReady)
                        {
                            heightCaptureController.PrepareForCapture(renderCapture);
                            rawHeight = heightCaptureController.CaptureHeightFrame(renderCapture);
                            heightCaptureController.RestoreAfterCapture(renderCapture);
                        }

                        int captureRes = renderCapture.GetCaptureResolution();

                        if (rawFrame == null)
                        {
                            Debug.LogError($"Failed to capture frame {frame}");
                            continue;
                        }

                        // Fix alpha for additive particle effects (they render RGB but don't write alpha)
                        rawFrame = imageProcessor.FixAdditiveAlpha(rawFrame);

                        // Debug: Check if frame has any non-transparent pixels
                        if (frame == 0)
                        {
                            int nonTransparentPixels = CountNonTransparentPixels(rawFrame);
                        }

                        // Apply VFX pixelation with integrated dithering BEFORE cropping
                        Texture2D pixelatedFrame = rawFrame;
                        if (config.VFXRendering != null && config.VFXRendering.EnablePixelation && config.VFXRendering.PixelBlockSize > 1)
                        {
                            int pixelSize = Mathf.RoundToInt(config.VFXRendering.PixelBlockSize);
                            int colorLevels = Mathf.RoundToInt(config.VFXRendering.ColorLevels);
                            bool enableDithering = config.VFXRendering.EnableDithering && colorLevels > 1;
                            int ditherSize = (int)config.VFXRendering.DitheringSize;
                            float ditherIntensity = config.VFXRendering.DitheringIntensity;

                            if (frame == 0)
                            {
                            }

                            pixelatedFrame = imageProcessor.ApplyTruePixelation(
                                rawFrame, pixelSize, colorLevels, enableDithering, ditherSize, ditherIntensity);

                            if (pixelatedFrame != rawFrame)
                            {
                                DestroyImmediate(rawFrame);
                                rawFrame = null;
                            }
                        }
                        else if (frame == 0)
                        {
                        }

                        // Compute content bounds before autocrop (for normal/height map cropping)
                        Rect vfxCropBounds = default;
                        if (rawNormal != null || rawHeight != null)
                        {
                            vfxCropBounds = imageProcessor.GetContentBounds(pixelatedFrame);
                            if (vfxCropBounds.width > 0 && vfxCropBounds.height > 0)
                                vfxCropBounds = PadBounds(vfxCropBounds, 2, pixelatedFrame.width, pixelatedFrame.height);
                        }

                        // Process frame (auto-crop, no mask removal for VFX)
                        Texture2D processedFrame = imageProcessor.AutoCrop(pixelatedFrame, 2);
                        if (processedFrame != pixelatedFrame)
                        {
                            DestroyImmediate(pixelatedFrame);
                        }

                        // Apply output rotation if specified
                        if (vfxConfig.OutputRotation != 0)
                        {
                            Texture2D rotatedFrame = imageProcessor.RotateTexture(processedFrame, vfxConfig.OutputRotation);
                            if (rotatedFrame != processedFrame)
                            {
                                DestroyImmediate(processedFrame);
                                processedFrame = rotatedFrame;
                            }
                        }

                        // Generate filename
                        string baseName = $"body_{vfxConfig.BodyId}_action_{action.ActionId}_dir_{dir}_frame_{frame:D3}";

                        // Save PNG
                        {
                            string pngPath = Path.Combine(dirDir, baseName + ".png");
                            byte[] pngData = processedFrame.EncodeToPNG();
                            File.WriteAllBytes(pngPath, pngData);
                        }

                        // Save metadata JSON
                        string jsonPath = Path.Combine(dirDir, baseName + ".json");
                        SaveVFXFrameMetadata(jsonPath, vfxConfig, action, dir, frame, processedFrame.width, processedFrame.height);

                        // Save VFX normal map
                        if (rawNormal != null && processedFrame != null && vfxCropBounds.width > 0)
                        {
                            Texture2D processedNormal = normalCaptureController.ProcessNormalFrame(
                                rawNormal, vfxCropBounds, processedFrame, imageProcessor);

                            if (processedNormal != null)
                            {
                                // Apply same output rotation as diffuse
                                if (vfxConfig.OutputRotation != 0)
                                {
                                    Texture2D rotatedNormal = imageProcessor.RotateTexture(processedNormal, vfxConfig.OutputRotation);
                                    if (rotatedNormal != processedNormal)
                                    {
                                        DestroyImmediate(processedNormal);
                                        processedNormal = rotatedNormal;
                                    }
                                }

                                string normalPath = Path.Combine(dirDir, baseName + "_normal.png");
                                byte[] normalPngData = processedNormal.EncodeToPNG();
                                File.WriteAllBytes(normalPath, normalPngData);
                                DestroyImmediate(processedNormal);
                            }

                            DestroyImmediate(rawNormal);
                            rawNormal = null;
                        }

                        // Save VFX height map
                        if (rawHeight != null && processedFrame != null && vfxCropBounds.width > 0)
                        {
                            Texture2D processedHeight = heightCaptureController.ProcessHeightFrame(
                                rawHeight, vfxCropBounds, processedFrame, imageProcessor);

                            if (processedHeight != null)
                            {
                                if (vfxConfig.OutputRotation != 0)
                                {
                                    Texture2D rotatedHeight = imageProcessor.RotateTexture(processedHeight, vfxConfig.OutputRotation);
                                    if (rotatedHeight != processedHeight)
                                    {
                                        DestroyImmediate(processedHeight);
                                        processedHeight = rotatedHeight;
                                    }
                                }

                                string heightPath = Path.Combine(dirDir, baseName + "_height.png");
                                byte[] heightPngData = processedHeight.EncodeToPNG();
                                File.WriteAllBytes(heightPath, heightPngData);
                                DestroyImmediate(processedHeight);
                            }

                            DestroyImmediate(rawHeight);
                            rawHeight = null;
                        }

                        // Collect for GIF
                        if (gifFrames != null)
                        {
                            // Create copy of the processed frame for GIF
                            Texture2D gifFrame = new Texture2D(processedFrame.width, processedFrame.height, TextureFormat.RGBA32, false);
                            gifFrame.SetPixels(processedFrame.GetPixels());
                            gifFrame.Apply();
                            gifFrames.Add(gifFrame);
                        }

                        // Cleanup (rawFrame and pixelatedFrame already cleaned up above)
                        DestroyImmediate(processedFrame);

                        // Update progress
                        framesRendered++;
                        progressPercentage = (float)framesRendered / totalFrames * 100f;
                        OnProgressChanged?.Invoke(progressPercentage);

                        // Periodic memory cleanup
                        if (framesRendered % 10 == 0)
                        {
                            if (memoryManager != null)
                                memoryManager.Cleanup();
                            yield return null;
                        }
                    }

                    // Generate GIF for this direction if enabled
                    if (gifFrames != null && gifFrames.Count > 0)
                    {
                        string gifFileName = $"body_{vfxConfig.BodyId}_action_{action.ActionId}_dir_{dir}.gif";
                        string gifPath = Path.Combine(dirDir, gifFileName);
                        GenerateGIFFromFrames(gifFrames, gifPath, 1000 / action.FPS);

                        foreach (var gf in gifFrames)
                            DestroyImmediate(gf);
                        gifFrames.Clear();
                    }
                }
            }

                // Cleanup VFX for this effect
                vfxController.DestroyEffect();

                // Generate VFX manifest for this effect
                GenerateVFXManifest(vfxConfig, outputDir);


                // Memory cleanup between effects
                if (memoryManager != null)
                    memoryManager.Cleanup();
                yield return null;
            }

            // All effects complete
            UpdateStatus($"VFX Generation complete: {framesRendered} frames across {enabledEffects.Count} effects");
            progressPercentage = 100;
            OnProgressChanged?.Invoke(progressPercentage);
            OnProcessingComplete?.Invoke();
            isProcessing = false;

            // Disable pixelation to avoid affecting other rendering
            renderCapture.SetPixelationEnabled(false);

        }

        /// <summary>
        /// Save VFX frame metadata as JSON
        /// </summary>
        private void SaveVFXFrameMetadata(string path, VFXEffectConfig vfxConfig, VFXActionConfig action,
            int direction, int frame, int width, int height)
        {
            try
            {
                string json = $@"{{
  ""bodyId"": {vfxConfig.BodyId},
  ""actionId"": {action.ActionId},
  ""actionName"": ""{action.ActionName}"",
  ""direction"": {direction},
  ""frame"": {frame},
  ""width"": {width},
  ""height"": {height},
  ""offsetX"": 0,
  ""offsetY"": 0,
  ""hasAlpha"": true,
  ""looping"": {action.Looping.ToString().ToLower()},
  ""fps"": {action.FPS},
  ""effectName"": ""{vfxConfig.EffectName}"",
  ""category"": ""{vfxConfig.Category}"",
  ""generator"": ""SpriteGenerationPipeline.VFX"",
  ""timestamp"": ""{DateTime.UtcNow:O}""
}}";
                File.WriteAllText(path, json);
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to save VFX metadata: {e.Message}");
            }
        }

        /// <summary>
        /// Generate VFX manifest file
        /// </summary>
        private void GenerateVFXManifest(VFXEffectConfig vfxConfig, string outputDir)
        {
            try
            {
                string manifestPath = Path.Combine(outputDir, "vfx_manifest.json");

                var actionsJson = new System.Text.StringBuilder();
                actionsJson.Append("[");
                bool first = true;
                foreach (var action in vfxConfig.Actions)
                {
                    if (!action.Enabled) continue;
                    if (!first) actionsJson.Append(",");
                    first = false;
                    actionsJson.Append($@"
    {{
      ""actionId"": {action.ActionId},
      ""actionName"": ""{action.ActionName}"",
      ""frameCount"": {action.FrameCount},
      ""duration"": {action.EffectDuration},
      ""fps"": {action.FPS},
      ""looping"": {action.Looping.ToString().ToLower()}
    }}");
                }
                actionsJson.Append("\n  ]");

                string json = $@"{{
  ""bodyId"": {vfxConfig.BodyId},
  ""effectName"": ""{vfxConfig.EffectName}"",
  ""category"": ""{vfxConfig.Category}"",
  ""renderDirections"": {vfxConfig.RenderDirections.ToString().ToLower()},
  ""directionCount"": {(vfxConfig.RenderDirections ? vfxConfig.DirectionCount : 1)},
  ""actions"": {actionsJson},
  ""generator"": ""SpriteGenerationPipeline.VFX"",
  ""generatedAt"": ""{DateTime.UtcNow:O}""
}}";
                File.WriteAllText(manifestPath, json);
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to save VFX manifest: {e.Message}");
            }
        }

        /// <summary>
        /// Generate animated GIF from frames (uses Python/PIL)
        /// </summary>
        private void GenerateGIFFromFrames(List<Texture2D> frames, string outputPath, int frameDurationMs)
        {
            if (frames == null || frames.Count == 0)
            {
                Debug.LogWarning("Cannot generate GIF with no frames");
                return;
            }


            try
            {
                // Create temp directory for frame PNGs
                string tempDir = Path.Combine(Path.GetTempPath(), $"gif_frames_{System.Guid.NewGuid()}");
                Directory.CreateDirectory(tempDir);

                // Save all frames as temporary PNGs
                for (int i = 0; i < frames.Count; i++)
                {
                    string framePath = Path.Combine(tempDir, $"frame_{i:D4}.png");
                    byte[] pngData = frames[i].EncodeToPNG();
                    File.WriteAllBytes(framePath, pngData);
                }

                // Python script to create GIF
                string pythonScript = @"
import sys
import os
from PIL import Image

frame_dir = sys.argv[1]
gif_path = sys.argv[2]
frame_duration = int(sys.argv[3])

print(f'Frame dir: {frame_dir}')
print(f'Output: {gif_path}')
print(f'Duration: {frame_duration}ms')

try:
    frame_files = sorted([f for f in os.listdir(frame_dir) if f.endswith('.png')])
    print(f'Found {len(frame_files)} PNG files: {frame_files}')

    frames = []
    for frame_file in frame_files:
        frame_path = os.path.join(frame_dir, frame_file)
        img = Image.open(frame_path).convert('RGBA')
        print(f'  Loaded {frame_file}: {img.size}')
        frames.append(img)

    if len(frames) > 0:
        print(f'Creating GIF with {len(frames)} frames...')
        frames[0].save(
            gif_path,
            format='GIF',
            append_images=frames[1:],
            save_all=True,
            duration=frame_duration,
            loop=0,
            disposal=2,
            optimize=False
        )
        print(f'SUCCESS: GIF created with {len(frames)} frames')
    else:
        print('ERROR: No frames found')
        sys.exit(1)

except Exception as e:
    print(f'ERROR: {e}')
    import traceback
    traceback.print_exc()
    sys.exit(1)
";

                // Write temporary Python script
                string scriptPath = Path.Combine(Path.GetTempPath(), "create_vfx_gif.py");
                File.WriteAllText(scriptPath, pythonScript);

                // Execute Python script
                var startInfo = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "python",
                    Arguments = $"\"{scriptPath}\" \"{tempDir}\" \"{outputPath}\" \"{frameDurationMs}\"",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                using (var process = System.Diagnostics.Process.Start(startInfo))
                {
                    string stdout = process.StandardOutput.ReadToEnd();
                    string stderr = process.StandardError.ReadToEnd();
                    process.WaitForExit(30000);

                    if (process.ExitCode == 0)
                    {
                    }
                    else
                    {
                        Debug.LogError($"GIF generation failed (exit code {process.ExitCode}): {stderr}");
                    }
                }

                // Cleanup temp directory
                try
                {
                    Directory.Delete(tempDir, true);
                }
                catch { }
            }
            catch (Exception e)
            {
                Debug.LogError($"GIF generation error: {e.Message}");
            }
        }

        /// <summary>
        /// Set layer recursively on a GameObject and all children
        /// </summary>
        private void SetLayerRecursively(GameObject obj, int layer)
        {
            if (obj == null) return;
            obj.layer = layer;
            foreach (Transform child in obj.transform)
            {
                SetLayerRecursively(child.gameObject, layer);
            }
        }

        /// <summary>
        /// Count non-transparent pixels in a texture (for debugging)
        /// </summary>
        private int CountNonTransparentPixels(Texture2D texture)
        {
            if (texture == null) return 0;
            Color32[] pixels = texture.GetPixels32();
            int count = 0;
            foreach (var pixel in pixels)
            {
                if (pixel.a > 10) count++; // Alpha > 10 considered non-transparent
            }
            return count;
        }

        /// <summary>
        /// Scale a texture to a new size using bilinear filtering
        /// </summary>
        private Texture2D ScaleTexture(Texture2D source, int targetWidth, int targetHeight)
        {
            if (source == null) return null;

            // Create a RenderTexture to do the scaling
            RenderTexture rt = RenderTexture.GetTemporary(targetWidth, targetHeight, 0, RenderTextureFormat.ARGB32);
            rt.filterMode = FilterMode.Bilinear;

            RenderTexture.active = rt;
            Graphics.Blit(source, rt);

            // Read the scaled result
            Texture2D result = new Texture2D(targetWidth, targetHeight, TextureFormat.RGBA32, false);
            result.ReadPixels(new Rect(0, 0, targetWidth, targetHeight), 0, 0);
            result.Apply();

            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(rt);

            return result;
        }

        #endregion

        #region Paperdoll Generation

        /// <summary>
        /// Start paperdoll sprite generation for the current body variant.
        /// This is the entry point called from the editor.
        /// </summary>
        /// <param name="bodyVariantKey">The body variant key (e.g., "human_male_fit")</param>
        /// <param name="outputBasePath">Base output path for paperdoll sprites</param>
        public void StartPaperdollGeneration(string bodyVariantKey, string outputBasePath)
        {
            if (isProcessing)
            {
                Debug.LogWarning("Generation already in progress!");
                return;
            }
            StartCoroutine(GeneratePaperdollSprite(bodyVariantKey, outputBasePath));
        }

        /// <summary>
        /// Start batch paperdoll sprite generation for all 24 body variants.
        /// This is the entry point called from the editor.
        /// </summary>
        /// <param name="outputBasePath">Base output path for paperdoll sprites</param>
        /// <param name="onProgress">Progress callback (variant index, total, variant key)</param>
        public void StartAllPaperdollGeneration(string outputBasePath, Action<int, int, string> onProgress = null)
        {
            if (isProcessing)
            {
                Debug.LogWarning("Generation already in progress!");
                return;
            }
            StartCoroutine(GenerateAllPaperdollSprites(outputBasePath, onProgress));
        }

        /// <summary>
        /// Generate a single paperdoll sprite for the current body variant.
        /// This captures a static frame and saves it to the paperdoll output path.
        /// </summary>
        /// <param name="bodyVariantKey">The body variant key (e.g., "human_male_fit")</param>
        /// <param name="outputBasePath">Base output path for paperdoll sprites</param>
        /// <returns>True if generation succeeded</returns>
        public IEnumerator GeneratePaperdollSprite(string bodyVariantKey, string outputBasePath)
        {
            if (isProcessing)
            {
                Debug.LogWarning("Cannot generate paperdoll while another generation is in progress!");
                yield break;
            }

            isProcessing = true;
            UpdateStatus($"Generating paperdoll for {bodyVariantKey}...");

            // Reset path cache
            Configuration.PortablePaths.ResetCache();

            // Validate components
            if (config == null || maskRenderer == null || animationSync == null ||
                cameraController == null || renderCapture == null || imageProcessor == null)
            {
                Debug.LogError("Required components not initialized for paperdoll generation!");
                isProcessing = false;
                yield break;
            }

            // Find the Paperdoll animation config
            var animationsList = config.GetAnimationsToRender();
            var paperdollConfig = animationsList.Find(a => a.ActionName == "Paperdoll");
            if (paperdollConfig == null)
            {
                Debug.LogError("Paperdoll action not found in config! Please load defaults first.");
                isProcessing = false;
                yield break;
            }

            // Load the animation clip
            AnimationClip clip = paperdollConfig.SourceClip;
            if (clip == null && !string.IsNullOrEmpty(paperdollConfig.SourceClipName))
            {
                clip = LoadAnimationClip(paperdollConfig.SourceClipName);
            }

            if (clip == null)
            {
                Debug.LogError($"Could not find animation clip for paperdoll: {paperdollConfig.SourceClipName}");
                isProcessing = false;
                yield break;
            }

            // Initialize components
            maskRenderer.Initialize();
            maskRenderer.PrepareForCompleteRender();
            animationSync.Initialize(maskRenderer.MainCharacter, maskRenderer.MaskCharacter);

            // Apply paperdoll camera preset (front-facing)
            cameraController.Initialize(config.Rendering);
            cameraController.ApplyPreset(CameraPreset.Paperdoll, config.Rendering);
            cameraController.SetTarget(maskRenderer.MainCharacter.transform, maskRenderer.MaskCharacter?.transform);

            // Apply paperdoll lighting preset (front-lit)
            if (lightingController != null)
            {
                lightingController.Initialize(config.Lighting);
                lightingController.ApplyPreset(LightingPreset.Paperdoll);
            }

            // Initialize render capture with paperdoll-specific resolution
            int resolution;
            if (config.Rendering.PaperdollUsePerspective)
            {
                // Use fixed resolution for perspective mode
                resolution = config.Rendering.PaperdollResolution;
            }
            else
            {
                // Use calculated resolution for orthographic mode
                resolution = Mathf.RoundToInt(config.Rendering.PaperdollOrthographicSize * 2f * config.Rendering.PaperdollPixelDensity);
            }
            renderCapture.Initialize(resolution);
            renderCapture.SetRenderCamera(cameraController.GetRenderCamera());
            imageProcessor.Initialize(config.Rendering);

            // Initialize normal and height capture for paperdoll mode
            InitializeNormalCapture();
            InitializeHeightCapture();

            // Override chunk size for paperdoll (less pixelation for crisper image)
            imageProcessor.SetTargetChunkSize(config.Rendering.PaperdollTargetChunkSize);

            // Set direction to South (front-facing for paperdoll)
            cameraController.SetDirection(Direction.South);

            // Sample the static pose
            float staticNormalizedTime = paperdollConfig.StaticPoseTime;
            animationSync.SampleAnimation(clip, staticNormalizedTime);

            // Wait for pose to settle
            yield return null;
            yield return null;
            yield return null;

            // Capture the frame
            Texture2D rawFrame = renderCapture.CaptureFrame();
            if (rawFrame == null)
            {
                Debug.LogError("[Paperdoll] Failed to capture frame!");
                isProcessing = false;
                yield break;
            }

            // Process the frame (crop, apply transparency, pixelate)
            Texture2D processedFrame = ProcessFrame(rawFrame, config.BodyID.ToString(), false);

            // Normal map capture (same pose as diffuse)
            Texture2D processedNormal = null;
            if (IsNormalCaptureReady)
            {
                Rect cropBounds = GetCropBounds(rawFrame, Direction.South);
                normalCaptureController.PrepareForCapture(renderCapture);
                Texture2D rawNormal = normalCaptureController.CaptureNormalFrame(renderCapture);
                normalCaptureController.RestoreAfterCapture(renderCapture);

                if (rawNormal != null)
                {
                    processedNormal = normalCaptureController.ProcessNormalFrame(
                        rawNormal, cropBounds, processedFrame, imageProcessor);
                    Destroy(rawNormal);
                }
            }

            // Height map capture (same pose as diffuse)
            Texture2D processedHeight = null;
            if (IsHeightCaptureReady)
            {
                Rect cropBounds = GetCropBounds(rawFrame, Direction.South);
                heightCaptureController.PrepareForCapture(renderCapture);
                Texture2D rawHeight = heightCaptureController.CaptureHeightFrame(renderCapture);
                heightCaptureController.RestoreAfterCapture(renderCapture);

                if (rawHeight != null)
                {
                    processedHeight = heightCaptureController.ProcessHeightFrame(
                        rawHeight, cropBounds, processedFrame, imageProcessor);
                    Destroy(rawHeight);
                }
            }

            // Scale to fit target resolution if enabled
            Texture2D finalFrame = processedFrame;
            Texture2D finalNormal = processedNormal;
            Texture2D finalHeight = processedHeight;
            if (config.Rendering.PaperdollScaleToFit)
            {
                finalFrame = imageProcessor.ScaleToFit(
                    processedFrame,
                    config.Rendering.PaperdollResolution,
                    config.Rendering.PaperdollPadding);
                Destroy(processedFrame);

                if (processedNormal != null)
                {
                    finalNormal = imageProcessor.ScaleToFit(
                        processedNormal,
                        config.Rendering.PaperdollResolution,
                        config.Rendering.PaperdollPadding);
                    Destroy(processedNormal);
                }

                if (processedHeight != null)
                {
                    finalHeight = imageProcessor.ScaleToFit(
                        processedHeight,
                        config.Rendering.PaperdollResolution,
                        config.Rendering.PaperdollPadding);
                    Destroy(processedHeight);
                }
            }

            // Create output directory
            string bodiesDir = Path.Combine(outputBasePath, "bodies");
            Directory.CreateDirectory(bodiesDir);

            // Save the paperdoll sprite
            string outputPath = Path.Combine(bodiesDir, $"{bodyVariantKey}.png");
            byte[] pngData = finalFrame.EncodeToPNG();
            WriteFileWithRetry(outputPath, pngData);

            // Save paperdoll normal map
            if (finalNormal != null)
            {
                string normalPath = Path.Combine(bodiesDir, $"{bodyVariantKey}_normal.png");
                byte[] normalPngData = finalNormal.EncodeToPNG();
                WriteFileWithRetry(normalPath, normalPngData);
                Destroy(finalNormal);
            }

            // Save paperdoll height map
            if (finalHeight != null)
            {
                string heightPath = Path.Combine(bodiesDir, $"{bodyVariantKey}_height.png");
                byte[] heightPngData = finalHeight.EncodeToPNG();
                WriteFileWithRetry(heightPath, heightPngData);
                Destroy(finalHeight);
            }

            // Generate paperdoll metadata
            var metadata = new PaperdollMetadata
            {
                bodyVariant = bodyVariantKey,
                width = finalFrame.width,
                height = finalFrame.height,
                generator = "SpriteGenerationPipeline.Paperdoll",
                generatedAt = DateTime.UtcNow.ToString("o")
            };
            string metadataPath = Path.Combine(bodiesDir, $"{bodyVariantKey}.json");
            string metadataJson = JsonUtility.ToJson(metadata, true);
            File.WriteAllText(metadataPath, metadataJson);

            // Cleanup
            Destroy(rawFrame);
            Destroy(finalFrame);

            if (memoryManager != null)
                memoryManager.Cleanup();

            UpdateStatus($"Paperdoll generated: {bodyVariantKey}");
            isProcessing = false;
            OnProcessingComplete?.Invoke();
        }

        /// <summary>
        /// Generate paperdoll sprites for all 24 body variants.
        /// </summary>
        /// <param name="outputBasePath">Base output path for paperdoll sprites</param>
        /// <param name="onProgress">Progress callback (variant index, total, variant key)</param>
        public IEnumerator GenerateAllPaperdollSprites(string outputBasePath, Action<int, int, string> onProgress = null)
        {
            var races = new[] { Race.Human, Race.Elf, Race.Orc, Race.Undead };
            var bodyTypes = new[] { BodyType.Male, BodyType.Female, BodyType.MaleSkinny, BodyType.FemaleSkinny, BodyType.MaleFat, BodyType.FemaleFat };

            int total = races.Length * bodyTypes.Length;
            int current = 0;

            foreach (var race in races)
            {
                foreach (var bodyType in bodyTypes)
                {
                    current++;
                    string variantKey = GetPaperdollBodyVariantKey(race, bodyType);

                    onProgress?.Invoke(current, total, variantKey);

                    // Update config to use this race/body type
                    config.SelectedRace = race;
                    config.SelectedBodyType = bodyType;

                    // Generate for this variant
                    yield return GeneratePaperdollSprite(variantKey, outputBasePath);

                    // Brief pause between variants
                    yield return null;
                }
            }

            // Generate manifest file
            GeneratePaperdollManifest(outputBasePath);

        }

        /// <summary>
        /// Generate a manifest file listing all paperdoll body variants.
        /// </summary>
        private void GeneratePaperdollManifest(string outputBasePath)
        {
            var manifest = new PaperdollManifest();
            manifest.InitializeAllVariants();
            manifest.basePath = "bodies/";
            manifest.generator = "SpriteGenerationPipeline.Paperdoll";
            manifest.generatedAt = DateTime.UtcNow.ToString("o");

            string manifestPath = Path.Combine(outputBasePath, "paperdoll_manifest.json");
            string json = JsonUtility.ToJson(manifest, true);
            File.WriteAllText(manifestPath, json);

        }

        /// <summary>
        /// Get the body variant key string for paperdoll naming.
        /// </summary>
        private string GetPaperdollBodyVariantKey(Race race, BodyType bodyType)
        {
            string raceStr = race.ToString().ToLowerInvariant();
            string genderStr = (bodyType == BodyType.Female || bodyType == BodyType.FemaleSkinny || bodyType == BodyType.FemaleFat)
                ? "female" : "male";
            string bodyStr = bodyType switch
            {
                BodyType.Male => "fit",
                BodyType.Female => "fit",
                BodyType.MaleSkinny => "slim",
                BodyType.FemaleSkinny => "slim",
                BodyType.MaleFat => "fat",
                BodyType.FemaleFat => "fat",
                _ => "fit"
            };
            return $"{raceStr}_{genderStr}_{bodyStr}";
        }

        #endregion

        #region Paperdoll Body Parts Generation

        /// <summary>
        /// Start paperdoll body parts generation for the current body variant.
        /// This renders each body part separately for equipment clipping management.
        /// </summary>
        /// <param name="bodyVariantKey">The body variant key (e.g., "human_male_fit")</param>
        /// <param name="outputBasePath">Base output path for paperdoll sprites</param>
        public void StartPaperdollBodyPartsGeneration(string bodyVariantKey, string outputBasePath)
        {
            if (isProcessing)
            {
                Debug.LogWarning("Generation already in progress!");
                return;
            }
            StartCoroutine(GeneratePaperdollBodyParts(bodyVariantKey, outputBasePath));
        }

        /// <summary>
        /// Start batch paperdoll body parts generation for all 24 body variants.
        /// </summary>
        /// <param name="outputBasePath">Base output path for paperdoll sprites</param>
        /// <param name="onProgress">Progress callback (variant index, total, variant key)</param>
        public void StartAllPaperdollBodyPartsGeneration(string outputBasePath, Action<int, int, string> onProgress = null)
        {
            if (isProcessing)
            {
                Debug.LogWarning("Generation already in progress!");
                return;
            }
            StartCoroutine(GenerateAllPaperdollBodyParts(outputBasePath, onProgress));
        }

        /// <summary>
        /// Generate paperdoll sprites with each body part rendered separately.
        /// This allows CUO to hide specific parts when equipment is worn to avoid clipping.
        /// Uses front-facing camera and lighting presets for proper paperdoll display.
        /// </summary>
        /// <param name="bodyVariantKey">The body variant key (e.g., "human_male_fit")</param>
        /// <param name="outputBasePath">Base output path for paperdoll sprites</param>
        public IEnumerator GeneratePaperdollBodyParts(string bodyVariantKey, string outputBasePath)
        {
            if (isProcessing)
            {
                Debug.LogWarning("Cannot generate paperdoll while another generation is in progress!");
                yield break;
            }

            isProcessing = true;

            var paperdollConfig = config.PaperdollBodyParts;
            if (paperdollConfig == null || !paperdollConfig.Enabled)
            {
                Debug.LogError("Paperdoll body parts config is not enabled! Enable it in the Sprite Generation window.");
                isProcessing = false;
                yield break;
            }

            UpdateStatus($"Generating paperdoll body parts for {bodyVariantKey}...");

            // Reset path cache
            Configuration.PortablePaths.ResetCache();

            // Validate components
            if (config == null || maskRenderer == null || animationSync == null ||
                cameraController == null || renderCapture == null || imageProcessor == null)
            {
                Debug.LogError("Required components not initialized for paperdoll generation!");
                isProcessing = false;
                yield break;
            }

            // Get animation config for the current stance (default to idle)
            AnimationClip clip = null;
            float poseTime = 0f;

            // Check for enabled stances
            StanceConfig activeStance = null;
            string stanceId = "idle"; // Default stance folder name
            var enabledStances = paperdollConfig.Stances?.GetEnabledStances();
            if (enabledStances != null && enabledStances.Count > 0)
            {
                activeStance = enabledStances[0]; // Use first enabled stance
                stanceId = !string.IsNullOrEmpty(activeStance.StanceId) ? activeStance.StanceId : "idle";
                clip = activeStance.AnimationClip;
                if (clip == null && !string.IsNullOrEmpty(activeStance.AnimationClipName))
                {
                    clip = LoadAnimationClip(activeStance.AnimationClipName);
                }
                if (clip != null)
                {
                    poseTime = activeStance.GetPoseTime(clip);
                }
            }

            // Fallback to Paperdoll action config if no stance defined
            if (clip == null)
            {
                var paperdollAnims = config.GetAnimationsToRender();
                var paperdollAnimConfig = paperdollAnims.Find(a => a.ActionName == "Paperdoll");
                if (paperdollAnimConfig != null)
                {
                    clip = paperdollAnimConfig.SourceClip;
                    if (clip == null && !string.IsNullOrEmpty(paperdollAnimConfig.SourceClipName))
                    {
                        clip = LoadAnimationClip(paperdollAnimConfig.SourceClipName);
                    }
                    poseTime = paperdollAnimConfig.StaticPoseTime;
                }
            }

            if (clip == null)
            {
                Debug.LogError("[Paperdoll] Could not find animation clip for paperdoll!");
                isProcessing = false;
                yield break;
            }

            // Initialize components
            maskRenderer.Initialize();
            animationSync.Initialize(maskRenderer.MainCharacter, maskRenderer.MaskCharacter);

            // Apply paperdoll camera preset (front-facing)
            cameraController.Initialize(config.Rendering);
            cameraController.ApplyPreset(CameraPreset.Paperdoll, config.Rendering);
            cameraController.SetTarget(maskRenderer.MainCharacter.transform, maskRenderer.MaskCharacter?.transform);

            // Apply paperdoll lighting preset (front-lit)
            if (lightingController != null)
            {
                lightingController.Initialize(config.Lighting);
                lightingController.ApplyPreset(LightingPreset.Paperdoll);
            }

            // Initialize render capture with paperdoll-specific resolution
            int resolution;
            if (config.Rendering.PaperdollUsePerspective)
            {
                // Use fixed resolution for perspective mode
                resolution = config.Rendering.PaperdollResolution;
            }
            else
            {
                // Use calculated resolution for orthographic mode
                resolution = Mathf.RoundToInt(config.Rendering.PaperdollOrthographicSize * 2f * config.Rendering.PaperdollPixelDensity);
            }
            renderCapture.Initialize(resolution);
            renderCapture.SetRenderCamera(cameraController.GetRenderCamera());
            imageProcessor.Initialize(config.Rendering);

            // Initialize normal and height capture for paperdoll body parts mode
            InitializeNormalCapture();
            InitializeHeightCapture();

            // Override chunk size for paperdoll (less pixelation for crisper image)
            imageProcessor.SetTargetChunkSize(config.Rendering.PaperdollTargetChunkSize);

            // Set direction to South (front-facing)
            cameraController.SetDirection(Direction.South);

            // Sample the pose
            animationSync.SampleAnimation(clip, poseTime);

            // Wait for pose to settle
            yield return null;
            yield return null;
            yield return null;

            // Create output directory for body parts: outputBasePath/bodyVariant/stance/
            string partsDir = Path.Combine(outputBasePath, bodyVariantKey, stanceId);
            Directory.CreateDirectory(partsDir);

            // Render each body part separately
            foreach (var partConfig in paperdollConfig.BodyParts)
            {
                if (!partConfig.Enabled) continue;

                UpdateStatus($"Rendering body part: {partConfig.GroupName}");

                // Prepare to render only this part (hide others)
                bool hasContent = maskRenderer.PrepareForItemRender(partConfig.GroupName);
                if (!hasContent)
                {
                    continue;
                }

                // Wait for rendering to settle
                yield return null;

                // Capture frame
                Texture2D rawFrame = renderCapture.CaptureFrame();
                if (rawFrame == null)
                {
                    Debug.LogError($"[Paperdoll] Failed to capture frame for {partConfig.GroupName}");
                    continue;
                }

                // Process frame (crop, apply transparency, pixelate)
                Texture2D processedFrame = ProcessItemFrame(rawFrame);

                // Normal map capture for body part
                if (IsNormalCaptureReady)
                {
                    Rect cropBounds = imageProcessor.GetContentBounds(rawFrame);
                    if (cropBounds.width > 0 && cropBounds.height > 0)
                    {
                        cropBounds = PadBounds(cropBounds, 2, rawFrame.width, rawFrame.height);

                        normalCaptureController.PrepareForCapture(renderCapture);
                        Texture2D rawNormal = normalCaptureController.CaptureNormalFrame(renderCapture);
                        normalCaptureController.RestoreAfterCapture(renderCapture);

                        if (rawNormal != null)
                        {
                            Texture2D processedNormal = normalCaptureController.ProcessNormalFrame(
                                rawNormal, cropBounds, processedFrame, imageProcessor);
                            if (processedNormal != null)
                            {
                                string normalPartPath = Path.Combine(partsDir, $"{partConfig.FilenameSuffix}_normal.png");
                                byte[] normalPngData = processedNormal.EncodeToPNG();
                                WriteFileWithRetry(normalPartPath, normalPngData);
                                Destroy(processedNormal);
                            }
                            Destroy(rawNormal);
                        }
                    }
                }

                // Height map capture for body part
                if (IsHeightCaptureReady)
                {
                    Rect cropBounds = imageProcessor.GetContentBounds(rawFrame);
                    if (cropBounds.width > 0 && cropBounds.height > 0)
                    {
                        cropBounds = PadBounds(cropBounds, 2, rawFrame.width, rawFrame.height);

                        heightCaptureController.PrepareForCapture(renderCapture);
                        Texture2D rawHeight = heightCaptureController.CaptureHeightFrame(renderCapture);
                        heightCaptureController.RestoreAfterCapture(renderCapture);

                        if (rawHeight != null)
                        {
                            Texture2D processedHeight = heightCaptureController.ProcessHeightFrame(
                                rawHeight, cropBounds, processedFrame, imageProcessor);
                            if (processedHeight != null)
                            {
                                string heightPartPath = Path.Combine(partsDir, $"{partConfig.FilenameSuffix}_height.png");
                                byte[] heightPngData = processedHeight.EncodeToPNG();
                                WriteFileWithRetry(heightPartPath, heightPngData);
                                Destroy(processedHeight);
                            }
                            Destroy(rawHeight);
                        }
                    }
                }

                // Apply paperdoll post-processing
                Texture2D postProcessedFrame = ApplyPaperdollPostProcessing(processedFrame, paperdollConfig);
                if (postProcessedFrame != processedFrame)
                {
                    Destroy(processedFrame);
                    processedFrame = postProcessedFrame;
                }

                // Save part sprite
                string partPath = Path.Combine(partsDir, $"{partConfig.FilenameSuffix}.png");
                byte[] pngData = processedFrame.EncodeToPNG();
                WriteFileWithRetry(partPath, pngData);

                // Cleanup
                Destroy(rawFrame);
                Destroy(processedFrame);
            }

            // Optionally render complete body composite
            if (paperdollConfig.RenderCompletedBody)
            {
                UpdateStatus("Rendering complete body composite");
                maskRenderer.PrepareForCompleteRender();

                yield return null;

                Texture2D completeFrame = renderCapture.CaptureFrame();
                if (completeFrame != null)
                {
                    Texture2D processed = ProcessFrame(completeFrame, config.BodyID.ToString(), false);

                    // Normal map capture for complete body composite
                    Texture2D compositeNormal = null;
                    if (IsNormalCaptureReady)
                    {
                        Rect cropBounds = GetCropBounds(completeFrame, Direction.South);
                        normalCaptureController.PrepareForCapture(renderCapture);
                        Texture2D rawNormal = normalCaptureController.CaptureNormalFrame(renderCapture);
                        normalCaptureController.RestoreAfterCapture(renderCapture);

                        if (rawNormal != null)
                        {
                            compositeNormal = normalCaptureController.ProcessNormalFrame(
                                rawNormal, cropBounds, processed, imageProcessor);
                            Destroy(rawNormal);
                        }
                    }

                    // Height map capture for complete body composite
                    Texture2D compositeHeight = null;
                    if (IsHeightCaptureReady)
                    {
                        Rect cropBounds = GetCropBounds(completeFrame, Direction.South);
                        heightCaptureController.PrepareForCapture(renderCapture);
                        Texture2D rawHeight = heightCaptureController.CaptureHeightFrame(renderCapture);
                        heightCaptureController.RestoreAfterCapture(renderCapture);

                        if (rawHeight != null)
                        {
                            compositeHeight = heightCaptureController.ProcessHeightFrame(
                                rawHeight, cropBounds, processed, imageProcessor);
                            Destroy(rawHeight);
                        }
                    }

                    // Apply paperdoll post-processing
                    Texture2D postProcessed = ApplyPaperdollPostProcessing(processed, paperdollConfig);
                    if (postProcessed != processed)
                    {
                        Destroy(processed);
                        processed = postProcessed;
                    }

                    string completePath = Path.Combine(partsDir, "_composite.png");
                    byte[] pngData = processed.EncodeToPNG();
                    WriteFileWithRetry(completePath, pngData);

                    // Save composite normal map
                    if (compositeNormal != null)
                    {
                        string normalCompletePath = Path.Combine(partsDir, "_composite_normal.png");
                        byte[] normalPngData = compositeNormal.EncodeToPNG();
                        WriteFileWithRetry(normalCompletePath, normalPngData);
                        Destroy(compositeNormal);
                    }

                    // Save composite height map
                    if (compositeHeight != null)
                    {
                        string heightCompletePath = Path.Combine(partsDir, "_composite_height.png");
                        byte[] heightPngData = compositeHeight.EncodeToPNG();
                        WriteFileWithRetry(heightCompletePath, heightPngData);
                        Destroy(compositeHeight);
                    }

                    Destroy(completeFrame);
                    Destroy(processed);
                }
            }

            // Generate metadata for this variant
            GeneratePaperdollPartMetadata(bodyVariantKey, partsDir, paperdollConfig);

            if (memoryManager != null)
                memoryManager.Cleanup();

            UpdateStatus($"Paperdoll body parts generated: {bodyVariantKey}");
            isProcessing = false;
            OnProcessingComplete?.Invoke();
        }

        /// <summary>
        /// Generate paperdoll body parts for all 24 body variants.
        /// </summary>
        /// <param name="outputBasePath">Base output path for paperdoll sprites</param>
        /// <param name="onProgress">Progress callback (variant index, total, variant key)</param>
        public IEnumerator GenerateAllPaperdollBodyParts(string outputBasePath, Action<int, int, string> onProgress = null)
        {
            var races = new[] { Race.Human, Race.Elf, Race.Orc, Race.Undead };
            var bodyTypes = new[] { BodyType.Male, BodyType.Female, BodyType.MaleSkinny, BodyType.FemaleSkinny, BodyType.MaleFat, BodyType.FemaleFat };

            int total = races.Length * bodyTypes.Length;
            int current = 0;

            foreach (var race in races)
            {
                foreach (var bodyType in bodyTypes)
                {
                    current++;
                    string variantKey = GetPaperdollBodyVariantKey(race, bodyType);

                    onProgress?.Invoke(current, total, variantKey);

                    // Update config to use this race/body type
                    config.SelectedRace = race;
                    config.SelectedBodyType = bodyType;

                    // Generate for this variant
                    yield return GeneratePaperdollBodyParts(variantKey, outputBasePath);

                    // Brief pause between variants
                    yield return null;
                }
            }

            // Generate manifest file
            GeneratePaperdollBodyPartsManifest(outputBasePath);

        }

        /// <summary>
        /// Generate metadata JSON for paperdoll body parts.
        /// </summary>
        private void GeneratePaperdollPartMetadata(string bodyVariantKey, string partsDir, PaperdollConfig paperdollConfig)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine($"  \"bodyVariant\": \"{bodyVariantKey}\",");
            sb.AppendLine($"  \"parts\": [");

            bool first = true;
            foreach (var part in paperdollConfig.BodyParts)
            {
                if (!part.Enabled) continue;
                if (!first) sb.AppendLine(",");
                first = false;

                sb.Append($"    {{ \"name\": \"{part.GroupName}\", ");
                sb.Append($"\"file\": \"{part.FilenameSuffix}.png\", ");
                sb.Append($"\"layer\": {part.LayerOrder} }}");
            }

            sb.AppendLine();
            sb.AppendLine("  ],");
            sb.AppendLine($"  \"generator\": \"SpriteGenerationPipeline.PaperdollBodyParts\",");
            sb.AppendLine($"  \"generatedAt\": \"{DateTime.UtcNow:O}\"");
            sb.AppendLine("}");

            string metadataPath = Path.Combine(partsDir, "metadata.json");
            File.WriteAllText(metadataPath, sb.ToString());
        }

        /// <summary>
        /// Generate a manifest file for all paperdoll body part variants.
        /// </summary>
        private void GeneratePaperdollBodyPartsManifest(string outputBasePath)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine($"  \"type\": \"paperdoll_body_parts\",");
            sb.AppendLine($"  \"basePath\": \"bodies/\",");
            sb.AppendLine($"  \"variants\": [");

            var races = new[] { "human", "elf", "orc", "undead" };
            var genders = new[] { "male", "female" };
            var bodyTypes = new[] { "fit", "slim", "fat" };

            bool first = true;
            foreach (var race in races)
            {
                foreach (var gender in genders)
                {
                    foreach (var bodyType in bodyTypes)
                    {
                        if (!first) sb.AppendLine(",");
                        first = false;
                        sb.Append($"    \"{race}_{gender}_{bodyType}\"");
                    }
                }
            }

            sb.AppendLine();
            sb.AppendLine("  ],");
            sb.AppendLine($"  \"generator\": \"SpriteGenerationPipeline.PaperdollBodyParts\",");
            sb.AppendLine($"  \"generatedAt\": \"{DateTime.UtcNow:O}\"");
            sb.AppendLine("}");

            string manifestPath = Path.Combine(outputBasePath, "paperdoll_bodyparts_manifest.json");
            File.WriteAllText(manifestPath, sb.ToString());
        }

        #endregion

        #region Equipment Paperdoll Generation

        /// <summary>
        /// Start equipment paperdoll generation for the current equipment on current body variant.
        /// </summary>
        public void StartEquipmentPaperdollGeneration()
        {
            if (isProcessing)
            {
                Debug.LogWarning("Generation already in progress!");
                return;
            }

            if (config.EquipmentPaperdoll == null)
            {
                Debug.LogError("EquipmentPaperdoll config is null!");
                return;
            }

            string variantKey = GetPaperdollBodyVariantKey(config.SelectedRace, config.SelectedBodyType);
            StartCoroutine(GenerateEquipmentPaperdollSprite(variantKey));
        }

        /// <summary>
        /// Start equipment paperdoll generation for all 24 body variants.
        /// </summary>
        public void StartAllEquipmentPaperdollGeneration(Action<int, int, string> onProgress = null)
        {
            if (isProcessing)
            {
                Debug.LogWarning("Generation already in progress!");
                return;
            }

            if (config.EquipmentPaperdoll == null)
            {
                Debug.LogError("EquipmentPaperdoll config is null!");
                return;
            }

            StartCoroutine(GenerateAllEquipmentPaperdollSprites(onProgress));
        }

        /// <summary>
        /// Generate a single equipment paperdoll sprite for the current body variant.
        /// </summary>
        private IEnumerator GenerateEquipmentPaperdollSprite(string bodyVariantKey)
        {
            if (isProcessing)
            {
                Debug.LogWarning("Cannot generate equipment paperdoll while another generation is in progress!");
                yield break;
            }

            isProcessing = true;
            var equipConfig = config.EquipmentPaperdoll;
            UpdateStatus($"Generating equipment paperdoll for {equipConfig.EquipmentId} - {bodyVariantKey}...");

            // Reset path cache
            Configuration.PortablePaths.ResetCache();

            // Validate components
            if (config == null || maskRenderer == null || animationSync == null ||
                cameraController == null || renderCapture == null || imageProcessor == null)
            {
                Debug.LogError("Required components not initialized for equipment paperdoll generation!");
                isProcessing = false;
                yield break;
            }

            // Find the Paperdoll animation config
            var animationsList = config.GetAnimationsToRender();
            var paperdollConfig = animationsList.Find(a => a.ActionName == "Paperdoll");
            if (paperdollConfig == null)
            {
                Debug.LogError("Paperdoll action not found in config! Please load defaults first.");
                isProcessing = false;
                yield break;
            }

            // Load the animation clip
            AnimationClip clip = paperdollConfig.SourceClip;
            if (clip == null && !string.IsNullOrEmpty(paperdollConfig.SourceClipName))
            {
                clip = LoadAnimationClip(paperdollConfig.SourceClipName);
            }

            if (clip == null)
            {
                Debug.LogError($"Could not find animation clip for paperdoll: {paperdollConfig.SourceClipName}");
                isProcessing = false;
                yield break;
            }

            // Initialize components
            maskRenderer.Initialize();

            // Prepare for equipment render - show only the target part group
            bool hasContent = maskRenderer.PrepareForItemRender(equipConfig.PartGroupName);
            if (!hasContent)
            {
                Debug.LogWarning($"Part group '{equipConfig.PartGroupName}' has no content to render");
                // Continue anyway - might be intentional for testing
            }

            animationSync.Initialize(maskRenderer.MainCharacter, maskRenderer.MaskCharacter);

            // Apply paperdoll camera preset (front-facing)
            cameraController.Initialize(config.Rendering);
            cameraController.ApplyPreset(CameraPreset.Paperdoll, config.Rendering);
            cameraController.SetTarget(maskRenderer.MainCharacter.transform, maskRenderer.MaskCharacter?.transform);

            // Apply paperdoll lighting preset (front-lit)
            if (lightingController != null)
            {
                lightingController.Initialize(config.Lighting);
                lightingController.ApplyPreset(LightingPreset.Paperdoll);
            }

            // Initialize render capture with paperdoll-specific resolution
            int resolution;
            if (config.Rendering.PaperdollUsePerspective)
            {
                // Use fixed resolution for perspective mode
                resolution = config.Rendering.PaperdollResolution;
            }
            else
            {
                // Use calculated resolution for orthographic mode
                resolution = Mathf.RoundToInt(config.Rendering.PaperdollOrthographicSize * 2f * config.Rendering.PaperdollPixelDensity);
            }
            renderCapture.Initialize(resolution);
            renderCapture.SetRenderCamera(cameraController.GetRenderCamera());
            imageProcessor.Initialize(config.Rendering);

            // Initialize normal and height capture for equipment paperdoll mode
            InitializeNormalCapture();
            InitializeHeightCapture();

            // Override chunk size for paperdoll (less pixelation for crisper image)
            imageProcessor.SetTargetChunkSize(config.Rendering.PaperdollTargetChunkSize);

            // Set direction to South (front-facing for paperdoll)
            cameraController.SetDirection(Direction.South);

            // Sample the static pose
            float staticNormalizedTime = paperdollConfig.StaticPoseTime;
            animationSync.SampleAnimation(clip, staticNormalizedTime);

            // Wait for pose to settle
            yield return null;
            yield return null;
            yield return null;

            // Capture the frame
            Texture2D rawFrame = renderCapture.CaptureFrame();
            if (rawFrame == null)
            {
                Debug.LogError("[Equipment Paperdoll] Failed to capture frame!");
                isProcessing = false;
                yield break;
            }

            // Process the frame
            Texture2D processedFrame = ProcessItemFrame(rawFrame);

            // Normal map capture (same pose as diffuse)
            Texture2D processedNormal = null;
            if (IsNormalCaptureReady)
            {
                Rect cropBounds = imageProcessor.GetContentBounds(rawFrame);
                if (cropBounds.width > 0 && cropBounds.height > 0)
                {
                    cropBounds = PadBounds(cropBounds, 2, rawFrame.width, rawFrame.height);

                    normalCaptureController.PrepareForCapture(renderCapture);
                    Texture2D rawNormal = normalCaptureController.CaptureNormalFrame(renderCapture);
                    normalCaptureController.RestoreAfterCapture(renderCapture);

                    if (rawNormal != null)
                    {
                        processedNormal = normalCaptureController.ProcessNormalFrame(
                            rawNormal, cropBounds, processedFrame, imageProcessor);
                        Destroy(rawNormal);
                    }
                }
            }

            // Height map capture (same pose as diffuse)
            Texture2D processedHeight = null;
            if (IsHeightCaptureReady)
            {
                Rect cropBounds = imageProcessor.GetContentBounds(rawFrame);
                if (cropBounds.width > 0 && cropBounds.height > 0)
                {
                    cropBounds = PadBounds(cropBounds, 2, rawFrame.width, rawFrame.height);

                    heightCaptureController.PrepareForCapture(renderCapture);
                    Texture2D rawHeight = heightCaptureController.CaptureHeightFrame(renderCapture);
                    heightCaptureController.RestoreAfterCapture(renderCapture);

                    if (rawHeight != null)
                    {
                        processedHeight = heightCaptureController.ProcessHeightFrame(
                            rawHeight, cropBounds, processedFrame, imageProcessor);
                        Destroy(rawHeight);
                    }
                }
            }

            // Create output directory
            string outputDir = equipConfig.GetResolvedOutputPath();
            Directory.CreateDirectory(outputDir);

            // Save the equipment paperdoll sprite
            string outputPath = Path.Combine(outputDir, $"{bodyVariantKey}.png");
            byte[] pngData = processedFrame.EncodeToPNG();
            WriteFileWithRetry(outputPath, pngData);

            // Save equipment paperdoll normal map
            if (processedNormal != null)
            {
                string normalPath = Path.Combine(outputDir, $"{bodyVariantKey}_normal.png");
                byte[] normalPngData = processedNormal.EncodeToPNG();
                WriteFileWithRetry(normalPath, normalPngData);
                Destroy(processedNormal);
            }

            // Save equipment paperdoll height map
            if (processedHeight != null)
            {
                string heightPath = Path.Combine(outputDir, $"{bodyVariantKey}_height.png");
                byte[] heightPngData = processedHeight.EncodeToPNG();
                WriteFileWithRetry(heightPath, heightPngData);
                Destroy(processedHeight);
            }

            // Cleanup
            Destroy(rawFrame);
            Destroy(processedFrame);

            if (memoryManager != null)
                memoryManager.Cleanup();

            UpdateStatus($"Equipment paperdoll generated: {equipConfig.EquipmentId}/{bodyVariantKey}");
            isProcessing = false;
            OnProcessingComplete?.Invoke();
        }

        /// <summary>
        /// Generate equipment paperdoll sprites for all 24 body variants.
        /// </summary>
        private IEnumerator GenerateAllEquipmentPaperdollSprites(Action<int, int, string> onProgress = null)
        {
            var equipConfig = config.EquipmentPaperdoll;
            var races = new[] { Race.Human, Race.Elf, Race.Orc, Race.Undead };
            var bodyTypes = new[] { BodyType.Male, BodyType.Female, BodyType.MaleSkinny, BodyType.FemaleSkinny, BodyType.MaleFat, BodyType.FemaleFat };

            int total = races.Length * bodyTypes.Length;
            int current = 0;

            // Store original selection
            var originalRace = config.SelectedRace;
            var originalBodyType = config.SelectedBodyType;

            foreach (var race in races)
            {
                foreach (var bodyType in bodyTypes)
                {
                    current++;
                    string variantKey = GetPaperdollBodyVariantKey(race, bodyType);

                    onProgress?.Invoke(current, total, variantKey);

                    // Update config to use this race/body type
                    config.SelectedRace = race;
                    config.SelectedBodyType = bodyType;

                    // Generate for this variant
                    yield return GenerateEquipmentPaperdollSprite(variantKey);

                    // Brief pause between variants
                    yield return null;
                }
            }

            // Restore original selection
            config.SelectedRace = originalRace;
            config.SelectedBodyType = originalBodyType;

            // Generate equipment metadata
            GenerateEquipmentMetadata(equipConfig);

        }

        /// <summary>
        /// Generate metadata.json for the equipment item.
        /// </summary>
        private void GenerateEquipmentMetadata(EquipmentPaperdollConfig equipConfig)
        {
            var metadata = new EquipmentPaperdollMetadata
            {
                id = equipConfig.EquipmentId,
                displayName = equipConfig.DisplayName,
                layer = equipConfig.Layer,
                generator = "SpriteGenerationPipeline.EquipmentPaperdoll",
                generatedAt = DateTime.UtcNow.ToString("o")
            };

            metadata.InitializeAllVariants("paperdoll");

            string metadataPath = Path.Combine(equipConfig.GetEquipmentDirectory(), "metadata.json");
            string json = metadata.ToJson();
            File.WriteAllText(metadataPath, json);

        }

        #endregion

        /// <summary>
        /// Stop generation process
        /// </summary>
        public void StopGeneration()
        {
            if (isProcessing)
            {
                StopAllCoroutines();
                isProcessing = false;
                UpdateStatus("Generation stopped by user");

                // Reset renderer visibility to default state so all parts are visible again
                // This prevents the issue where stopping mid-render leaves only some parts enabled
                if (maskRenderer != null && maskRenderer.IsInitialized)
                {
                    maskRenderer.ResetToDefault();
                }

                if (animationSync != null && animationSync.IsInitialized)
                {
                    animationSync.ResetToTPose();
                }
            }
        }

        // Public properties
        public bool IsProcessing => isProcessing;
        public string CurrentStatus => currentStatus;
        public float ProgressPercentage => progressPercentage;
    }

    /// <summary>
    /// Direction enumeration for 8-directional sprites
    /// </summary>
    public enum Direction
    {
        South = 0,
        SouthWest = 1,
        West = 2,
        NorthWest = 3,
        North = 4,
        NorthEast = 5,
        East = 6,
        SouthEast = 7
    }

    #region Item Metadata JSON Classes

    /// <summary>
    /// Item metadata structure for JSON serialization.
    /// Matches existing static item JSON format.
    /// </summary>
    [System.Serializable]
    public class ItemMetadataJson
    {
        public List<string> flags;
        public string name;
        public string itemId;
        public int offsetX;
        public int offsetY;
        public int weight;
        public int height;
        public int lightIndex;
        public int animID;
        public int hue;
        public int layer;
        public int count;
        public ItemPropertiesJson properties;
        public string type;
        public string description;
    }

    /// <summary>
    /// Item properties for JSON serialization.
    /// </summary>
    [System.Serializable]
    public class ItemPropertiesJson
    {
        public bool hoverOver;
        public bool unused28;
        public bool wet;
        public bool partialHue;
        public bool weapon;
        public bool unused32;
        public bool unused29;
        public bool roof;
        public bool impassable;
        public bool unused16;
        public bool armor;
        public bool unused31;
        public bool unused25;
        public bool unused11;
        public bool window;
        public bool unused21;
        public bool artUsed;
        public bool unknown1;
        public bool unused8;
        public bool articleA;
        public bool background;
        public bool unused24;
        public bool useNewArt;
        public bool wall;
        public bool unused17;
        public bool unused10;
        public bool unused26;
        public bool stairRight;
        public bool unused12;
        public bool playAnimOnce;
        public bool unused19;
        public bool articleThe;
        public bool container;
        public bool lightSource;
        public bool noDiagonal;
        public bool surface;
        public bool articleAn;
        public bool unused13;
        public bool unused14;
        public bool multiMovable;
        public bool pixelBleed;
        public bool unused27;
        public bool animation;
        public bool transparent;
        public bool door;
        public bool wearable;
        public bool unused22;
        public bool foliage;
        public bool unused18;
        public bool noShadow;
        public bool generic;
        public bool stairBack;
        public bool unused20;
        public bool alphaBlend;
        public bool bridge;
        public bool unused15;
        public bool unused30;
        public bool translucent;
        public bool unused23;
        public bool damaging;
        public bool noShoot;
        public bool noHouse;
        public bool map;
    }

    /// <summary>
    /// Paperdoll body sprite metadata for JSON serialization.
    /// Used for base body sprites (naked character).
    /// </summary>
    [System.Serializable]
    public class PaperdollMetadata
    {
        public string bodyVariant;
        public int width;
        public int height;
        public string generator;
        public string generatedAt;
    }

    /// <summary>
    /// Equipment paperdoll metadata for JSON serialization.
    /// Contains paths to all 24 body variant sprites for an equipment item.
    /// </summary>
    [System.Serializable]
    public class EquipmentPaperdollMetadata
    {
        public string id;
        public string displayName;
        public string layer;
        public Dictionary<string, string> paperdoll;
        public string fallback;
        public string generator;
        public string generatedAt;

        public EquipmentPaperdollMetadata()
        {
            paperdoll = new Dictionary<string, string>();
        }

        /// <summary>
        /// Initialize with all 24 body variant paths.
        /// </summary>
        public void InitializeAllVariants(string paperdollDir)
        {
            var races = new[] { "human", "elf", "orc", "undead" };
            var genders = new[] { "male", "female" };
            var bodyTypes = new[] { "slim", "fit", "fat" };

            foreach (var race in races)
            {
                foreach (var gender in genders)
                {
                    foreach (var bodyType in bodyTypes)
                    {
                        string key = $"{race}_{gender}_{bodyType}";
                        paperdoll[key] = $"{paperdollDir}/{key}.png";
                    }
                }
            }

            fallback = "human_male_fit";
        }

        /// <summary>
        /// Convert to JSON string for serialization.
        /// Unity's JsonUtility doesn't support Dictionary, so we use a custom format.
        /// </summary>
        public string ToJson()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine($"  \"id\": \"{id}\",");
            sb.AppendLine($"  \"displayName\": \"{displayName}\",");
            sb.AppendLine($"  \"layer\": \"{layer}\",");
            sb.AppendLine("  \"paperdoll\": {");

            int count = 0;
            foreach (var kvp in paperdoll)
            {
                count++;
                string comma = count < paperdoll.Count ? "," : "";
                sb.AppendLine($"    \"{kvp.Key}\": \"{kvp.Value}\"{comma}");
            }

            sb.AppendLine("  },");
            sb.AppendLine($"  \"fallback\": \"{fallback}\",");
            sb.AppendLine($"  \"generator\": \"{generator}\",");
            sb.AppendLine($"  \"generatedAt\": \"{generatedAt}\"");
            sb.AppendLine("}");

            return sb.ToString();
        }
    }

    /// <summary>
    /// Manifest of all generated paperdoll body sprites.
    /// </summary>
    [System.Serializable]
    public class PaperdollManifest
    {
        public string version;
        public int totalVariants;
        public List<string> bodyVariants;
        public string basePath;
        public string generator;
        public string generatedAt;

        public PaperdollManifest()
        {
            version = "1.0";
            bodyVariants = new List<string>();
        }

        /// <summary>
        /// Initialize with all 24 body variant keys.
        /// </summary>
        public void InitializeAllVariants()
        {
            var races = new[] { "human", "elf", "orc", "undead" };
            var genders = new[] { "male", "female" };
            var bodyTypes = new[] { "slim", "fit", "fat" };

            bodyVariants.Clear();
            foreach (var race in races)
            {
                foreach (var gender in genders)
                {
                    foreach (var bodyType in bodyTypes)
                    {
                        bodyVariants.Add($"{race}_{gender}_{bodyType}");
                    }
                }
            }
            totalVariants = bodyVariants.Count;
        }
    }

    #endregion
}