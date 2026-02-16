using UnityEngine;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using SpriteGeneration.Rendering;
using SpriteGeneration.Processing;

namespace SpriteGeneration.SpellEffects
{
    /// <summary>
    /// DEPRECATED: Use SpriteGenerationPipeline with Mode = VFX instead.
    /// Main pipeline for rendering spell effect sprites.
    /// Orchestrates VFX playback, frame capture, and export.
    /// </summary>
    [System.Obsolete("Use SpriteGeneration.Core.SpriteGenerationPipeline with GenerationMode.VFX instead. This class will be removed in a future version.")]
    public class SpellEffectPipeline : MonoBehaviour
    {
        [Header("Core Components")]
        [SerializeField] private VFXPlaybackController vfxController;
        [SerializeField] private Camera renderCamera;

        [Header("Processing Components (Optional)")]
        [SerializeField] private ImageProcessor imageProcessor;
        [SerializeField] private UOTiffConverter tiffConverter;

        [Header("Configuration")]
        [SerializeField] private SpellEffectConfig config;

        [Header("Runtime Status")]
        [SerializeField] private bool isProcessing = false;
        [SerializeField] private string currentStatus = "Idle";
        [SerializeField] private float progressPercentage = 0f;
        [SerializeField] private int framesRendered = 0;
        [SerializeField] private int totalFrames = 0;

        // Events
        public event Action<string> OnStatusChanged;
        public event Action<float> OnProgressChanged;
        public event Action OnProcessingComplete;
        public event Action<string> OnError;

        // Direction rotations (matching character pipeline)
        private readonly float[] directionRotations = { 0f, 45f, 90f, 135f, 180f, 225f, 270f, 315f };

        // Render texture for capturing
        private RenderTexture captureRenderTexture;

        /// <summary>
        /// Current processing state
        /// </summary>
        public bool IsProcessing => isProcessing;

        /// <summary>
        /// Current status message
        /// </summary>
        public string CurrentStatus => currentStatus;

        /// <summary>
        /// Progress percentage (0-100)
        /// </summary>
        public float Progress => progressPercentage;

        /// <summary>
        /// Current configuration
        /// </summary>
        public SpellEffectConfig Config
        {
            get => config;
            set => config = value;
        }

        private void Awake()
        {
            InitializeComponents();
        }

        /// <summary>
        /// Initialize pipeline components
        /// </summary>
        public void InitializeComponents()
        {
            if (vfxController == null)
                vfxController = GetComponent<VFXPlaybackController>();

            if (vfxController == null)
                vfxController = gameObject.AddComponent<VFXPlaybackController>();

            if (renderCamera == null)
                renderCamera = Camera.main;

            if (imageProcessor == null)
                imageProcessor = GetComponent<ImageProcessor>();

            if (tiffConverter == null)
                tiffConverter = GetComponent<UOTiffConverter>();
        }

        /// <summary>
        /// Start the spell effect generation process
        /// </summary>
        public void StartGeneration()
        {
            if (isProcessing)
            {
                Debug.LogWarning("SpellEffectPipeline: Generation already in progress!");
                return;
            }

            StartCoroutine(GenerateAllFrames());
        }

        /// <summary>
        /// Stop the current generation process
        /// </summary>
        public void StopGeneration()
        {
            if (isProcessing)
            {
                StopAllCoroutines();
                Cleanup();
                isProcessing = false;
                UpdateStatus("Generation cancelled");
            }
        }

        /// <summary>
        /// Main generation coroutine
        /// </summary>
        private IEnumerator GenerateAllFrames()
        {
            isProcessing = true;
            progressPercentage = 0;
            framesRendered = 0;

            UpdateStatus("Initializing spell effect pipeline...");

            // Validate configuration
            if (config == null)
            {
                ReportError("No configuration assigned!");
                yield break;
            }

            if (!config.Validate(out string validationError))
            {
                ReportError($"Configuration validation failed: {validationError}");
                yield break;
            }

            // Calculate total frames
            totalFrames = config.GetTotalFrameCount();
            if (totalFrames == 0)
            {
                ReportError("No frames to render (check action configurations)");
                yield break;
            }

            UpdateStatus($"Preparing to render {totalFrames} frames...");

            // Setup camera
            if (!SetupCamera())
            {
                ReportError("Failed to setup camera!");
                yield break;
            }

            // Create output directory
            string outputDir = config.GetOutputDirectory();
            try
            {
                Directory.CreateDirectory(outputDir);
            }
            catch (Exception e)
            {
                ReportError($"Failed to create output directory: {e.Message}");
                yield break;
            }

            // Spawn the VFX
            vfxController.SpawnEffect(config.vfxPrefab, Vector3.zero, Quaternion.identity);

            if (!vfxController.HasEffect)
            {
                ReportError("Failed to spawn VFX prefab!");
                yield break;
            }

            yield return null; // Let Unity process the instantiation

            // Process each action
            foreach (var action in config.actions)
            {
                if (!action.enabled) continue;

                UpdateStatus($"Rendering action: {action.actionName}");

                // Create action directory
                string actionDir = Path.Combine(outputDir, $"action_{action.actionId}");
                Directory.CreateDirectory(actionDir);

                // Determine directions to render
                int directions = config.renderDirections ? config.directionCount : 1;

                for (int dir = 0; dir < directions; dir++)
                {
                    // Create direction directory
                    string dirDir = Path.Combine(actionDir, $"dir_{dir}");
                    Directory.CreateDirectory(dirDir);

                    // Set rotation for this direction
                    if (config.renderDirections && dir < directionRotations.Length)
                    {
                        vfxController.SetRotation(directionRotations[dir]);
                    }
                    else
                    {
                        vfxController.SetRotation(0);
                    }

                    yield return null;

                    // Render all frames for this action/direction
                    for (int frame = 0; frame < action.frameCount; frame++)
                    {
                        // Calculate simulation time for this frame
                        float frameTime = action.GetFrameTime(frame);

                        // Simulate VFX to this time
                        if (action.restartVFX || frame == 0)
                        {
                            vfxController.SimulateToTime(frameTime);
                        }
                        else
                        {
                            // Incremental simulation
                            float deltaTime = action.GetFrameInterval();
                            vfxController.SimulateStep(deltaTime);
                        }

                        yield return null; // Let particles update

                        // Capture frame
                        Texture2D capturedFrame = CaptureFrame();

                        if (capturedFrame != null)
                        {
                            // Generate filename
                            string frameNum = frame.ToString("D3");
                            string baseName = $"body_{config.bodyId}_action_{action.actionId}_dir_{dir}_frame_{frameNum}";

                            // Save PNG
                            {
                                string pngPath = Path.Combine(dirDir, baseName + ".png");
                                SavePng(capturedFrame, pngPath);
                            }

                            // Generate metadata JSON
                            string jsonPath = Path.Combine(dirDir, baseName + ".json");
                            SaveMetadata(jsonPath, config.bodyId, action.actionId, dir, frame,
                                        capturedFrame.width, capturedFrame.height);

                            // Cleanup
                            DestroyImmediate(capturedFrame);
                        }

                        framesRendered++;
                        progressPercentage = (float)framesRendered / totalFrames * 100f;
                        OnProgressChanged?.Invoke(progressPercentage);

                        // Yield every few frames to keep UI responsive
                        if (framesRendered % 5 == 0)
                        {
                            UpdateStatus($"Rendering: {action.actionName} dir_{dir} frame_{frame} ({progressPercentage:F1}%)");
                            yield return null;
                        }
                    }
                }
            }

            // Cleanup
            Cleanup();

            // Complete
            isProcessing = false;
            progressPercentage = 100f;
            UpdateStatus($"Complete! Rendered {framesRendered} frames to {outputDir}");

            OnProcessingComplete?.Invoke();

        }

        /// <summary>
        /// Setup the render camera for capturing
        /// </summary>
        private bool SetupCamera()
        {
            if (renderCamera == null)
            {
                renderCamera = Camera.main;
                if (renderCamera == null)
                {
                    // Create a camera
                    GameObject camObj = new GameObject("SpellEffectRenderCamera");
                    renderCamera = camObj.AddComponent<Camera>();
                }
            }

            // Configure camera
            renderCamera.orthographic = true;
            renderCamera.orthographicSize = config.orthographicSize;
            renderCamera.clearFlags = CameraClearFlags.SolidColor;
            renderCamera.backgroundColor = config.backgroundColor;
            renderCamera.nearClipPlane = 0.1f;
            renderCamera.farClipPlane = 100f;

            // Position camera
            if (config.useIsometricView)
            {
                renderCamera.transform.position = config.isometricCameraPosition;
                renderCamera.transform.eulerAngles = config.isometricCameraRotation;
            }
            else
            {
                renderCamera.transform.position = config.cameraPosition;
                renderCamera.transform.eulerAngles = config.cameraRotation;
            }

            // Create render texture
            if (captureRenderTexture != null)
            {
                captureRenderTexture.Release();
                DestroyImmediate(captureRenderTexture);
            }

            captureRenderTexture = new RenderTexture(
                config.resolution,
                config.resolution,
                24,
                RenderTextureFormat.ARGB32
            );
            captureRenderTexture.filterMode = FilterMode.Point;
            captureRenderTexture.antiAliasing = 1;
            captureRenderTexture.Create();

            renderCamera.targetTexture = captureRenderTexture;

            return true;
        }

        /// <summary>
        /// Capture a single frame
        /// </summary>
        private Texture2D CaptureFrame()
        {
            if (renderCamera == null || captureRenderTexture == null)
            {
                Debug.LogError("SpellEffectPipeline: Camera or render texture not setup!");
                return null;
            }

            // Render the camera
            renderCamera.Render();

            // Read pixels from render texture
            RenderTexture previousRT = RenderTexture.active;
            RenderTexture.active = captureRenderTexture;

            Texture2D captured = new Texture2D(
                captureRenderTexture.width,
                captureRenderTexture.height,
                TextureFormat.RGBA32,
                false
            );
            captured.ReadPixels(new Rect(0, 0, captureRenderTexture.width, captureRenderTexture.height), 0, 0);
            captured.Apply();

            RenderTexture.active = previousRT;

            return captured;
        }

        /// <summary>
        /// Save texture as PNG
        /// </summary>
        private void SavePng(Texture2D texture, string path)
        {
            try
            {
                byte[] pngData = texture.EncodeToPNG();
                File.WriteAllBytes(path, pngData);
            }
            catch (Exception e)
            {
                Debug.LogError($"SpellEffectPipeline: Failed to save PNG: {e.Message}");
            }
        }

        /// <summary>
        /// Save frame metadata as JSON
        /// </summary>
        private void SaveMetadata(string path, int bodyId, int actionId, int direction, int frame, int width, int height)
        {
            try
            {
                string json = $@"{{
  ""bodyId"": {bodyId},
  ""actionId"": {actionId},
  ""direction"": {direction},
  ""frame"": {frame},
  ""width"": {width},
  ""height"": {height},
  ""offsetX"": 0,
  ""offsetY"": 0,
  ""hasAlpha"": true,
  ""generator"": ""SpellEffectPipeline"",
  ""timestamp"": ""{DateTime.UtcNow:O}""
}}";
                File.WriteAllText(path, json);
            }
            catch (Exception e)
            {
                Debug.LogError($"SpellEffectPipeline: Failed to save metadata: {e.Message}");
            }
        }

        /// <summary>
        /// Cleanup resources
        /// </summary>
        private void Cleanup()
        {
            // Destroy VFX instance
            if (vfxController != null)
            {
                vfxController.DestroyEffect();
            }

            // Release render texture
            if (captureRenderTexture != null)
            {
                if (renderCamera != null)
                {
                    renderCamera.targetTexture = null;
                }
                captureRenderTexture.Release();
                DestroyImmediate(captureRenderTexture);
                captureRenderTexture = null;
            }
        }

        /// <summary>
        /// Update status and fire event
        /// </summary>
        private void UpdateStatus(string status)
        {
            currentStatus = status;
            OnStatusChanged?.Invoke(status);
        }

        /// <summary>
        /// Report an error and stop processing
        /// </summary>
        private void ReportError(string error)
        {
            Debug.LogError($"SpellEffectPipeline Error: {error}");
            OnError?.Invoke(error);
            Cleanup();
            isProcessing = false;
            currentStatus = $"Error: {error}";
        }

        private void OnDestroy()
        {
            Cleanup();
        }

        /// <summary>
        /// Preview the effect in the editor (doesn't render frames, just shows the VFX)
        /// </summary>
        public void PreviewEffect()
        {
            if (config == null || config.vfxPrefab == null)
            {
                Debug.LogWarning("SpellEffectPipeline: No config or VFX prefab assigned for preview");
                return;
            }

            InitializeComponents();
            vfxController.SpawnEffect(config.vfxPrefab, Vector3.zero, Quaternion.identity);
            vfxController.PlayEffect();
        }

        /// <summary>
        /// Stop the preview
        /// </summary>
        public void StopPreview()
        {
            if (vfxController != null)
            {
                vfxController.DestroyEffect();
            }
        }
    }
}
