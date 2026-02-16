using UnityEngine;
using System.IO;
using System;

namespace SpriteGeneration.Processing
{
    /// <summary>
    /// Handles conversion and color correction for UO-compatible TIFF format
    /// </summary>
    public class UOTiffConverter : MonoBehaviour
    {
        [Header("Color Correction Settings")]
        [SerializeField] private float orangeReductionFactor = 0.7f;
        [SerializeField] private float grayscaleBlend = 0.3f;
        [SerializeField] private bool applyGrayscaleToNaked = true;

        // Public accessors for combined processing in ImageProcessor
        public float OrangeReductionFactor => orangeReductionFactor;
        public float GrayscaleBlend => grayscaleBlend;
        public bool ApplyGrayscaleToNaked => applyGrayscaleToNaked;

        /// <summary>
        /// Initialize the converter
        /// </summary>
        public void Initialize()
        {
        }

        /// <summary>
        /// Apply UO-specific color correction
        /// </summary>
        public Texture2D ApplyColorCorrection(Texture2D texture, bool isNakedPart)
        {
            if (texture == null)
                return null;

            int width = texture.width;
            int height = texture.height;
            Color[] pixels = texture.GetPixels();
            Color[] correctedPixels = new Color[pixels.Length];

            for (int i = 0; i < pixels.Length; i++)
            {
                Color pixel = pixels[i];

                // Skip transparent pixels
                if (pixel.a < 0.01f)
                {
                    correctedPixels[i] = pixel;
                    continue;
                }

                // Apply corrections
                Color corrected = pixel;

                // Reduce orange/red tint
                corrected = ReduceOrangeTint(corrected);

                // Apply grayscale blend for naked parts
                if (isNakedPart && applyGrayscaleToNaked)
                {
                    corrected = ApplyGrayscaleBlend(corrected);
                }

                // Adjust brightness and contrast
                corrected = AdjustBrightnessContrast(corrected, 1.1f, 1.05f);

                // Preserve alpha
                corrected.a = pixel.a;

                correctedPixels[i] = corrected;
            }

            Texture2D correctedTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            correctedTexture.SetPixels(correctedPixels);
            correctedTexture.Apply();

            return correctedTexture;
        }

        /// <summary>
        /// Reduce orange/red tint from Synty models
        /// </summary>
        private Color ReduceOrangeTint(Color color)
        {
            // Detect if color is orange-ish (high red, moderate green, low blue)
            float orangeness = 0f;
            if (color.r > color.g && color.g > color.b)
            {
                orangeness = (color.r - color.b) * (color.g / color.r);
            }

            if (orangeness > 0.1f)
            {
                // Reduce red channel and slightly boost blue
                color.r *= (1f - orangeness * orangeReductionFactor);
                color.b *= (1f + orangeness * 0.2f);
            }

            return color;
        }

        /// <summary>
        /// Apply grayscale blend for more neutral skin tones
        /// </summary>
        private Color ApplyGrayscaleBlend(Color color)
        {
            float gray = color.r * 0.299f + color.g * 0.587f + color.b * 0.114f;
            Color grayColor = new Color(gray, gray, gray, color.a);

            return Color.Lerp(color, grayColor, grayscaleBlend);
        }

        /// <summary>
        /// Adjust brightness and contrast
        /// </summary>
        private Color AdjustBrightnessContrast(Color color, float brightness, float contrast)
        {
            // Apply brightness
            color.r *= brightness;
            color.g *= brightness;
            color.b *= brightness;

            // Apply contrast
            color.r = ((color.r - 0.5f) * contrast) + 0.5f;
            color.g = ((color.g - 0.5f) * contrast) + 0.5f;
            color.b = ((color.b - 0.5f) * contrast) + 0.5f;

            // Clamp values
            color.r = Mathf.Clamp01(color.r);
            color.g = Mathf.Clamp01(color.g);
            color.b = Mathf.Clamp01(color.b);

            return color;
        }

        /// <summary>
        /// Convert texture to UO color palette (256 colors)
        /// </summary>
        public Texture2D QuantizeToUOPalette(Texture2D texture)
        {
            if (texture == null)
                return null;

            int width = texture.width;
            int height = texture.height;
            Color[] pixels = texture.GetPixels();
            Color[] quantizedPixels = new Color[pixels.Length];

            for (int i = 0; i < pixels.Length; i++)
            {
                Color pixel = pixels[i];

                // Skip transparent pixels
                if (pixel.a < 0.01f)
                {
                    quantizedPixels[i] = new Color(0, 0, 0, 0);
                    continue;
                }

                // Quantize to 5-6-5 bit color (UO standard)
                int r = Mathf.RoundToInt(pixel.r * 31f) * 8;
                int g = Mathf.RoundToInt(pixel.g * 63f) * 4;
                int b = Mathf.RoundToInt(pixel.b * 31f) * 8;

                quantizedPixels[i] = new Color(
                    r / 255f,
                    g / 255f,
                    b / 255f,
                    pixel.a
                );
            }

            Texture2D quantizedTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            quantizedTexture.SetPixels(quantizedPixels);
            quantizedTexture.Apply();

            return quantizedTexture;
        }

        /// <summary>
        /// Save texture as TIFF file
        /// Note: Unity doesn't have built-in TIFF support, so we'll save as PNG and note this for conversion
        /// </summary>
        public void SaveAsTiff(Texture2D texture, string filePath)
        {
            if (texture == null)
            {
                Debug.LogError("Cannot save null texture as TIFF");
                return;
            }

            // Save as PNG first, then convert to TIFF using Python
            byte[] pngData = texture.EncodeToPNG();
            string pngPath = Path.ChangeExtension(filePath, ".png");
            SpriteGeneration.Core.SpriteGenerationPipeline.WriteFileWithRetry(pngPath, pngData);

            // Convert PNG to TIFF using Python (same approach as StaticItemRenderer)
            ConvertPngToTiff(pngPath, filePath);
        }

        /// <summary>
        /// Convert PNG to TIFF using Python with PIL
        /// </summary>
        private void ConvertPngToTiff(string pngPath, string tiffPath)
        {
            try
            {
                // Use Python with PIL to convert PNG to TIFF with LZW compression
                string pythonScript = @"
import sys
from PIL import Image

png_path = sys.argv[1]
tiff_path = sys.argv[2]

try:
    img = Image.open(png_path)
    if img.mode != 'RGBA':
        img = img.convert('RGBA')
    img.save(tiff_path, format='TIFF', compression='tiff_lzw')
    print(f'Converted: {tiff_path}')
except Exception as e:
    print(f'Error: {e}')
    sys.exit(1)
";

                // Write temporary Python script
                string scriptPath = Path.Combine(Path.GetTempPath(), "png_to_tiff_sprite.py");
                File.WriteAllText(scriptPath, pythonScript);

                // Execute Python script
                var startInfo = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "python",
                    Arguments = $"\"{scriptPath}\" \"{pngPath}\" \"{tiffPath}\"",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                using (var process = System.Diagnostics.Process.Start(startInfo))
                {
                    process.WaitForExit(5000); // 5 second timeout

                    if (process.ExitCode == 0)
                    {
                        // Successfully converted - keep PNG for debugging
                        // File.Delete(pngPath);
                        // TIFF conversion successful, PNG kept
                    }
                    else
                    {
                        // Conversion failed, keep PNG
                        string error = process.StandardError.ReadToEnd();
                        Debug.LogWarning($"TIFF conversion failed for {pngPath}, keeping PNG: {error}");
                    }
                }

                // Cleanup temp script
                if (File.Exists(scriptPath))
                    File.Delete(scriptPath);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"Could not convert to TIFF (Python/PIL not available): {e.Message}. Keeping PNG at {pngPath}");
            }
        }

        /// <summary>
        /// Create TIFF header (placeholder for actual TIFF implementation)
        /// </summary>
        private byte[] CreateTiffHeader(int width, int height, int bitsPerSample)
        {
            // This is a simplified placeholder
            // Actual TIFF implementation would create proper IFD structures
            byte[] header = new byte[8];

            // TIFF magic number (little-endian)
            header[0] = 0x49; // 'I'
            header[1] = 0x49; // 'I'

            // TIFF version (42)
            header[2] = 0x2A;
            header[3] = 0x00;

            // Offset to first IFD
            header[4] = 0x08;
            header[5] = 0x00;
            header[6] = 0x00;
            header[7] = 0x00;

            return header;
        }

        /// <summary>
        /// Apply hue shift for different equipment colors
        /// </summary>
        public Texture2D ApplyHueShift(Texture2D texture, float hueShift)
        {
            if (texture == null)
                return null;

            int width = texture.width;
            int height = texture.height;
            Color[] pixels = texture.GetPixels();
            Color[] shiftedPixels = new Color[pixels.Length];

            for (int i = 0; i < pixels.Length; i++)
            {
                Color pixel = pixels[i];

                if (pixel.a < 0.01f)
                {
                    shiftedPixels[i] = pixel;
                    continue;
                }

                // Convert to HSV
                float h, s, v;
                Color.RGBToHSV(pixel, out h, out s, out v);

                // Apply hue shift
                h = (h + hueShift) % 1f;
                if (h < 0) h += 1f;

                // Convert back to RGB
                Color shifted = Color.HSVToRGB(h, s, v);
                shifted.a = pixel.a;

                shiftedPixels[i] = shifted;
            }

            Texture2D shiftedTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            shiftedTexture.SetPixels(shiftedPixels);
            shiftedTexture.Apply();

            return shiftedTexture;
        }

        /// <summary>
        /// Apply dyeing system for UO color customization
        /// </summary>
        public Texture2D ApplyDyeColor(Texture2D texture, Color dyeColor, float intensity = 0.5f)
        {
            if (texture == null)
                return null;

            int width = texture.width;
            int height = texture.height;
            Color[] pixels = texture.GetPixels();
            Color[] dyedPixels = new Color[pixels.Length];

            for (int i = 0; i < pixels.Length; i++)
            {
                Color pixel = pixels[i];

                if (pixel.a < 0.01f)
                {
                    dyedPixels[i] = pixel;
                    continue;
                }

                // Apply dye color based on grayscale value
                float gray = pixel.r * 0.299f + pixel.g * 0.587f + pixel.b * 0.114f;

                // Multiply grayscale by dye color
                Color dyed = dyeColor * gray;

                // Blend with original based on intensity
                dyed = Color.Lerp(pixel, dyed, intensity);
                dyed.a = pixel.a;

                dyedPixels[i] = dyed;
            }

            Texture2D dyedTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            dyedTexture.SetPixels(dyedPixels);
            dyedTexture.Apply();

            return dyedTexture;
        }

        /// <summary>
        /// Ensure proper transparency for UO client
        /// </summary>
        public Texture2D EnsureUOTransparency(Texture2D texture)
        {
            if (texture == null)
                return null;

            Color[] pixels = texture.GetPixels();

            for (int i = 0; i < pixels.Length; i++)
            {
                Color pixel = pixels[i];

                // Pure black (0,0,0) should be transparent in UO
                if (pixel.r < 0.01f && pixel.g < 0.01f && pixel.b < 0.01f)
                {
                    pixels[i] = new Color(0, 0, 0, 0);
                }
                // Very dark colors might also need transparency
                else if (pixel.r < 0.05f && pixel.g < 0.05f && pixel.b < 0.05f && pixel.a > 0.5f)
                {
                    // Reduce alpha for very dark colors
                    pixel.a *= 0.5f;
                    pixels[i] = pixel;
                }
            }

            Texture2D processedTexture = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
            processedTexture.SetPixels(pixels);
            processedTexture.Apply();

            return processedTexture;
        }
    }
}