using UnityEngine;
using System.Collections.Generic;

namespace SpriteGeneration.Rendering
{
    /// <summary>
    /// Static utility for inline normal map capture in Editor scripts that don't use
    /// the SpriteGenerationPipeline's component system (e.g., StaticItemRenderer, GroundTileRenderer).
    ///
    /// Usage pattern:
    ///   1. Render diffuse frame as usual
    ///   2. NormalCaptureHelper.SwapMaterials() → save returned dictionary
    ///   3. camera.Render() → read pixels for normal map
    ///   4. NormalCaptureHelper.RestoreMaterials(saved)
    ///   5. Transfer alpha from diffuse to normal, save
    /// </summary>
    public static class NormalCaptureHelper
    {
        private static Material _normalMaterial;

        /// <summary>
        /// Initialize the helper by finding the ViewSpaceNormal shader.
        /// Returns true if shader was found and material created.
        /// </summary>
        public static bool Initialize()
        {
            if (_normalMaterial != null)
                return true;

            var shader = Shader.Find("Hidden/SpriteGen/ViewSpaceNormal");
            if (shader == null)
            {
                Debug.LogError("NormalCaptureHelper: Could not find Hidden/SpriteGen/ViewSpaceNormal shader.");
                return false;
            }

            _normalMaterial = new Material(shader);
            return true;
        }

        /// <summary>
        /// Whether the helper has been initialized successfully.
        /// </summary>
        public static bool IsInitialized => _normalMaterial != null;

        /// <summary>
        /// Swap all active renderer materials in the scene to the normal shader.
        /// Returns a dictionary mapping each renderer to its original materials (for restore).
        /// </summary>
        public static Dictionary<Renderer, Material[]> SwapMaterials()
        {
            if (_normalMaterial == null)
            {
                Debug.LogError("NormalCaptureHelper: Not initialized. Call Initialize() first.");
                return null;
            }

            var saved = new Dictionary<Renderer, Material[]>();
            var renderers = Object.FindObjectsOfType<Renderer>();

            foreach (var renderer in renderers)
            {
                if (!renderer.gameObject.activeInHierarchy || !renderer.enabled)
                    continue;

                var originalMats = renderer.sharedMaterials;
                saved[renderer] = originalMats;

                var normalMats = new Material[originalMats.Length];
                for (int i = 0; i < originalMats.Length; i++)
                {
                    var normalMatInstance = new Material(_normalMaterial);

                    if (originalMats[i] != null)
                        CopyAlphaClipProperties(originalMats[i], normalMatInstance);

                    normalMats[i] = normalMatInstance;
                }

                renderer.sharedMaterials = normalMats;
            }

            return saved;
        }

        /// <summary>
        /// Restore original materials after normal capture.
        /// </summary>
        public static void RestoreMaterials(Dictionary<Renderer, Material[]> saved)
        {
            if (saved == null) return;

            foreach (var kvp in saved)
            {
                if (kvp.Key != null)
                {
                    // Destroy temporary normal material instances
                    var currentMats = kvp.Key.sharedMaterials;
                    foreach (var mat in currentMats)
                    {
                        if (mat != null && mat != _normalMaterial)
                            Object.DestroyImmediate(mat);
                    }

                    kvp.Key.sharedMaterials = kvp.Value;
                }
            }
        }

        /// <summary>
        /// Transfer alpha channel from a diffuse texture to a normal texture (pixel-by-pixel).
        /// Both textures must have the same dimensions.
        /// Dilates normal RGB outward into transparent areas first so that anti-aliased
        /// edge pixels (which have valid diffuse alpha but no rendered normal data) get
        /// valid normals from their nearest opaque neighbor instead of black.
        /// Returns a new texture with the normal RGB and diffuse alpha.
        /// </summary>
        public static Texture2D TransferAlpha(Texture2D normalTex, Texture2D diffuseTex)
        {
            if (normalTex == null || diffuseTex == null)
                return null;

            int width = normalTex.width;
            int height = normalTex.height;

            Color[] normalPixels = normalTex.GetPixels();
            Color[] diffusePixels = diffuseTex.GetPixels();

            // Dilate normal RGB into transparent areas before alpha transfer.
            // The normal render uses alpha-test, so edge pixels below the cutoff
            // have black RGB from the clear color. Dilation copies valid normals
            // from opaque neighbors into those edge pixels.
            DilateRGB(normalPixels, width, height, 4);

            int count = Mathf.Min(normalPixels.Length, diffusePixels.Length);
            for (int i = 0; i < count; i++)
            {
                normalPixels[i].a = diffusePixels[i].a;
            }

            var result = new Texture2D(width, height, TextureFormat.RGBA32, false);
            result.SetPixels(normalPixels);
            result.Apply();
            return result;
        }

        /// <summary>
        /// Expand RGB from opaque pixels into transparent neighbors (in-place).
        /// Each pass extends coverage by 1 pixel using 4-connected neighbors.
        /// </summary>
        private static void DilateRGB(Color[] pixels, int width, int height, int passes)
        {
            const float threshold = 0.01f;
            Color[] temp = new Color[pixels.Length];

            for (int pass = 0; pass < passes; pass++)
            {
                System.Array.Copy(pixels, temp, pixels.Length);
                bool changed = false;

                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        int idx = y * width + x;
                        if (temp[idx].a > threshold)
                            continue; // Already has valid data

                        // Find best neighbor (highest alpha = most reliable data)
                        float bestAlpha = 0f;
                        Color bestColor = default;

                        if (x > 0 && temp[idx - 1].a > bestAlpha)
                        { bestAlpha = temp[idx - 1].a; bestColor = temp[idx - 1]; }
                        if (x < width - 1 && temp[idx + 1].a > bestAlpha)
                        { bestAlpha = temp[idx + 1].a; bestColor = temp[idx + 1]; }
                        if (y > 0 && temp[idx - width].a > bestAlpha)
                        { bestAlpha = temp[idx - width].a; bestColor = temp[idx - width]; }
                        if (y < height - 1 && temp[idx + width].a > bestAlpha)
                        { bestAlpha = temp[idx + width].a; bestColor = temp[idx + width]; }

                        if (bestAlpha > threshold)
                        {
                            // Copy RGB from neighbor, mark with small alpha so next pass can propagate
                            pixels[idx] = new Color(bestColor.r, bestColor.g, bestColor.b, threshold + 0.001f);
                            changed = true;
                        }
                    }
                }

                if (!changed)
                    break;
            }
        }

        /// <summary>
        /// Copy alpha clipping properties from original material to normal material.
        /// </summary>
        private static void CopyAlphaClipProperties(Material original, Material normalMat)
        {
            bool hasAlphaClip = false;

            if (original.HasProperty("_AlphaClip"))
                hasAlphaClip = original.GetFloat("_AlphaClip") > 0.5f;
            else if (original.IsKeywordEnabled("_ALPHATEST_ON"))
                hasAlphaClip = true;

            if (hasAlphaClip)
            {
                normalMat.SetFloat("_AlphaClip", 1f);
                normalMat.EnableKeyword("_ALPHATEST_ON");

                if (original.HasProperty("_BaseMap"))
                {
                    normalMat.SetTexture("_BaseMap", original.GetTexture("_BaseMap"));
                    normalMat.SetTextureScale("_BaseMap", original.GetTextureScale("_BaseMap"));
                    normalMat.SetTextureOffset("_BaseMap", original.GetTextureOffset("_BaseMap"));
                }
                else if (original.HasProperty("_MainTex"))
                {
                    normalMat.SetTexture("_BaseMap", original.GetTexture("_MainTex"));
                    normalMat.SetTextureScale("_BaseMap", original.GetTextureScale("_MainTex"));
                    normalMat.SetTextureOffset("_BaseMap", original.GetTextureOffset("_MainTex"));
                }

                if (original.HasProperty("_Cutoff"))
                    normalMat.SetFloat("_Cutoff", original.GetFloat("_Cutoff"));
            }
            else
            {
                normalMat.SetFloat("_AlphaClip", 0f);
                normalMat.DisableKeyword("_ALPHATEST_ON");
            }
        }

        /// <summary>
        /// Clean up the static material when no longer needed.
        /// </summary>
        public static void Cleanup()
        {
            if (_normalMaterial != null)
            {
                Object.DestroyImmediate(_normalMaterial);
                _normalMaterial = null;
            }
        }
    }
}
