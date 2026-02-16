using UnityEngine;
using System;
using SpriteGeneration.Configuration;

namespace SpriteGeneration.Processing
{
    /// <summary>
    /// Handles image processing operations for sprite generation
    /// Now with chunk-based pixelation matching StaticItemRenderer
    /// </summary>
    public class ImageProcessor : MonoBehaviour
    {
        [Header("Settings")]
        [SerializeField] private int targetChunkSize = 1; // Size of pixel chunks (1 = no chunking)
        [SerializeField] private float transparencyThreshold = 0.01f;

        private RenderingConfig config;

        /// <summary>
        /// Initialize the image processor
        /// </summary>
        public void Initialize(RenderingConfig renderConfig)
        {
            config = renderConfig;
            targetChunkSize = config.TargetChunkSize;
        }

        /// <summary>
        /// Get the bounds of non-transparent content in the image
        /// Exact port from Python implementation
        /// Treats pure black (0,0,0) as transparent for volume plane occlusion support
        /// </summary>
        public Rect GetContentBounds(Texture2D texture)
        {
            return GetContentBoundsInternal(texture, ignoreBlack: true);
        }

        /// <summary>
        /// Get the bounds of ALL non-transparent content INCLUDING black pixels.
        /// Used for mask character bounds calculation where the mask is rendered as black.
        /// </summary>
        public Rect GetContentBoundsIncludingMask(Texture2D texture)
        {
            return GetContentBoundsInternal(texture, ignoreBlack: false);
        }

        /// <summary>
        /// Internal bounds calculation with option to include or exclude black pixels.
        /// </summary>
        private Rect GetContentBoundsInternal(Texture2D texture, bool ignoreBlack)
        {
            if (texture == null)
                return new Rect(0, 0, 0, 0);

            int width = texture.width;
            int height = texture.height;

            int minX = width;
            int maxX = 0;
            int minY = height;
            int maxY = 0;

            Color[] pixels = texture.GetPixels();

            // Find bounds of non-transparent pixels
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Color pixel = pixels[y * width + x];

                    bool includePixel;
                    if (ignoreBlack)
                    {
                        // Treat pure black (0,0,0) as transparent - used for volume plane occlusion
                        bool isPureBlack = pixel.r < transparencyThreshold && pixel.g < transparencyThreshold && pixel.b < transparencyThreshold;
                        // Check if pixel is not transparent AND not pure black
                        includePixel = pixel.a > transparencyThreshold && !isPureBlack;
                    }
                    else
                    {
                        // Include ALL non-transparent pixels, even black ones (for mask bounds)
                        includePixel = pixel.a > transparencyThreshold;
                    }

                    if (includePixel)
                    {
                        minX = Mathf.Min(minX, x);
                        maxX = Mathf.Max(maxX, x);
                        minY = Mathf.Min(minY, y);
                        maxY = Mathf.Max(maxY, y);
                    }
                }
            }

            // If no non-transparent pixels found, return empty rect
            if (minX >= width || minY >= height)
            {
                return new Rect(0, 0, 0, 0);
            }

            // Calculate bounds
            int boundWidth = maxX - minX + 1;
            int boundHeight = maxY - minY + 1;

            return new Rect(minX, minY, boundWidth, boundHeight);
        }

        /// <summary>
        /// Crop image to content bounds
        /// </summary>
        public Texture2D CropToContent(Texture2D texture, Rect contentBounds)
        {
            if (texture == null || contentBounds.width == 0 || contentBounds.height == 0)
                return texture;

            int cropX = Mathf.Clamp(Mathf.RoundToInt(contentBounds.x), 0, texture.width - 1);
            int cropY = Mathf.Clamp(Mathf.RoundToInt(contentBounds.y), 0, texture.height - 1);
            int cropWidth = Mathf.Min(Mathf.RoundToInt(contentBounds.width), texture.width - cropX);
            int cropHeight = Mathf.Min(Mathf.RoundToInt(contentBounds.height), texture.height - cropY);

            Texture2D croppedTexture = new Texture2D(cropWidth, cropHeight, texture.format, false);
            Color[] pixels = texture.GetPixels(cropX, cropY, cropWidth, cropHeight);
            croppedTexture.SetPixels(pixels);
            croppedTexture.Apply();

            return croppedTexture;
        }

        /// <summary>
        /// Apply chunk-based pixelation effect (matches StaticItemRenderer)
        /// Respects transparency - won't spread solid colors into transparent areas
        /// </summary>
        public Texture2D ApplyChunking(Texture2D texture, int chunkSize)
        {
            if (texture == null || chunkSize <= 1)
                return texture;

            int width = texture.width;
            int height = texture.height;

            // Create a new texture for the chunked result
            Texture2D chunkedTexture = new Texture2D(width, height, texture.format, false);
            Color[] originalPixels = texture.GetPixels();
            Color[] chunkedPixels = new Color[originalPixels.Length];

            // Initialize all pixels as transparent
            for (int i = 0; i < chunkedPixels.Length; i++)
            {
                chunkedPixels[i] = new Color(0, 0, 0, 0);
            }

            // Process the image in chunks
            for (int y = 0; y < height; y += chunkSize)
            {
                for (int x = 0; x < width; x += chunkSize)
                {
                    // Calculate chunk bounds
                    int chunkEndX = Mathf.Min(x + chunkSize, width);
                    int chunkEndY = Mathf.Min(y + chunkSize, height);

                    // Sample the center pixel of the chunk for color (keeps details sharp)
                    int sampleX = Mathf.Min(x + chunkSize / 2, width - 1);
                    int sampleY = Mathf.Min(y + chunkSize / 2, height - 1);
                    Color centerColor = originalPixels[sampleY * width + sampleX];

                    // Check if ANY pixel in chunk is opaque
                    bool hasOpaquePixel = false;
                    for (int cy = y; cy < chunkEndY && !hasOpaquePixel; cy++)
                    {
                        for (int cx = x; cx < chunkEndX && !hasOpaquePixel; cx++)
                        {
                            if (originalPixels[cy * width + cx].a > 0.5f)
                            {
                                hasOpaquePixel = true;
                            }
                        }
                    }

                    // If chunk has any opaque pixels, fill the ENTIRE chunk
                    if (hasOpaquePixel)
                    {
                        // Use center color if it's opaque, otherwise find first opaque pixel
                        Color chunkColor;
                        if (centerColor.a > 0.5f)
                        {
                            chunkColor = new Color(centerColor.r, centerColor.g, centerColor.b, 1f);
                        }
                        else
                        {
                            // Center was transparent, find first opaque pixel for color
                            chunkColor = Color.magenta; // Fallback (shouldn't happen)
                            for (int cy = y; cy < chunkEndY; cy++)
                            {
                                for (int cx = x; cx < chunkEndX; cx++)
                                {
                                    Color pixel = originalPixels[cy * width + cx];
                                    if (pixel.a > 0.5f)
                                    {
                                        chunkColor = new Color(pixel.r, pixel.g, pixel.b, 1f);
                                        goto foundColor;
                                    }
                                }
                            }
                            foundColor:;
                        }

                        // Fill entire chunk
                        for (int cy = y; cy < chunkEndY; cy++)
                        {
                            for (int cx = x; cx < chunkEndX; cx++)
                            {
                                chunkedPixels[cy * width + cx] = chunkColor;
                            }
                        }
                    }
                    // If chunk is entirely transparent, leave it transparent (already initialized)
                }
            }

            chunkedTexture.SetPixels(chunkedPixels);
            chunkedTexture.Apply();

            return chunkedTexture;
        }

        /// <summary>
        /// Apply pixelation effect using the configured chunk size
        /// </summary>
        public Texture2D Pixelate(Texture2D texture)
        {
            if (texture == null)
                return texture;

            // Use chunk-based approach if chunk size > 1
            if (targetChunkSize > 1)
            {
                return ApplyChunking(texture, targetChunkSize);
            }

            // No pixelation if chunk size is 1
            return texture;
        }

        /// <summary>
        /// Apply true pixelation by downscaling then upscaling.
        /// This creates authentic chunky pixel art look by actually reducing resolution.
        /// </summary>
        /// <param name="texture">Source texture</param>
        /// <param name="pixelSize">Size of each "pixel" block in the final image</param>
        /// <param name="colorLevels">Optional color quantization (0 = disabled)</param>
        /// <param name="enableDithering">Apply ordered dithering during quantization</param>
        /// <param name="ditherMatrixSize">Size of Bayer matrix (2, 4, or 8)</param>
        /// <param name="ditherIntensity">Dithering strength (0-1)</param>
        /// <returns>Pixelated texture at original dimensions</returns>
        public Texture2D ApplyTruePixelation(Texture2D texture, int pixelSize,
            int colorLevels = 0, bool enableDithering = false, int ditherMatrixSize = 4, float ditherIntensity = 0.5f)
        {
            if (texture == null || pixelSize <= 1)
                return texture;

            int width = texture.width;
            int height = texture.height;

            // Calculate small dimensions (rounded up to avoid losing edge pixels)
            int smallWidth = Mathf.Max(1, (width + pixelSize - 1) / pixelSize);
            int smallHeight = Mathf.Max(1, (height + pixelSize - 1) / pixelSize);


            Color[] originalPixels = texture.GetPixels();
            Color[] smallPixels = new Color[smallWidth * smallHeight];

            // Select dithering matrix
            float[,] ditherMatrix = null;
            int mSize = 4;
            if (enableDithering && colorLevels > 1)
            {
                switch (ditherMatrixSize)
                {
                    case 2:
                        ditherMatrix = Bayer2x2;
                        mSize = 2;
                        break;
                    case 8:
                        ditherMatrix = Bayer8x8;
                        mSize = 8;
                        break;
                    default:
                        ditherMatrix = Bayer4x4;
                        mSize = 4;
                        break;
                }
            }

            // Step 1: Downsample to small texture (average colors in each block)
            for (int sy = 0; sy < smallHeight; sy++)
            {
                for (int sx = 0; sx < smallWidth; sx++)
                {
                    // Calculate source region for this small pixel
                    int srcStartX = sx * pixelSize;
                    int srcStartY = sy * pixelSize;
                    int srcEndX = Mathf.Min(srcStartX + pixelSize, width);
                    int srcEndY = Mathf.Min(srcStartY + pixelSize, height);

                    // Average all pixels in the source region
                    float r = 0, g = 0, b = 0, a = 0;
                    int count = 0;
                    int opaqueCount = 0;

                    for (int y = srcStartY; y < srcEndY; y++)
                    {
                        for (int x = srcStartX; x < srcEndX; x++)
                        {
                            Color pixel = originalPixels[y * width + x];
                            if (pixel.a > 0.01f)
                            {
                                r += pixel.r * pixel.a;
                                g += pixel.g * pixel.a;
                                b += pixel.b * pixel.a;
                                a += pixel.a;
                                opaqueCount++;
                            }
                            count++;
                        }
                    }

                    // Calculate final color
                    Color finalColor;
                    if (opaqueCount > 0 && a > 0)
                    {
                        finalColor = new Color(r / a, g / a, b / a, a / count);

                        // Apply dithering and color quantization to the small pixel
                        if (colorLevels > 1)
                        {
                            float pr = finalColor.r;
                            float pg = finalColor.g;
                            float pb = finalColor.b;

                            if (enableDithering && ditherMatrix != null)
                            {
                                // Get dither threshold for this pixel position
                                float threshold = ditherMatrix[sy % mSize, sx % mSize] - 0.5f;
                                float step = 1.0f / colorLevels;
                                float spread = step * ditherIntensity * 2f; // *2 for stronger effect

                                pr += threshold * spread;
                                pg += threshold * spread;
                                pb += threshold * spread;
                            }

                            // Quantize colors
                            pr = Mathf.Floor(pr * colorLevels + 0.5f) / colorLevels;
                            pg = Mathf.Floor(pg * colorLevels + 0.5f) / colorLevels;
                            pb = Mathf.Floor(pb * colorLevels + 0.5f) / colorLevels;

                            finalColor = new Color(
                                Mathf.Clamp01(pr),
                                Mathf.Clamp01(pg),
                                Mathf.Clamp01(pb),
                                finalColor.a
                            );
                        }
                    }
                    else
                    {
                        finalColor = new Color(0, 0, 0, 0);
                    }

                    smallPixels[sy * smallWidth + sx] = finalColor;
                }
            }

            // Step 2: Upscale back to original size with point filtering (nearest neighbor)
            Texture2D result = new Texture2D(width, height, TextureFormat.RGBA32, false);
            result.filterMode = FilterMode.Point;

            Color[] resultPixels = new Color[width * height];

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    // Find corresponding small pixel
                    int sx = x / pixelSize;
                    int sy = y / pixelSize;
                    sx = Mathf.Min(sx, smallWidth - 1);
                    sy = Mathf.Min(sy, smallHeight - 1);

                    resultPixels[y * width + x] = smallPixels[sy * smallWidth + sx];
                }
            }

            result.SetPixels(resultPixels);
            result.Apply();

            return result;
        }

        #region Dithering

        // Bayer dithering matrices (normalized to 0-1 range)
        private static readonly float[,] Bayer2x2 = {
            { 0.00f, 0.50f },
            { 0.75f, 0.25f }
        };

        private static readonly float[,] Bayer4x4 = {
            { 0.0000f, 0.5000f, 0.1250f, 0.6250f },
            { 0.7500f, 0.2500f, 0.8750f, 0.3750f },
            { 0.1875f, 0.6875f, 0.0625f, 0.5625f },
            { 0.9375f, 0.4375f, 0.8125f, 0.3125f }
        };

        private static readonly float[,] Bayer8x8 = {
            { 0.0000f, 0.5000f, 0.1250f, 0.6250f, 0.0313f, 0.5313f, 0.1563f, 0.6563f },
            { 0.7500f, 0.2500f, 0.8750f, 0.3750f, 0.7813f, 0.2813f, 0.9063f, 0.4063f },
            { 0.1875f, 0.6875f, 0.0625f, 0.5625f, 0.2188f, 0.7188f, 0.0938f, 0.5938f },
            { 0.9375f, 0.4375f, 0.8125f, 0.3125f, 0.9688f, 0.4688f, 0.8438f, 0.3438f },
            { 0.0469f, 0.5469f, 0.1719f, 0.6719f, 0.0156f, 0.5156f, 0.1406f, 0.6406f },
            { 0.7969f, 0.2969f, 0.9219f, 0.4219f, 0.7656f, 0.2656f, 0.8906f, 0.4063f },
            { 0.2344f, 0.7344f, 0.1094f, 0.6094f, 0.2031f, 0.7031f, 0.0781f, 0.5781f },
            { 0.9844f, 0.4844f, 0.8594f, 0.3594f, 0.9531f, 0.4531f, 0.8281f, 0.3281f }
        };

        /// <summary>
        /// Apply ordered dithering using a Bayer matrix.
        /// Creates classic retro dithered gradients.
        /// </summary>
        /// <param name="texture">Source texture</param>
        /// <param name="colorLevels">Number of color levels per channel (e.g., 8 for 8 shades per channel)</param>
        /// <param name="matrixSize">Size of dithering matrix (2, 4, or 8)</param>
        /// <param name="intensity">Dithering intensity (0-1)</param>
        /// <returns>Dithered texture</returns>
        public Texture2D ApplyOrderedDithering(Texture2D texture, int colorLevels, int matrixSize = 4, float intensity = 0.5f)
        {
            if (texture == null || colorLevels <= 1)
                return texture;

            // Select the appropriate Bayer matrix
            float[,] matrix;
            int mSize;
            switch (matrixSize)
            {
                case 2:
                    matrix = Bayer2x2;
                    mSize = 2;
                    break;
                case 8:
                    matrix = Bayer8x8;
                    mSize = 8;
                    break;
                default:
                    matrix = Bayer4x4;
                    mSize = 4;
                    break;
            }

            int width = texture.width;
            int height = texture.height;
            Color[] pixels = texture.GetPixels();
            Color[] resultPixels = new Color[pixels.Length];

            // Calculate the threshold spread based on color levels
            float spread = intensity / colorLevels;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int index = y * width + x;
                    Color pixel = pixels[index];

                    // Skip fully transparent pixels
                    if (pixel.a < 0.01f)
                    {
                        resultPixels[index] = pixel;
                        continue;
                    }

                    // Get threshold from Bayer matrix (tiled across image)
                    float threshold = matrix[y % mSize, x % mSize] - 0.5f; // Center around 0

                    // Apply dithering to each color channel
                    float r = pixel.r + threshold * spread;
                    float g = pixel.g + threshold * spread;
                    float b = pixel.b + threshold * spread;

                    // Quantize to color levels
                    r = Mathf.Floor(r * colorLevels + 0.5f) / colorLevels;
                    g = Mathf.Floor(g * colorLevels + 0.5f) / colorLevels;
                    b = Mathf.Floor(b * colorLevels + 0.5f) / colorLevels;

                    // Clamp and set result
                    resultPixels[index] = new Color(
                        Mathf.Clamp01(r),
                        Mathf.Clamp01(g),
                        Mathf.Clamp01(b),
                        pixel.a
                    );
                }
            }

            Texture2D result = new Texture2D(width, height, TextureFormat.RGBA32, false);
            result.SetPixels(resultPixels);
            result.Apply();


            return result;
        }

        /// <summary>
        /// Apply color quantization without dithering (posterize effect)
        /// </summary>
        public Texture2D ApplyColorQuantization(Texture2D texture, int colorLevels)
        {
            if (texture == null || colorLevels <= 1)
                return texture;

            int width = texture.width;
            int height = texture.height;
            Color[] pixels = texture.GetPixels();

            for (int i = 0; i < pixels.Length; i++)
            {
                Color pixel = pixels[i];
                if (pixel.a < 0.01f) continue;

                pixel.r = Mathf.Floor(pixel.r * colorLevels + 0.5f) / colorLevels;
                pixel.g = Mathf.Floor(pixel.g * colorLevels + 0.5f) / colorLevels;
                pixel.b = Mathf.Floor(pixel.b * colorLevels + 0.5f) / colorLevels;
                pixels[i] = pixel;
            }

            Texture2D result = new Texture2D(width, height, TextureFormat.RGBA32, false);
            result.SetPixels(pixels);
            result.Apply();

            return result;
        }

        #endregion

        /// <summary>
        /// Legacy pixelation method (kept for compatibility)
        /// </summary>
        [Obsolete("Use ApplyChunking for better control")]
        public Texture2D PixelateLegacy(Texture2D texture, int pixelSize)
        {
            if (texture == null || pixelSize <= 1)
                return texture;

            int width = texture.width;
            int height = texture.height;

            // Calculate pixelated dimensions
            int pixelatedWidth = width / pixelSize;
            int pixelatedHeight = height / pixelSize;

            if (pixelatedWidth == 0 || pixelatedHeight == 0)
            {
                Debug.LogWarning("Texture too small for pixelation");
                return texture;
            }

            // Create temporary smaller texture
            Texture2D smallTexture = new Texture2D(pixelatedWidth, pixelatedHeight, texture.format, false);
            smallTexture.filterMode = FilterMode.Point;

            // Sample down to smaller size
            for (int y = 0; y < pixelatedHeight; y++)
            {
                for (int x = 0; x < pixelatedWidth; x++)
                {
                    // Sample from center of each pixel block
                    int sourceX = x * pixelSize + pixelSize / 2;
                    int sourceY = y * pixelSize + pixelSize / 2;

                    sourceX = Mathf.Clamp(sourceX, 0, width - 1);
                    sourceY = Mathf.Clamp(sourceY, 0, height - 1);

                    Color pixel = texture.GetPixel(sourceX, sourceY);
                    smallTexture.SetPixel(x, y, pixel);
                }
            }

            smallTexture.Apply();

            // Scale back up to original size with point filtering
            Texture2D pixelatedTexture = new Texture2D(width, height, texture.format, false);
            pixelatedTexture.filterMode = FilterMode.Point;

            // Nearest neighbor upscale
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int smallX = x / pixelSize;
                    int smallY = y / pixelSize;

                    smallX = Mathf.Clamp(smallX, 0, pixelatedWidth - 1);
                    smallY = Mathf.Clamp(smallY, 0, pixelatedHeight - 1);

                    Color pixel = smallTexture.GetPixel(smallX, smallY);
                    pixelatedTexture.SetPixel(x, y, pixel);
                }
            }

            pixelatedTexture.Apply();

            // Cleanup temporary texture
            Destroy(smallTexture);

            return pixelatedTexture;
        }

        /// <summary>
        /// Fix alpha channel for additive particle effects.
        /// Additive shaders don't write alpha, so pixels have color but alpha=0.
        /// This derives alpha from RGB luminance for any pixel with color but no alpha.
        /// </summary>
        public Texture2D FixAdditiveAlpha(Texture2D texture)
        {
            if (texture == null)
                return texture;

            int width = texture.width;
            int height = texture.height;
            Color[] pixels = texture.GetPixels();
            int fixedCount = 0;

            for (int i = 0; i < pixels.Length; i++)
            {
                Color pixel = pixels[i];

                // Check if pixel has color but no alpha (additive particle artifact)
                float luminance = pixel.r * 0.299f + pixel.g * 0.587f + pixel.b * 0.114f;

                if (luminance > 0.01f && pixel.a < 0.01f)
                {
                    // Derive alpha from luminance - brighter = more opaque
                    // Clamp to reasonable range
                    float newAlpha = Mathf.Clamp01(luminance);
                    pixels[i] = new Color(pixel.r, pixel.g, pixel.b, newAlpha);
                    fixedCount++;
                }
            }

            if (fixedCount > 0)
            {
                texture.SetPixels(pixels);
                texture.Apply();
            }

            return texture;
        }

        /// <summary>
        /// Auto-crop with padding (excludes black pixels from bounds calculation)
        /// </summary>
        public Texture2D AutoCrop(Texture2D texture, int padding = 2)
        {
            Rect bounds = GetContentBounds(texture);

            if (bounds.width == 0 || bounds.height == 0)
                return texture;

            // Add padding
            bounds.x = Mathf.Max(0, bounds.x - padding);
            bounds.y = Mathf.Max(0, bounds.y - padding);
            bounds.width = Mathf.Min(texture.width - bounds.x, bounds.width + padding * 2);
            bounds.height = Mathf.Min(texture.height - bounds.y, bounds.height + padding * 2);

            return CropToContent(texture, bounds);
        }

        /// <summary>
        /// Auto-crop INCLUDING black mask pixels in bounds calculation.
        /// Use this when rendering body parts with a black mask character - the crop will
        /// be based on the full character bounds (mask + body part), ensuring all body part
        /// sprites have consistent positioning when layered together.
        /// </summary>
        public Texture2D AutoCropWithMaskBounds(Texture2D texture, int padding = 0)
        {
            // Get bounds INCLUDING black pixels (the mask character)
            Rect bounds = GetContentBoundsIncludingMask(texture);

            if (bounds.width == 0 || bounds.height == 0)
                return texture;

            // Add padding
            bounds.x = Mathf.Max(0, bounds.x - padding);
            bounds.y = Mathf.Max(0, bounds.y - padding);
            bounds.width = Mathf.Min(texture.width - bounds.x, bounds.width + padding * 2);
            bounds.height = Mathf.Min(texture.height - bounds.y, bounds.height + padding * 2);

            return CropToContent(texture, bounds);
        }

        /// <summary>
        /// Resize texture to specific dimensions
        /// </summary>
        public Texture2D Resize(Texture2D texture, int targetWidth, int targetHeight)
        {
            if (texture == null)
                return null;

            RenderTexture rt = RenderTexture.GetTemporary(targetWidth, targetHeight);
            rt.filterMode = FilterMode.Point; // Maintain pixel-perfect scaling

            RenderTexture.active = rt;
            Graphics.Blit(texture, rt);

            Texture2D resizedTexture = new Texture2D(targetWidth, targetHeight, texture.format, false);
            resizedTexture.ReadPixels(new Rect(0, 0, targetWidth, targetHeight), 0, 0);
            resizedTexture.Apply();

            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(rt);

            return resizedTexture;
        }

        /// <summary>
        /// Scale texture to fit within target size while maintaining aspect ratio.
        /// Centers the content and fills remaining space with transparency.
        /// </summary>
        /// <param name="texture">Source texture to scale</param>
        /// <param name="targetSize">Target width and height (square)</param>
        /// <param name="padding">Padding in pixels around the content</param>
        /// <returns>New texture at target size with content scaled to fit</returns>
        public Texture2D ScaleToFit(Texture2D texture, int targetSize, int padding = 0)
        {
            if (texture == null)
                return null;

            int availableSize = targetSize - (padding * 2);
            if (availableSize <= 0)
            {
                Debug.LogWarning("ScaleToFit: Padding too large for target size");
                availableSize = targetSize;
                padding = 0;
            }

            // Calculate scale to fit while maintaining aspect ratio
            float scaleX = (float)availableSize / texture.width;
            float scaleY = (float)availableSize / texture.height;
            float scale = Mathf.Min(scaleX, scaleY); // Use smaller scale to fit both dimensions

            int scaledWidth = Mathf.RoundToInt(texture.width * scale);
            int scaledHeight = Mathf.RoundToInt(texture.height * scale);

            // Create output texture with transparent background
            Texture2D result = new Texture2D(targetSize, targetSize, TextureFormat.RGBA32, false);
            Color[] clearPixels = new Color[targetSize * targetSize];
            for (int i = 0; i < clearPixels.Length; i++)
            {
                clearPixels[i] = new Color(0, 0, 0, 0); // Transparent
            }
            result.SetPixels(clearPixels);

            // Scale the source texture
            Texture2D scaledTexture = Resize(texture, scaledWidth, scaledHeight);
            Color[] scaledPixels = scaledTexture.GetPixels();

            // Calculate position to center the scaled content
            int offsetX = (targetSize - scaledWidth) / 2;
            int offsetY = (targetSize - scaledHeight) / 2;

            // Copy scaled pixels to centered position
            for (int y = 0; y < scaledHeight; y++)
            {
                for (int x = 0; x < scaledWidth; x++)
                {
                    int srcIndex = y * scaledWidth + x;
                    int dstX = offsetX + x;
                    int dstY = offsetY + y;

                    if (dstX >= 0 && dstX < targetSize && dstY >= 0 && dstY < targetSize)
                    {
                        result.SetPixel(dstX, dstY, scaledPixels[srcIndex]);
                    }
                }
            }

            result.Apply();

            // Cleanup
            Destroy(scaledTexture);


            return result;
        }

        /// <summary>
        /// Apply transparency to pure black pixels (for mask system)
        /// </summary>
        public Texture2D ApplyMaskTransparency(Texture2D texture, float blackThreshold = 0.01f)
        {
            if (texture == null)
                return null;

            Color[] pixels = texture.GetPixels();

            for (int i = 0; i < pixels.Length; i++)
            {
                Color pixel = pixels[i];

                // If pixel is pure black (or very close), make it transparent
                if (pixel.r < blackThreshold && pixel.g < blackThreshold && pixel.b < blackThreshold)
                {
                    pixels[i] = new Color(0, 0, 0, 0); // Transparent
                }
            }

            Texture2D processedTexture = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
            processedTexture.SetPixels(pixels);
            processedTexture.Apply();

            return processedTexture;
        }

        /// <summary>
        /// Combined single-pass: mask transparency + optional chunking + color correction.
        /// Replaces the 3 separate ApplyMaskTransparency → Pixelate → ApplyColorCorrection calls.
        /// Returns a new texture; caller must Destroy it.
        /// </summary>
        public Texture2D ProcessCroppedFrame(Texture2D croppedTexture, float blackThreshold,
            float orangeReductionFactor, float grayscaleBlend, bool applyGrayscale, bool isNaked)
        {
            if (croppedTexture == null) return null;

            int width = croppedTexture.width;
            int height = croppedTexture.height;
            Color[] pixels = croppedTexture.GetPixels();

            // Pass 1: Mask transparency + color correction (combined)
            for (int i = 0; i < pixels.Length; i++)
            {
                Color p = pixels[i];

                // Mask transparency: black → transparent
                if (p.r < blackThreshold && p.g < blackThreshold && p.b < blackThreshold)
                {
                    pixels[i] = new Color(0, 0, 0, 0);
                    continue;
                }

                // Skip fully transparent pixels
                if (p.a < 0.01f) continue;

                // Color correction: reduce orange tint
                float orangeness = 0f;
                if (p.r > p.g && p.g > p.b)
                    orangeness = (p.r - p.b) * (p.g / p.r);
                if (orangeness > 0.1f)
                {
                    p.r *= (1f - orangeness * orangeReductionFactor);
                    p.b *= (1f + orangeness * 0.2f);
                }

                // Grayscale blend for naked parts
                if (isNaked && applyGrayscale)
                {
                    float gray = p.r * 0.299f + p.g * 0.587f + p.b * 0.114f;
                    p.r += (gray - p.r) * grayscaleBlend;
                    p.g += (gray - p.g) * grayscaleBlend;
                    p.b += (gray - p.b) * grayscaleBlend;
                }

                // Brightness (1.1) and contrast (1.05)
                p.r = Mathf.Clamp01(((p.r * 1.1f - 0.5f) * 1.05f) + 0.5f);
                p.g = Mathf.Clamp01(((p.g * 1.1f - 0.5f) * 1.05f) + 0.5f);
                p.b = Mathf.Clamp01(((p.b * 1.1f - 0.5f) * 1.05f) + 0.5f);

                pixels[i] = p;
            }

            // Chunking (pixelation) — needs its own pass since it's spatial
            if (targetChunkSize > 1)
            {
                Color[] chunked = new Color[pixels.Length];
                // Initialize transparent
                for (int i = 0; i < chunked.Length; i++)
                    chunked[i] = new Color(0, 0, 0, 0);

                for (int y = 0; y < height; y += targetChunkSize)
                {
                    for (int x = 0; x < width; x += targetChunkSize)
                    {
                        int chunkEndX = Mathf.Min(x + targetChunkSize, width);
                        int chunkEndY = Mathf.Min(y + targetChunkSize, height);

                        // Check for any opaque pixel and find representative color
                        Color chunkColor = default;
                        bool found = false;

                        // Try center first
                        int cx = Mathf.Min(x + targetChunkSize / 2, width - 1);
                        int cy = Mathf.Min(y + targetChunkSize / 2, height - 1);
                        Color center = pixels[cy * width + cx];
                        if (center.a > 0.5f)
                        {
                            chunkColor = new Color(center.r, center.g, center.b, 1f);
                            found = true;
                        }

                        if (!found)
                        {
                            for (int iy = y; iy < chunkEndY && !found; iy++)
                            {
                                for (int ix = x; ix < chunkEndX && !found; ix++)
                                {
                                    Color px = pixels[iy * width + ix];
                                    if (px.a > 0.5f)
                                    {
                                        chunkColor = new Color(px.r, px.g, px.b, 1f);
                                        found = true;
                                    }
                                }
                            }
                        }

                        if (found)
                        {
                            for (int iy = y; iy < chunkEndY; iy++)
                                for (int ix = x; ix < chunkEndX; ix++)
                                    chunked[iy * width + ix] = chunkColor;
                        }
                    }
                }
                pixels = chunked;
            }

            Texture2D result = new Texture2D(width, height, TextureFormat.RGBA32, false);
            result.SetPixels(pixels);
            result.Apply();
            return result;
        }

        /// <summary>
        /// Combined crop + alpha transfer from diffuse frame.
        /// Replaces the separate CropToContent → GetPixels → alpha loop → SetPixels calls
        /// used in ProcessNormalFrame/ProcessHeightFrame.
        /// Dilates RGB outward into transparent areas before alpha transfer so that
        /// anti-aliased edge pixels get valid data from nearest opaque neighbor.
        /// </summary>
        public Texture2D CropAndTransferAlpha(Texture2D rawTexture, Rect cropBounds, Texture2D diffuseFrame)
        {
            if (rawTexture == null || diffuseFrame == null) return null;

            int cropX = Mathf.Clamp(Mathf.RoundToInt(cropBounds.x), 0, rawTexture.width - 1);
            int cropY = Mathf.Clamp(Mathf.RoundToInt(cropBounds.y), 0, rawTexture.height - 1);
            int cropW = Mathf.Min(Mathf.RoundToInt(cropBounds.width), rawTexture.width - cropX);
            int cropH = Mathf.Min(Mathf.RoundToInt(cropBounds.height), rawTexture.height - cropY);

            // Single GetPixels call for the crop region
            Color[] pixels = rawTexture.GetPixels(cropX, cropY, cropW, cropH);
            Color[] diffusePixels = diffuseFrame.GetPixels();

            // Dilate RGB into transparent areas before alpha transfer.
            // Normal/height renders use alpha-test, so edge pixels below the cutoff
            // have black RGB from the clear color. Dilation copies valid data from
            // opaque neighbors into those edge pixels.
            DilateRGB(pixels, cropW, cropH, 4);

            // Transfer alpha in-place
            int count = Mathf.Min(pixels.Length, diffusePixels.Length);
            for (int i = 0; i < count; i++)
            {
                pixels[i].a = diffusePixels[i].a;
            }

            Texture2D result = new Texture2D(cropW, cropH, TextureFormat.RGBA32, false);
            result.SetPixels(pixels);
            result.Apply();
            return result;
        }

        /// <summary>
        /// Expand RGB from opaque pixels into transparent neighbors (in-place).
        /// Each pass extends coverage by 1 pixel using 4-connected neighbors.
        /// Used to fill edge pixels that have black RGB from render target clear color
        /// but will receive non-zero alpha from diffuse alpha transfer.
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
        /// Calculate center point for sprite anchoring
        /// </summary>
        public Vector2 CalculateCenterPoint(Texture2D texture, Rect contentBounds)
        {
            if (texture == null || contentBounds.width == 0 || contentBounds.height == 0)
                return Vector2.zero;

            // Calculate center relative to content bounds
            float centerX = contentBounds.x + contentBounds.width / 2f;
            float centerY = contentBounds.y + contentBounds.height / 2f;

            // Normalize to texture dimensions
            centerX /= texture.width;
            centerY /= texture.height;

            return new Vector2(centerX, centerY);
        }

        /// <summary>
        /// Apply edge cleanup to remove artifacts
        /// </summary>
        public Texture2D CleanupEdges(Texture2D texture, float alphaThreshold = 0.5f)
        {
            if (texture == null)
                return null;

            int width = texture.width;
            int height = texture.height;
            Color[] pixels = texture.GetPixels();
            Color[] newPixels = new Color[pixels.Length];

            // Copy original pixels
            Array.Copy(pixels, newPixels, pixels.Length);

            // Clean up isolated pixels
            for (int y = 1; y < height - 1; y++)
            {
                for (int x = 1; x < width - 1; x++)
                {
                    int index = y * width + x;
                    Color pixel = pixels[index];

                    if (pixel.a > alphaThreshold)
                    {
                        // Count neighboring pixels with alpha
                        int neighbors = 0;

                        for (int dy = -1; dy <= 1; dy++)
                        {
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                if (dx == 0 && dy == 0) continue;

                                int neighborIndex = (y + dy) * width + (x + dx);
                                if (pixels[neighborIndex].a > alphaThreshold)
                                {
                                    neighbors++;
                                }
                            }
                        }

                        // Remove isolated pixels (less than 2 neighbors)
                        if (neighbors < 2)
                        {
                            newPixels[index] = new Color(0, 0, 0, 0);
                        }
                    }
                }
            }

            Texture2D cleanedTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            cleanedTexture.SetPixels(newPixels);
            cleanedTexture.Apply();

            return cleanedTexture;
        }

        /// <summary>
        /// Create a composite image from multiple layers
        /// </summary>
        public Texture2D CompositeLayers(Texture2D[] layers)
        {
            if (layers == null || layers.Length == 0)
                return null;

            // Find maximum dimensions
            int maxWidth = 0;
            int maxHeight = 0;

            foreach (var layer in layers)
            {
                if (layer != null)
                {
                    maxWidth = Mathf.Max(maxWidth, layer.width);
                    maxHeight = Mathf.Max(maxHeight, layer.height);
                }
            }

            if (maxWidth == 0 || maxHeight == 0)
                return null;

            // Create composite texture
            Texture2D composite = new Texture2D(maxWidth, maxHeight, TextureFormat.RGBA32, false);
            Color[] compositePixels = new Color[maxWidth * maxHeight];

            // Initialize with transparent
            for (int i = 0; i < compositePixels.Length; i++)
            {
                compositePixels[i] = new Color(0, 0, 0, 0);
            }

            // Blend layers
            foreach (var layer in layers)
            {
                if (layer == null) continue;

                Color[] layerPixels = layer.GetPixels();

                for (int y = 0; y < layer.height; y++)
                {
                    for (int x = 0; x < layer.width; x++)
                    {
                        int layerIndex = y * layer.width + x;
                        int compositeIndex = y * maxWidth + x;

                        Color layerPixel = layerPixels[layerIndex];

                        if (layerPixel.a > 0)
                        {
                            // Alpha blend
                            Color existingPixel = compositePixels[compositeIndex];
                            compositePixels[compositeIndex] = Color.Lerp(existingPixel, layerPixel, layerPixel.a);
                        }
                    }
                }
            }

            composite.SetPixels(compositePixels);
            composite.Apply();

            return composite;
        }

        /// <summary>
        /// Set the target chunk size for pixelation
        /// </summary>
        public void SetTargetChunkSize(int chunkSize)
        {
            targetChunkSize = Mathf.Clamp(chunkSize, 1, 8);
        }

        /// <summary>
        /// Get current chunk size
        /// </summary>
        public int GetTargetChunkSize()
        {
            return targetChunkSize;
        }

        /// <summary>
        /// Rotate a texture by 0, 90, 180, or 270 degrees clockwise
        /// </summary>
        /// <param name="source">Source texture to rotate</param>
        /// <param name="degrees">Rotation angle (must be 0, 90, 180, or 270)</param>
        /// <returns>New rotated texture (caller is responsible for destroying it)</returns>
        public Texture2D RotateTexture(Texture2D source, int degrees)
        {
            if (source == null)
                return null;

            // Normalize to 0, 90, 180, 270
            degrees = ((degrees % 360) + 360) % 360;
            if (degrees != 0 && degrees != 90 && degrees != 180 && degrees != 270)
            {
                Debug.LogWarning($"RotateTexture: Invalid rotation {degrees}, must be 0, 90, 180, or 270. Returning original.");
                return source;
            }

            if (degrees == 0)
                return source; // No rotation needed

            int srcWidth = source.width;
            int srcHeight = source.height;
            Color[] srcPixels = source.GetPixels();

            int dstWidth, dstHeight;
            if (degrees == 90 || degrees == 270)
            {
                dstWidth = srcHeight;
                dstHeight = srcWidth;
            }
            else // 180
            {
                dstWidth = srcWidth;
                dstHeight = srcHeight;
            }

            Texture2D rotated = new Texture2D(dstWidth, dstHeight, TextureFormat.RGBA32, false);
            Color[] dstPixels = new Color[dstWidth * dstHeight];

            for (int y = 0; y < srcHeight; y++)
            {
                for (int x = 0; x < srcWidth; x++)
                {
                    Color pixel = srcPixels[y * srcWidth + x];
                    int dstX, dstY;

                    switch (degrees)
                    {
                        case 90:
                            // 90° clockwise: (x,y) -> (height-1-y, x)
                            dstX = srcHeight - 1 - y;
                            dstY = x;
                            break;
                        case 180:
                            // 180°: (x,y) -> (width-1-x, height-1-y)
                            dstX = srcWidth - 1 - x;
                            dstY = srcHeight - 1 - y;
                            break;
                        case 270:
                            // 270° clockwise (90° counter-clockwise): (x,y) -> (y, width-1-x)
                            dstX = y;
                            dstY = srcWidth - 1 - x;
                            break;
                        default:
                            dstX = x;
                            dstY = y;
                            break;
                    }

                    dstPixels[dstY * dstWidth + dstX] = pixel;
                }
            }

            rotated.SetPixels(dstPixels);
            rotated.Apply();

            return rotated;
        }
    }
}