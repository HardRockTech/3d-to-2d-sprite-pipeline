using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SpriteGeneration.Rendering
{
    /// <summary>
    /// URP Render Feature that applies real-time pixelation to VFX effects.
    /// This allows previewing the final pixelated look during development
    /// and integrates with the sprite capture pipeline.
    /// </summary>
    public class PixelationRenderFeature : ScriptableRendererFeature
    {
        [System.Serializable]
        public class PixelationSettings
        {
            [Tooltip("Enable the pixelation effect")]
            public bool enabled = true;

            [Tooltip("When to apply the pixelation in the render pipeline")]
            public RenderPassEvent renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;

            [Tooltip("Size of pixel blocks (e.g., 4 = 4x4 pixel blocks)")]
            [Range(1f, 16f)]
            public float blockSize = 4f;

            [Tooltip("Number of color levels per channel (0 = no quantization, 16 = retro look)")]
            [Range(0f, 64f)]
            public float colorLevels = 0f;

            [Tooltip("Material using the PixelationEffect shader")]
            public Material pixelationMaterial;
        }

        public PixelationSettings settings = new PixelationSettings();
        private PixelationRenderPass _pass;

        /// <summary>
        /// Public access to enable/disable the feature at runtime
        /// </summary>
        public bool IsEnabled
        {
            get => settings.enabled;
            set => settings.enabled = value;
        }

        /// <summary>
        /// Public access to block size for runtime adjustment
        /// </summary>
        public float BlockSize
        {
            get => settings.blockSize;
            set => settings.blockSize = Mathf.Max(1f, value);
        }

        /// <summary>
        /// Public access to color levels for runtime adjustment
        /// </summary>
        public float ColorLevels
        {
            get => settings.colorLevels;
            set => settings.colorLevels = Mathf.Max(0f, value);
        }

        public override void Create()
        {
            _pass = new PixelationRenderPass(settings);
            _pass.renderPassEvent = settings.renderPassEvent;
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (!settings.enabled)
                return;

            if (settings.pixelationMaterial == null)
            {
                Debug.LogWarning("PixelationRenderFeature: No pixelation material assigned. Please assign a material using the Hidden/PixelationEffect shader.");
                return;
            }

            // Skip for scene view cameras if desired (uncomment to enable)
            // if (renderingData.cameraData.cameraType == CameraType.SceneView)
            //     return;

            renderer.EnqueuePass(_pass);
        }

        protected override void Dispose(bool disposing)
        {
            _pass?.Cleanup();
        }
    }

    /// <summary>
    /// Render pass that applies the pixelation effect using command buffer blitting.
    /// </summary>
    public class PixelationRenderPass : ScriptableRenderPass
    {
        private readonly PixelationRenderFeature.PixelationSettings _settings;
        private RTHandle _tempRT;
        private const string ProfilerTag = "Pixelation Pass";

        // Shader property IDs (cached for performance)
        private static readonly int BlockSizeId = Shader.PropertyToID("_BlockSize");
        private static readonly int ColorLevelsId = Shader.PropertyToID("_ColorLevels");

        public PixelationRenderPass(PixelationRenderFeature.PixelationSettings settings)
        {
            _settings = settings;
            profilingSampler = new ProfilingSampler(ProfilerTag);
        }

        public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
        {
            var descriptor = renderingData.cameraData.cameraTargetDescriptor;
            descriptor.depthBufferBits = 0; // No depth needed for post-process
            descriptor.msaaSamples = 1; // No MSAA for temp RT

            RenderingUtils.ReAllocateIfNeeded(ref _tempRT, descriptor, FilterMode.Point, TextureWrapMode.Clamp, name: "_PixelationTempRT");
        }

        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
        {
            if (_settings.pixelationMaterial == null)
                return;

            // Skip if block size is 1 (no pixelation)
            if (_settings.blockSize <= 1f)
                return;

            var cmd = CommandBufferPool.Get(ProfilerTag);

            using (new ProfilingScope(cmd, profilingSampler))
            {
                // Get the camera color target
                var source = renderingData.cameraData.renderer.cameraColorTargetHandle;

                // Set shader parameters
                _settings.pixelationMaterial.SetFloat(BlockSizeId, _settings.blockSize);
                _settings.pixelationMaterial.SetFloat(ColorLevelsId, _settings.colorLevels);

                // Blit source to temp with pixelation effect
                Blitter.BlitCameraTexture(cmd, source, _tempRT, _settings.pixelationMaterial, 0);

                // Blit temp back to source
                Blitter.BlitCameraTexture(cmd, _tempRT, source);
            }

            context.ExecuteCommandBuffer(cmd);
            CommandBufferPool.Release(cmd);
        }

        public void Cleanup()
        {
            _tempRT?.Release();
            _tempRT = null;
        }

        public override void OnCameraCleanup(CommandBuffer cmd)
        {
            // RTHandle cleanup is handled in Cleanup() to allow reuse across frames
        }
    }
}
