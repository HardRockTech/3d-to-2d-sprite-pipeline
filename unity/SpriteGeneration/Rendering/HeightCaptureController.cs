using UnityEngine;
using System.Collections.Generic;
using SpriteGeneration.Processing;

namespace SpriteGeneration.Rendering
{
    /// <summary>
    /// Manages the height map capture pass by swapping scene materials
    /// to a world-space height encoding shader, capturing the frame,
    /// then restoring original materials.
    ///
    /// Outputs grayscale height (RGB = surface height) via standard ZWrite shader.
    /// Shadow casting is handled separately by the shadow mask atlas system.
    /// </summary>
    public class HeightCaptureController : MonoBehaviour
    {
        private Material _heightMaterial;
        private Dictionary<Renderer, Material[]> _originalMaterials;
        private bool _wasPixelationEnabled;
        private Color _savedClearColor;
        private Camera _renderCamera;

        /// <summary>
        /// Initialize the height capture system. Call once during pipeline setup.
        /// </summary>
        public void Initialize(Camera renderCamera)
        {
            _renderCamera = renderCamera;

            var shader = Shader.Find("Hidden/SpriteGen/ObjectHeightMap");
            if (shader == null)
            {
                Debug.LogError("HeightCaptureController: Could not find Hidden/SpriteGen/ObjectHeightMap shader. " +
                               "Ensure ObjectHeightMap.shader is in the project.");
                return;
            }

            _heightMaterial = new Material(shader);
            _originalMaterials = new Dictionary<Renderer, Material[]>();
        }

        /// <summary>
        /// Whether the controller was successfully initialized.
        /// </summary>
        public bool IsInitialized => _heightMaterial != null;

        /// <summary>
        /// Prepare the scene for height map capture:
        /// - Cache and replace all renderer materials with the height shader
        /// - Use fixed max height for consistent cross-object encoding
        /// - Disable pixelation (heights need smooth interpolation)
        /// - Set camera clear color to black/transparent
        /// </summary>
        public void PrepareForCapture(RenderCapture renderCapture)
        {
            if (!IsInitialized)
            {
                Debug.LogError("HeightCaptureController: Not initialized");
                return;
            }

            // Cache and replace materials on all active renderers in the scene
            _originalMaterials.Clear();
            var renderers = FindObjectsOfType<Renderer>();

            foreach (var renderer in renderers)
            {
                if (!renderer.gameObject.activeInHierarchy || !renderer.enabled)
                    continue;

                var originalMats = renderer.sharedMaterials;
                _originalMaterials[renderer] = originalMats;

                // Build replacement material array (one height material per slot)
                var heightMats = new Material[originalMats.Length];
                for (int i = 0; i < originalMats.Length; i++)
                {
                    var heightMatInstance = new Material(_heightMaterial);

                    heightMatInstance.SetFloat("_MaxHeight", 20.0f);

                    if (originalMats[i] != null)
                    {
                        // Copy alpha clip properties if the original material has them
                        CopyAlphaClipProperties(originalMats[i], heightMatInstance);
                    }

                    heightMats[i] = heightMatInstance;
                }

                renderer.sharedMaterials = heightMats;
            }

            // Save and disable pixelation — heights must not be pixelated
            _wasPixelationEnabled = renderCapture.IsPixelationEnabled;
            if (_wasPixelationEnabled)
            {
                renderCapture.SetPixelationEnabled(false);
            }

            // Set camera clear color to black with zero alpha
            // This ensures background pixels are zero height and transparent
            if (_renderCamera != null)
            {
                _savedClearColor = _renderCamera.backgroundColor;
                _renderCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            }

        }

        /// <summary>
        /// Capture a grayscale height map frame.
        /// Call this after PrepareForCapture and before RestoreAfterCapture.
        /// </summary>
        public Texture2D CaptureHeightFrame(RenderCapture renderCapture)
        {
            return renderCapture.CaptureFrame();
        }

        /// <summary>
        /// Restore all original materials and settings after height capture.
        /// </summary>
        public void RestoreAfterCapture(RenderCapture renderCapture)
        {
            // Restore original materials
            foreach (var kvp in _originalMaterials)
            {
                if (kvp.Key != null)
                {
                    // Destroy the temporary height material instances
                    var currentMats = kvp.Key.sharedMaterials;
                    foreach (var mat in currentMats)
                    {
                        if (mat != null && mat != _heightMaterial)
                        {
                            Destroy(mat);
                        }
                    }

                    kvp.Key.sharedMaterials = kvp.Value;
                }
            }
            _originalMaterials.Clear();

            // Restore pixelation state
            if (_wasPixelationEnabled)
            {
                renderCapture.SetPixelationEnabled(true);
            }

            // Restore camera clear color
            if (_renderCamera != null)
            {
                _renderCamera.backgroundColor = _savedClearColor;
            }

        }

        /// <summary>
        /// Process a raw height frame: crop to the same bounds as the diffuse,
        /// then transfer the diffuse alpha channel to the height map.
        /// </summary>
        public Texture2D ProcessHeightFrame(Texture2D rawHeight, Rect cropBounds,
            Texture2D diffuseFrame, ImageProcessor imageProcessor)
        {
            if (rawHeight == null || diffuseFrame == null) return null;

            // Combined crop + alpha transfer in single pass
            return imageProcessor.CropAndTransferAlpha(rawHeight, cropBounds, diffuseFrame);
        }

        /// <summary>
        /// Copy alpha clipping properties from the original material to the height material.
        /// </summary>
        private void CopyAlphaClipProperties(Material original, Material heightMat)
        {
            bool hasAlphaClip = false;

            if (original.HasProperty("_AlphaClip"))
            {
                hasAlphaClip = original.GetFloat("_AlphaClip") > 0.5f;
            }
            else if (original.IsKeywordEnabled("_ALPHATEST_ON"))
            {
                hasAlphaClip = true;
            }

            if (hasAlphaClip)
            {
                heightMat.SetFloat("_AlphaClip", 1f);
                heightMat.EnableKeyword("_ALPHATEST_ON");

                if (original.HasProperty("_BaseMap"))
                {
                    heightMat.SetTexture("_BaseMap", original.GetTexture("_BaseMap"));
                    heightMat.SetTextureScale("_BaseMap", original.GetTextureScale("_BaseMap"));
                    heightMat.SetTextureOffset("_BaseMap", original.GetTextureOffset("_BaseMap"));
                }
                else if (original.HasProperty("_MainTex"))
                {
                    heightMat.SetTexture("_BaseMap", original.GetTexture("_MainTex"));
                    heightMat.SetTextureScale("_BaseMap", original.GetTextureScale("_MainTex"));
                    heightMat.SetTextureOffset("_BaseMap", original.GetTextureOffset("_MainTex"));
                }

                if (original.HasProperty("_Cutoff"))
                {
                    heightMat.SetFloat("_Cutoff", original.GetFloat("_Cutoff"));
                }
            }
            else
            {
                heightMat.SetFloat("_AlphaClip", 0f);
                heightMat.DisableKeyword("_ALPHATEST_ON");
            }
        }

        private void OnDestroy()
        {
            if (_heightMaterial != null)
            {
                Destroy(_heightMaterial);
                _heightMaterial = null;
            }
        }
    }
}
