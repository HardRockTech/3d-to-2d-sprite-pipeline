using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using SpriteGeneration.Configuration;

namespace SpriteGeneration.Rendering
{
    /// <summary>
    /// Handles capturing rendered frames to textures with dynamic resolution support
    /// </summary>
    public class RenderCapture : MonoBehaviour
    {
        [Header("Settings")]
        [SerializeField] private int captureResolution = 512;
        [SerializeField] private TextureFormat textureFormat = TextureFormat.RGBA32;
        [SerializeField] private bool useAntiAliasing = false;
        [SerializeField] private bool useDynamicResolution = true;

        [Header("Render Texture Pool")]
        [SerializeField] private int poolSize = 32;

        [Header("Pixelation")]
        [SerializeField] private bool enablePixelation = false;
        [SerializeField] private float pixelBlockSize = 4f;
        [SerializeField] private float colorLevels = 0f;

        private Camera renderCamera;
        private CameraController cameraController;
        private RenderTexture currentRenderTexture;
        private Stack<RenderTexture> renderTexturePool;
        private PixelationRenderFeature _pixelationFeature;

        /// <summary>
        /// Initialize render capture system
        /// </summary>
        public void Initialize(int resolution)
        {
            captureResolution = resolution;
            renderTexturePool = new Stack<RenderTexture>();

            // Find camera controller for dynamic resolution
            cameraController = GetComponent<CameraController>();

            // Find or create render camera
            renderCamera = cameraController?.GetRenderCamera();
            if (renderCamera == null)
            {
                renderCamera = Camera.main;
            }

            if (renderCamera == null)
            {
                Debug.LogError("No render camera found!");
                return;
            }

            // Use dynamic resolution if camera controller is available
            if (useDynamicResolution && cameraController != null)
            {
                captureResolution = cameraController.CalculatedRenderResolution;
            }

            // Create initial render texture
            SetupRenderTexture();

        }

        /// <summary>
        /// Setup render texture for capturing
        /// </summary>
        private void SetupRenderTexture()
        {
            // Get dynamic resolution if available
            if (useDynamicResolution && cameraController != null)
            {
                int dynamicResolution = cameraController.CalculatedRenderResolution;
                if (dynamicResolution != captureResolution)
                {
                    captureResolution = dynamicResolution;
                }
            }

            currentRenderTexture = GetPooledRenderTexture();
            renderCamera.targetTexture = currentRenderTexture;
        }

        /// <summary>
        /// Get a render texture from the pool or create a new one
        /// </summary>
        private RenderTexture GetPooledRenderTexture()
        {
            if (renderTexturePool != null && renderTexturePool.Count > 0)
            {
                var rt = renderTexturePool.Pop();
                if (rt != null && rt.width == captureResolution && rt.height == captureResolution)
                {
                    return rt;
                }
                rt.Release();
            }

            // Create new render texture
            RenderTexture newRT = new RenderTexture(
                captureResolution,
                captureResolution,
                24, // Depth buffer
                RenderTextureFormat.ARGB32
            );

            newRT.antiAliasing = useAntiAliasing ? 2 : 1;
            newRT.filterMode = FilterMode.Point; // Pixel-perfect rendering for chunky pixels
            newRT.wrapMode = TextureWrapMode.Clamp;
            newRT.Create();

            return newRT;
        }

        /// <summary>
        /// Return a render texture to the pool
        /// </summary>
        private void ReturnToPool(RenderTexture rt)
        {
            if (rt != null && renderTexturePool != null && renderTexturePool.Count < poolSize)
            {
                renderTexturePool.Push(rt);
            }
            else
            {
                rt?.Release();
            }
        }

        /// <summary>
        /// Capture the current frame to a Texture2D
        /// </summary>
        public Texture2D CaptureFrame()
        {
            if (renderCamera == null || currentRenderTexture == null)
            {
                Debug.LogError("Camera or render texture not initialized!");
                return null;
            }

            // Check if resolution needs updating
            if (useDynamicResolution && cameraController != null)
            {
                int dynamicResolution = cameraController.CalculatedRenderResolution;
                if (dynamicResolution != captureResolution)
                {
                    SetupRenderTexture();
                }
            }

            // CRITICAL: Ensure targetTexture is set right before render
            // This prevents any race conditions where targetTexture might have been cleared
            renderCamera.targetTexture = currentRenderTexture;

            // Ensure camera has URP additional data configured properly for rendering
            EnsureURPCameraConfiguration(renderCamera);

            // Render the camera - in URP this should work if camera is configured correctly
            renderCamera.Render();

            // Save current active render texture
            RenderTexture previousActive = RenderTexture.active;

            // Set our render texture as active
            RenderTexture.active = currentRenderTexture;

            // Create a new Texture2D and read pixels from render texture
            Texture2D capturedTexture = new Texture2D(
                captureResolution,
                captureResolution,
                textureFormat,
                false // No mipmaps
            );

            capturedTexture.ReadPixels(
                new Rect(0, 0, captureResolution, captureResolution),
                0, 0
            );

            capturedTexture.Apply();

            // Restore previous active render texture
            RenderTexture.active = previousActive;

            return capturedTexture;
        }

        /// <summary>
        /// Read the current contents of the render texture without calling Camera.Render().
        /// Use this after WaitForEndOfFrame() when Unity has already rendered to the RenderTexture
        /// through its normal pipeline. This is more reliable for URP particle rendering.
        /// </summary>
        public Texture2D ReadRenderTexture()
        {
            if (currentRenderTexture == null)
            {
                Debug.LogError("RenderCapture: No render texture to read!");
                return null;
            }

            // Save current active render texture
            RenderTexture previousActive = RenderTexture.active;

            // Set our render texture as active
            RenderTexture.active = currentRenderTexture;

            // Create a new Texture2D and read pixels from render texture
            Texture2D capturedTexture = new Texture2D(
                captureResolution,
                captureResolution,
                textureFormat,
                false // No mipmaps
            );

            capturedTexture.ReadPixels(
                new Rect(0, 0, captureResolution, captureResolution),
                0, 0
            );

            capturedTexture.Apply();

            // Restore previous active render texture
            RenderTexture.active = previousActive;

            return capturedTexture;
        }

        /// <summary>
        /// Capture frame with specific resolution (overrides dynamic resolution)
        /// </summary>
        public Texture2D CaptureFrameWithResolution(int resolution)
        {
            int originalResolution = captureResolution;
            bool originalDynamic = useDynamicResolution;

            useDynamicResolution = false;
            captureResolution = resolution;
            SetupRenderTexture();

            Texture2D result = CaptureFrame();

            // Restore original settings
            captureResolution = originalResolution;
            useDynamicResolution = originalDynamic;
            SetupRenderTexture();

            return result;
        }

        /// <summary>
        /// Capture frame to existing texture (reduces memory allocation)
        /// </summary>
        public bool CaptureFrameToTexture(ref Texture2D targetTexture)
        {
            if (renderCamera == null || currentRenderTexture == null)
            {
                Debug.LogError("Camera or render texture not initialized!");
                return false;
            }

            // Check if resolution needs updating
            if (useDynamicResolution && cameraController != null)
            {
                int dynamicResolution = cameraController.CalculatedRenderResolution;
                if (dynamicResolution != captureResolution)
                {
                    SetupRenderTexture();
                }
            }

            if (targetTexture == null ||
                targetTexture.width != captureResolution ||
                targetTexture.height != captureResolution)
            {
                // Create or recreate texture if size doesn't match
                targetTexture = new Texture2D(
                    captureResolution,
                    captureResolution,
                    textureFormat,
                    false
                );
            }

            // Render the camera
            renderCamera.Render();

            // Save current active render texture
            RenderTexture previousActive = RenderTexture.active;

            // Set our render texture as active
            RenderTexture.active = currentRenderTexture;

            // Read pixels from render texture
            targetTexture.ReadPixels(
                new Rect(0, 0, captureResolution, captureResolution),
                0, 0
            );

            targetTexture.Apply();

            // Restore previous active render texture
            RenderTexture.active = previousActive;

            return true;
        }

        /// <summary>
        /// Set camera for rendering
        /// </summary>
        public void SetRenderCamera(Camera camera)
        {
            renderCamera = camera;
            if (camera != null && currentRenderTexture != null)
            {
                camera.targetTexture = currentRenderTexture;
            }
        }

        /// <summary>
        /// Set capture resolution (disables dynamic resolution)
        /// </summary>
        public void SetResolution(int resolution)
        {
            if (resolution != captureResolution)
            {
                useDynamicResolution = false;
                captureResolution = resolution;
                SetupRenderTexture();
            }
        }

        /// <summary>
        /// Enable or disable dynamic resolution
        /// </summary>
        public void SetDynamicResolution(bool enabled)
        {
            useDynamicResolution = enabled;
            if (enabled && cameraController != null)
            {
                SetupRenderTexture();
            }
        }

        /// <summary>
        /// Set anti-aliasing
        /// </summary>
        public void SetAntiAliasing(bool enabled)
        {
            if (useAntiAliasing != enabled)
            {
                useAntiAliasing = enabled;
                SetupRenderTexture();
            }
        }

        /// <summary>
        /// Clear render texture
        /// </summary>
        public void ClearRenderTexture()
        {
            if (currentRenderTexture != null)
            {
                RenderTexture previousActive = RenderTexture.active;
                RenderTexture.active = currentRenderTexture;
                GL.Clear(true, true, new Color(0, 0, 0, 0));
                RenderTexture.active = previousActive;
            }
        }

        /// <summary>
        /// Cleanup resources
        /// </summary>
        public void Cleanup()
        {
            // Release current render texture
            if (currentRenderTexture != null)
            {
                if (renderCamera != null)
                {
                    renderCamera.targetTexture = null;
                }
                currentRenderTexture.Release();
                currentRenderTexture = null;
            }

            // Clear pool
            if (renderTexturePool != null)
            {
                while (renderTexturePool.Count > 0)
                {
                    var rt = renderTexturePool.Pop();
                    rt?.Release();
                }
            }
        }

        /// <summary>
        /// Get current render texture
        /// </summary>
        public RenderTexture GetRenderTexture()
        {
            return currentRenderTexture;
        }

        /// <summary>
        /// Get current capture resolution
        /// </summary>
        public int GetCaptureResolution()
        {
            if (useDynamicResolution && cameraController != null)
            {
                return cameraController.CalculatedRenderResolution;
            }
            return captureResolution;
        }

        #region Parallel Capture Support

        /// <summary>
        /// Capture a frame using a specific camera (not the default render camera).
        /// Used for parallel capture where multiple cameras render simultaneously.
        /// The caller provides the camera; a pooled RenderTexture is used for the capture.
        /// </summary>
        public Texture2D CaptureWithCamera(Camera camera)
        {
            if (camera == null)
            {
                Debug.LogError("RenderCapture.CaptureWithCamera: Camera is null!");
                return null;
            }

            // Get or create a render texture for this capture
            RenderTexture rt = GetPooledRenderTexture();

            // Assign RT to camera, render, read back
            camera.targetTexture = rt;
            camera.Render();

            RenderTexture previousActive = RenderTexture.active;
            RenderTexture.active = rt;

            Texture2D captured = new Texture2D(
                captureResolution, captureResolution,
                textureFormat, false
            );
            captured.ReadPixels(new Rect(0, 0, captureResolution, captureResolution), 0, 0);
            captured.Apply();

            RenderTexture.active = previousActive;

            // Detach and return RT to pool
            camera.targetTexture = null;
            ReturnToPool(rt);

            return captured;
        }

        #endregion

        #region Async GPU Readback

        /// <summary>
        /// Holds state for an in-flight async GPU readback request.
        /// </summary>
        public struct PendingReadback
        {
            public AsyncGPUReadbackRequest Request;
            public RenderTexture SourceRT;
            public int Width;
            public int Height;
            public bool IsValid;
        }

        /// <summary>
        /// Renders a camera into a pooled RT and issues an async GPU readback request.
        /// Does NOT block — the GPU work is queued and the request can be completed later.
        /// </summary>
        public PendingReadback RenderAndRequestReadback(Camera camera)
        {
            if (camera == null)
            {
                Debug.LogError("RenderCapture.RenderAndRequestReadback: Camera is null!");
                return default;
            }

            RenderTexture rt = GetPooledRenderTexture();
            camera.targetTexture = rt;
            camera.Render();
            camera.targetTexture = null;

            var request = AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBA32);

            return new PendingReadback
            {
                Request = request,
                SourceRT = rt,
                Width = rt.width,
                Height = rt.height,
                IsValid = true
            };
        }

        /// <summary>
        /// Completes a pending async readback, returning the pixel data as a Texture2D.
        /// Should be called after a yield (so the GPU has had time to finish).
        /// Returns the RT to the pool.
        /// </summary>
        public Texture2D CompletePendingReadback(ref PendingReadback pending)
        {
            if (!pending.IsValid)
            {
                Debug.LogError("RenderCapture.CompletePendingReadback: Invalid pending readback!");
                return null;
            }

            pending.Request.WaitForCompletion();

            if (pending.Request.hasError)
            {
                Debug.LogError("RenderCapture.CompletePendingReadback: Async readback failed!");
                ReturnToPool(pending.SourceRT);
                pending.IsValid = false;
                return null;
            }

            NativeArray<byte> data = pending.Request.GetData<byte>();

            Texture2D texture = new Texture2D(
                pending.Width, pending.Height,
                TextureFormat.RGBA32, false
            );
            texture.SetPixelData(data, 0);
            texture.Apply(false, false);

            ReturnToPool(pending.SourceRT);
            pending.IsValid = false;

            return texture;
        }

        #endregion

        /// <summary>
        /// Ensure the camera has proper URP configuration for rendering particles to RenderTexture
        /// </summary>
        private void EnsureURPCameraConfiguration(Camera camera)
        {
            if (camera == null) return;

            // Get or add UniversalAdditionalCameraData component
            var urpCameraData = camera.GetComponent<UniversalAdditionalCameraData>();
            if (urpCameraData == null)
            {
                urpCameraData = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            }

            // Configure as a Base camera (not Overlay)
            urpCameraData.renderType = CameraRenderType.Base;

            // Ensure post-processing is disabled for clean sprite capture
            urpCameraData.renderPostProcessing = false;

            // Enable depth texture for particles that need it (soft particles)
            urpCameraData.requiresDepthTexture = true;

            // Enable opaque texture for any effects that need it
            urpCameraData.requiresColorTexture = false;

            // Set anti-aliasing mode to none for pixel-perfect sprites
            urpCameraData.antialiasing = AntialiasingMode.None;

            // URP camera configuration applied silently (called every CaptureFrame)
        }

        #region Pixelation Feature Control

        /// <summary>
        /// Find and cache the PixelationRenderFeature from the URP renderer.
        /// Returns null if not found.
        /// </summary>
        private PixelationRenderFeature FindPixelationFeature()
        {
            if (_pixelationFeature != null)
                return _pixelationFeature;

            // Get the current URP asset
            var urpAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urpAsset == null)
            {
                Debug.LogWarning("RenderCapture: No URP asset found in graphics settings");
                return null;
            }

            // Access the renderer data through reflection (URP doesn't expose this directly)
            // Note: This is a workaround; in production you might want to cache the renderer data reference
            var rendererDataListField = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

            if (rendererDataListField == null)
            {
                Debug.LogWarning("RenderCapture: Could not access URP renderer data list");
                return null;
            }

            var rendererDataList = rendererDataListField.GetValue(urpAsset) as ScriptableRendererData[];
            if (rendererDataList == null || rendererDataList.Length == 0)
            {
                Debug.LogWarning("RenderCapture: No renderer data found in URP asset");
                return null;
            }

            // Search for PixelationRenderFeature in all renderers
            foreach (var rendererData in rendererDataList)
            {
                if (rendererData == null) continue;

                foreach (var feature in rendererData.rendererFeatures)
                {
                    if (feature is PixelationRenderFeature pixelationFeature)
                    {
                        _pixelationFeature = pixelationFeature;
                        return _pixelationFeature;
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Configure pixelation settings from VFXRenderSettings
        /// </summary>
        public void ConfigurePixelation(VFXRenderSettings settings)
        {
            if (settings == null) return;

            enablePixelation = settings.EnablePixelation;
            pixelBlockSize = settings.PixelBlockSize;
            colorLevels = settings.ColorLevels;

            ApplyPixelationSettings();
        }

        /// <summary>
        /// Enable or disable the pixelation render feature
        /// </summary>
        public void SetPixelationEnabled(bool enabled)
        {
            enablePixelation = enabled;
            ApplyPixelationSettings();
        }

        /// <summary>
        /// Set the pixel block size for pixelation
        /// </summary>
        public void SetPixelBlockSize(float blockSize)
        {
            pixelBlockSize = Mathf.Max(1f, blockSize);
            ApplyPixelationSettings();
        }

        /// <summary>
        /// Set the color quantization levels
        /// </summary>
        public void SetColorLevels(float levels)
        {
            colorLevels = Mathf.Max(0f, levels);
            ApplyPixelationSettings();
        }

        /// <summary>
        /// Apply current pixelation settings to the render feature
        /// </summary>
        private void ApplyPixelationSettings()
        {
            var feature = FindPixelationFeature();
            if (feature == null)
            {
                if (enablePixelation)
                {
                    Debug.LogWarning("RenderCapture: Cannot apply pixelation settings - PixelationRenderFeature not found. " +
                                   "Add it to your URP Renderer Asset.");
                }
                return;
            }

            feature.IsEnabled = enablePixelation;
            feature.BlockSize = pixelBlockSize;
            feature.ColorLevels = colorLevels;

        }

        /// <summary>
        /// Get current pixelation state
        /// </summary>
        public bool IsPixelationEnabled => enablePixelation;

        /// <summary>
        /// Get current pixel block size
        /// </summary>
        public float PixelBlockSize => pixelBlockSize;

        /// <summary>
        /// Get current color levels
        /// </summary>
        public float PixelationColorLevels => colorLevels;

        #endregion

        private void OnDestroy()
        {
            Cleanup();
        }
    }
}