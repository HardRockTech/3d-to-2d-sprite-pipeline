using UnityEngine;
using System.Collections.Generic;

namespace SpriteGeneration.Rendering
{
    /// <summary>
    /// Static utility for inline height map capture in Editor scripts that don't use
    /// the SpriteGenerationPipeline's component system (e.g., StaticItemRenderer, GroundTileRenderer).
    ///
    /// Grayscale capture flow:
    ///   1. Render diffuse frame as usual
    ///   2. HeightCaptureHelper.SwapMaterials() -> save returned dictionary
    ///   3. camera.Render() -> read pixels for surface height (grayscale)
    ///   4. HeightCaptureHelper.RestoreMaterials(saved)
    ///   5. Transfer alpha from diffuse to height, save
    /// Shadow casting is handled separately by the shadow mask atlas system.
    /// </summary>
    public static class HeightCaptureHelper
    {
        private static Material _heightMaterial;

        /// <summary>
        /// Initialize the helper by finding height map shaders.
        /// Returns true if surface shader was found and material created.
        /// </summary>
        public static bool Initialize()
        {
            if (_heightMaterial != null)
                return true;

            var shader = Shader.Find("Hidden/SpriteGen/ObjectHeightMap");
            if (shader == null)
            {
                Debug.LogError("HeightCaptureHelper: Could not find Hidden/SpriteGen/ObjectHeightMap shader.");
                return false;
            }

            _heightMaterial = new Material(shader);
            return true;
        }

        /// <summary>
        /// Whether the helper has been initialized successfully.
        /// </summary>
        public static bool IsInitialized => _heightMaterial != null;

        /// <summary>
        /// Swap all active renderer materials in the scene to the height shader.
        /// Uses a fixed max height for consistent cross-object height encoding.
        /// Returns a dictionary mapping each renderer to its original materials (for restore).
        /// </summary>
        public static Dictionary<Renderer, Material[]> SwapMaterials()
        {
            if (_heightMaterial == null)
            {
                Debug.LogError("HeightCaptureHelper: Not initialized. Call Initialize() first.");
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

                var heightMats = new Material[originalMats.Length];
                for (int i = 0; i < originalMats.Length; i++)
                {
                    var heightMatInstance = new Material(_heightMaterial);

                    heightMatInstance.SetFloat("_MaxHeight", 20.0f);

                    if (originalMats[i] != null)
                        CopyAlphaClipProperties(originalMats[i], heightMatInstance);

                    heightMats[i] = heightMatInstance;
                }

                renderer.sharedMaterials = heightMats;
            }

            return saved;
        }

        /// <summary>
        /// Restore original materials after height capture.
        /// </summary>
        public static void RestoreMaterials(Dictionary<Renderer, Material[]> saved)
        {
            if (saved == null) return;

            foreach (var kvp in saved)
            {
                if (kvp.Key != null)
                {
                    var currentMats = kvp.Key.sharedMaterials;
                    foreach (var mat in currentMats)
                    {
                        if (mat != null && mat != _heightMaterial)
                            Object.DestroyImmediate(mat);
                    }

                    kvp.Key.sharedMaterials = kvp.Value;
                }
            }
        }

        /// <summary>
        /// Transfer alpha channel from a diffuse texture to a height texture (pixel-by-pixel).
        /// Both textures must have the same dimensions.
        /// Dilates height RGB outward into transparent areas first so that anti-aliased
        /// edge pixels get valid height data from their nearest opaque neighbor.
        /// Returns a new texture with the height RGB and diffuse alpha.
        /// </summary>
        public static Texture2D TransferAlpha(Texture2D heightTex, Texture2D diffuseTex)
        {
            if (heightTex == null || diffuseTex == null)
                return null;

            int width = heightTex.width;
            int height = heightTex.height;

            Color[] heightPixels = heightTex.GetPixels();
            Color[] diffusePixels = diffuseTex.GetPixels();

            // Dilate height RGB into transparent areas before alpha transfer.
            DilateRGB(heightPixels, width, height, 4);

            int count = Mathf.Min(heightPixels.Length, diffusePixels.Length);
            for (int i = 0; i < count; i++)
            {
                heightPixels[i].a = diffusePixels[i].a;
            }

            var result = new Texture2D(width, height, TextureFormat.RGBA32, false);
            result.SetPixels(heightPixels);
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
                            continue;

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
        /// Copy alpha clipping properties from original material to height material.
        /// </summary>
        private static void CopyAlphaClipProperties(Material original, Material heightMat)
        {
            bool hasAlphaClip = false;

            if (original.HasProperty("_AlphaClip"))
                hasAlphaClip = original.GetFloat("_AlphaClip") > 0.5f;
            else if (original.IsKeywordEnabled("_ALPHATEST_ON"))
                hasAlphaClip = true;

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
                    heightMat.SetFloat("_Cutoff", original.GetFloat("_Cutoff"));
            }
            else
            {
                heightMat.SetFloat("_AlphaClip", 0f);
                heightMat.DisableKeyword("_ALPHATEST_ON");
            }
        }

        /// <summary>
        /// Clean up the static material when no longer needed.
        /// </summary>
        public static void Cleanup()
        {
            if (_heightMaterial != null)
            {
                Object.DestroyImmediate(_heightMaterial);
                _heightMaterial = null;
            }
        }
    }
}
