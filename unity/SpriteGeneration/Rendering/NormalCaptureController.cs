using UnityEngine;
using System.Collections.Generic;
using SpriteGeneration.Processing;

namespace SpriteGeneration.Rendering
{
    /// <summary>
    /// Manages the normal map capture pass by swapping scene materials
    /// to a world-space normal encoding shader, capturing the frame,
    /// then restoring original materials.
    /// </summary>
    public class NormalCaptureController : MonoBehaviour
    {
        private Material _normalMaterial;
        private Dictionary<Renderer, Material[]> _originalMaterials;
        private bool _wasPixelationEnabled;
        private Color _savedClearColor;
        private Camera _renderCamera;

        /// <summary>
        /// Initialize the normal capture system. Call once during pipeline setup.
        /// </summary>
        public void Initialize(Camera renderCamera)
        {
            _renderCamera = renderCamera;

            var shader = Shader.Find("Hidden/SpriteGen/ViewSpaceNormal");
            if (shader == null)
            {
                Debug.LogError("NormalCaptureController: Could not find Hidden/SpriteGen/ViewSpaceNormal shader. " +
                               "Ensure WorldSpaceNormal.shader is in the project.");
                return;
            }

            _normalMaterial = new Material(shader);
            _originalMaterials = new Dictionary<Renderer, Material[]>();

        }

        /// <summary>
        /// Whether the controller was successfully initialized.
        /// </summary>
        public bool IsInitialized => _normalMaterial != null;

        /// <summary>
        /// Prepare the scene for normal map capture:
        /// - Cache and replace all renderer materials with the normal shader
        /// - Disable pixelation (normals need smooth interpolation)
        /// - Set camera clear color to default normal (pointing up)
        /// </summary>
        public void PrepareForCapture(RenderCapture renderCapture)
        {
            if (!IsInitialized)
            {
                Debug.LogError("NormalCaptureController: Not initialized");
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

                // Build replacement material array (one normal material per slot)
                var normalMats = new Material[originalMats.Length];
                for (int i = 0; i < originalMats.Length; i++)
                {
                    // Create instance so we can copy alpha clip properties per-material
                    var normalMatInstance = new Material(_normalMaterial);

                    if (originalMats[i] != null)
                    {
                        // Copy alpha clip properties if the original material has them
                        CopyAlphaClipProperties(originalMats[i], normalMatInstance);
                    }

                    normalMats[i] = normalMatInstance;
                }

                renderer.sharedMaterials = normalMats;
            }

            // Save and disable pixelation — normals must not be pixelated
            _wasPixelationEnabled = renderCapture.IsPixelationEnabled;
            if (_wasPixelationEnabled)
            {
                renderCapture.SetPixelationEnabled(false);
            }

            // Set camera clear color to "up" normal (0.5, 0.5, 1.0) with zero alpha
            // This ensures background pixels encode as "pointing up" normal but are
            // transparent, so we can use the diffuse alpha to mask them out later
            if (_renderCamera != null)
            {
                _savedClearColor = _renderCamera.backgroundColor;
                _renderCamera.backgroundColor = new Color(0.5f, 0.5f, 1.0f, 0f);
            }

        }

        /// <summary>
        /// Capture a normal map frame using the existing render capture system.
        /// Call this after PrepareForCapture and before RestoreAfterCapture.
        /// </summary>
        public Texture2D CaptureNormalFrame(RenderCapture renderCapture)
        {
            return renderCapture.CaptureFrame();
        }

        /// <summary>
        /// Restore all original materials and settings after normal capture.
        /// </summary>
        public void RestoreAfterCapture(RenderCapture renderCapture)
        {
            // Restore original materials
            foreach (var kvp in _originalMaterials)
            {
                if (kvp.Key != null)
                {
                    // Destroy the temporary normal material instances
                    var currentMats = kvp.Key.sharedMaterials;
                    foreach (var mat in currentMats)
                    {
                        if (mat != null && mat != _normalMaterial)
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
        /// Process a raw normal frame: crop to the same bounds as the diffuse,
        /// then transfer the diffuse alpha channel to the normal map.
        /// No pixelation, no mask transparency, no color correction.
        /// </summary>
        /// <param name="rawNormal">Raw normal capture (full render texture size)</param>
        /// <param name="cropBounds">Same crop bounds used for the diffuse frame</param>
        /// <param name="diffuseFrame">The processed diffuse frame (for alpha transfer)</param>
        /// <param name="imageProcessor">Image processor for cropping</param>
        /// <returns>Processed normal map texture with diffuse alpha</returns>
        public Texture2D ProcessNormalFrame(Texture2D rawNormal, Rect cropBounds,
            Texture2D diffuseFrame, ImageProcessor imageProcessor)
        {
            if (rawNormal == null || diffuseFrame == null) return null;

            // Combined crop + alpha transfer in single pass
            return imageProcessor.CropAndTransferAlpha(rawNormal, cropBounds, diffuseFrame);
        }

        /// <summary>
        /// Copy alpha clipping properties from the original material to the normal material.
        /// This ensures chain mail, foliage, and other alpha-tested materials clip correctly
        /// in the normal pass.
        /// </summary>
        private void CopyAlphaClipProperties(Material original, Material normalMat)
        {
            // Check common property names for alpha clip enable
            bool hasAlphaClip = false;

            if (original.HasProperty("_AlphaClip"))
            {
                hasAlphaClip = original.GetFloat("_AlphaClip") > 0.5f;
            }
            // URP Lit shader uses _Surface for transparency mode (0=Opaque, 1=Transparent)
            // and _AlphaClip for cutout
            else if (original.IsKeywordEnabled("_ALPHATEST_ON"))
            {
                hasAlphaClip = true;
            }

            if (hasAlphaClip)
            {
                normalMat.SetFloat("_AlphaClip", 1f);
                normalMat.EnableKeyword("_ALPHATEST_ON");

                // Copy base map for alpha sampling
                if (original.HasProperty("_BaseMap"))
                {
                    normalMat.SetTexture("_BaseMap", original.GetTexture("_BaseMap"));
                    normalMat.SetTextureScale("_BaseMap", original.GetTextureScale("_BaseMap"));
                    normalMat.SetTextureOffset("_BaseMap", original.GetTextureOffset("_BaseMap"));
                }
                else if (original.HasProperty("_MainTex"))
                {
                    // Fallback for Standard shader or older materials
                    normalMat.SetTexture("_BaseMap", original.GetTexture("_MainTex"));
                    normalMat.SetTextureScale("_BaseMap", original.GetTextureScale("_MainTex"));
                    normalMat.SetTextureOffset("_BaseMap", original.GetTextureOffset("_MainTex"));
                }

                // Copy cutoff threshold
                if (original.HasProperty("_Cutoff"))
                {
                    normalMat.SetFloat("_Cutoff", original.GetFloat("_Cutoff"));
                }
            }
            else
            {
                normalMat.SetFloat("_AlphaClip", 0f);
                normalMat.DisableKeyword("_ALPHATEST_ON");
            }
        }

        private void OnDestroy()
        {
            if (_normalMaterial != null)
            {
                Destroy(_normalMaterial);
                _normalMaterial = null;
            }
        }
    }
}
