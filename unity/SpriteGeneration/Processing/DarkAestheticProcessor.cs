using UnityEngine;
using System;

namespace SpriteGeneration.Processing
{
    /// <summary>
    /// Applies Dark Souls aesthetic post-processing to UI sprites.
    /// Matches the TopDownWorld.fx shader effects for visual consistency.
    /// </summary>
    public static class DarkAestheticProcessor
    {
        /// <summary>
        /// Preset configuration for dark aesthetic processing
        /// </summary>
        [Serializable]
        public class AestheticPreset
        {
            public string Name;
            public int ColorLevels = 24;           // Color quantization levels (lower = more limited palette)
            public float Desaturation = 0.20f;     // How much to desaturate (0 = full color, 1 = grayscale)
            public float BlackCrush = 0.03f;       // Push dark values darker (subtle)
            public float DarkTintStrength = 0.5f;  // Strength of dark tint
            public Color DarkTint = new Color(0.08f, 0.06f, 0.05f); // Dark Souls ashen brown-gray
            public int ChunkSize = 2;              // Pixelation chunk size (1 = no pixelation)
            public bool EnableDithering = false;   // Enable Floyd-Steinberg dithering

            // Shadow removal settings
            public bool EnableShadowRemoval = true;   // Remove semi-transparent pixels (shadows, glows)
            public float AlphaThreshold = 0.9f;       // Pixels with alpha below this become fully transparent
        }

        /// <summary>
        /// Default "Dark Souls" preset matching TopDownWorld.fx
        /// </summary>
        public static AestheticPreset DarkSoulsPreset => new AestheticPreset
        {
            Name = "Dark Souls",
            ColorLevels = 24,
            Desaturation = 0.20f,
            BlackCrush = 0.03f,
            DarkTintStrength = 0.5f,
            DarkTint = new Color(0.08f, 0.06f, 0.05f),
            ChunkSize = 2, // Consistent 2x2 chunk size across all assets
            EnableDithering = false,
            EnableShadowRemoval = true,
            AlphaThreshold = 0.9f
        };

        /// <summary>
        /// Heavy pixel art preset with more aggressive effects
        /// Note: ChunkSize kept at 2 for consistency - use other effects for more pixel-art look
        /// </summary>
        public static AestheticPreset HeavyPixelPreset => new AestheticPreset
        {
            Name = "Heavy Pixel",
            ColorLevels = 16,
            Desaturation = 0.30f,
            BlackCrush = 0.05f,
            DarkTintStrength = 0.6f,
            DarkTint = new Color(0.10f, 0.08f, 0.06f),
            ChunkSize = 2, // Consistent 2x2 chunk size across all assets
            EnableDithering = true,
            EnableShadowRemoval = true,
            AlphaThreshold = 0.9f
        };

        /// <summary>
        /// Subtle preset for minimal transformation
        /// </summary>
        public static AestheticPreset SubtlePreset => new AestheticPreset
        {
            Name = "Subtle",
            ColorLevels = 32,
            Desaturation = 0.10f,
            BlackCrush = 0.02f,
            DarkTintStrength = 0.3f,
            DarkTint = new Color(0.05f, 0.04f, 0.03f),
            ChunkSize = 1,
            EnableDithering = false,
            EnableShadowRemoval = true,
            AlphaThreshold = 0.9f
        };

        /// <summary>
        /// Apply the full dark aesthetic pipeline to a texture
        /// </summary>
        /// <param name="source">Source texture to process</param>
        /// <param name="preset">Aesthetic preset to use</param>
        /// <returns>Processed texture with dark aesthetic applied</returns>
        public static Texture2D ApplyDarkAesthetic(Texture2D source, AestheticPreset preset)
        {
            if (source == null) return null;
            if (preset == null) preset = DarkSoulsPreset;

            // Create working copy
            Texture2D result = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            result.filterMode = FilterMode.Point;

            Color[] pixels = source.GetPixels();
            Color[] processedPixels = new Color[pixels.Length];

            // Apply effects per-pixel
            for (int i = 0; i < pixels.Length; i++)
            {
                Color pixel = pixels[i];

                // Skip fully transparent pixels
                if (pixel.a < 0.01f)
                {
                    processedPixels[i] = pixel;
                    continue;
                }

                // 0. Shadow removal - make semi-transparent pixels fully transparent
                // Use <= to also remove pixels AT the threshold, not just below it
                if (preset.EnableShadowRemoval && pixel.a <= preset.AlphaThreshold)
                {
                    processedPixels[i] = new Color(0, 0, 0, 0);
                    continue;
                }

                // 1. Color quantization (palette limiting)
                pixel = ApplyColorQuantization(pixel, preset.ColorLevels);

                // 2. Desaturation
                pixel = ApplyDesaturation(pixel, preset.Desaturation);

                // 3. Black crush
                pixel = ApplyBlackCrush(pixel, preset.BlackCrush);

                // 4. Dark tint (stronger in shadows)
                pixel = ApplyDarkTint(pixel, preset.DarkTint, preset.DarkTintStrength);

                // 5. Make remaining pixels fully opaque (clean edges after shadow removal)
                if (preset.EnableShadowRemoval)
                {
                    pixel.a = 1f;
                }

                processedPixels[i] = pixel;
            }

            result.SetPixels(processedPixels);
            result.Apply();

            // 5. Optional dithering (before chunking for better results)
            if (preset.EnableDithering)
            {
                result = ApplyOrderedDithering(result, preset.ColorLevels);
            }

            // 6. Pixelation/Chunking (last step)
            if (preset.ChunkSize > 1)
            {
                result = ApplyChunking(result, preset.ChunkSize);
            }

            return result;
        }

        /// <summary>
        /// Apply color quantization to reduce color palette
        /// </summary>
        private static Color ApplyColorQuantization(Color color, int levels)
        {
            float quantize = levels;
            color.r = Mathf.Floor(color.r * quantize + 0.5f) / quantize;
            color.g = Mathf.Floor(color.g * quantize + 0.5f) / quantize;
            color.b = Mathf.Floor(color.b * quantize + 0.5f) / quantize;

            // Blend between original and quantized for subtlety (60% quantized)
            // This matches the shader: lerp(color, quantized, 0.6f)
            // Already applied above, so we skip the lerp here

            return color;
        }

        /// <summary>
        /// Desaturate colors toward grayscale
        /// </summary>
        private static Color ApplyDesaturation(Color color, float amount)
        {
            float luminance = 0.299f * color.r + 0.587f * color.g + 0.114f * color.b;
            color.r = Mathf.Lerp(color.r, luminance, amount);
            color.g = Mathf.Lerp(color.g, luminance, amount);
            color.b = Mathf.Lerp(color.b, luminance, amount);
            return color;
        }

        /// <summary>
        /// Push dark values darker for gritty look
        /// </summary>
        private static Color ApplyBlackCrush(Color color, float threshold)
        {
            // Subtract threshold and renormalize
            color.r = Mathf.Max(color.r - threshold, 0f) / (1f - threshold);
            color.g = Mathf.Max(color.g - threshold, 0f) / (1f - threshold);
            color.b = Mathf.Max(color.b - threshold, 0f) / (1f - threshold);
            return color;
        }

        /// <summary>
        /// Apply warm dark tint in shadow areas
        /// </summary>
        private static Color ApplyDarkTint(Color color, Color tint, float strength)
        {
            float luminance = 0.299f * color.r + 0.587f * color.g + 0.114f * color.b;
            float shadowAmount = 1f - luminance;

            // Add tint weighted by shadow amount
            color.r = Mathf.Clamp01(Mathf.Lerp(color.r, color.r + tint.r * shadowAmount, strength));
            color.g = Mathf.Clamp01(Mathf.Lerp(color.g, color.g + tint.g * shadowAmount, strength));
            color.b = Mathf.Clamp01(Mathf.Lerp(color.b, color.b + tint.b * shadowAmount, strength));

            return color;
        }

        /// <summary>
        /// Apply chunk-based pixelation effect
        /// Respects transparency - won't spread solid colors into transparent areas
        /// </summary>
        public static Texture2D ApplyChunking(Texture2D texture, int chunkSize)
        {
            if (texture == null || chunkSize <= 1)
                return texture;

            int width = texture.width;
            int height = texture.height;

            Texture2D chunkedTexture = new Texture2D(width, height, texture.format, false);
            chunkedTexture.filterMode = FilterMode.Point;

            Color[] originalPixels = texture.GetPixels();
            Color[] chunkedPixels = new Color[originalPixels.Length];

            // Process the image in chunks
            for (int y = 0; y < height; y += chunkSize)
            {
                for (int x = 0; x < width; x += chunkSize)
                {
                    // Sample the center pixel of each chunk
                    int sampleX = Mathf.Min(x + chunkSize / 2, width - 1);
                    int sampleY = Mathf.Min(y + chunkSize / 2, height - 1);
                    Color sampleColor = originalPixels[sampleY * width + sampleX];

                    // Apply the sampled color to the chunk, but RESPECT original transparency
                    // Don't spread solid colors into areas that were transparent
                    for (int cy = y; cy < Mathf.Min(y + chunkSize, height); cy++)
                    {
                        for (int cx = x; cx < Mathf.Min(x + chunkSize, width); cx++)
                        {
                            int originalIndex = cy * width + cx;
                            Color originalPixel = originalPixels[originalIndex];

                            // If original pixel was transparent, keep it transparent
                            // Don't let chunking spread solid colors into shadow-removed areas
                            if (originalPixel.a < 0.01f)
                            {
                                chunkedPixels[originalIndex] = new Color(0, 0, 0, 0);
                            }
                            else
                            {
                                chunkedPixels[originalIndex] = sampleColor;
                            }
                        }
                    }
                }
            }

            chunkedTexture.SetPixels(chunkedPixels);
            chunkedTexture.Apply();

            return chunkedTexture;
        }

        /// <summary>
        /// Apply ordered (Bayer) dithering for smoother gradients with limited palette
        /// </summary>
        public static Texture2D ApplyOrderedDithering(Texture2D texture, int colorLevels)
        {
            if (texture == null) return null;

            int width = texture.width;
            int height = texture.height;

            // 4x4 Bayer matrix normalized to 0-1
            float[,] bayerMatrix = new float[4, 4]
            {
                { 0f/16f,  8f/16f,  2f/16f, 10f/16f },
                { 12f/16f, 4f/16f, 14f/16f,  6f/16f },
                { 3f/16f, 11f/16f,  1f/16f,  9f/16f },
                { 15f/16f, 7f/16f, 13f/16f,  5f/16f }
            };

            Texture2D ditheredTexture = new Texture2D(width, height, texture.format, false);
            ditheredTexture.filterMode = FilterMode.Point;

            Color[] pixels = texture.GetPixels();
            Color[] ditheredPixels = new Color[pixels.Length];

            float step = 1f / colorLevels;
            float ditherStrength = step * 0.5f; // Subtle dithering

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int i = y * width + x;
                    Color pixel = pixels[i];

                    if (pixel.a < 0.01f)
                    {
                        ditheredPixels[i] = pixel;
                        continue;
                    }

                    // Get dither threshold from Bayer matrix
                    float threshold = bayerMatrix[x % 4, y % 4] - 0.5f;

                    // Apply dithering offset before quantization
                    pixel.r = Mathf.Clamp01(pixel.r + threshold * ditherStrength);
                    pixel.g = Mathf.Clamp01(pixel.g + threshold * ditherStrength);
                    pixel.b = Mathf.Clamp01(pixel.b + threshold * ditherStrength);

                    // Quantize
                    pixel.r = Mathf.Floor(pixel.r * colorLevels + 0.5f) / colorLevels;
                    pixel.g = Mathf.Floor(pixel.g * colorLevels + 0.5f) / colorLevels;
                    pixel.b = Mathf.Floor(pixel.b * colorLevels + 0.5f) / colorLevels;

                    ditheredPixels[i] = pixel;
                }
            }

            ditheredTexture.SetPixels(ditheredPixels);
            ditheredTexture.Apply();

            return ditheredTexture;
        }

        /// <summary>
        /// Create a side-by-side comparison texture
        /// </summary>
        public static Texture2D CreateComparisonTexture(Texture2D original, Texture2D processed)
        {
            if (original == null || processed == null) return null;

            int width = original.width + processed.width + 4; // 4px divider
            int height = Mathf.Max(original.height, processed.height);

            Texture2D comparison = new Texture2D(width, height, TextureFormat.RGBA32, false);
            comparison.filterMode = FilterMode.Point;

            // Fill with dark gray background
            Color[] pixels = new Color[width * height];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color(0.2f, 0.2f, 0.2f, 1f);

            // Copy original on left
            Color[] origPixels = original.GetPixels();
            for (int y = 0; y < original.height; y++)
            {
                for (int x = 0; x < original.width; x++)
                {
                    int destIndex = y * width + x;
                    int srcIndex = y * original.width + x;
                    pixels[destIndex] = origPixels[srcIndex];
                }
            }

            // Draw divider
            for (int y = 0; y < height; y++)
            {
                for (int x = original.width; x < original.width + 4; x++)
                {
                    pixels[y * width + x] = Color.white;
                }
            }

            // Copy processed on right
            Color[] procPixels = processed.GetPixels();
            int offsetX = original.width + 4;
            for (int y = 0; y < processed.height; y++)
            {
                for (int x = 0; x < processed.width; x++)
                {
                    int destIndex = y * width + (x + offsetX);
                    int srcIndex = y * processed.width + x;
                    pixels[destIndex] = procPixels[srcIndex];
                }
            }

            comparison.SetPixels(pixels);
            comparison.Apply();

            return comparison;
        }
    }
}
